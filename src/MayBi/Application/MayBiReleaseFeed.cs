using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
internal sealed class MayBiReleaseFeed : IDisposable
{
    private readonly MayBiReleaseIdentity? identity;
    private readonly Version installed;
    private readonly string statePath;
    private readonly HttpClient http;
    private readonly CancellationTokenSource lifetime=new();
    private DateTimeOffset lastAttempt;
    // After a failed background check (offline, GitHub busy) wait before asking again instead of every minute.
    private DateTimeOffset retryAfter;
    private int failures;
    internal static readonly TimeSpan[] FailureDelays={TimeSpan.FromMinutes(5),TimeSpan.FromMinutes(15),TimeSpan.FromMinutes(30),TimeSpan.FromHours(1)};
    private Version? announcedVersion;
    private int active;
    internal MayBiReleaseFeed(MayBiReleaseIdentity? identity,Version installed,string statePath,HttpMessageHandler? transport=null)
    {
        this.identity=identity;this.installed=installed;this.statePath=statePath;
        http=new(transport??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(30)};
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MayBi/"+installed);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        http.DefaultRequestHeaders.Add("X-GitHub-Api-Version","2022-11-28");
        Status=Enabled?"MayBi release notifications are enabled.":"MayBi release repository is not configured in this build.";
    }
    internal bool Enabled=>identity!=null;
    // Whether the person asked for trial releases too.
    internal Func<bool> Trial {get;set;}=()=>false;
    internal MayBiReleaseIdentity? Identity=>identity;
    internal bool Busy=>active!=0;
    internal MayBiRelease? Available {get;private set;}
    internal Uri? ReleasePage=>Available?.Page??identity?.LatestPage;
    internal string Status {get;private set;}
    // When GitHub last answered a check in this session.
    internal DateTimeOffset? LastChecked {get;private set;}
    internal System.Collections.Generic.IReadOnlyList<MayBiReleaseNotes> History {get;private set;}=Array.Empty<MayBiReleaseNotes>();
    internal event Action<MayBiRelease>? UpdateAvailable;
    internal event Action? Changed;
    internal event Action? BackgroundReleaseChecked;
    private void StampAttempt()
    {
        lastAttempt=DateTimeOffset.UtcNow;LastChecked=lastAttempt;failures=0;retryAfter=default;
        // Throttle only after the server answered; failure to persist must not prevent a manual check.
        try{File.WriteAllText(statePath,lastAttempt.ToString("O",System.Globalization.CultureInfo.InvariantCulture));}catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal async Task Check(bool manual=false)
    {
        var now=DateTimeOffset.UtcNow;
        if(identity==null || (!manual && (now-lastAttempt<TimeSpan.FromHours(1) || now<retryAfter)) || Interlocked.CompareExchange(ref active,1,0)!=0)return;
        bool checkedRelease=false;
        try
        {
            Status="Checking MayBi releases…";
            Changed?.Invoke();
            bool trial=Trial();
            using var response=await http.GetAsync(trial?identity.HistoryEndpoint:identity.Endpoint,HttpCompletionOption.ResponseHeadersRead,lifetime.Token);
            if(response.StatusCode==HttpStatusCode.NotFound){StampAttempt();Available=null;Status="No published stable MayBi release is available yet.";return;}
            response.EnsureSuccessStatusCode();
            using var stream=await response.Content.ReadAsStreamAsync(lifetime.Token);
            using var bytes=new MemoryStream();byte[] buffer=new byte[8192];int count;
            while((count=await stream.ReadAsync(buffer,lifetime.Token))>0){if(bytes.Length+count>(trial?2:1)*1024*1024)throw new InvalidDataException("Release metadata is too large.");bytes.Write(buffer,0,count);}
            string json=System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            Available=trial?identity.ParseNewest(json,installed):identity.Parse(json,installed);
            StampAttempt();
            checkedRelease=true;
            Status=Available==null?"You have the latest stable MayBi version.":"A new MayBi version is available.";
            if(Available is {} release && announcedVersion!=release.Version)
            {
                announcedVersion=release.Version;
                UpdateAvailable?.Invoke(release);
            }
        }
        catch(OperationCanceledException){Failed();Status="MayBi release check was cancelled or timed out.";}
        catch(HttpRequestException error) when(error.StatusCode==null){Failed();Status="No internet connection. MayBi will check again later.";}
        catch(HttpRequestException error) when(error.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests){Failed();Status="GitHub is limiting checks right now. MayBi will try again later.";}
        catch(Exception){Failed();Status="Could not check MayBi releases. Try again later.";}
        finally
        {
            Interlocked.Exchange(ref active,0);
            Changed?.Invoke();
            if(!manual && checkedRelease && Available?.Installer!=null)BackgroundReleaseChecked?.Invoke();
        }
    }
    private void Failed()
    {
        retryAfter=DateTimeOffset.UtcNow+FailureDelays[Math.Min(failures,FailureDelays.Length-1)];
        failures++;
    }
    // Release notes of recent versions for the Updates page. Failures leave the previous list in place.
    internal async Task LoadHistory()
    {
        if(identity==null)return;
        try
        {
            using var response=await http.GetAsync(identity.HistoryEndpoint,HttpCompletionOption.ResponseHeadersRead,lifetime.Token);
            if(!response.IsSuccessStatusCode)return;
            using var stream=await response.Content.ReadAsStreamAsync(lifetime.Token);
            using var bytes=new MemoryStream();byte[] buffer=new byte[8192];int count;
            while((count=await stream.ReadAsync(buffer,lifetime.Token))>0){if(bytes.Length+count>2*1024*1024)return;bytes.Write(buffer,0,count);}
            History=identity.ParseHistory(System.Text.Encoding.UTF8.GetString(bytes.ToArray()),Trial());
            Changed?.Invoke();
        }
        catch(Exception){}
    }
    public void Dispose(){lifetime.Cancel();http.Dispose();lifetime.Dispose();}
}
