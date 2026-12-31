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
    // HttpClient stops timing once the headers are in, so a whole answer, body included, gets its own limit.
    internal TimeSpan AnswerLimit {get;init;}=TimeSpan.FromSeconds(30);
    internal static readonly TimeSpan[] FailureDelays={TimeSpan.FromMinutes(5),TimeSpan.FromMinutes(15),TimeSpan.FromMinutes(30),TimeSpan.FromHours(1)};
    private Version? announcedVersion;
    private int active;
    // The channel the running (or last) check asks about, and its cancellation.
    private bool asked;
    private CancellationTokenSource? asking;
    private (MayBiRelease Release,bool Trial)? offer;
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
    // An offer belongs to the channel it was asked for: once the other one is chosen, it is no longer on offer.
    internal MayBiRelease? Available=>offer is {} found && found.Trial==Trial()?found.Release:null;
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
        if(identity==null || (!manual && asked==Trial() && (now-lastAttempt<TimeSpan.FromHours(1) || now<retryAfter)))return;
        if(Interlocked.CompareExchange(ref active,1,0)!=0)
        {
            // The channel changed during a check: that check stops and asks again for the new one.
            if(asked!=Trial()){try{asking?.Cancel();}catch(ObjectDisposedException){}Changed?.Invoke();}
            return;
        }
        bool stale,checkedRelease;
        do
        {
            bool trial=Trial();
            if(asked!=trial){lastAttempt=default;LastChecked=null;}   // the other channel's answer says nothing about this one
            asked=trial;
            (checkedRelease,stale)=await Ask(trial);
            Interlocked.Exchange(ref active,0);
        }
        while(stale && !lifetime.IsCancellationRequested && Interlocked.CompareExchange(ref active,1,0)==0);
        if(stale)return;   // MayBi is closing, or another call is already asking for the new channel
        Changed?.Invoke();
        if(!manual && checkedRelease && Available?.Installer!=null)BackgroundReleaseChecked?.Invoke();
    }
    // One question to GitHub. A stale answer, one for a channel that is no longer the chosen one, changes nothing.
    private async Task<(bool Checked,bool Stale)> Ask(bool trial)
    {
        CancellationTokenSource? cancel=null;
        bool Stale()=>trial!=Trial() || cancel?.IsCancellationRequested==true && !lifetime.IsCancellationRequested;
        try
        {
            asking=cancel=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            // Apart from cancel, whose end means a changed channel.
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);budget.CancelAfter(AnswerLimit);var token=budget.Token;
            Status="Checking MayBi releases…";
            Changed?.Invoke();
            using var response=await http.GetAsync(trial?identity!.HistoryEndpoint:identity!.Endpoint,HttpCompletionOption.ResponseHeadersRead,token);
            if(Stale())return (false,true);
            if(response.StatusCode==HttpStatusCode.NotFound){StampAttempt();offer=null;Status="No published stable MayBi release is available yet.";return (false,false);}
            response.EnsureSuccessStatusCode();
            using var stream=await response.Content.ReadAsStreamAsync(token);
            using var bytes=new MemoryStream();byte[] buffer=new byte[8192];int count;
            while((count=await stream.ReadAsync(buffer,token))>0){if(bytes.Length+count>(trial?2:1)*1024*1024)throw new InvalidDataException("Release metadata is too large.");bytes.Write(buffer,0,count);}
            string json=System.Text.Encoding.UTF8.GetString(bytes.ToArray());
            var found=trial?identity.ParseNewest(json,installed):identity.Parse(json,installed);
            if(Stale())return (false,true);
            offer=found==null?null:(found,trial);
            StampAttempt();
            Status=Available==null?"You have the latest stable MayBi version.":"A new MayBi version is available.";
            if(Available is {} release && announcedVersion!=release.Version)
            {
                announcedVersion=release.Version;
                UpdateAvailable?.Invoke(release);
            }
            return (true,Stale());
        }
        catch(Exception) when(Stale()){return (false,true);}
        catch(OperationCanceledException){Failed();Status="MayBi release check was cancelled or timed out.";}
        catch(HttpRequestException error) when(error.StatusCode==null){Failed();Status="No internet connection. MayBi will check again later.";}
        catch(HttpRequestException error) when(error.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests){Failed();Status="GitHub is limiting checks right now. MayBi will try again later.";}
        catch(Exception){Failed();Status="Could not check MayBi releases. Try again later.";}
        finally{asking=null;cancel?.Dispose();}
        return (false,false);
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
            using var budget=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);budget.CancelAfter(AnswerLimit);var token=budget.Token;
            using var response=await http.GetAsync(identity.HistoryEndpoint,HttpCompletionOption.ResponseHeadersRead,token);
            if(!response.IsSuccessStatusCode)return;
            using var stream=await response.Content.ReadAsStreamAsync(token);
            using var bytes=new MemoryStream();byte[] buffer=new byte[8192];int count;
            while((count=await stream.ReadAsync(buffer,token))>0){if(bytes.Length+count>2*1024*1024)return;bytes.Write(buffer,0,count);}
            History=identity.ParseHistory(System.Text.Encoding.UTF8.GetString(bytes.ToArray()),Trial());
            Changed?.Invoke();
        }
        catch(Exception){}
    }
    public void Dispose(){lifetime.Cancel();http.Dispose();lifetime.Dispose();}
}
