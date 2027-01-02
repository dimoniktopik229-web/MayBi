using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using NAudio.CoreAudioApi;
using Windows.Media.Control;

namespace MayBi;

// Selection is local to this running instance. None never issues a transport command.
internal sealed class MediaSourceSelection
{
    internal const string NoneId="@none",AutoId="@auto";
    internal string Id {get;private set;}=AutoId;
    internal bool IsNone=>Id==NoneId;
    internal void Select(string? id)=>Id=id??NoneId;
    internal string? Resolve(IReadOnlyList<string> sessions,string? current,string? previous=null)
    {
        if(IsNone)return null;
        if(Id!=AutoId){if(sessions.Contains(Id))return Id;Id=AutoId;}
        return previous!=null && sessions.Contains(previous)?previous:current!=null && sessions.Contains(current)?current:sessions.FirstOrDefault();
    }
}

// What a player says about its track; Cover opens the picture and is null when there is none.
internal sealed record MediaTrack(string? Title,string? Artist,string? Album,string? AlbumArtist,Func<Task<Stream?>>? Cover=null);

public sealed class MediaService : IDisposable
{
    private GlobalSystemMediaTransportControlsSessionManager? manager;
    private GlobalSystemMediaTransportControlsSession? selected;
    private readonly System.Windows.Threading.Dispatcher dispatcher;
    private readonly Action<Exception> log;
    private bool disposed;
    private int generation,managerGeneration;
    private bool enabled=true,managerInitializing;
    // The source whose track is shown, and that track.
    private string source="",trackKey="";
    private (string Title,string Artist,string Album,string AlbumArtist) track;
    private MediaCover? cover;
    private readonly LateCoverCheck lateCover=new();
    private long timelineStamp;
    private (double elapsed,double duration) timelineSample;
    private readonly MediaTimelineClock timelineClock=new();
    private readonly MediaSourceSelection sourceSelection=new();
    private bool excludeBrowserMedia,followPlayback=true,browserPreviews=true;
    private readonly HashSet<string> playingSessions=new(StringComparer.Ordinal);
    private List<GlobalSystemMediaTransportControlsSession> watched=new();
    internal bool BrowserMediaExcluded=>excludeBrowserMedia;
    internal bool FollowsPlayback=>followPlayback;
    internal string SourceSelectionId=>sourceSelection.Id;
    internal bool SourceDisabled=>sourceSelection.IsNone;
    public event Action? Changed;
    public List<GlobalSystemMediaTransportControlsSession> Sessions { get; private set; }=new();
    public GlobalSystemMediaTransportControlsSession? Selected=>selected;
    public static string SessionName(GlobalSystemMediaTransportControlsSession session)=>SourceName(session.SourceAppUserModelId);
    internal static string SourceName(string id)
    {
        try {return Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(id).DisplayInfo.DisplayName;}
        catch {if(id.Contains("Chrome",StringComparison.OrdinalIgnoreCase))return "Google Chrome";return Path.GetFileNameWithoutExtension(id);}
    }
    public string Title { get; private set; } =Localization.Text("Nothing playing");
    public string Artist { get; private set; }=Localization.Text("Play something in your favorite app");
    public ImageSource? Artwork { get; private set; }
    public bool Playing { get; private set; }
    // The track in the player's own words, for scene wallpapers; null when nothing is there.
    internal SceneSong? Song=>!Available || trackKey.Length==0?null:new(Playing,track.Title,track.Artist,track.Album,track.AlbumArtist,Artwork as BitmapSource);
    internal string SourceId=>selected?.SourceAppUserModelId??"";
    internal bool DiagnosticFixture {get;set;}
    internal void DiagnosticPlayback(bool playing){if(!DiagnosticFixture)throw new InvalidOperationException();Playing=playing;Title=Localization.Text("Performance fixture");Artist="Deterministic local signal";CanToggle=CanSeek=true;Changed?.Invoke();}
    public bool Available=>!SourceDisabled && (DiagnosticFixture || selected!=null);
    public bool CanToggle { get; private set; }
    public bool CanNext { get; private set; }
    public bool CanPrevious { get; private set; }
    public bool CanSeek { get; private set; }
    public MediaService(Action<Exception> log)
    { dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher; this.log=log; }
    internal void Configure(Settings settings)
    {
        followPlayback=settings.MediaFollowsPlayback;browserPreviews=settings.BrowserMediaPreviews;
        if(excludeBrowserMedia==settings.ExcludeBrowserMedia && hiddenApps.SetEquals(settings.HiddenMediaApps))return;
        excludeBrowserMedia=settings.ExcludeBrowserMedia;hiddenApps=new(settings.HiddenMediaApps,StringComparer.Ordinal);
        if(!DiagnosticFixture)Reload();
    }
    // Programs that played something since MayBi started. Settings lists them, the hidden ones included.
    private readonly List<(string Id,string Name)> knownApps=[];
    private HashSet<string> hiddenApps=new(StringComparer.Ordinal);
    internal IReadOnlyList<(string Id,string Name)> KnownApps=>knownApps;
    internal void Remember(string id,string name)
    {
        // Browsers share one switch of their own.
        if(id.Length==0||MediaPreviewPolicy.IsBrowser(id)||MediaPreviewPolicy.IsBrowser(name)||MediaPreviewPolicy.OpaqueIdentity(id)||knownApps.Any(app=>app.Id==id))return;
        knownApps.Add((id,name));
    }
    private bool SessionAllowed(GlobalSystemMediaTransportControlsSession session)
        =>!hiddenApps.Contains(session.SourceAppUserModelId) && MediaPreviewPolicy.AllowSession(excludeBrowserMedia,session.SourceAppUserModelId,excludeBrowserMedia?SessionName(session):null);
    internal void SetEnabled(bool value)
    {
        // Deterministic diagnostic playback must not be overwritten by the user's
        // real Windows media session after an asynchronous Settings update.
        if(DiagnosticFixture && value)return;
        if(disposed || !value && !enabled)return;enabled=value;
        if(value){if(manager==null)_=Initialize();return;}
        managerGeneration++;
        if(manager!=null){manager.SessionsChanged-=SessionsChanged;manager.CurrentSessionChanged-=CurrentChanged;manager=null;}
        Watch(new());Select(null,false);
    }
    // Every listed session reports playback changes so Auto can follow the app that starts playing.
    private void Watch(List<GlobalSystemMediaTransportControlsSession> sessions)
    {
        foreach(var session in watched)try{session.PlaybackInfoChanged-=AnyPlaybackChanged;}catch(Exception ex){log(ex);}
        watched=sessions;Sessions=sessions;
        foreach(var session in watched)try{session.PlaybackInfoChanged+=AnyPlaybackChanged;}catch(Exception ex){log(ex);}
        playingSessions.IntersectWith(sessions.Select(s=>s.SourceAppUserModelId));
    }
    private void AnyPlaybackChanged(GlobalSystemMediaTransportControlsSession sender,PlaybackInfoChangedEventArgs args)=>dispatcher.BeginInvoke(()=>
    {
        if(disposed || !enabled || manager==null)return;
        var started=ObservePlaying();if(started.Length>0 && followPlayback && sourceSelection.Id==MediaSourceSelection.AutoId)ApplySelection(selected?.SourceAppUserModelId,started);
    });
    private string[] ObservePlaying()
    {
        var now=new List<string>();
        foreach(var session in Sessions)
            try{if(session.GetPlaybackInfo()?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)now.Add(session.SourceAppUserModelId);}
            catch { /* An expiring session simply stops counting as playing. */ }
        var started=MediaFollowPolicy.Started(playingSessions,now);
        playingSessions.Clear();playingSessions.UnionWith(now);return started;
    }
    public async Task Initialize()
    {
        if(disposed || !enabled || manager!=null || managerInitializing)return;managerInitializing=true;int version=++managerGeneration;
        try
        {
            var discovered=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if(disposed || !enabled || version!=managerGeneration)return;manager=discovered;
            manager.SessionsChanged+=SessionsChanged; manager.CurrentSessionChanged+=CurrentChanged;
            Reload();
        }
        catch(Exception ex) { if(!disposed && enabled && version==managerGeneration){log(ex);Artist="Media controls unavailable";Changed?.Invoke();} }
        finally{managerInitializing=false;if(!disposed && enabled && version!=managerGeneration && manager==null)_=Initialize();}
    }
    private void SessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender,SessionsChangedEventArgs args)=>dispatcher.BeginInvoke(Reload);
    private void CurrentChanged(GlobalSystemMediaTransportControlsSessionManager sender,CurrentSessionChangedEventArgs args)=>dispatcher.BeginInvoke(()=>
    {
        if(disposed || !enabled || manager==null)return;
        var started=ObservePlaying();string? previous=selected?.SourceAppUserModelId;
        // Windows can make a hover-preview browser session current before it sends playback events.
        string? current=manager.GetCurrentSession()?.SourceAppUserModelId;
        bool incidental=MediaPreviewPolicy.IsBrowser(current) || MediaPreviewPolicy.OpaqueIdentity(current);
        bool protect=previous!=null && playingSessions.Contains(previous) && incidental;
        ApplySelection(followPlayback || protect?previous:null,followPlayback?started:null);
    });
    private void Reload()
    {
        if(disposed || !enabled || manager==null) return;
        var present=manager.GetSessions();
        foreach(var session in present)
            if(!knownApps.Any(app=>app.Id==session.SourceAppUserModelId))Remember(session.SourceAppUserModelId,SessionName(session));
        Watch(present.Where(SessionAllowed).ToList());
        ApplySelection(selected?.SourceAppUserModelId,ObservePlaying());
    }
    private void ApplySelection(string? previous=null,IReadOnlyList<string>? started=null)
    {
        if(disposed || !enabled)return;
        string? current=manager?.GetCurrentSession()?.SourceAppUserModelId;
        string? id=sourceSelection.Resolve(Sessions.Select(s=>s.SourceAppUserModelId).ToArray(),current,previous);
        if(started!=null && sourceSelection.Id==MediaSourceSelection.AutoId)
            id=MediaFollowPolicy.Follow(followPlayback,true,id,id!=null && playingSessions.Contains(id),started,current,browserPreviews)??id;
        Select(Sessions.FirstOrDefault(s=>s.SourceAppUserModelId==id),false);
    }
    public void SelectNone()=>Select(null);
    public void SelectAutomatic()
    {
        sourceSelection.Select(MediaSourceSelection.AutoId);ApplySelection();
    }
    public void Select(GlobalSystemMediaTransportControlsSession? session,bool manual=true)
    {
        if(disposed) return;
        // An excluded browser cannot be chosen, even from a menu rendered before the exclusion.
        if(session!=null && !SessionAllowed(session)){session=Sessions.FirstOrDefault(SessionAllowed);manual=false;}
        if(manual)sourceSelection.Select(session?.SourceAppUserModelId);
        if(ReferenceEquals(selected,session)){if(session==null)_=Refresh();else Changed?.Invoke();return;}
        if(selected!=null) { selected.MediaPropertiesChanged-=PropertiesChanged; selected.PlaybackInfoChanged-=PlaybackChanged;selected.TimelinePropertiesChanged-=TimelineChanged; }
        selected=session;timelineStamp=0;timelineClock.Reset();
        if(selected!=null) { selected.MediaPropertiesChanged+=PropertiesChanged; selected.PlaybackInfoChanged+=PlaybackChanged;selected.TimelinePropertiesChanged+=TimelineChanged; }
        // Playback of the new source is known at once, its track only after an answer that can be slow.
        if(session!=null && SwitchSource(session.SourceAppUserModelId)){ReadPlayback(session);Changed?.Invoke();}
        _=Refresh();
    }
    // Another source: nothing of the old one stays, and its late answers no longer count. The same source keeps its track until the next answer.
    internal bool SwitchSource(string id)
    {
        if(source==id)return false;
        generation++;ClearTrack();source=id;return true;
    }
    private void ClearTrack()
    {
        source=trackKey=Title=Artist="";track=default;cover=null;Artwork=null;lateCover.Stop();
        timelineStamp=0;timelineSample=(0,0);timelineClock.Reset();Playing=CanToggle=CanNext=CanPrevious=CanSeek=false;
    }
    private void PropertiesChanged(GlobalSystemMediaTransportControlsSession sender,MediaPropertiesChangedEventArgs args)=>dispatcher.BeginInvoke(()=>_=Refresh());
    private void PlaybackChanged(GlobalSystemMediaTransportControlsSession sender,PlaybackInfoChangedEventArgs args)=>dispatcher.BeginInvoke(()=>{if(!disposed && selected!=null && sender.SourceAppUserModelId==selected.SourceAppUserModelId){ReadPlayback(selected);Changed?.Invoke();}});
    private void TimelineChanged(GlobalSystemMediaTransportControlsSession sender,TimelinePropertiesChangedEventArgs args)=>dispatcher.BeginInvoke(()=>{if(!disposed && selected!=null && selected.SourceAppUserModelId==sender.SourceAppUserModelId)timelineStamp=0;});
    private void ReadPlayback(GlobalSystemMediaTransportControlsSession session)
    {
        timelineStamp=0;
        try{var playback=session.GetPlaybackInfo();var controls=playback?.Controls;
        Playing=playback?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        CanToggle=controls?.IsPlayPauseToggleEnabled==true;CanNext=controls?.IsNextEnabled==true;CanPrevious=controls?.IsPreviousEnabled==true;CanSeek=controls?.IsPlaybackPositionEnabled==true;}
        catch(Exception ex){log(ex);Playing=false;CanToggle=CanNext=CanPrevious=CanSeek=false;}
    }
    public Task Refresh()
    {
        if(selected is {} session)return ReadTrack(()=>session.SourceAppUserModelId,()=>AskTrack(session),()=>ReadPlayback(session));
        generation++;ClearTrack();Title=Localization.Text("Nothing playing");Artist=SourceDisabled?Localization.Text("Media source is set to None"):Localization.Text("Play something in your favorite app");
        try{Changed?.Invoke();}catch(Exception ex){log(ex);}
        return Task.CompletedTask;
    }
    private static async Task<MediaTrack?> AskTrack(GlobalSystemMediaTransportControlsSession session)
        =>await session.TryGetMediaPropertiesAsync() is {} p?new(p.Title,p.Artist,p.AlbumTitle,p.AlbumArtist,p.Thumbnail is not {} picture?null:async()=>
        {
            var stream=await picture.OpenReadAsync();
            if(stream.Size>0 && stream.Size<=10*1024*1024)return stream.AsStreamForRead();
            stream.Dispose();return null;
        }):null;
    // Kept apart from the Windows session so checks can answer late, with nothing or with an error.
    internal async Task ReadTrack(Func<string> player,Func<Task<MediaTrack?>> ask,Action playback)
    {
        var version=++generation;
        try
        {
            var p=await ask();
            if(disposed || version!=generation)return;
            if(p==null){if(trackKey.Length==0){Title=Localization.Text("Untitled media");Artist=player();}Playing=false;CanToggle=CanNext=CanPrevious=CanSeek=false;Changed?.Invoke();return;}
            string id=player(),key=id+"\n"+p.Title+"\n"+p.Artist+"\n"+p.Album;
            bool newTrack=key!=trackKey;MediaCover? next=null;
            if(p.Cover!=null)
            {
                try
                {
                    using var managed=await p.Cover();
                    if(managed!=null)
                    {
                        using var data=new MemoryStream();await managed.CopyToAsync(data);
                        if(disposed || version!=generation)return;
                        next=MediaCover.Read(data,cover);
                    }
                    else if(!newTrack)next=cover;
                }
                catch(Exception ex) when(ex is System.Runtime.InteropServices.COMException or IOException or NotSupportedException or FormatException or ArgumentException)
                { /* Artwork is optional; playback metadata and commands remain usable. */ if(!newTrack)next=cover; }
            }
            if(disposed || version!=generation) return;
            Title=string.IsNullOrWhiteSpace(p.Title) ? Localization.Text("Untitled media") : p.Title;
            Artist=string.IsNullOrWhiteSpace(p.Artist) ? id : p.Artist;
            playback();
            if(newTrack){timelineClock.Reset();timelineStamp=0;}
            lateCover.Observe(newTrack,cover,next);
            track=(p.Title??"",p.Artist??"",p.Album??"",p.AlbumArtist??"");
            trackKey=key;cover=next;Artwork=next?.Image;Changed?.Invoke();
            if(lateCover.Wait is int wait)_=RecheckCover(version,wait);
        }
        catch(Exception ex) { if(disposed || version!=generation)return;log(ex);if(trackKey.Length==0)Title=Localization.Text("Untitled media");Artist="Media session unavailable";CanToggle=CanNext=CanPrevious=CanSeek=false;Changed?.Invoke(); }
    }
    private async Task RecheckCover(int version,int wait)
    {
        await Task.Delay(wait);
        if(disposed || version!=generation)return;
        lateCover.Spend();await Refresh();
    }
    public async Task Command(string command)
    {
        try
        {
            if(selected==null) return;
            bool ok=command switch { "next" when CanNext=>await selected.TrySkipNextAsync(), "previous" when CanPrevious=>await selected.TrySkipPreviousAsync(), "toggle" when CanToggle=>await selected.TryTogglePlayPauseAsync(), _=>false };
            if(!ok) Artist="This media app does not support this control";
            Changed?.Invoke();
        }
        catch(Exception ex) { log(ex); Artist="Media control failed; try selecting the session again";Changed?.Invoke(); }
    }
    public (double elapsed,double duration) Timeline()
    {
        long now=Stopwatch.GetTimestamp();
        if(timelineStamp==0 || Stopwatch.GetElapsedTime(timelineStamp,now).TotalSeconds>=1){timelineSample=ReadTimeline();timelineStamp=now;}
        double elapsed=timelineSample.elapsed+(Playing?Stopwatch.GetElapsedTime(timelineStamp,now).TotalSeconds:0);
        return(Math.Clamp(elapsed,0,Math.Max(0,timelineSample.duration)),timelineSample.duration);
    }
    private (double elapsed,double duration) ReadTimeline()
    {
        if(SourceDisabled)return(0,0);
        if(DiagnosticFixture)return(Playing?Environment.TickCount64/1000d%240:40,240);
        try
        {
            if(selected==null)return(0,0);var timeline=selected.GetTimelineProperties();
            if(timeline==null)return(0,0);
            return timelineClock.Sample(timeline.StartTime,timeline.EndTime,timeline.Position,timeline.LastUpdatedTime,Playing,DateTimeOffset.UtcNow);
        }
        catch{return(0,0);}
    }
    // None hides the position, ReadOnly shows progress without seeking, Seekable allows both.
    internal MediaTimelineState TimelineState=>Available?MediaTimelinePolicy.State(Timeline().duration,CanSeek):MediaTimelineState.None;
    public async Task Seek(double fraction)
    {
        try
        {
            if(selected==null || !CanSeek)return;
            var timeline=selected.GetTimelineProperties();if(timeline==null)return;var span=timeline.EndTime-timeline.StartTime;if(span<=TimeSpan.Zero)return;
            long ticks=timeline.StartTime.Ticks+(long)(span.Ticks*Math.Clamp(fraction,0,1));
            timelineStamp=0;bool changed=await selected.TryChangePlaybackPositionAsync(ticks);timelineStamp=0;if(!changed){Artist="This app does not support seeking";Changed?.Invoke();}
        }
        catch(Exception ex){log(ex);}
    }
    public void Dispose()
    {
        disposed=true;generation++;managerGeneration++;
        if(manager!=null) { manager.SessionsChanged-=SessionsChanged;manager.CurrentSessionChanged-=CurrentChanged; }
        if(selected!=null) { selected.MediaPropertiesChanged-=PropertiesChanged;selected.PlaybackInfoChanged-=PlaybackChanged;selected.TimelinePropertiesChanged-=TimelineChanged; }
        foreach(var session in watched)try{session.PlaybackInfoChanged-=AnyPlaybackChanged;}catch { /* Closing never blocks on an expired session. */ }
        watched=new();
    }
}

public sealed partial class AudioService : IDisposable
{
    private MMDeviceEnumerator? enumerator;
    private MMDeviceEnumerator EndpointEnumerator=>enumerator??=new MMDeviceEnumerator();
    private MMDevice? meterDevice;
    private PeakCache<MMDevice>? peakCache;
    private readonly System.Windows.Threading.Dispatcher dispatcher=System.Windows.Threading.Dispatcher.CurrentDispatcher;
    private bool disposed;
    private int endpointGeneration;
    private readonly Action<Exception>? log;
    private string? lastLoggedError;
    public string? LastError { get; private set; }
    public AudioService(Action<Exception>? log=null) { this.log=log; }
    internal void AudioError(Exception error,AudioOperation operation=AudioOperation.ReadOutput)
    {
        LastError=error is ObjectDisposedException
            ? "The audio service has closed. Reopen MayBi to use audio controls."
            : operation switch
            {
                AudioOperation.ListOutputs=>"Could not read audio outputs. Reconnect your device, then open Windows Sound Settings.",
                AudioOperation.SetOutput=>"Could not switch audio output. Choose an active device or change the output in Windows Sound Settings.",
                AudioOperation.SetVolume=>"Could not change volume. Reconnect your output device or adjust volume in Windows Sound Settings.",
                AudioOperation.ToggleMute=>"Could not mute the output. Choose an active device and try again in Windows Sound Settings.",
                AudioOperation.ReadMicrophone=>"Could not read the microphone. Reconnect it and choose an input in Windows Sound Settings.",
                AudioOperation.ToggleMicrophoneMute=>"Could not mute the microphone. Reconnect it or choose an input in Windows Sound Settings.",
                _=>"Could not read the audio device. Reconnect it and choose an output in Windows Sound Settings."
            };
        // No sound device is a state, not a fault. Windows words it in two ways by turns, so it used to be logged every two seconds.
        if(error.HResult==unchecked((int)0x80070490)||lastLoggedError==error.Message)return;
        lastLoggedError=error.Message;
        try { if(log!=null)log(error);else Trace.TraceError(error.ToString()); } catch { /* A logger must not break audio controls. */ }
    }
    private bool CheckAudioActive(AudioOperation operation=AudioOperation.ReadOutput)
    {
        if(!disposed)return true;
        AudioError(new ObjectDisposedException(nameof(AudioService),"The audio service has closed."),operation);return false;
    }
    public event Action? Changed;
    private void ReleaseMeter()
    {
        endpointGeneration++;
        var old=meterDevice;meterDevice=null;
        if(old!=null)
        {
            try{old.AudioEndpointVolume.OnVolumeNotification-=VolumeChanged;}catch(Exception ex){AudioError(ex);}
            try{old.Dispose();}catch(Exception ex){AudioError(ex);}
        }
    }
    private void VolumeChanged(AudioVolumeNotificationData data)
    {
        int version=endpointGeneration;
        if(disposed || dispatcher.HasShutdownStarted)return;
        try{dispatcher.BeginInvoke(()=>{if(disposed || version!=endpointGeneration)return;if(Math.Abs(Volume-data.MasterVolume)<.0005f && Muted==data.Muted)return;Volume=data.MasterVolume;Muted=data.Muted;Changed?.Invoke();});}
        catch(Exception ex){AudioError(ex);}
    }
    internal float Peak()
    {
        if(disposed)return 0;
        peakCache??=new PeakCache<MMDevice>(()=>EndpointEnumerator.EnumerateAudioEndPoints(DataFlow.Render,DeviceState.Active).ToArray(),
            d=>d.AudioEndpointVolume.Mute?0:d.AudioMeterInformation.MasterPeakValue,d=>d.Dispose(),ex=>AudioError(ex));
        return peakCache.Read(DateTimeOffset.UtcNow);
    }
    public bool Available { get; private set; }
    public float Volume { get; private set; }
    public bool Muted { get; private set; }
    public string Device { get; private set; }="No audio device";
    // Acquire the current default endpoint every time: unplugging or changing devices cannot leave a stale COM endpoint.
    public void Read()=>Read(refreshNames:false);
    private void Read(bool refreshNames)
    {
        if(!CheckAudioActive())return;
        LastError=null;EnsureDeviceNotifications();
        MMDevice? current=null;
        try
        {
            current=EndpointEnumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
            if(meterDevice==null || meterDevice.ID!=current.ID)
            {
                ReleaseMeter();meterDevice=current;current=null;
                meterDevice.AudioEndpointVolume.OnVolumeNotification+=VolumeChanged;
            }
            Volume=meterDevice!.AudioEndpointVolume.MasterVolumeLevelScalar;Muted=meterDevice.AudioEndpointVolume.Mute;
            string id=meterDevice.ID;
            if(DefaultOutputId!=id)Device=Localization.Text("Output device");
            DefaultOutputId=id;Available=true;
        }
        catch(Exception ex){AudioError(ex);ReleaseMeter();Available=false;Volume=0;Muted=false;DefaultOutputId="";Device="No audio device";}
        finally{try{current?.Dispose();}catch(Exception ex){AudioError(ex);}}
        ReadMicrophone();RefreshEndpointNames(refreshNames);nextAudioAudit=Environment.TickCount64+(notifications!=null && Available?60000:2000);
    }
    public void SetVolume(double value)
    {
        if(!CheckAudioActive(AudioOperation.SetVolume))return;
        try {
            if(!double.IsFinite(value))return;
            if(meterDevice==null)Read();
            if(meterDevice==null)return;
            float target=(float)Math.Clamp(value,0,1);
            if(Math.Abs(Volume-target)<.001f)return;
            meterDevice.AudioEndpointVolume.MasterVolumeLevelScalar=target;Volume=target;LastError=null;
        }
        catch(Exception ex){AudioError(ex,AudioOperation.SetVolume);Available=false;}
    }
    public void ToggleMute()
    {
        if(!CheckAudioActive(AudioOperation.ToggleMute))return;
        try { using var d=EndpointEnumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);d.AudioEndpointVolume.Mute=!d.AudioEndpointVolume.Mute;Read(); }
        catch(Exception ex){AudioError(ex,AudioOperation.ToggleMute);Available=false;}
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;endpointNames?.Dispose();outputSpectrum?.Dispose();outputSpectrum=null;MediaSpectrum=null;DisposeNotifications();ReleaseMeter();mediaPeaks?.Dispose();mediaPeaks=null;peakCache?.Dispose();peakCache=null;
        try{enumerator?.Dispose();}catch(Exception ex){AudioError(ex);}
        enumerator=null;Available=MicrophoneAvailable=false;Volume=0;Muted=MicrophoneMuted=false;DefaultOutputId="";
    }
}

public static class StartupService
{
    private static WindowsStartupRegistration Registration()=>new(ResolveExecutable(InstallPaths.Registered,Environment.ProcessPath));
    public static bool Enabled()=>Registration().Detect("StartupFolder").Enabled;
    internal static void Reconcile(Settings settings)
    {
        var actual=Registration().Detect(settings.StartupMode);
        settings.AutoStart=actual.Enabled;settings.StartupMode=actual.Mode;
    }
    public static void Set(bool enabled)=>ApplyWithRollback(enabled,"StartupFolder",()=>{});
    internal static void ApplyWithRollback(bool enabled,Action persist)=>ApplyWithRollback(enabled,"Registry",persist);
    internal static void ApplyWithRollback(bool enabled,string mode,Action persist)=>StartupTransition.Apply(Registration(),enabled,mode,persist);
    internal static string ResolveExecutable(string? installedDirectory,string? currentExecutable)
    {
        if(installedDirectory!=null)
        {
            var installed=new FileInfo(Path.Combine(installedDirectory,"MayBi.exe"));
            if(installed.Exists && (installed.Attributes&FileAttributes.ReparsePoint)==0)return installed.FullName;
        }
        return currentExecutable??throw new IOException("MayBi executable is unavailable.");
    }
}
public static class ShortcutService
{
    // Windows opens the app itself, as Start does; an explorer.exe in between only takes longer.
    internal static ProcessStartInfo InstalledAppStartInfo(string appId)
    {
        if(!WindowsAppCatalog.ValidAppId(appId))throw new ArgumentException("This installed app shortcut is invalid. Remove it and add the app again in Settings.");
        return new("shell:AppsFolder\\"+appId){UseShellExecute=true};
    }
    // The program starts in its own folder, as from Explorer. Many older programs and games look for their files there.
    internal static ProcessStartInfo FileStartInfo(string target)=>new(target){UseShellExecute=true,WorkingDirectory=Path.IsPathFullyQualified(target)?Path.GetDirectoryName(target)??"":""};
    private static void Start(ProcessStartInfo info,bool administrator)
    {
        WindowsEnvironment.Refresh();
        if(administrator)
        {
            // What Windows cannot open as administrator (a Store app, a document) opens the ordinary way, as from Start.
            info.Verb="runas";try{Process.Start(info)?.Dispose();return;}catch(System.ComponentModel.Win32Exception error)when(error.NativeErrorCode==1155){info.Verb="";}
        }
        Process.Start(info)?.Dispose();
    }
    private static void OpenInstalledApp(string appId,bool administrator)
    {
        var info=InstalledAppStartInfo(appId);object? shell=null,folder=null,item=null;
        try
        {
            shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!);folder=((dynamic)shell!).NameSpace("shell:AppsFolder");
            item=folder==null?null:((dynamic)folder).ParseName(appId);
            if(item==null)throw new FileNotFoundException("This app is no longer installed. Remove the shortcut and choose an installed app in Settings.");
        }
        finally{ShellWorker.Release(item);ShellWorker.Release(folder);ShellWorker.Release(shell);}
        Start(info,administrator);
    }

    public static void Open(Shortcut shortcut,bool administrator=false)
    {
        if(shortcut.AppId!=null){OpenInstalledApp(shortcut.AppId,administrator);return;}
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        if(string.IsNullOrWhiteSpace(target)) throw new ArgumentException("The shortcut destination is empty.");
        if(Uri.TryCreate(target,UriKind.Absolute,out var uri) && !uri.IsFile)
        {
            if(uri.Scheme is not ("http" or "https" or "ms-settings" or "spotify" or "mailto"))
                throw new ArgumentException("Use a file, folder, application, or http/https URL.");
        }
        else if((Path.IsPathRooted(target) || target.Contains('\\')) && !File.Exists(target) && !Directory.Exists(target))
            throw new FileNotFoundException("The shortcut file or folder could not be found.");
        if(Directory.Exists(target))
        {
            if(!ExplorerLaunch.TryStart(target))throw new IOException(Localization.Text("The folder could not be opened."));
            return;
        }
        Start(FileStartInfo(target),administrator);
    }
}
