using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MayBi;

internal sealed class WallpaperController:IDisposable
{
    private sealed record ActiveVideo(WallpaperEntry Entry,WallpaperAssignment Assignment,WallpaperMonitor Monitor,IVideoWallpaper Surface)
    {
        internal string PauseReason {get;set;}="";
        internal uint CoveringProcessId {get;set;}
    }
    private readonly Settings settings;
    private readonly Action<Exception> log;
    private readonly IWallpaperDesktop desktop;
    private readonly WallpaperEngineClient engine;
    private readonly string? runtimeStatusPath;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly Dictionary<string,ActiveVideo> videos=new(StringComparer.OrdinalIgnoreCase);
    private LockScreenFeed? lockFeed;
    private IReadOnlyList<WallpaperMonitor>? monitors;
    private bool disposed,manualPause,enginePaused,locked,systemEvents,presentationHold;
    // While MayBi's own live lock screen covers the displays, that full-screen
    // window must not count as an app covering (and pausing) the wallpaper.
    internal bool PresentationHold
    {
        get=>presentationHold;
        set{if(presentationHold==value)return;presentationHold=value;Tick();}
    }
    // One entry per connected display: the live drawing MayBi already presents
    // (no second decoder or renderer), or the assigned entry for a still fallback.
    internal IReadOnlyList<LiveLockSurface> LiveLockSurfaces()
    {
        var result=new List<LiveLockSurface>();
        foreach(var monitor in Monitors())
        {
            if(videos.TryGetValue(monitor.Id,out var active)&&active.Surface.Alive)
            {
                result.Add(new(monitor,active.Surface.SharedImage,active.Assignment.Placement,active.Entry,active.Surface.Snapshot.PositionSeconds));
                continue;
            }
            var assignment=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==monitor.Id);
            var entry=assignment==null?null:settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==assignment.EntryId);
            result.Add(new(monitor,null,assignment?.Placement??"Fill",entry,0));
        }
        return result;
    }
    internal string Status {get;private set;}="Choose a wallpaper and press Apply.";
    internal event Action? Changed;
    internal bool Paused=>manualPause;
    internal bool HasVideos=>videos.Count>0;
    // Library shares the existing decoder, sound and pause policy. No file is
    // reopened, no native snapshot lookup is needed and closing Library cannot
    // pause, close or seek the desktop wallpaper.
    internal (System.Windows.Media.ImageSource Image,string Placement)? LibraryBackdrop(System.Drawing.Rectangle bounds)
    {
        var active=videos.Values.FirstOrDefault(video=>video.Monitor.Bounds==bounds&&video.Surface.Alive);
        if(active?.Surface.SharedImage is not {} image)return null;
        return(image,active.Assignment.Placement);
    }
    internal string PlaybackStatus {get;private set;}="No MayBi video wallpapers are running.";
    internal string EnginePath=>settings.WallpaperEnginePath;
    internal WallpaperController(Settings settings,Action<Exception> log,IWallpaperDesktop? desktop=null,WallpaperEngineClient? engine=null,string? runtimeStatusPath=null)
    {this.settings=settings;this.log=log;this.desktop=desktop??new WallpaperDesktop();this.engine=engine??new WallpaperEngineClient();this.runtimeStatusPath=runtimeStatusPath;settings.NormalizeWallpapers();timer.Tick+=(_,_)=>Tick();}
    internal IReadOnlyList<WallpaperMonitor> Monitors()=>monitors??=desktop.Monitors();
    internal bool EngineReady=>engine.IsReady(EnginePath);
    internal bool EngineInstalled=>engine.Available(EnginePath);
    private static bool ManagedWallpaper(WallpaperEntry entry,WallpaperAssignment? assignment=null)=>entry.Kind is "Video" or "Web"||entry.Kind=="Engine"&&assignment?.NativeSceneApproved==true;
    internal bool IsNativeScene(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)=>selected.Count>0&&selected.All(m=>settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==entry.Id&&a.NativeSceneApproved));
    internal void Start()
    {
        if(disposed)return;
        // Static Windows wallpaper already persists. WE controls require explicit Apply;
        // MayBi only resumes its own previously approved video assignments at startup.
        if(!settings.WallpaperEnabled){WriteRuntimeStatus();return;}
        foreach(var assignment in settings.WallpaperAssignments.ToArray())
        {
            var entry=settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==assignment.EntryId);
            if(entry==null||!ManagedWallpaper(entry,assignment)||entry.Kind=="Web"&&!assignment.NativeWebApproved)continue;
            try{var monitor=Monitors().FirstOrDefault(m=>m.Id==assignment.Monitor);if(monitor!=null)OpenVideo(entry,assignment,monitor);}catch(Exception ex){Fail(ex);}
        }
        ConfigureMonitoring();
        Tick();
    }
    // Tells MayBi's lock screen mod what to show: live scene frames, the video
    // file, or nothing. Only the primary display is mirrored.
    private void UpdateLockFeed()
    {
        try
        {
            if(disposed||!settings.WallpaperLockModFeed){CloseLockFeed();return;}
            lockFeed??=new LockScreenFeed();
            var primary=videos.Values.FirstOrDefault(v=>v.Monitor.Primary&&v.Surface.Alive)??videos.Values.FirstOrDefault(v=>v.Surface.Alive);
            foreach(var video in videos.Values)if(video.Surface is DesktopSceneWallpaper other)other.FrameTap=null;
            if(primary?.Surface is DesktopSceneWallpaper scene){lockFeed.SetMode(LockScreenFeedMode.Frames);var feed=lockFeed;scene.FrameTap=(frame,width,height)=>feed.Publish(frame,width,height);}
            else if(primary!=null&&primary.Entry.Kind=="Video"&&File.Exists(primary.Entry.Path))lockFeed.SetMode(LockScreenFeedMode.File,Path.GetFullPath(primary.Entry.Path));
            else lockFeed.SetMode(LockScreenFeedMode.None);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){log(ex);CloseLockFeed();}
    }
    private void CloseLockFeed()
    {
        foreach(var video in videos.Values)if(video.Surface is DesktopSceneWallpaper scene)scene.FrameTap=null;
        lockFeed?.Dispose();lockFeed=null;
    }
    internal void SettingsChanged()
    {
        if(disposed)return;UpdateLockFeed();if(!settings.WallpaperEnabled){CloseVideos();return;}
        foreach(var active in videos.Values)active.Surface.Configure(active.Assignment.Placement,active.Assignment.Volume);
        Tick();
    }
    internal void Apply(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,string placement,double volume,IReadOnlyDictionary<string,JsonElement>? properties=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!File.Exists(entry.Path))throw new FileNotFoundException(Localization.Text("Wallpaper file was not found."),entry.Path);
        if(selected.Count==0)throw new InvalidOperationException(Localization.Text("Choose a display first."));
        if(!WallpaperPlacement.Choices.Contains(placement))throw new ArgumentException("Invalid placement.");
        if(entry.Kind=="Unsupported")throw new InvalidOperationException(Localization.Text("This wallpaper format is not supported."));
        if(entry.Kind=="Video"&&placement is "Tile" or "Span")throw new InvalidOperationException(Localization.Text("Video supports Fill, Fit, Stretch and Center."));
        if(entry.Kind=="Engine"&&!EngineReady)throw new InvalidOperationException(Localization.Text("Start the installed Wallpaper Engine first."));
        var currentMonitors=Monitors();if(selected.Any(m=>!currentMonitors.Any(x=>x.Id==m.Id)))throw new InvalidOperationException(Localization.Text("The selected display is no longer connected."));
        var available=entry.Kind is "Engine" or "Web"?ReadProperties(entry):Array.Empty<WallpaperProperty>();
        var valid=properties==null?new Dictionary<string,JsonElement>():WallpaperEngineClient.Validate(properties,available);
        int done=0;
        foreach(var monitor in selected)
        {
            var assignment=new WallpaperAssignment{Monitor=monitor.Id,EntryId=entry.Id,Placement=placement,Volume=double.IsFinite(volume)?Math.Clamp(volume,0,1):0,Properties=new(valid),NativeWebApproved=entry.Kind=="Web"};
            if(entry.Kind=="Web"&&properties==null&&settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==monitor.Id&&a.EntryId==entry.Id) is {} previous)
                assignment.Properties=new(previous.Properties);
            try
            {
                if(entry.Kind=="Image")desktop.ApplyImage(entry.Path,monitor,placement);
                else if(entry.Kind=="Engine"){engine.Open(EnginePath,entry.Path,monitor.Index);engine.ApplyProperties(EnginePath,monitor.Index,valid,available);}
                else if(ManagedWallpaper(entry))OpenVideo(entry,assignment,monitor);
                else throw new InvalidOperationException(Localization.Text("This wallpaper format is not supported."));
                if(!ManagedWallpaper(entry))CloseVideo(monitor.Id);
                settings.WallpaperAssignments.RemoveAll(x=>x.Monitor==monitor.Id);settings.WallpaperAssignments.Add(assignment);settings.WallpaperEnabled=true;done++;
            }
            catch(Exception ex){log(ex);Status=done>0?"Applied to some displays. Check the remaining displays and try again.":ex.Message;Changed?.Invoke();throw;}
        }
        ConfigureMonitoring();Tick();Status=entry.Kind=="Engine"?"Wallpaper request sent to Wallpaper Engine.":entry.Kind=="Video"?"Video is loading. Windows codec support depends on the file.":entry.Kind=="Web"?"Web wallpaper is loading.":"Wallpaper applied.";Changed?.Invoke();
    }
    internal void ApplyNativeScene(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,string placement,string executable,string assets)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(entry.Kind!="Engine"||WallpaperLibraryService.PackagePath(entry).Length==0)throw new InvalidOperationException(Localization.Text("Choose a scene package first."));
        if(!File.Exists(executable)||!Path.GetFileName(executable).Equals("MayBi.SceneHost.exe",StringComparison.OrdinalIgnoreCase))throw new FileNotFoundException(Localization.Text("Choose MayBi.SceneHost.exe first."),executable);
        if(assets.Length>0&&!Directory.Exists(assets))throw new DirectoryNotFoundException(Localization.Text("The scene assets folder was not found."));
        if(selected.Count==0)throw new InvalidOperationException(Localization.Text("Choose a display first."));
        if(placement is not ("Fill" or "Fit" or "Stretch" or "Center"))throw new ArgumentException(Localization.Text("Scene playback supports Fill, Fit, Stretch and Center."));
        if(selected.Any(m=>!Monitors().Any(x=>x.Id==m.Id)))throw new InvalidOperationException(Localization.Text("The selected display is no longer connected."));
        // This separate action is the person's explicit choice of the local renderer.
        // Existing Engine assignments and the regular Apply action keep using WE.
        foreach(var monitor in selected)
        {
            var assignment=new WallpaperAssignment{Monitor=monitor.Id,EntryId=entry.Id,Placement=placement,NativeSceneApproved=true};
            OpenVideo(entry,assignment,monitor,executable,assets);
            settings.WallpaperAssignments.RemoveAll(a=>a.Monitor==monitor.Id);settings.WallpaperAssignments.Add(assignment);
            settings.WallpaperSceneHostPath=executable;settings.WallpaperSceneAssetsPath=assets;settings.WallpaperEnabled=true;
        }
        ConfigureMonitoring();Tick();Status="Scene is loading in MayBi.";Changed?.Invoke();
    }
    private void OpenVideo(WallpaperEntry entry,WallpaperAssignment assignment,WallpaperMonitor monitor,string? sceneExecutable=null,string? sceneAssets=null)
    {
        IVideoWallpaper? surface=null;
        void Failed(Exception ex)
        {
            timer.Dispatcher.BeginInvoke(()=>{if(disposed||!videos.TryGetValue(monitor.Id,out var active)||active.Surface!=surface)return;CloseVideo(monitor.Id);Fail(ex);ConfigureMonitoring();UpdatePlaybackStatus();WriteRuntimeStatus();});
        }
        if(entry.Kind=="Engine"&&assignment.NativeSceneApproved)
        {
            string package=WallpaperLibraryService.PackagePath(entry);
            if(package.Length==0)throw new InvalidDataException(Localization.Text("Choose a scene package first."));
            surface=desktop.CreateScene(sceneExecutable??settings.WallpaperSceneHostPath,package,sceneAssets??settings.WallpaperSceneAssetsPath,monitor,assignment.Placement,Failed);
        }
        else if(entry.Kind=="Web")
        {
            string file=WallpaperLibraryService.WebEntryFile(entry.Path);
            if(file.Length==0)throw new InvalidDataException(Localization.Text("The web wallpaper entry file is missing or invalid."));
            string directory=Path.GetDirectoryName(Path.GetFullPath(entry.Path))!;
            string root=runtimeStatusPath!=null?Path.GetDirectoryName(Path.GetFullPath(runtimeStatusPath))!:
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi");
            string key=Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(directory.ToUpperInvariant()+"\n"+monitor.Id)));
            string relativeFile=Path.GetRelativePath(directory,file).Replace('\\','/');
            surface=desktop.CreateWeb(directory,relativeFile,Path.Combine(root,"web-wallpaper-runtime",key),monitor,assignment.Volume,
                WebProperties(ReadProperties(entry),assignment.Properties),Failed);
        }
        else surface=desktop.CreateVideo(entry.Path,monitor,assignment.Placement,assignment.Volume,Failed);
        CloseVideo(monitor.Id);videos[monitor.Id]=new(entry,assignment,monitor,surface);UpdateLockFeed();
    }
    internal void TogglePause(WallpaperEntry? entry=null)
    {
        if(entry?.Kind=="Engine"&&!settings.WallpaperAssignments.Any(a=>a.EntryId==entry.Id&&a.NativeSceneApproved)){engine.Pause(EnginePath,!enginePaused);enginePaused=!enginePaused;Status=enginePaused?"All Wallpaper Engine wallpapers paused.":"All Wallpaper Engine wallpapers resumed.";}
        else{manualPause=!manualPause;Tick();Status=manualPause?"MayBi video wallpapers paused.":"MayBi video wallpapers resumed.";}
        Changed?.Invoke();
    }
    internal void ApplySelectedProperties(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,IReadOnlyDictionary<string,JsonElement> values)
    {
        if(selected.Any(m=>settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==entry.Id&&a.NativeSceneApproved)))
            throw new InvalidOperationException(Localization.Text("Author settings are not available for scenes playing in MayBi yet."));
        bool web=entry.Kind=="Web";
        if(!web&&(entry.Kind!="Engine"||!EngineReady))throw new InvalidOperationException(Localization.Text("Start the installed Wallpaper Engine first."));
        var available=ReadProperties(entry);var valid=WallpaperEngineClient.Validate(values,available);
        if(selected.Count==0)throw new InvalidOperationException(Localization.Text("Choose a display first."));
        if(selected.Any(m=>!settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==entry.Id)))throw new InvalidOperationException(Localization.Text("Apply this scene to the selected display first."));
        foreach(var monitor in selected)
        {
            var assignment=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==monitor.Id&&a.EntryId==entry.Id)??throw new InvalidOperationException(Localization.Text("Apply this scene to the selected display first."));
            if(web)
            {
                if(!videos.TryGetValue(monitor.Id,out var active)||active.Surface is not IWebWallpaperSurface surface)
                    throw new InvalidOperationException(Localization.Text("Apply this web wallpaper to the selected display first."));
                surface.SetProperties(WebProperties(available,valid));
            }
            else engine.ApplyProperties(EnginePath,monitor.Index,valid,available);
            assignment.Properties=new(valid);
        }
        Status=web?"Web wallpaper settings applied.":"Wallpaper property request sent to Wallpaper Engine.";Changed?.Invoke();
    }
    internal static IReadOnlyList<WallpaperProperty> ReadProperties(WallpaperEntry entry)=>
        Path.GetExtension(entry.Path).Equals(".json",StringComparison.OrdinalIgnoreCase)?WallpaperEngineClient.ReadProperties(entry.Path):Array.Empty<WallpaperProperty>();
    private static Dictionary<string,JsonElement> WebProperties(IReadOnlyList<WallpaperProperty> available,IReadOnlyDictionary<string,JsonElement> values)
    {
        var overrides=WallpaperEngineClient.Validate(values.Where(x=>available.Any(p=>p.Key==x.Key)).ToDictionary(x=>x.Key,x=>x.Value),available);
        return available.ToDictionary(p=>p.Key,p=>overrides.TryGetValue(p.Key,out var value)?value:p.Value);
    }
    internal void Stop()
    {
        settings.WallpaperEnabled=false;manualPause=false;CloseVideos();Status="MayBi video wallpapers stopped. The Windows background is visible again.";Changed?.Invoke();
    }
    internal void Remove(WallpaperEntry entry)
    {
        foreach(var monitor in videos.Where(v=>v.Value.Entry.Id==entry.Id).Select(x=>x.Key).ToArray())CloseVideo(monitor);
        settings.WallpaperAssignments.RemoveAll(a=>a.EntryId==entry.Id);settings.WallpaperLibrary.RemoveAll(e=>e.Id==entry.Id);ConfigureMonitoring();Status="Removed from the library. Original files were kept.";Changed?.Invoke();
    }
    internal void RefreshDisplays()
    {
        monitors=null;var current=Monitors();
        foreach(var pair in videos.ToArray())
        {
            var replacement=current.FirstOrDefault(x=>x.Id==pair.Key);CloseVideo(pair.Key);
            if(replacement!=null)try{OpenVideo(pair.Value.Entry,pair.Value.Assignment,replacement);}catch(Exception ex){Fail(ex);}
        }
        ConfigureMonitoring();Changed?.Invoke();
    }
    internal void Tick()
    {
        if(disposed||videos.Count==0)return;
        try
        {
            bool battery=settings.WallpaperPauseBattery&&desktop.OnBattery;
            // While MayBi's lock screen mod asks for frames, the wallpaper keeps playing under the lock.
            bool lockDemand=lockFeed?.Demanded==true;
            bool suspended=manualPause||locked&&!lockDemand||battery;
            var covered=videos.Values.ToDictionary(x=>x.Monitor.Id,x=>!suspended&&!presentationHold?desktop.Coverage(x.Monitor,settings.WallpaperPauseFullscreen,settings.WallpaperPauseMaximized):new WallpaperCoverage(false));
            var shared=covered.Values.FirstOrDefault(x=>x.Covered);
            foreach(var active in videos.Values.ToArray())
            {
                if(!active.Surface.Alive){CloseVideo(active.Monitor.Id);Status="Explorer restarted. Press Apply to resume this video.";Changed?.Invoke();continue;}
                var covering=settings.WallpaperPausePerMonitor?covered[active.Monitor.Id]:shared;
                active.PauseReason=manualPause?"Manual":locked&&!lockDemand?"SessionLocked":battery?"Battery":covering?.Covered==true?covering.Reason:"";
                active.CoveringProcessId=covering?.Covered==true?covering.ProcessId:0;
                active.Surface.SetPaused(active.PauseReason.Length>0);
            }
            UpdatePlaybackStatus();WriteRuntimeStatus();
            ConfigureMonitoring();
        }catch(Exception ex){Fail(ex);}
    }
    private void ConfigureMonitoring()
    {
        bool needed=videos.Count>0&&!disposed;
        if(needed){if(!timer.IsEnabled)timer.Start();if(!systemEvents){SystemEvents.DisplaySettingsChanged+=DisplaysChanged;SystemEvents.SessionSwitch+=SessionChanged;systemEvents=true;}}
        else{timer.Stop();if(systemEvents){SystemEvents.DisplaySettingsChanged-=DisplaysChanged;SystemEvents.SessionSwitch-=SessionChanged;systemEvents=false;}UpdatePlaybackStatus();WriteRuntimeStatus();}
    }
    private void UpdatePlaybackStatus()
    {
        string value=videos.Count==0?"No MayBi video wallpapers are running.":videos.Values.All(v=>v.PauseReason.Length==0)?videos.Values.All(v=>v.Surface.Snapshot.Opened)?"Video is playing on the desktop.":"Video is loading.":videos.Values.Any(v=>v.PauseReason.Length==0)?"Video is paused on covered displays and playing on other displays.":
            videos.Values.Any(v=>v.PauseReason=="Manual")?"Video paused manually.":videos.Values.Any(v=>v.PauseReason=="SessionLocked")?"Video paused while Windows is locked.":videos.Values.Any(v=>v.PauseReason=="Battery")?"Video paused on battery power.":"Video paused while an app or game covers the display.";
        if(videos.Values.Any(v=>v.Assignment.NativeSceneApproved))
            value=videos.Values.All(v=>v.PauseReason.Length==0)?videos.Values.All(v=>v.Surface.Snapshot.Opened)?"Animated wallpapers are playing in MayBi.":"Animated wallpapers are loading in MayBi.":
                videos.Values.Any(v=>v.PauseReason.Length==0)?"Animated wallpapers are paused on covered displays.":"Animated wallpapers are paused in MayBi.";
        bool loaded=(Status is "Video is loading. Windows codec support depends on the file." or "Web wallpaper is loading." or "Scene is loading in MayBi.")&&videos.Count>0&&videos.Values.All(v=>v.Surface.Snapshot.Opened);
        if(loaded)Status="Wallpaper applied.";
        if(PlaybackStatus==value&&!loaded)return;PlaybackStatus=value;Changed?.Invoke();
    }
    private void WriteRuntimeStatus()
    {
        if(runtimeStatusPath==null)return;
        try
        {
            // Read-only evidence for support and performance checks. No source paths,
            // window titles, command inbox, credentials or user content are recorded.
            var snapshot=new{UpdatedUtc=DateTimeOffset.UtcNow,ProcessId=Environment.ProcessId,Enabled=settings.WallpaperEnabled,Videos=videos.Values.Select(v=>new{MonitorIndex=v.Monitor.Index,v.PauseReason,v.CoveringProcessId,Surface=v.Surface.Snapshot}).ToArray()};
            string temporary=runtimeStatusPath+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(snapshot));File.Move(temporary,runtimeStatusPath,true);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){/* A locked support file must not interrupt playback. */}
    }
    private void DisplaysChanged(object? sender,EventArgs args)=>timer.Dispatcher.BeginInvoke(()=>{if(!disposed)try{RefreshDisplays();}catch(Exception ex){Fail(ex);}});
    internal void HandleSessionChange(SessionSwitchReason reason)
    {
        if(reason is not (SessionSwitchReason.SessionLock or SessionSwitchReason.SessionUnlock))return;
        locked=reason==SessionSwitchReason.SessionLock;Tick();
    }
    private void SessionChanged(object sender,SessionSwitchEventArgs args)=>timer.Dispatcher.BeginInvoke(()=>HandleSessionChange(args.Reason));
    private void CloseVideo(string monitor){if(videos.Remove(monitor,out var video))video.Surface.Dispose();}
    private void CloseVideos(){foreach(var video in videos.Values)video.Surface.Dispose();videos.Clear();UpdateLockFeed();ConfigureMonitoring();UpdatePlaybackStatus();WriteRuntimeStatus();}
    private void Fail(Exception ex){log(ex);Status=ex.Message;Changed?.Invoke();}
    public void Dispose(){if(disposed)return;disposed=true;CloseVideos();CloseLockFeed();}
}
