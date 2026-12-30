using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MayBi;

// Timeline availability, sparse-position interpolation, Auto source following, browser exclusion
// (ported from PR #7) and output-capture diagnostics. No media session or audio device is opened.
internal static class MediaPlaybackTests
{
    private static void Assert(bool value,string reason="Media playback assertion failed."){if(!value)throw new Exception(reason);}
    internal static void Run(Action<string,Action> test)
    {
        test("Timeline availability hides unknown durations and separates read-only progress from seeking",()=>
        {
            foreach(double duration in new[]{0,-5,double.NaN,double.PositiveInfinity})Assert(MediaTimelinePolicy.State(duration,true)==MediaTimelineState.None && MediaTimelinePolicy.State(duration,false)==MediaTimelineState.None);
            Assert(MediaTimelinePolicy.State(180,false)==MediaTimelineState.ReadOnly && MediaTimelinePolicy.State(180,true)==MediaTimelineState.Seekable);
            using var media=new MediaService(ex=>throw ex){DiagnosticFixture=true};media.DiagnosticPlayback(true);Assert(media.TimelineState==MediaTimelineState.Seekable);
            media.SelectNone();Assert(media.TimelineState==MediaTimelineState.None && media.Timeline()==(0d,0d));
        });
        test("Timeline labels show accumulated hours instead of wrapping long media at midnight",()=>
        {
            Assert(MediaTimelinePolicy.FormatPosition(12.9,180)=="0:12");
            Assert(MediaTimelinePolicy.FormatPosition(12.9,7200)=="0:00:12");
            Assert(MediaTimelinePolicy.FormatPosition(86399.9,90000)=="23:59:59");
            Assert(MediaTimelinePolicy.FormatPosition(86400,90000)=="24:00:00");
            Assert(MediaTimelinePolicy.FormatPosition(172801,172801)=="48:00:01");
        });
        test("Hover media progress never follows an unrelated running countdown",()=>
        {
            Assert(MediaTimelinePolicy.PeekLiveProgress(true,false,100,10,2,.7)==null,"Paused media must retain its published position.");
            Assert(MediaTimelinePolicy.PeekLiveProgress(true,true,100,10,2,.7)==.12,"Playing media must follow its own timeline.");
            Assert(MediaTimelinePolicy.PeekLiveProgress(true,true,0,0,2,.7)==null,"Unavailable media timeline must not use a countdown.");
            Assert(MediaTimelinePolicy.PeekLiveProgress(false,false,100,10,2,.7)==.7,"Countdown preview must still follow its own progress.");
        });
        test("Timeline interpolates sparse player updates and survives a missing update stamp",()=>
        {
            var t0=new DateTimeOffset(2026,11,14,12,0,0,TimeSpan.Zero);var start=TimeSpan.Zero;var end=TimeSpan.FromSeconds(200);var clock=new MediaTimelineClock();
            Assert(clock.Sample(start,end,TimeSpan.FromSeconds(10),t0,true,t0.AddSeconds(5))==(15d,200d),"Fresh stamp did not advance.");
            Assert(clock.Sample(start,end,TimeSpan.FromSeconds(10),t0,true,t0.AddSeconds(30)).elapsed==40,"Sparse snapshot did not keep advancing.");
            Assert(clock.Sample(start,end,TimeSpan.FromSeconds(10),t0,false,t0.AddSeconds(31)).elapsed==40,"Pause without a new snapshot jumped back.");
            Assert(clock.Sample(start,end,TimeSpan.FromSeconds(42),t0.AddSeconds(31),false,t0.AddSeconds(32)).elapsed==42,"A published pause position was ignored.");
            var missing=new MediaTimelineClock();
            Assert(missing.Sample(start,end,TimeSpan.FromSeconds(20),default,true,t0).elapsed==20 && missing.Sample(start,end,TimeSpan.FromSeconds(20),default,true,t0.AddSeconds(3)).elapsed==23,"Unset stamp did not interpolate locally.");
            Assert(new MediaTimelineClock().Sample(start,end,TimeSpan.FromSeconds(20),t0.AddHours(1),true,t0).elapsed==20,"Future stamp moved the position.");
            Assert(clock.Sample(start,end,TimeSpan.FromSeconds(190),t0,true,t0.AddSeconds(60)).elapsed==200,"Position exceeded the duration.");
            Assert(new MediaTimelineClock().Sample(TimeSpan.FromSeconds(100),TimeSpan.FromSeconds(160),TimeSpan.FromSeconds(130),t0,false,t0)==(30d,60d),"Start offset was not applied.");
            Assert(new MediaTimelineClock().Sample(TimeSpan.Zero,TimeSpan.Zero,TimeSpan.Zero,t0,true,t0.AddSeconds(9))==(0d,0d),"A player without a timeline reported progress.");
        });
        test("Live timeline accumulates subpixel progress without changing the interpolated time or endpoints",()=>
        {
            foreach(double dpi in new[]{1d,1.25,2d})
            {
                const double width=360,duration=200;double presented=.4;int writes=0;
                for(int frame=1;frame<=240;frame++)
                {
                    double exact=.4+frame/(240d*duration);
                    if(MediaTimelinePolicy.ShouldPresentProgress(presented,exact,width,dpi)){presented=exact;writes++;}
                    Assert(Math.Abs(exact-presented)*width*dpi<.125+1e-9,"Deferred position exceeded the visible tolerance.");
                }
                Assert(writes>0 && writes<60,"Slow position still rewrote the WPF range every frame.");
                Assert(MediaTimelinePolicy.ShouldPresentProgress(.99999,1,width,dpi)&&MediaTimelinePolicy.ShouldPresentProgress(.00001,0,width,dpi));
                Assert(!MediaTimelinePolicy.ShouldPresentProgress(presented,presented,width,dpi));
            }
        });
        test("Timeline follows playback after a focused seek stops editing, without interrupting drag or debounce",()=>
        {
            Assert(!MediaTimelinePolicy.ShouldFollowPosition(true,false),"A drag was overwritten by playback.");
            Assert(!MediaTimelinePolicy.ShouldFollowPosition(false,true),"A pending keyboard or click seek was overwritten.");
            Assert(!MediaTimelinePolicy.ShouldFollowPosition(true,true));
            Assert(MediaTimelinePolicy.ShouldFollowPosition(false,false),"Playback did not resume presenting progress after the edit.");
        });
        test("Auto source follows an app that starts playing without stealing from pins or for browser previews",()=>
        {
            Assert(MediaFollowPolicy.Started(new[]{"Spotify.exe"},new[]{"Spotify.exe","Telegram.TelegramDesktop","Telegram.TelegramDesktop"}).SequenceEqual(new[]{"Telegram.TelegramDesktop"}));
            var telegram=new[]{"Telegram.TelegramDesktop"};
            Assert(MediaFollowPolicy.Follow(true,true,"Spotify.exe",false,telegram,null,true)=="Telegram.TelegramDesktop");
            Assert(MediaFollowPolicy.Follow(true,true,"Spotify.exe",true,telegram,null,true)=="Telegram.TelegramDesktop");
            Assert(MediaFollowPolicy.Follow(false,true,"Spotify.exe",false,telegram,null,true)==null && MediaFollowPolicy.Follow(true,false,"Spotify.exe",false,telegram,null,true)==null);
            Assert(MediaFollowPolicy.Follow(true,true,"Spotify.exe",true,new[]{"chrome"},null,true)==null && MediaFollowPolicy.Follow(true,true,"Spotify.exe",true,new[]{"308046B0AF4A39CB"},null,true)==null);
            Assert(MediaFollowPolicy.Follow(true,true,"Spotify.exe",false,new[]{"chrome"},null,true)=="chrome" && MediaFollowPolicy.Follow(true,true,"Spotify.exe",false,new[]{"chrome"},null,false)==null);
            Assert(MediaFollowPolicy.Follow(true,true,"Spotify.exe",false,new[]{"Spotify.exe"},null,true)==null && MediaFollowPolicy.Follow(true,true,"Spotify.exe",false,Array.Empty<string>(),null,true)==null);
            Assert(MediaFollowPolicy.Follow(true,true,null,false,new[]{"a.exe","b.exe"},"b.exe",true)=="b.exe" && MediaFollowPolicy.Follow(true,true,null,false,new[]{"a.exe","b.exe"},"c.exe",true)=="a.exe");
            var pinned=new MediaSourceSelection();pinned.Select("Spotify.exe");
            Assert(pinned.Resolve(new[]{"Spotify.exe","Telegram.TelegramDesktop"},"Telegram.TelegramDesktop","Spotify.exe")=="Spotify.exe" && pinned.Id!=MediaSourceSelection.AutoId);
            using var media=new MediaService(ex=>throw ex){DiagnosticFixture=true};Assert(media.FollowsPlayback && !media.BrowserMediaExcluded);
            media.Configure(new Settings{MediaFollowsPlayback=false,ExcludeBrowserMedia=true});Assert(!media.FollowsPlayback && media.BrowserMediaExcluded);
        });
        test("Browser exclusion rejects browsers and opaque identities while preserving music apps",()=>
        {
            foreach(string source in new[]{"chrome.exe","Microsoft.MSEdge_8weky","firefox.exe","brave.exe","opera.exe","vivaldi.exe","Arc.exe","Aside.exe","zen.exe","58F7597A8562782A","8e84ae57-22ff-4526-a705-a6249c1f5e60"})
                Assert(!MediaPreviewPolicy.AllowSession(true,source) && MediaPreviewPolicy.AllowSession(false,source),"Not excluded: "+source);
            Assert(!MediaPreviewPolicy.AllowSession(true,"com.vendor.player","Google Chrome") && !MediaPreviewPolicy.AllowSession(true,"com.vendor.player","Microsoft Edge"));
            foreach(string source in new[]{"Spotify.exe","AppleMusic.exe","vlc.exe","Music.UI.exe","Telegram.TelegramDesktop"})Assert(MediaPreviewPolicy.AllowSession(true,source),"Excluded: "+source);
            Assert(!new Settings().ExcludeBrowserMedia);
        });
        test("Filtered media sessions cannot restore a browser through current previous or pinned selection",()=>
        {
            string[] discovered={"chrome.exe","Spotify.exe","firefox.exe"};
            var sessions=discovered.Where(source=>MediaPreviewPolicy.AllowSession(true,source)).ToArray();
            var selection=new MediaSourceSelection();
            Assert(selection.Resolve(sessions,"chrome.exe","firefox.exe")=="Spotify.exe");
            selection.Select("chrome.exe");Assert(selection.Resolve(sessions,"chrome.exe")=="Spotify.exe" && selection.Id==MediaSourceSelection.AutoId);
            Assert(selection.Resolve(Array.Empty<string>(),"chrome.exe")==null);
            selection.Select(null);Assert(selection.Resolve(sessions,"Spotify.exe")==null && selection.IsNone);
            selection.Select(MediaSourceSelection.AutoId);Assert(selection.Resolve(discovered,"chrome.exe")=="chrome.exe");
        });
        test("Media source preferences default, persist and follow Audio reset and restore",()=>
        {
            var defaults=FactoryDefaults.Create();Assert(defaults.MediaFollowsPlayback && !defaults.ExcludeBrowserMedia && new Settings().MediaFollowsPlayback);
            Assert(PreferenceReset.Categories["Audio"].Contains(nameof(Settings.MediaFollowsPlayback)) && PreferenceReset.Categories["Audio"].Contains(nameof(Settings.ExcludeBrowserMedia)));
            string root=Path.Combine(Path.GetTempPath(),"MayBi-media-source-"+Guid.NewGuid().ToString("N"));
            try
            {
                var store=new Store(root);store.Save("settings",new Settings{ExcludeBrowserMedia=true,MediaFollowsPlayback=false});
                var reloaded=new Store(root).Load<Settings>("settings");reloaded.Normalize();Assert(reloaded.ExcludeBrowserMedia && !reloaded.MediaFollowsPlayback,"Media source preferences did not survive reload.");
                PreferenceReset.Reset(store,reloaded,"Audio");Assert(!reloaded.ExcludeBrowserMedia && reloaded.MediaFollowsPlayback,"Audio reset kept media source preferences.");
                PreferenceReset.Restore(store,reloaded);Assert(reloaded.ExcludeBrowserMedia && !reloaded.MediaFollowsPlayback,"Restore lost media source preferences.");
            }
            finally{if(Directory.Exists(root))Directory.Delete(root,true);}
        });
        test("Output capture failures are described, retried with backoff and formats validated",()=>
        {
            Exception Hr(uint code)=>new System.Runtime.InteropServices.COMException("fixture",unchecked((int)code));
            Assert(AudioCaptureDiagnostics.Describe(Hr(0x8889000A)).StartsWith(Localization.Text("another app is using the output in exclusive mode")) && AudioCaptureDiagnostics.Describe(Hr(0x8889000A)).EndsWith("(0x8889000A)"));
            Assert(AudioCaptureDiagnostics.Describe(Hr(0x88890004)).Contains(Localization.Text("the output device changed or was removed")) && AudioCaptureDiagnostics.Describe(Hr(0x88890010)).Contains(Localization.Text("the Windows audio service is not running")));
            Assert(AudioCaptureDiagnostics.Describe(new NotSupportedException()).Contains(Localization.Text("the output sample format is not supported")) && AudioCaptureDiagnostics.Describe(new TimeoutException()).Contains(Localization.Text("the output delivered no samples while audio was playing")) && AudioCaptureDiagnostics.Describe(new InvalidOperationException()).StartsWith(Localization.Text("output capture could not start")));
            Assert(AudioCaptureDiagnostics.RetryDelay(1)==5000 && AudioCaptureDiagnostics.RetryDelay(2)==10000 && AudioCaptureDiagnostics.RetryDelay(5)==60000 && AudioCaptureDiagnostics.RetryDelay(50)==60000);
            Assert(AudioCaptureDiagnostics.SupportedFormat(32,2,true) && AudioCaptureDiagnostics.SupportedFormat(16,2,false) && AudioCaptureDiagnostics.SupportedFormat(24,6,false) && AudioCaptureDiagnostics.SupportedFormat(32,8,false));
            Assert(!AudioCaptureDiagnostics.SupportedFormat(64,2,true) && !AudioCaptureDiagnostics.SupportedFormat(16,2,true) && !AudioCaptureDiagnostics.SupportedFormat(8,2,false) && !AudioCaptureDiagnostics.SupportedFormat(16,0,false));
        });
        test("Timeline resume ignores the interval spent paused and resets for the next source",()=>
        {
            var t0=new DateTimeOffset(2026,11,26,10,0,0,TimeSpan.Zero);var clock=new MediaTimelineClock();var end=TimeSpan.FromSeconds(180);
            Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.FromSeconds(20),default,true,t0).elapsed==20);
            Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.FromSeconds(20),default,true,t0.AddSeconds(5)).elapsed==25);
            Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.FromSeconds(20),default,false,t0.AddSeconds(6)).elapsed==25);
            Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.FromSeconds(20),default,true,t0.AddSeconds(50)).elapsed==25);
            Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.FromSeconds(20),default,true,t0.AddSeconds(53)).elapsed==28);
            clock.Reset();Assert(clock.Sample(TimeSpan.Zero,end,TimeSpan.Zero,default,true,t0.AddSeconds(54)).elapsed==0);
        });
        test("Seek hit area belongs to the hover control and prevents page swipes",()=>
        {
            var strip=new PeekSeekStrip();var child=new System.Windows.Controls.Border();strip.Child=child;
            Assert(OverlayWindow.PeekGestureBlocked(child));
            Assert(!OverlayWindow.PeekGestureBlocked(new System.Windows.Controls.Border()));
        });
        test("A cover is replaced when its bytes change and reused while they stay the same",()=>
        {
            static MemoryStream Picture(byte shade)
            {
                var pixels=new byte[8*8*4];Array.Fill(pixels,shade);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(System.Windows.Media.Imaging.BitmapSource.Create(8,8,96,96,System.Windows.Media.PixelFormats.Bgra32,null,pixels,32)));
                var stream=new MemoryStream();encoder.Save(stream);return stream;
            }
            var first=MediaCover.Read(Picture(80),null);
            Assert(ReferenceEquals(first,MediaCover.Read(Picture(80),first)),"The same picture was decoded again.");
            var second=MediaCover.Read(Picture(200),first);
            Assert(!ReferenceEquals(first,second) && !ReferenceEquals(first.Image,second.Image),"A new picture kept the previous cover.");
        });
        test("A track that kept the previous cover is checked twice more, a track with its own cover never",()=>
        {
            var old=new MediaCover([1],new System.Windows.Media.DrawingImage());var fresh=new MediaCover([2],new System.Windows.Media.DrawingImage());var late=new LateCoverCheck();
            late.Observe(true,old,fresh);Assert(late.Wait==null,"A fresh cover needs no second look.");
            late.Observe(true,old,old);Assert(late.Wait==1200);
            late.Observe(false,old,old);Assert(late.Wait==1200,"Another event must not use up a check.");
            late.Spend();late.Observe(false,old,old);Assert(late.Wait==2500);
            late.Spend();late.Observe(false,old,old);Assert(late.Wait==null,"The checks must end.");
            late.Observe(true,old,null);Assert(late.Wait==1200,"A track without a picture may still get one.");
            late.Observe(false,null,fresh);Assert(late.Wait==null,"The late picture ends the checks.");
        });
        test("Another media source never shows the track or cover of the one before it",()=>
        {
            byte[] picture;
            {
                var pixels=System.Windows.Media.Imaging.BitmapSource.Create(4,4,96,96,System.Windows.Media.PixelFormats.Gray8,null,new byte[16],4);var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(pixels));
                using var data=new MemoryStream();encoder.Save(data);picture=data.ToArray();
            }
            foreach(string answer in new[]{"song","nothing","error"})
            {
                using var media=new MediaService(_=>{}){DiagnosticFixture=true};var seen=new List<string>();SceneSong? song=null;media.Changed+=()=>{seen.Add(media.Title);song=media.Song;};
                var track=new MediaTrack("Song A","Singer A","Album A","",()=>Task.FromResult<Stream?>(new MemoryStream(picture)));
                Task Ask(string id,Task<MediaTrack?> reply)=>media.ReadTrack(()=>id,()=>reply,()=>{});
                media.SwitchSource("A");Ask("A",Task.FromResult<MediaTrack?>(track)).GetAwaiter().GetResult();
                Assert(media.Title=="Song A" && media.Artwork!=null && song is {Title:"Song A"});
                // The same source keeps everything while it is asked again.
                var again=new TaskCompletionSource<MediaTrack?>();var refresh=Ask("A",again.Task);
                Assert(!media.SwitchSource("A") && media.Title=="Song A" && media.Artwork!=null,"The same source blinked.");
                again.SetResult(track);refresh.GetAwaiter().GetResult();Assert(media.Title=="Song A" && seen.All(title=>title=="Song A"));
                // An answer and a cover of A are still on their way when B is chosen.
                var lateCover=new TaskCompletionSource<Stream?>();var late=Ask("A",Task.FromResult<MediaTrack?>(track with{Title="Song A2",Cover=()=>lateCover.Task}));
                Assert(media.SwitchSource("B"));
                Assert(media.Title=="" && media.Artist=="" && media.Artwork==null && media.Song==null && !media.Playing && !media.CanToggle && !media.CanNext && !media.CanPrevious && !media.CanSeek,"The old track is still there.");
                var slow=new TaskCompletionSource<MediaTrack?>();var asked=Ask("B",slow.Task);
                lateCover.SetResult(new MemoryStream(picture));late.GetAwaiter().GetResult();
                Assert(media.Title=="" && media.Artwork==null && media.Song==null,"A late cover of the old source came through.");
                if(answer=="error")slow.SetException(new InvalidOperationException("Synthetic media failure"));else slow.SetResult(answer=="song"?new("Song B","Singer B","",""):null);
                asked.GetAwaiter().GetResult();
                Assert(media.Title==(answer=="song"?"Song B":Localization.Text("Untitled media")) && media.Artist==(answer switch{"song"=>"Singer B","nothing"=>"B",_=>"Media session unavailable"}) && media.Artwork==null,answer);
                Assert(answer=="song"?song is {Title:"Song B",Cover:null}:song==null,"The wallpaper kept the old song.");
            }
        });
    }
}
