using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record LyricLine(double At,string Text)
{
    // Word and syllable times, when the source has them; empty for a line that only knows its start.
    internal LyricCue[] Cues {get;init;}=[];
}
internal enum LyricState { Off, Searching, None, Found, Failed }
internal readonly record struct LyricKey(string Source,string Title,string Artist,double Duration);
internal sealed record LyricResult(LyricLine[] Lines,string Status,string Plain="")
{
    internal static readonly LyricResult Off=new([],"Lyrics are off."){State=LyricState.Off};
    internal LyricKey Key {get;init;}
    // Found by the automatic search, so it may be searched again; a file or a chosen result may not.
    internal bool Automatic {get;init;}
    internal bool WordTimed=>Lines.Any(line=>line.Cues.Length>0);
    internal LyricState State {get;init;}=Lines.Length>0 || Plain.Length>0?LyricState.Found:LyricState.None;
}
internal static class LyricTiming
{
    private static readonly Regex stamps=new(@"\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    internal static LyricLine[] Parse(string source)
    {
        if(source.Length>512*1024)throw new InvalidDataException("Lyrics are too large.");
        var result=new List<LyricLine>();double offset=0;
        var match=Regex.Match(source,@"\[offset:([+-]?\d{1,6})\]",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
        if(match.Success)offset=int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture)/1000d;
        foreach(string raw in source.Split('\n').Take(5000))
        {
            if(result.Count>=10000)break;
            var matches=stamps.Matches(raw);if(matches.Count==0)continue;
            var (text,cues)=LyricCue.Parse(stamps.Replace(raw,"").Trim(),offset);
            foreach(Match time in matches)
            {
                int seconds=int.Parse(time.Groups[2].Value,CultureInfo.InvariantCulture);if(seconds>=60)continue;
                string fraction=time.Groups[3].Value;double at=int.Parse(time.Groups[1].Value,CultureInfo.InvariantCulture)*60+seconds+(fraction.Length==0?0:int.Parse(fraction,CultureInfo.InvariantCulture)/Math.Pow(10,fraction.Length))+offset;
                if(at>=0 && at<=86400)
                {
                    // Repeated verse tags share text, but absolute word times describe one occurrence.
                    result.Add(new(at,text){Cues=matches.Count==1?cues:Array.Empty<LyricCue>()});
                    if(result.Count>=10000)break;
                }
            }
        }
        return result.OrderBy(line=>line.At).DistinctBy(line=>(line.At,line.Text)).ToArray();
    }
    internal static int Index(IReadOnlyList<LyricLine> lines,double seconds)
    {int low=0,high=lines.Count-1,result=-1;while(low<=high){int middle=(low+high)/2;if(lines[middle].At<=seconds){result=middle;low=middle+1;}else high=middle-1;}return result;}
    // Use timestamped blank/section markers as breaks, never guess from line length
    // or audio level: a long sung line must remain visible until its next timestamp.
    internal static int VocalIndex(IReadOnlyList<LyricLine> lines,double seconds)
    {
        int index=Index(lines,seconds);
        if(index<0)return -1;
        string text=lines[index].Text.Trim();
        // Brief timestamp gaps between vocal lines are transitions, not instrumental breaks.
        if(text.Length==0 && index>0 && index+1<lines.Count && lines[index+1].At-lines[index].At<=1 && lines[index+1].Text.Trim().Length>0 && lines[index-1].Text.Trim().Length>0)
        {index--;text=lines[index].Text.Trim();}
        if(text.Length==0 || text.Trim('♪','♫','♬','♩',' ','\t').Length==0 || text is "🎵" or "🎶")return -1;
        string marker=text.Trim('[',']','(',')',' ','\t');
        if(marker.Equals("instrumental",StringComparison.OrdinalIgnoreCase) || marker.Equals("instrumental break",StringComparison.OrdinalIgnoreCase))return -1;
        bool section=text[0] is '[' or '(';
        if(section && (marker.Equals("music",StringComparison.OrdinalIgnoreCase) || marker.Equals("interlude",StringComparison.OrdinalIgnoreCase) || marker.Equals("intro",StringComparison.OrdinalIgnoreCase) || marker.Equals("outro",StringComparison.OrdinalIgnoreCase) || marker.Equals("solo",StringComparison.OrdinalIgnoreCase)))return -1;
        return index;
    }
    internal static bool CanUse(MediaService media)=>media.Available && !string.IsNullOrWhiteSpace(media.Title) && media.Timeline().duration>0 &&
        (!string.IsNullOrWhiteSpace(media.Artist) && media.Artist!=media.Selected?.SourceAppUserModelId || LyricsMetadata.Queries(media.Title,"").Length>0);
    internal static bool IsSpotify(string? source)=>source?.Contains("spotify",StringComparison.OrdinalIgnoreCase)==true;
}

// Metadata lookup (on by default; the Lyrics setting turns it off). No cookies, profile files or screen contents
// are read. Manual authenticated sources use Credential Manager; Automatic uses public sources.
internal sealed partial class LyricsService : IDisposable
{
    private readonly HttpClient client;
    private readonly IAssistantKeys lyricKeys;
    private readonly Dictionary<LyricKey,LyricResult> cache=new();
    // "No lyrics for this track" is remembered for a few minutes, so reopening the panel says so at once.
    private readonly Dictionary<LyricKey,(LyricResult Result,long At)> missed=new();
    // HttpClient stops timing once the headers are in, so a whole answer, body included, gets its own limit.
    internal TimeSpan AnswerLimit {get;init;}=TimeSpan.FromSeconds(8);
    internal Func<long> Ticks {get;init;}=()=>Environment.TickCount64;
    private const long MissedFor=5*60*1000,FailedRetry=30*1000;
    private long failedAt;
    private CancellationTokenSource? pending;
    private bool disposed;
    private readonly HashSet<object> consumers=new();
    internal int ConsumerCount=>consumers.Count;
    internal void Acquire(object owner)=>consumers.Add(owner);
    internal void Release(object owner)
    {
        if(!consumers.Remove(owner) || consumers.Count>0)return;
        Cancel();
    }
    internal LyricResult Result {get;private set;}=LyricResult.Off;
    internal event Action? Changed;
    private LyricKey TrackKey(string title,string artist,double duration)=>new(SelectedSource,title,artist,Math.Round(duration));
    internal LyricResult Current(MediaService media)=>Current(media.Title,media.Artist,media.Timeline().duration);
    internal LyricResult Current(string title,string artist,double duration)=>
        Result.State==LyricState.Off || Result.Key==TrackKey(title,artist,duration)?Result:LyricResult.Off;
    internal LyricsService(HttpMessageHandler? handler=null,IAssistantKeys? providerKeys=null)
    {lyricKeys=providerKeys??new AssistantKeys();client=new(handler??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=2*1024*1024};client.DefaultRequestHeaders.UserAgent.ParseAdd("MayBi/"+(typeof(App).Assembly.GetName().Version?.ToString(3)??"2"));}
    internal async Task Load(string title,string artist,double duration,bool enabled,bool compatible,string? mediaSource=null)
    {
        if(disposed)return;
        if(!enabled || !compatible){CancelPending();Set(enabled?LyricResult.Off with{Status="Choose a music session with a title, artist and playback timeline."}:LyricResult.Off);return;}
        var next=TrackKey(title,artist,duration);string selectedSource=next.Source;
        // Repeated media ticks must not restart a search. A failure is tried again only after a pause,
        // so a short network drop at the start of a song does not leave it without lyrics.
        if(Result.Key==next && (Result.State is LyricState.Searching or LyricState.Found || Result.State==LyricState.Failed && Ticks()-failedAt<FailedRetry))return;
        CancelPending();
        if(cache.TryGetValue(next,out var found)){Set(found);return;}
        if(missed.TryGetValue(next,out var miss))
        {
            if(Ticks()-miss.At<MissedFor){Set(miss.Result);return;}
            missed.Remove(next);
        }
        var request=new CancellationTokenSource();pending=request;
        bool Active()=>ReferenceEquals(pending,request) && !request.IsCancellationRequested && !disposed;
        const string noMatch="No matching lyrics. Try another source or LRC.";
        try
        {
            Set(new([],"Finding synced lyrics…"){Key=next,State=LyricState.Searching});
            if(!Active())return;
            if(selectedSource=="Automatic")
            {
                var match=await FindAutomatic(title,artist==mediaSource?"":artist,duration,request.Token);
                if(Active())Remember(next,match==null?new([],noMatch):new(LyricTiming.Parse(match.Value.Choice.Lrc),"Synced lyrics · "+match.Value.Source+" · Automatic"){Automatic=true});
                return;
            }
            if(string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))throw new InvalidDataException("Track details are unavailable.");
            if(selectedSource!="LRCLIB")
            {
                var choices=await FetchProvider(selectedSource,title,artist,duration,request.Token);
                if(!Active())return;
                var chosen=choices.FirstOrDefault();
                var providerResult=chosen==null?new LyricResult(Array.Empty<LyricLine>(),"No synced lyrics · "+selectedSource):new LyricResult(LyricTiming.Parse(chosen.Lrc),(chosen.Plain.Length>0?"Plain lyrics · ":"Synced lyrics · ")+selectedSource,chosen.Plain);
                Remember(next,providerResult);return;
            }
            string query="https://lrclib.net/api/get?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(artist);
            if(duration>=1 && duration<=3600)query+="&duration="+Math.Round(duration).ToString(CultureInfo.InvariantCulture);
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(request.Token);budget.CancelAfter(AnswerLimit);
            using var response=await client.GetAsync(query,HttpCompletionOption.ResponseHeadersRead,budget.Token);
            LyricResult result;
            if(response.StatusCode==HttpStatusCode.NotFound)result=new(Array.Empty<LyricLine>(),"No synced lyrics for this track.");
            else
            {
                response.EnsureSuccessStatusCode();if(response.Content.Headers.ContentLength>1024*1024)throw new InvalidDataException("Lyrics response is too large.");
                await using var body=await response.Content.ReadAsStreamAsync(budget.Token);using var buffer=new MemoryStream();var chunk=new byte[8192];int count;
                while((count=await body.ReadAsync(chunk,budget.Token))>0){if(buffer.Length+count>1024*1024)throw new InvalidDataException("Lyrics response is too large.");buffer.Write(chunk,0,count);}
                using var json=JsonDocument.Parse(buffer.ToArray());var data=json.RootElement;
                bool instrumental=data.TryGetProperty("instrumental",out var ins) && ins.ValueKind==JsonValueKind.True;
                string? lrc=data.TryGetProperty("syncedLyrics",out var value) && value.ValueKind==JsonValueKind.String?value.GetString():null;
                var lines=lrc==null?Array.Empty<LyricLine>():LyricTiming.Parse(lrc);
                result=new(lines,lines.Length>0?"Synced lyrics · LRCLIB":instrumental?"Instrumental track":"No synced lyrics for this track.");
            }
            if(Active())Remember(next,result);
        }
        catch(HttpRequestException ex) when(ex.StatusCode==HttpStatusCode.NotFound)
        {if(Active())Remember(next,new([],"No synced lyrics · "+selectedSource));}
        catch(OperationCanceledException){if(Active()){failedAt=Ticks();Set(new([],"Lyrics request timed out. Tap Retry."){Key=next,State=LyricState.Failed});}}
        catch(Exception ex) when(ex is not (OutOfMemoryException or StackOverflowException or AccessViolationException or ThreadAbortException))
        {
            bool denied=selectedSource=="Automatic" && ex is HttpRequestException{StatusCode:HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized};
            if(Active()){failedAt=Ticks();Set(new([],denied?noMatch:"Lyrics unavailable. Tap Retry."){Key=next,State=LyricState.Failed});}
        }
        finally{if(ReferenceEquals(pending,request))pending=null;request.Dispose();}
    }
    internal async Task<LyricChoice[]> Search(string title,string artist,CancellationToken token,Uri? endpoint=null)
    {
        var baseUri=endpoint??new Uri("https://lrclib.net/");
        if(!baseUri.IsAbsoluteUri || !(baseUri.Scheme=="https" || baseUri.Scheme=="http" && baseUri.IsLoopback) || baseUri.UserInfo.Length>0 || baseUri.Query.Length>0 || baseUri.Fragment.Length>0)throw new InvalidDataException("Use an HTTPS API base URL, or a local HTTP server.");
        var url=new Uri(baseUri.AbsoluteUri.TrimEnd('/')+"/api/search?track_name="+Uri.EscapeDataString(title)+"&artist_name="+Uri.EscapeDataString(artist));
        string json=await client.GetStringAsync(url,token);
        using var document=JsonDocument.Parse(json);var result=new List<LyricChoice>();
        if(document.RootElement.ValueKind!=JsonValueKind.Array)return result.ToArray();
        foreach(var entry in document.RootElement.EnumerateArray().Take(30))
        {
            if(entry.ValueKind!=JsonValueKind.Object)continue;
            string Text(string key)=>entry.TryGetProperty(key,out var v) && v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
            string lrc=Text("syncedLyrics");if(lrc.Length==0 || lrc.Length>512*1024)continue;
            double seconds=entry.TryGetProperty("duration",out var d) && d.ValueKind==JsonValueKind.Number && d.TryGetDouble(out double n)?n:0;
            result.Add(new(Text("trackName"),Text("artistName"),Text("albumName"),seconds,lrc));
        }
        return result.ToArray();
    }
    internal async Task<LyricChoice[]> SearchBini(string title,string artist,CancellationToken token,int limit=8)
    {
        string json=await ReadBiniDocument(new Uri("https://lyrics-api.binimum.org/getLyrics?track="+Uri.EscapeDataString(title)+"&artist="+Uri.EscapeDataString(artist)),token);
        using var doc=JsonDocument.Parse(json);var choices=new List<LyricChoice>();
        if(!doc.RootElement.TryGetProperty("results",out var entries) || entries.ValueKind!=JsonValueKind.Array)return choices.ToArray();
        foreach(var item in entries.EnumerateArray().Take(Math.Clamp(limit,1,8)))
        {
            if(item.ValueKind!=JsonValueKind.Object)continue;
            string Text(string key)=>item.TryGetProperty(key,out var v) && v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
            if(!Uri.TryCreate(Text("lyricsUrl"),UriKind.Absolute,out var url) || url.Scheme!="https" || url.UserInfo.Length>0 || !url.IsDefaultPort || !(url.Host=="lrc.red" || url.Host=="lyrics-api.binimum.org"))continue;
            string body=await ReadBiniDocument(url,token);string lrc=TimedLyricsDocument.ToLrc(body);
            if(lrc.Length==0)continue;
            double seconds=item.TryGetProperty("duration",out var d) && d.ValueKind==JsonValueKind.Number && d.TryGetDouble(out var n)?n:0;
            choices.Add(new(Text("track_name"),Text("artist_name"),Text("album_name"),seconds,lrc));
        }
        return choices.ToArray();
    }
    private async Task<string> ReadBiniDocument(Uri url,CancellationToken token)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);budget.CancelAfter(AnswerLimit);token=budget.Token;
        for(int redirects=0;redirects<=3;redirects++)
        {
            if(url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo.Length>0 || url.Host is not ("lyrics-api.binimum.org" or "lrc.red"))throw new InvalidDataException("Lyrics redirect is outside the trusted provider hosts.");
            using var request=new HttpRequestMessage(HttpMethod.Get,url);
            using var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                if(response.Headers.Location==null)throw new InvalidDataException("Lyrics redirect has no destination.");
                url=new Uri(url,response.Headers.Location);continue;
            }
            response.EnsureSuccessStatusCode();
            await using var stream=await response.Content.ReadAsStreamAsync(token);using var buffer=new MemoryStream();var chunk=new byte[8192];int count;
            while((count=await stream.ReadAsync(chunk,token))>0){if(buffer.Length+count>2*1024*1024)throw new InvalidDataException("Lyrics response is too large.");buffer.Write(chunk,0,count);}
            return System.Text.Encoding.UTF8.GetString(buffer.ToArray());
        }
        throw new InvalidDataException("Too many lyrics redirects.");
    }
    private void Remember(LyricKey key,LyricResult result)
    {
        result=result with{Key=key};
        if(result.State==LyricState.Found)
        {
            missed.Remove(key);
            if(cache.Count>=20 && !cache.ContainsKey(key))cache.Remove(cache.Keys.First());
            cache[key]=result;
        }
        else
        {
            if(missed.Count>=40)missed.Remove(missed.Keys.First());
            missed[key]=(result,Ticks());
        }
        Set(result);
    }
    private void Set(LyricResult result){if(ReferenceEquals(originalResult,result))return;originalResult=result;Present(result);}
    internal void Import(string title,string artist,double duration,string lrc,string origin="Local LRC · this session")
    {
        var lines=LyricTiming.Parse(lrc);if(lines.Length==0)throw new InvalidDataException("Choose an LRC file with [mm:ss] line timestamps.");
        CancelPending();Remember(TrackKey(title,artist,duration),new(lines,origin));
    }
    internal void ImportPlain(string title,string artist,double duration,string text,string origin)
    {
        if(string.IsNullOrWhiteSpace(text) || text.Length>100000)throw new InvalidDataException("Plain lyrics are empty or too large.");
        CancelPending();Remember(TrackKey(title,artist,duration),new([],origin,text));
    }
    private bool preferWords;
    // Karaoke fills word by word, so it looks for a text with word times; the other styles take the first match.
    internal void PreferWordTiming(bool value)
    {
        if(preferWords==value)return;
        preferWords=value;if(!value)return;
        foreach(var key in cache.Where(entry=>entry.Value.Automatic && !entry.Value.WordTimed).Select(entry=>entry.Key).ToArray())cache.Remove(key);
        if(originalResult.Automatic && !originalResult.WordTimed || originalResult.State==LyricState.Searching)Cancel();
    }
    internal void Retry(){var key=Result.Key with{Source=SelectedSource};cache.Remove(key);missed.Remove(key);Cancel();}
    private void CancelPending(){var request=pending;pending=null;request?.Cancel();}
    internal void Cancel(){CancelPending();Set(LyricResult.Off);}
    public void Dispose(){disposed=true;CancelPending();++textRevision;romanizing?.Cancel();romanizing=null;romanized.Clear();client.Dispose();cache.Clear();missed.Clear();}
}

internal sealed record LyricChoice(string Title,string Artist,string Album,double Duration,string Lrc,string Plain="");
