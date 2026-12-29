using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;

// The island chooses its layout from the lyric state, so "searching", "none" and "found" must always
// describe the track that is playing now, never an earlier one or a short network failure.
internal static class LyricsTrackStateTests
{
    private static void Assert(bool value,string what){if(!value)throw new Exception("Lyric track state: "+what);}
    private const string Synced="{\"syncedLyrics\":\"[00:01.00]Fixture line\\n[00:03.00]Second line\"}";
    private static HttpResponseMessage Ok()=>new(HttpStatusCode.OK){Content=new StringContent(Synced)};
    // Each request waits until the test answers it, so the order of replies is under the test's control.
    private sealed class Gated : HttpMessageHandler
    {
        internal readonly List<TaskCompletionSource<HttpResponseMessage>> Replies=new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {var reply=new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);lock(Replies)Replies.Add(reply);token.Register(()=>reply.TrySetCanceled(token));return reply.Task;}
        internal async Task<TaskCompletionSource<HttpResponseMessage>> Wait(int index)
        {for(int i=0;i<200;i++){lock(Replies)if(Replies.Count>index)return Replies[index];await Task.Delay(10);}throw new TimeoutException("No lyric request arrived.");}
    }
    private sealed class Scripted(params Func<HttpResponseMessage>[] replies) : HttpMessageHandler
    {
        internal int Requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {int index=Math.Min(Requests++,replies.Length-1);return Task.FromResult(replies[index]());}
    }
    internal static void Run(Action<string,Action> test)
    {
        test("A late lyric reply for an earlier track cannot change the current track's state",()=>Task.Run(async()=>
        {
            var gated=new Gated();using var service=new LyricsService(gated){SelectedSource="LRCLIB"};
            var first=service.Load("First fixture","Artist",180,true,true);var firstReply=await gated.Wait(0);
            Assert(service.Current("First fixture","Artist",180).State==LyricState.Searching,"first track searches");
            var second=service.Load("Second fixture","Artist",200,true,true);var secondReply=await gated.Wait(1);
            Assert(service.Current("Second fixture","Artist",200).State==LyricState.Searching,"second track searches");
            Assert(service.Current("First fixture","Artist",180).State==LyricState.Off,"the earlier track no longer has a state");
            firstReply.TrySetResult(Ok());await first;
            Assert(service.Result.State==LyricState.Searching && service.Result.Lines.Length==0,"the late reply is ignored");
            secondReply.TrySetResult(new HttpResponseMessage(HttpStatusCode.NotFound));await second;
            Assert(service.Current("Second fixture","Artist",200).State==LyricState.None,"the second track has no lyrics");
        }).GetAwaiter().GetResult());
        test("Going back to an earlier track uses its cached lyrics without a new request",()=>Task.Run(async()=>
        {
            var handler=new Scripted(Ok);using var service=new LyricsService(handler){SelectedSource="LRCLIB"};
            await service.Load("First fixture","Artist",180,true,true);await service.Load("Second fixture","Artist",200,true,true);
            await service.Load("First fixture","Artist",180,true,true);
            Assert(handler.Requests==2 && service.Current("First fixture","Artist",180).State==LyricState.Found,"cache is reused");
        }).GetAwaiter().GetResult());
        test("Repeated media ticks during a search do not start another request",()=>Task.Run(async()=>
        {
            var gated=new Gated();using var service=new LyricsService(gated){SelectedSource="LRCLIB"};
            var first=service.Load("Fixture","Artist",180,true,true);var reply=await gated.Wait(0);
            for(int i=0;i<5;i++)await service.Load("Fixture","Artist",180,true,true);
            lock(gated.Replies)Assert(gated.Replies.Count==1,"one request only");
            reply.TrySetResult(Ok());await first;Assert(service.Result.State==LyricState.Found,"lyrics found");
        }).GetAwaiter().GetResult());
        test("A failed lyric request is not remembered as missing lyrics and is tried again after a pause",()=>Task.Run(async()=>
        {
            long now=0;var handler=new Scripted(()=>new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),Ok);
            using var service=new LyricsService(handler){SelectedSource="LRCLIB",Ticks=()=>now};
            await service.Load("Fixture","Artist",180,true,true);Assert(service.Result.State==LyricState.Failed,"failure is shown as a failure");
            now+=1000;await service.Load("Fixture","Artist",180,true,true);Assert(handler.Requests==1 && service.Result.State==LyricState.Failed,"no retry on every tick");
            now+=30_000;await service.Load("Fixture","Artist",180,true,true);Assert(handler.Requests==2 && service.Result.State==LyricState.Found,"retried after the pause");
        }).GetAwaiter().GetResult());
        test("Lyrics whose answer stops after the headers time out and can be retried",()=>Task.Run(async()=>
        {
            HttpResponseMessage Stalled()=>new(HttpStatusCode.OK){Content=new StreamContent(new MayBiForkTests.StalledNetwork.Silent())};
            var handler=new Scripted(Stalled,Ok);using var service=new LyricsService(handler){SelectedSource="LRCLIB",AnswerLimit=TimeSpan.FromMilliseconds(200)};
            await service.Load("Fixture","Artist",180,true,true).WaitAsync(TimeSpan.FromSeconds(10));
            Assert(service.Result is {State:LyricState.Failed,Status:"Lyrics request timed out. Tap Retry."},"the wait ends");
            service.Retry();await service.Load("Fixture","Artist",180,true,true);
            Assert(handler.Requests==2 && service.Result.State==LyricState.Found,"a retry works");
        }).GetAwaiter().GetResult());
        test("A stalled answer for an earlier track ends without a word about it",()=>Task.Run(async()=>
        {
            var handler=new Scripted(()=>new(HttpStatusCode.OK){Content=new StreamContent(new MayBiForkTests.StalledNetwork.Silent())},Ok);
            using var service=new LyricsService(handler){SelectedSource="LRCLIB"};var states=new List<LyricState>();
            var first=service.Load("First fixture","Artist",180,true,true);service.Changed+=()=>states.Add(service.Result.State);
            await service.Load("Second fixture","Artist",200,true,true);await first.WaitAsync(TimeSpan.FromSeconds(5));
            Assert(!states.Contains(LyricState.Failed) && service.Current("Second fixture","Artist",200).State==LyricState.Found,"the change of track is silent");
        }).GetAwaiter().GetResult());
        test("Missing lyrics are remembered for five minutes and then looked up again",()=>Task.Run(async()=>
        {
            long now=0;var handler=new Scripted(()=>new HttpResponseMessage(HttpStatusCode.NotFound));
            using var service=new LyricsService(handler){SelectedSource="LRCLIB",Ticks=()=>now};
            await service.Load("Fixture","Artist",180,true,true);Assert(service.Result.State==LyricState.None,"none found");
            await service.Load("Other fixture","Artist",200,true,true);now+=60_000;
            await service.Load("Fixture","Artist",180,true,true);Assert(handler.Requests==2 && service.Result.State==LyricState.None,"the miss is remembered");
            now+=5*60*1000;await service.Load("Fixture","Artist",180,true,true);Assert(handler.Requests==3,"looked up again after five minutes");
        }).GetAwaiter().GetResult());
        test("A late Romaji conversion cannot replace the next track's lyrics",()=>Task.Run(async()=>
        {
            var conversion=new TaskCompletionSource<string[]>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var service=new LyricsService{Romanize=(_,_)=>conversion.Task};service.SetTextMode("Romaji");
            service.Import("First fixture","Artist",100,"[00:01]君の声が聞こえる");var pending=service.Conversion;
            Assert(service.Result.Status.StartsWith("Preparing Romaji",StringComparison.Ordinal),"conversion starts");
            service.Import("Second fixture","Artist",120,"[00:01]Plain English line");
            conversion.TrySetResult(new[]{"kimi no koe ga kikoeru",""});await pending;
            Assert(service.Result.Lines[0].Text=="Plain English line" && service.Current("Second fixture","Artist",120).State==LyricState.Found,"the second track stays");
        }).GetAwaiter().GetResult());
    }
}
