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
        internal WallpaperRenderOptions? RenderOptions {get;init;}
        // Stall watchdog for ordinary videos: the last playback position seen and when it last moved.
        internal double LastPosition {get;set;}=double.NaN;
        internal DateTime ProgressAt {get;set;}
    }
    private sealed record SceneSettings(string? HostPath=null,string? AssetsPath=null,long Request=0);
    private sealed record PendingScene(ActiveVideo Video,string Executable,string Assets,SceneSettings? Settings,bool Recovery=false);
    private sealed record SceneFailure(WallpaperEntry Entry,WallpaperAssignment Assignment,string Executable,
        DateTime Version,string Assets,SceneSettings? Settings,string Message,IDisposable? Cover)
    {
        internal int Attempts;
        internal DateTime? RetryAt;
    }
    private readonly Dictionary<string,SceneFailure> sceneFailures=new(StringComparer.OrdinalIgnoreCase);
    internal string? SceneStatus(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)=>
        selected.Select(m=>sceneFailures.GetValueOrDefault(m.Id)).FirstOrDefault(f=>f?.Entry.Id==entry.Id)?.Message;
    // A wallpaper whose surface was lost (Explorer restarted, the renderer stopped or froze) is
    // brought back on its own a few times with growing pauses, then left for the person to Apply.
    private sealed record Recovery(WallpaperEntry Entry,WallpaperAssignment Assignment,DateTime Due);
    // The previous surface stays on screen, frozen and silent, until its replacement shows a
    // first frame, so switching wallpapers never flashes black or the plain Windows background.
    private sealed record Retiring(IVideoWallpaper Surface,IVideoWallpaper Replacement,DateTime Deadline);
    internal static readonly TimeSpan[] RecoveryDelays={TimeSpan.FromSeconds(2),TimeSpan.FromSeconds(5),TimeSpan.FromSeconds(15),TimeSpan.FromSeconds(30),TimeSpan.FromSeconds(60)};
    internal static readonly TimeSpan RecoveryWindow=TimeSpan.FromMinutes(10);
    internal static readonly TimeSpan StallLimit=TimeSpan.FromSeconds(12);
    internal static readonly TimeSpan HandoffLimit=TimeSpan.FromSeconds(8);
    private readonly Dictionary<string,Recovery> recoveries=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,List<DateTime>> recoveryHistory=new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Retiring> retiring=new();
    // Linked sites that do not answer: how often they were tried, and their picture shown meanwhile.
    private readonly Dictionary<string,(int Attempts,IDisposable? Cover,WallpaperMonitor Monitor)> waitingSites=new(StringComparer.OrdinalIgnoreCase);
    internal static readonly TimeSpan[] SiteDelays={TimeSpan.FromSeconds(10),TimeSpan.FromSeconds(30),TimeSpan.FromMinutes(1),TimeSpan.FromMinutes(2),TimeSpan.FromMinutes(5)};
    internal const string WaitingSiteStatus="The site is not answering. MayBi will try again.";
    // Displays with a saved live wallpaper that are switched off or unplugged. The wallpaper opens
    // again when the display returns, so MayBi keeps listening even with nothing left to play.
    private readonly HashSet<string> away=new(StringComparer.OrdinalIgnoreCase);
    // Windows can announce a display change before its own display list is ready.
    private DateTime? displayCheckAt;
    private int displayChecks;
    private readonly Settings settings;
    private readonly Action<Exception> log;
    private readonly IWallpaperDesktop desktop;
    private readonly WallpaperEngineClient engine;
    private readonly string? runtimeStatusPath;
    private readonly WallpaperRuntimeStatusWriter? runtimeStatusWriter;
    private readonly Action? persistSceneSettings;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly WallpaperBusyPolicy busyPolicy=new();
    private readonly WallpaperAudioPolicy audioPolicy=new();
    internal Func<DateTime> Clock {get;set;}=()=>DateTime.UtcNow;
    // The screen a game is on, an empty rectangle for all screens (Gaming mode), or null without a game.
    internal Func<System.Drawing.Rectangle?> GameScreen {get;set;}=()=>null;
    private readonly Dictionary<string,ActiveVideo> videos=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,PendingScene> pendingScenes=new(StringComparer.OrdinalIgnoreCase);
    private LockScreenFeed? lockFeed;
    private bool presentationHold;
    private IReadOnlyList<WallpaperMonitor>? monitors;
    private bool disposed,manualPause,enginePaused,locked,systemEvents,wallpaperWasEnabled,systemSuspended,sessionDisconnected;
    private long nextSceneRequest,lastAppliedSceneRequest;
    internal string Status {get;private set;}="Choose a wallpaper and press Apply.";
    internal event Action? Changed;
    internal bool Paused=>manualPause;
    internal System.Threading.Tasks.Task RuntimeStatusIdle=>runtimeStatusWriter?.Idle??System.Threading.Tasks.Task.CompletedTask;
    internal bool HasVideos=>videos.Count>0||pendingScenes.Count>0||sceneFailures.Values.Any(f=>f.Cover!=null);
    internal bool Recovering=>recoveries.Count>0||sceneFailures.Values.Any(f=>f.RetryAt!=null);
    // Recoveries and hand-offs still need the one-second tick after the last live surface is gone.
    private bool NeedsTick=>videos.Count>0||pendingScenes.Count>0||Recovering||retiring.Count>0||displayCheckAt!=null;
    // Library shares the existing decoder, sound and pause policy. No file is
    // reopened, no native snapshot lookup is needed and closing Library cannot
    // pause, close or seek the desktop wallpaper.
    internal (System.Windows.Media.ImageSource Image,string Placement)? LibraryBackdrop(System.Drawing.Rectangle bounds)
    {
        var active=videos.Values.FirstOrDefault(video=>video.Monitor.Bounds==bounds&&video.Surface.Alive);
        if(active?.Surface.SharedImage is not {} image)return null;
        return(image,active.Assignment.Placement);
    }
    // What the glass lens shows instead of the Windows desktop picture: the running wallpaper of a display.
    // A MayBi still picture is already the Windows wallpaper, so it is read from there.
    internal LensWallpaper? LensPicture(System.Drawing.Rectangle bounds)
    {
        var active=videos.Values.FirstOrDefault(video=>video.Monitor.Bounds==bounds&&video.Surface.Alive);
        if(active==null||active.Entry.Kind=="Image")return null;
        string? cover=WallpaperLibraryService.HasCover(active.Entry)&&!WallpaperLibraryService.IsAnimatedCover(active.Entry.PreviewPath)?active.Entry.PreviewPath:null;
        return new(active.Entry.Id+"|"+active.Assignment.Placement+"|"+active.Assignment.Brightness,active.Surface.Snapshot.Opened?active.Surface.SharedImage:null,
            cover,active.Assignment.Placement,WallpaperRenderOptions.Brightness(active.Assignment.Brightness));
    }
    internal string PlaybackStatus {get;private set;}="No MayBi video wallpapers are running.";
    internal string EnginePath=>settings.WallpaperEnginePath;
    internal WallpaperController(Settings settings,Action<Exception> log,IWallpaperDesktop? desktop=null,WallpaperEngineClient? engine=null,string? runtimeStatusPath=null,Action? persistSceneSettings=null)
    {this.settings=settings;this.log=log;this.desktop=desktop??new WallpaperDesktop();this.engine=engine??new WallpaperEngineClient();this.runtimeStatusPath=runtimeStatusPath;runtimeStatusWriter=runtimeStatusPath==null?null:new WallpaperRuntimeStatusWriter(runtimeStatusPath);this.persistSceneSettings=persistSceneSettings;settings.NormalizeWallpapers();wallpaperWasEnabled=settings.WallpaperEnabled;timer.Tick+=(_,_)=>Tick();PublishLockSwitch(settings.WallpaperLockModFeed);}
    internal IReadOnlyList<WallpaperMonitor> Monitors()=>monitors??=desktop.Monitors();
    internal bool EngineReady=>engine.IsReady(EnginePath);
    // A scene MayBi can play itself, without Wallpaper Engine running.
    internal bool SceneReady(WallpaperEntry entry)
    {
        if(entry.Kind!="Engine"||ResolveSceneHost().Length==0)return false;
        try{return WallpaperLibraryService.PackagePath(entry).Length>0;}
        catch(Exception ex) when(ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException){return false;}
    }
    internal bool EngineInstalled=>engine.Available(EnginePath);
    internal string ResolveSceneHost(string? configuredPath=null)=>WallpaperSceneHost.Resolve(configuredPath??settings.WallpaperSceneHostPath,AppContext.BaseDirectory);
    internal string ResolveSceneAssets(string? configuredPath=null,string? enginePath=null)
    {
        string path=configuredPath??settings.WallpaperSceneAssetsPath;
        if(!string.IsNullOrWhiteSpace(path))return path;
        string executable=enginePath??EnginePath;
        if(!engine.Available(executable))return "";
        string assets=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(executable))!,"assets");
        return Directory.Exists(assets)?assets:"";
    }
    private static bool ManagedWallpaper(WallpaperEntry entry,WallpaperAssignment? assignment=null)=>entry.Kind is "Video" or "Web"||entry.Kind=="Engine"&&assignment?.NativeSceneApproved==true;
    // Parallax runs over a Fill or Stretch image; other placements keep the plain Windows picture.
    private bool ParallaxWanted(WallpaperEntry entry,WallpaperAssignment assignment)=>entry.Kind=="Image"&&settings.WallpaperParallaxEnabled&&assignment.Placement is "Fill" or "Stretch";
    internal bool ParallaxRunning=>videos.Values.Any(video=>video.Entry.Kind=="Image"&&video.Surface.Alive);
    private string CacheRoot=>runtimeStatusPath!=null?Path.GetDirectoryName(Path.GetFullPath(runtimeStatusPath))!:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MayBi");
    private string AdjustedImage(WallpaperEntry entry,WallpaperAssignment assignment)=>WallpaperAppearance.AdjustImage(entry.Path,assignment.Brightness,assignment.Blur,Path.Combine(CacheRoot,"wallpaper-image-cache"));
    // The static picture is already on the desktop, so a parallax problem only logs and leaves it there.
    private void OpenParallax(WallpaperEntry entry,WallpaperAssignment assignment,WallpaperMonitor monitor)
    {
        try{OpenVideo(entry,assignment,monitor);}
        catch(Exception ex){CloseVideo(monitor.Id);log(ex);}
    }
    private void SyncParallax()
    {
        foreach(var id in videos.Where(pair=>pair.Value.Entry.Kind=="Image"&&!ParallaxWanted(pair.Value.Entry,pair.Value.Assignment)).Select(pair=>pair.Key).ToArray())CloseVideo(id);
        if(!settings.WallpaperParallaxEnabled)return;
        foreach(var assignment in settings.WallpaperAssignments.ToArray())
        {
            if(videos.ContainsKey(assignment.Monitor)||pendingScenes.ContainsKey(assignment.Monitor)||sceneFailures.ContainsKey(assignment.Monitor))continue;
            var entry=settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==assignment.EntryId);
            if(entry==null||!ParallaxWanted(entry,assignment)||!File.Exists(entry.Path))continue;
            var monitor=Monitors().FirstOrDefault(m=>m.Id==assignment.Monitor);
            if(monitor!=null)OpenParallax(entry,assignment,monitor);
        }
    }
    internal WallpaperAssignment? FindPreferences(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)
    {
        if(selected.Count==0)return null;
        string monitor=selected[0].Id;
        var preference=settings.WallpaperAssignments.FirstOrDefault(a=>a.EntryId==entry.Id&&a.Monitor.Equals(monitor,StringComparison.OrdinalIgnoreCase))
            ??settings.WallpaperProfiles.FirstOrDefault(a=>a.EntryId==entry.Id&&a.Monitor.Equals(monitor,StringComparison.OrdinalIgnoreCase));
        return preference==null?null:CopyPreferences(preference);
    }
    internal bool SupportsAppearance(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)=>entry.Kind is "Image" or "Video" or "Web"||entry.Kind=="Engine"&&WallpaperLibraryService.PackagePath(entry).Length>0&&ResolveSceneHost().Length>0;
    private static WallpaperAssignment CopyPreferences(WallpaperAssignment source)=>new()
    {
        Monitor=source.Monitor,EntryId=source.EntryId,Placement=source.Placement,Volume=source.Volume,
        Brightness=source.Brightness,Blur=source.Blur,Speed=source.Speed,
        Properties=source.Properties.ToDictionary(pair=>pair.Key,pair=>pair.Value.Clone())
    };
    private void Remember(WallpaperAssignment assignment)
    {
        settings.WallpaperProfiles.RemoveAll(a=>a.EntryId==assignment.EntryId&&a.Monitor.Equals(assignment.Monitor,StringComparison.OrdinalIgnoreCase));
        settings.WallpaperProfiles.Add(CopyPreferences(assignment));
    }
    private void SaveAssignment(WallpaperAssignment assignment)
    {
        foreach(var previous in settings.WallpaperAssignments.Where(a=>a.Monitor.Equals(assignment.Monitor,StringComparison.OrdinalIgnoreCase)))
        {
            Remember(previous);
            // The outgoing wallpaper was on the screen until now.
            WallpaperRecentPolicy.Touch(settings.WallpaperRecent,previous.EntryId,Clock());
        }
        WallpaperRecentPolicy.Touch(settings.WallpaperRecent,assignment.EntryId,Clock());
        settings.WallpaperAssignments.RemoveAll(a=>a.Monitor.Equals(assignment.Monitor,StringComparison.OrdinalIgnoreCase));
        settings.WallpaperAssignments.Add(assignment);Remember(assignment);
    }
    internal bool IsNativeScene(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)=>selected.Count>0&&selected.All(m=>settings.WallpaperAssignments.Any(a=>a.Monitor==m.Id&&a.EntryId==entry.Id&&a.NativeSceneApproved));
    internal void Start()
    {
        if(disposed)return;
        // Static Windows wallpaper already persists. WE controls require explicit Apply;
        // MayBi only resumes its own previously approved video assignments at startup.
        if(!settings.WallpaperEnabled){WriteRuntimeStatus();return;}
        foreach(var assignment in settings.WallpaperAssignments)if(Resumable(assignment)!=null)away.Add(assignment.Monitor);
        try{OpenReturned(Monitors());}catch(Exception ex){Fail(ex);}
        if(away.Count>0)CheckDisplaysSoon();
        ConfigureMonitoring();
        Tick();
    }
    // The wallpaper MayBi may open for this display without asking again, or null.
    private WallpaperEntry? Resumable(WallpaperAssignment assignment)
    {
        var entry=settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==assignment.EntryId);
        if(entry==null)return null;
        if(entry.Kind=="Image")return ParallaxWanted(entry,assignment)&&File.Exists(entry.Path)?entry:null;
        return ManagedWallpaper(entry,assignment)&&(entry.Kind!="Web"||assignment.NativeWebApproved)?entry:null;
    }
    private void OpenReturned(IReadOnlyList<WallpaperMonitor> current)
    {
        if(!settings.WallpaperEnabled){away.Clear();return;}
        foreach(var assignment in settings.WallpaperAssignments.ToArray())
        {
            string id=assignment.Monitor;
            if(Resumable(assignment) is not {} entry){away.Remove(id);continue;}
            var monitor=current.FirstOrDefault(m=>m.Id==id);
            if(monitor==null){away.Add(id);continue;}
            if(!away.Remove(id)||videos.ContainsKey(id)||pendingScenes.ContainsKey(id)||sceneFailures.ContainsKey(id))continue;
            if(entry.Kind=="Image")OpenParallax(entry,assignment,monitor);
            else try{OpenVideo(entry,assignment,monitor);}catch(Exception ex){Fail(ex);}
        }
    }
    private void CheckDisplaysSoon(){displayChecks=0;displayCheckAt=Clock()+RecoveryDelays[0];ConfigureMonitoring();}
    // Looks once after every change, then a few more times with growing pauses while a display is missing.
    private void CheckDisplays()
    {
        if(displayCheckAt is not {} at||at>Clock()||systemSuspended||sessionDisconnected)return;
        displayCheckAt=null;bool failed=false;
        try{SyncDisplays();}catch(Exception ex){log(ex);failed=true;}
        if((failed||away.Count>0)&&++displayChecks<RecoveryDelays.Length)displayCheckAt=Clock()+RecoveryDelays[displayChecks];
    }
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
        // Without a live wallpaper nobody hears about display changes: a display missed here would stay uncovered.
        monitors=null;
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
    // Tells MayBi's lock screen mod what to show: live scene frames, the video
    // file, or nothing. Only the primary display is mirrored. Off by default.
    private void UpdateLockFeed()
    {
        try
        {
            // Closing MayBi is not turning the feature off: the service keeps the person's own choice.
            if(!disposed)PublishLockSwitch(settings.WallpaperLockModFeed);
            if(disposed||!settings.WallpaperLockModFeed){CloseLockFeed();return;}
            lockFeed??=new LockScreenFeed();
            var primary=videos.Values.FirstOrDefault(v=>v.Monitor.Primary&&v.Surface.Alive)??videos.Values.FirstOrDefault(v=>v.Surface.Alive);
            foreach(var video in videos.Values)if(video.Surface is DesktopSceneWallpaper other)other.FrameTap=null;
            if(primary?.Surface is DesktopSceneWallpaper scene){lockFeed.SetMode(LockScreenFeedMode.Frames,"",primary.Assignment.Placement,LockIdentity(primary));var feed=lockFeed;scene.FrameTap=(frame,width,height)=>feed.Publish(frame,width,height);}
            else if(primary!=null&&primary.Entry.Kind=="Video"&&File.Exists(primary.Entry.Path))lockFeed.SetMode(LockScreenFeedMode.File,Path.GetFullPath(primary.Entry.Path),primary.Assignment.Placement);
            else lockFeed.SetMode(LockScreenFeedMode.None);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidOperationException){log(ex);CloseLockFeed();}
    }
    // The MayBi service (LocalSystem) reads this switch to decide whether it loads
    // MayBi's lock screen host into LogonUI.exe; it keeps a machine-wide copy so
    // the sign-in screen right after boot follows the same choice.
    private int lockSwitch=-1;
    private void PublishLockSwitch(bool enabled)
    {
        int value=enabled?1:0;if(lockSwitch==value)return;
        try{desktop.SetLockScreenSwitch(enabled);lockSwitch=value;}
        catch(Exception ex) when(ex is UnauthorizedAccessException or IOException or System.Security.SecurityException){log(ex);}
    }
    private static string LockIdentity(ActiveVideo video)
    {
        var a=video.Assignment;
        string properties=string.Join(";",(a.Properties??new()).OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>x.Key+"="+x.Value.GetRawText()));
        return string.Join("|",video.Entry.Id,video.Entry.Path,a.Brightness,a.Blur,a.Speed,properties);
    }
    private void CloseLockFeed()
    {
        foreach(var video in videos.Values)if(video.Surface is DesktopSceneWallpaper scene)scene.FrameTap=null;
        lockFeed?.Dispose();lockFeed=null;
    }
    internal void SettingsChanged()
    {
        if(disposed)return;UpdateLockFeed();
        if(!settings.WallpaperEnabled)
        {
            if(wallpaperWasEnabled||pendingScenes.Count==0&&sceneFailures.Count==0){wallpaperWasEnabled=false;CloseVideos();return;}
        }
        wallpaperWasEnabled=settings.WallpaperEnabled;
        settings.NormalizeWallpapers();
        foreach(var pending in pendingScenes.Values.ToArray())
        {
            var monitor=pending.Video.Monitor;
            if(SceneBudget(monitor)==pending.Video.RenderOptions)continue;
            try{ReopenPendingScene(pending,monitor);}catch(Exception ex){Fail(ex);}
        }
        SyncParallax();
        foreach(var active in videos.Values.ToArray())
        {
            try
            {
                if(active.Assignment.NativeSceneApproved&&SceneBudget(active.Monitor)!=active.RenderOptions&&!pendingScenes.ContainsKey(active.Monitor.Id)&&!sceneFailures.ContainsKey(active.Monitor.Id))
                    OpenVideo(active.Entry,active.Assignment,active.Monitor);
                else ConfigureSurface(active.Surface,active.Assignment);
            }
            catch(Exception ex){Fail(ex);}
        }
        ConfigureMonitoring();Tick();
    }
    internal void Apply(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,string placement,double volume,IReadOnlyDictionary<string,JsonElement>? properties=null,double brightness=1,double blur=0,double speed=1)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!WallpaperLibraryService.Available(entry.Path))throw new FileNotFoundException(Localization.Text("Wallpaper file was not found."),entry.Path);
        if(selected.Count==0)throw new InvalidOperationException(Localization.Text("Choose a display first."));
        if(!WallpaperPlacement.Choices.Contains(placement))throw new ArgumentException("Invalid placement.");
        if(entry.Kind=="Unsupported")throw new InvalidOperationException(Localization.Text("This wallpaper format is not supported."));
        if(entry.Kind=="Engine"&&(WallpaperRenderOptions.Brightness(brightness)!=1||WallpaperRenderOptions.Blur(blur)!=0))throw new NotSupportedException(Localization.Text("Visual adjustments are available for images, videos, sites and scenes playing in MayBi."));
        if(entry.Kind!="Video"&&WallpaperRenderOptions.Speed(speed)!=1)throw new NotSupportedException(Localization.Text("Playback speed is available for videos."));
        if(entry.Kind=="Video"&&placement is "Tile" or "Span")throw new InvalidOperationException(Localization.Text("Video supports Fill, Fit, Stretch and Center."));
        if(entry.Kind=="Engine"&&!EngineReady)throw new InvalidOperationException(Localization.Text("Start the installed Wallpaper Engine first."));
        var currentMonitors=Monitors();if(selected.Any(m=>!currentMonitors.Any(x=>x.Id==m.Id)))throw new InvalidOperationException(Localization.Text("The selected display is no longer connected."));
        var available=entry.Kind is "Engine" or "Web"?ReadProperties(entry):Array.Empty<WallpaperProperty>();
        var valid=properties==null?new Dictionary<string,JsonElement>():WallpaperEngineClient.Validate(properties,available);
        int done=0;
        foreach(var monitor in selected)
        {
            var assignment=new WallpaperAssignment{Monitor=monitor.Id,EntryId=entry.Id,Placement=placement,Volume=double.IsFinite(volume)?Math.Clamp(volume,0,1):0,Brightness=WallpaperRenderOptions.Brightness(brightness),Blur=WallpaperRenderOptions.Blur(blur),Speed=WallpaperRenderOptions.Speed(speed),Properties=new(valid),NativeWebApproved=entry.Kind=="Web"};
            if(entry.Kind=="Web"&&properties==null&&FindPreferences(entry,new[]{monitor}) is {} previous)
                assignment.Properties=new(previous.Properties);
            try
            {
                ClosePendingScene(monitor.Id);recoveries.Remove(monitor.Id);SiteAnswered(monitor.Id);
                if(entry.Kind=="Image")
                {
                    desktop.ApplyImage(AdjustedImage(entry,assignment),monitor,placement);
                    if(ParallaxWanted(entry,assignment))OpenParallax(entry,assignment,monitor);else CloseVideo(monitor.Id);
                }
                else if(entry.Kind=="Engine"){engine.Open(EnginePath,entry.Path,monitor.Index);engine.ApplyProperties(EnginePath,monitor.Index,valid,available);}
                else if(ManagedWallpaper(entry))OpenVideo(entry,assignment,monitor);
                else throw new InvalidOperationException(Localization.Text("This wallpaper format is not supported."));
                if(!ManagedWallpaper(entry)&&entry.Kind!="Image")CloseVideo(monitor.Id);
                ClearSceneFailure(monitor.Id);
                SaveAssignment(assignment);settings.WallpaperEnabled=wallpaperWasEnabled=true;done++;
            }
            catch(Exception ex){log(ex);Status=done>0?"Applied to some displays. Check the remaining displays and try again.":ex.Message;Changed?.Invoke();throw;}
        }
        ConfigureMonitoring();Tick();Status=entry.Kind=="Engine"?"Wallpaper request sent to Wallpaper Engine.":entry.Kind=="Video"?"Video is loading. Windows codec support depends on the file.":entry.Kind=="Web"?"Web wallpaper is loading.":"Wallpaper applied.";Changed?.Invoke();
    }
    internal void ApplyNativeScene(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,string placement,string executable,string assets,double volume=0,double brightness=1,double blur=0,IReadOnlyDictionary<string,JsonElement>? properties=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(entry.Kind!="Engine"||WallpaperLibraryService.PackagePath(entry).Length==0)throw new InvalidOperationException(Localization.Text("Choose a scene package first."));
        string resolvedExecutable=ResolveSceneHost(executable),resolvedAssets=ResolveSceneAssets(assets);
        if(resolvedExecutable.Length==0)throw new FileNotFoundException(Localization.Text("Choose MayBi.SceneHost.exe first."),executable);
        if(resolvedAssets.Length>0&&!Directory.Exists(resolvedAssets))throw new DirectoryNotFoundException(Localization.Text("The scene assets folder was not found."));
        if(selected.Count==0)throw new InvalidOperationException(Localization.Text("Choose a display first."));
        if(placement is not ("Fill" or "Fit" or "Stretch" or "Center"))throw new ArgumentException(Localization.Text("Scene playback supports Fill, Fit, Stretch and Center."));
        if(selected.Any(m=>!Monitors().Any(x=>x.Id==m.Id)))throw new InvalidOperationException(Localization.Text("The selected display is no longer connected."));
        var valid=WallpaperEngineClient.Validate(properties??new Dictionary<string,JsonElement>(),ReadProperties(entry));
        // This separate action is the person's explicit choice of the local renderer.
        // Existing Engine assignments and the regular Apply action keep using WE.
        var sceneSettings=new SceneSettings(executable,assets,++nextSceneRequest);
        foreach(var monitor in selected)
        {
            var assignment=new WallpaperAssignment{Monitor=monitor.Id,EntryId=entry.Id,Placement=placement,Volume=double.IsFinite(volume)?Math.Clamp(volume,0,1):0,Brightness=WallpaperRenderOptions.Brightness(brightness),Blur=WallpaperRenderOptions.Blur(blur),Properties=new(valid),NativeSceneApproved=true};
            OpenVideo(entry,assignment,monitor,resolvedExecutable,resolvedAssets,sceneSettings);
        }
        Status=SceneStatus(entry,selected)??"Scene is loading in MayBi.";Tick();Changed?.Invoke();
    }
    private WallpaperRenderOptions SceneBudget(WallpaperMonitor monitor)=>
        WallpaperRenderOptions.Create(settings.WallpaperQuality,settings.WallpaperFps,monitor.Bounds.Width,monitor.Bounds.Height,settings.WallpaperSceneResolution);
    private void ReopenPendingScene(PendingScene scene,WallpaperMonitor monitor)=>
        OpenVideo(scene.Video.Entry,scene.Video.Assignment,monitor,scene.Executable,scene.Assets,scene.Settings,scene.Recovery);
    private void OpenVideo(WallpaperEntry entry,WallpaperAssignment assignment,WallpaperMonitor monitor,string? sceneExecutable=null,string? sceneAssets=null,SceneSettings? sceneSettings=null,bool recovery=false)
    {
        ClosePendingScene(monitor.Id);
        if(!recovery){recoveries.Remove(monitor.Id);SiteAnswered(monitor.Id);}
        IVideoWallpaper? surface=null;
        void Failed(Exception ex)
        {
            timer.Dispatcher.BeginInvoke(()=>
            {
                if(disposed)return;
                // A pending scene has its own bounded retry policy before the first frame.
                bool retry;
                if(pendingScenes.TryGetValue(monitor.Id,out var pending)&&pending.Video.Surface==surface)
                {
                    SceneStopped(pending,ex);UpdatePlaybackStatus();WriteRuntimeStatus();return;
                }
                else if(videos.TryGetValue(monitor.Id,out var active)&&active.Surface==surface){retry=active.Surface.IsOpened;CloseVideo(monitor.Id);}
                else return;
                if(ex is WallpaperLinkException{Temporary:true}&&WaitForSite(entry,monitor,ex))return;
                Fail(ex);
                if(retry&&ScheduleRecovery(entry.Id,monitor.Id)){Status=RestoringStatus;Changed?.Invoke();}
                ConfigureMonitoring();UpdatePlaybackStatus();WriteRuntimeStatus();
            });
        }
        if(entry.Kind=="Engine"&&assignment.NativeSceneApproved)
        {
            string package=WallpaperLibraryService.PackagePath(entry);
            if(package.Length==0)throw new InvalidDataException(Localization.Text("Choose a scene package first."));
            var renderOptions=SceneBudget(monitor);
            string executable=ResolveSceneHost(sceneExecutable),assets=sceneAssets??ResolveSceneAssets();
            if(executable.Length==0)throw new FileNotFoundException(Localization.Text("Choose MayBi.SceneHost.exe first."));
            if(assets.Length>0&&!Directory.Exists(assets))throw new DirectoryNotFoundException(Localization.Text("The scene assets folder was not found."));
            if(sceneFailures.TryGetValue(monitor.Id,out var failure))
            {
                if(failure.Entry.Id!=entry.Id||!failure.Executable.Equals(executable,StringComparison.OrdinalIgnoreCase)||
                    failure.Version!=File.GetLastWriteTimeUtc(executable))ClearSceneFailure(monitor.Id);
                else if(failure.Attempts>=3){Status=failure.Message;return;}
                else failure.RetryAt=null;
            }
            try
            {
                surface=desktop.CreateScene(executable,package,assets,monitor,assignment.Placement,Failed,renderOptions,assignment.Properties);
                ConfigureSurface(surface,assignment);
            }
            catch(Exception ex)
            {
                surface?.Dispose();
                SceneFailed(entry,assignment,monitor,executable,assets,sceneSettings,ex);
                return;
            }
            var video=new ActiveVideo(entry,assignment,monitor,surface){RenderOptions=renderOptions};
            pendingScenes.Add(monitor.Id,new(video,executable,assets,sceneSettings,recovery));
            ConfigureMonitoring();
            return;
        }
        else if(WallpaperLink.IsLink(entry))
            surface=desktop.CreateLink(WallpaperLink.Parse(entry.Path),WebData(entry.Path,monitor.Id),monitor,assignment.Placement,Loudness(assignment),Failed);
        else if(entry.Kind=="Web")
        {
            string file=WallpaperLibraryService.WebEntryFile(entry.Path);
            if(file.Length==0)throw new InvalidDataException(Localization.Text("The web wallpaper entry file is missing or invalid."));
            string directory=Path.GetDirectoryName(Path.GetFullPath(entry.Path))!;
            string relativeFile=Path.GetRelativePath(directory,file).Replace('\\','/');
            surface=desktop.CreateWeb(directory,relativeFile,WebData(directory.ToUpperInvariant(),monitor.Id),monitor,Loudness(assignment),
                WebProperties(ReadProperties(entry),assignment.Properties),Failed);
        }
        else if(entry.Kind=="Image")surface=desktop.CreateParallax(AdjustedImage(entry,assignment),monitor,assignment.Placement,ParallaxOptions.From(settings),Failed);
        else surface=desktop.CreateVideo(entry.Path,monitor,assignment.Placement,Loudness(assignment),Failed);
        try{ConfigureSurface(surface,assignment);}catch{surface.Dispose();throw;}
        Retire(monitor.Id,surface);videos[monitor.Id]=new(entry,assignment,monitor,surface){ProgressAt=Clock()};UpdateLockFeed();
    }
    // The browser's own folder, one for each page and display.
    private string WebData(string page,string monitor)=>Path.Combine(CacheRoot,"web-wallpaper-runtime",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(page+"\n"+monitor))));
    // Keeps the outgoing surface frozen and silent under its replacement until the replacement has a
    // picture (or gives up), instead of tearing it down first and flashing the bare desktop.
    private void Retire(string monitor,IVideoWallpaper replacement)
    {
        if(!videos.Remove(monitor,out var old))return;
        if(!old.Surface.Alive||replacement.IsOpened){old.Surface.Dispose();return;}
        try
        {
            if(old.Surface is DesktopSceneWallpaper scene)scene.FrameTap=null;
            old.Surface.SetPaused(true);old.Surface.Configure(old.Assignment.Placement,0);
        }
        catch(Exception ex){log(ex);old.Surface.Dispose();return;}
        retiring.Add(new(old.Surface,replacement,Clock()+HandoffLimit));
        ConfigureMonitoring();
    }
    private void ReleaseRetired(bool all=false)
    {
        var now=Clock();
        for(int i=retiring.Count-1;i>=0;i--)
        {
            var item=retiring[i];
            if(!all&&!item.Replacement.IsOpened&&item.Replacement.Alive&&now<item.Deadline)continue;
            retiring.RemoveAt(i);
            try{item.Surface.Dispose();}catch(Exception ex){log(ex);}
        }
    }
    internal const string RestoringStatus="The live wallpaper stopped. MayBi is bringing it back.";
    internal const string RestoredStatus="The live wallpaper is back.";
    private void ClearSceneFailure(string monitor)
    {
        if(sceneFailures.Remove(monitor,out var failure))failure.Cover?.Dispose();
    }
    private void SceneStopped(PendingScene scene,Exception error)
    {
        var video=scene.Video;
        if(!pendingScenes.TryGetValue(video.Monitor.Id,out var current)||current!=scene)return;
        ClosePendingScene(video.Monitor.Id);
        SceneFailed(video.Entry,video.Assignment,video.Monitor,scene.Executable,scene.Assets,scene.Settings,error);
    }
    private void SceneFailed(WallpaperEntry entry,WallpaperAssignment assignment,WallpaperMonitor monitor,
        string executable,string assets,SceneSettings? changes,Exception error)
    {
        string id=monitor.Id;
        if(!sceneFailures.TryGetValue(id,out var failure))
        {
            string reason=SceneReason(error);
            IDisposable? cover=null;
            if(WallpaperLibraryService.HasCover(entry))
            {
                try{cover=desktop.ShowCover(entry.PreviewPath,monitor,assignment.Placement);}
                catch(Exception coverError){error=new AggregateException(error.Message,error,coverError);}
            }
            bool previous=videos.TryGetValue(id,out var active)&&active.Surface.Alive&&active.Surface.IsOpened;
            if(previous)active!.Surface.SetPaused(true);
            string format=cover!=null?"This scene is not supported by the renderer: {0}. Showing the cover.":
                previous?"This scene is not supported by the renderer: {0}. Showing the previous frame.":
                "This scene is not supported by the renderer: {0}. Showing the Windows background.";
            string message=Localization.Format(format,reason);
            failure=new(entry,assignment,executable,File.GetLastWriteTimeUtc(executable),assets,changes,message,cover);
            if(!sceneFailures.Values.Any(f=>f.Entry.Id==entry.Id&&f.Executable==executable&&f.Version==failure.Version))
                log(new InvalidDataException(entry.Name+": "+message,error));
        }
        else failure=failure with{Assignment=assignment,Assets=assets,Settings=changes};
        sceneFailures[id]=failure;
        failure.Attempts++;
        failure.RetryAt=failure.Attempts<3?Clock()+RecoveryDelays[failure.Attempts-1]:null;
        Status=failure.Message;ConfigureMonitoring();Changed?.Invoke();
    }
    private static string SceneReason(Exception error)
    {
        string reason=error.Message;
        if(error.InnerException is InvalidDataException details)
        {
            var lines=details.Message.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
            reason=lines.FirstOrDefault(line=>line.Contains("glslang(",StringComparison.OrdinalIgnoreCase))??
                lines.LastOrDefault(line=>line.Contains("error",StringComparison.OrdinalIgnoreCase))??lines.LastOrDefault()??reason;
            int prefix=reason.IndexOf("] ",StringComparison.Ordinal);
            if(reason.StartsWith('[')&&prefix>=0)reason=reason[(prefix+2)..];
        }
        return reason.Length>200?reason[..200]+"…":reason.TrimEnd('.');
    }
    private void RetryScenes()
    {
        if(systemSuspended||sessionDisconnected||sceneFailures.Count==0)return;
        var now=Clock();
        foreach(var (id,failure) in sceneFailures.Where(p=>p.Value.RetryAt<=now).ToArray())
        {
            failure.RetryAt=null;
            var monitor=Monitors().FirstOrDefault(m=>m.Id==id);
            if(monitor==null||pendingScenes.ContainsKey(id))continue;
            try{OpenVideo(failure.Entry,failure.Assignment,monitor,failure.Executable,failure.Assets,failure.Settings);}
            catch(Exception ex){SceneFailed(failure.Entry,failure.Assignment,monitor,failure.Executable,failure.Assets,failure.Settings,ex);}
        }
    }
    // Returns false once this display used up its recoveries for the last ten minutes, or the
    // wallpaper is no longer the saved choice for the display.
    private bool ScheduleRecovery(string entryId,string monitor)
    {
        if(disposed||!settings.WallpaperEnabled)return false;
        var saved=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor.Equals(monitor,StringComparison.OrdinalIgnoreCase)&&a.EntryId==entryId);
        var entry=settings.WallpaperLibrary.FirstOrDefault(e=>e.Id==entryId);
        if(saved==null||entry==null||!ManagedWallpaper(entry,saved)&&!ParallaxWanted(entry,saved)||entry.Kind=="Web"&&!saved.NativeWebApproved)return false;
        var now=Clock();
        if(!recoveryHistory.TryGetValue(monitor,out var history))recoveryHistory[monitor]=history=new();
        history.RemoveAll(time=>now-time>=RecoveryWindow||time>now);
        if(history.Count>=RecoveryDelays.Length)return false;
        history.Add(now);
        recoveries[monitor]=new(entry,saved,now+RecoveryDelays[history.Count-1]);
        ConfigureMonitoring();
        return true;
    }
    // Without the internet a linked site shows its picture and is tried again for as long as it stays chosen.
    private bool WaitForSite(WallpaperEntry entry,WallpaperMonitor monitor,Exception error)
    {
        var saved=settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor.Equals(monitor.Id,StringComparison.OrdinalIgnoreCase)&&a.EntryId==entry.Id);
        if(saved==null||!settings.WallpaperEnabled)return false;
        var (attempts,cover,_)=waitingSites.GetValueOrDefault(monitor.Id);
        if(attempts==0){log(error);cover=SitePicture(entry,saved,monitor);}
        waitingSites[monitor.Id]=(attempts+1,cover,monitor);
        recoveries[monitor.Id]=new(entry,saved,Clock()+SiteDelays[Math.Min(attempts,SiteDelays.Length-1)]);
        Status=WaitingSiteStatus;ConfigureMonitoring();UpdatePlaybackStatus();WriteRuntimeStatus();Changed?.Invoke();
        return true;
    }
    private IDisposable? SitePicture(WallpaperEntry entry,WallpaperAssignment assignment,WallpaperMonitor monitor)
    {
        if(!WallpaperLibraryService.HasCover(entry))return null;
        try{return desktop.ShowCover(entry.PreviewPath,monitor,assignment.Placement);}catch(Exception ex){log(ex);return null;}
    }
    private void SiteAnswered(string monitor){if(waitingSites.Remove(monitor,out var site))site.Cover?.Dispose();}
    private void RunRecoveries()
    {
        // Explorer and the display driver are not back yet while Windows sleeps or the session is away.
        if(recoveries.Count==0||systemSuspended||sessionDisconnected)return;
        var now=Clock();
        var due=recoveries.Where(pair=>pair.Value.Due<=now).ToArray();
        if(due.Length==0)return;
        monitors=null;
        foreach(var (id,recovery) in due)
        {
            recoveries.Remove(id);
            if(videos.ContainsKey(id)||pendingScenes.ContainsKey(id)||!settings.WallpaperEnabled)continue;
            var monitor=Monitors().FirstOrDefault(m=>m.Id.Equals(id,StringComparison.OrdinalIgnoreCase));
            if(monitor==null){SiteAnswered(id);away.Add(id);CheckDisplaysSoon();continue;}
            if(!WallpaperLibraryService.Available(recovery.Entry.Path))continue;
            // No browser is started just to find out that there is still no network.
            if(waitingSites.ContainsKey(id)&&!desktop.Online()){recoveries[id]=recovery with{Due=now+RecoveryDelays[1]};continue;}
            try{OpenVideo(recovery.Entry,recovery.Assignment,monitor,recovery:true);if(recovery.Entry.Kind!="Image"&&!sceneFailures.ContainsKey(id)&&!waitingSites.ContainsKey(id)){Status=RestoringStatus;Changed?.Invoke();}}
            catch(Exception ex)
            {
                log(ex);
                if(!ScheduleRecovery(recovery.Entry.Id,id)){Status=ex.Message;Changed?.Invoke();}
            }
        }
    }
    // An ordinary video whose clock stopped while it should be playing (a display driver reset or
    // sleep can leave Windows' decoder frozen on one frame) is reopened under its frozen picture.
    private bool Stalled(ActiveVideo video,DateTime now)
    {
        if(video.Entry.Kind!="Video"||video.PauseReason.Length>0||!video.Surface.IsOpened){video.LastPosition=double.NaN;video.ProgressAt=now;return false;}
        var snapshot=video.Surface.Snapshot;
        if(snapshot.DurationSeconds is not >1){video.ProgressAt=now;return false;}
        if(double.IsNaN(video.LastPosition)||snapshot.PositionSeconds!=video.LastPosition){video.LastPosition=snapshot.PositionSeconds;video.ProgressAt=now;return false;}
        return now-video.ProgressAt>=StallLimit;
    }
    // The wallpaper's own volume, the common volume of all wallpapers, and room for other sound.
    private double Loudness(WallpaperAssignment assignment)=>assignment.Volume*settings.WallpaperVolume/100d*audioPolicy.Factor;
    private void MakeRoomForOtherSound()
    {
        string mode=settings.WallpaperOtherAudio;
        // Other programs are listened to only while a wallpaper that makes sound is playing.
        bool audible=mode!="Keep"&&settings.WallpaperVolume>0&&videos.Values.Any(video=>video.Assignment.Volume>0&&video.PauseReason.Length==0&&video.Surface.IsOpened);
        if(!audioPolicy.Update(mode,audible?desktop.OtherAudio():null,audible,Clock()))return;
        foreach(var video in videos.Values)video.Surface.Configure(video.Assignment.Placement,Loudness(video.Assignment));
    }
    private void ConfigureSurface(IVideoWallpaper surface,WallpaperAssignment assignment)
    {
        surface.Configure(assignment.Placement,Loudness(assignment));
        surface.ConfigureAppearance(assignment.Brightness,assignment.Blur,assignment.Speed);
        surface.ConfigureParallax(ParallaxOptions.From(settings));
        if(surface is ISceneWallpaperSurface scene){scene.React(Reactions());scene.SetSong(song);}
    }
    // Under the lock screen and during a game a scene that still plays hears and sees nothing.
    private SceneReactions Reactions()=>new(settings.WallpaperSceneMouse,settings.WallpaperSceneMusic,locked||GameScreen()!=null);
    private SceneSong? song;
    internal void SetSong(SceneSong? value)
    {
        if(song==value)return;song=value;
        foreach(var surface in SceneSurfaces())surface.SetSong(value);
    }
    private IEnumerable<ISceneWallpaperSurface> SceneSurfaces()=>videos.Values.Concat(pendingScenes.Values.Select(scene=>scene.Video))
        .Where(video=>video.Assignment.NativeSceneApproved).Select(video=>video.Surface).OfType<ISceneWallpaperSurface>();
    internal void TogglePause(WallpaperEntry? entry=null)
    {
        if(entry?.Kind=="Engine"&&!settings.WallpaperAssignments.Any(a=>a.EntryId==entry.Id&&a.NativeSceneApproved)&&!pendingScenes.Values.Any(scene=>scene.Video.Entry.Id==entry.Id)&&!sceneFailures.Values.Any(f=>f.Entry.Id==entry.Id)){engine.Pause(EnginePath,!enginePaused);enginePaused=!enginePaused;Status=enginePaused?"All Wallpaper Engine wallpapers paused.":"All Wallpaper Engine wallpapers resumed.";}
        else{manualPause=!manualPause;Tick();Status=manualPause?"MayBi video wallpapers paused.":"MayBi video wallpapers resumed.";}
        Changed?.Invoke();
    }
    internal void ApplySelectedProperties(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,IReadOnlyDictionary<string,JsonElement> values)
    {
        var native=selected.Select(m=>settings.WallpaperAssignments.FirstOrDefault(a=>a.Monitor==m.Id&&a.EntryId==entry.Id&&a.NativeSceneApproved)).ToArray();
        if(native.Any(a=>a!=null))
        {
            if(native.Any(a=>a==null))throw new InvalidOperationException(Localization.Text("Apply this scene to the selected display first."));
            var author=ReadProperties(entry);
            var validated=WallpaperEngineClient.Validate(values,author);
            bool reopened=false;
            foreach(var monitor in selected)
            {
                var previous=native.First(a=>a!.Monitor==monitor.Id)!;
                var replacement=CopyPreferences(previous);replacement.NativeSceneApproved=true;replacement.Properties=new(validated);
                if(UpdateLiveScene(entry,previous,replacement,monitor,author))continue;
                OpenVideo(entry,replacement,monitor,sceneSettings:new SceneSettings());reopened=true;
            }
            Status=SceneStatus(entry,selected)??(reopened?"Scene is loading in MayBi.":"Wallpaper applied.");Tick();Changed?.Invoke();return;
        }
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
            assignment.Properties=new(valid);Remember(assignment);
        }
        Status=web?"Web wallpaper settings applied.":"Wallpaper property request sent to Wallpaper Engine.";Changed?.Invoke();
    }
    // Hands the changed properties to a scene that is already playing, so it neither restarts its
    // animation nor shows a still. A paused or not yet started scene is reopened as before.
    private bool UpdateLiveScene(WallpaperEntry entry,WallpaperAssignment previous,WallpaperAssignment replacement,
        WallpaperMonitor monitor,IReadOnlyList<WallpaperProperty> author)
    {
        if(pendingScenes.ContainsKey(monitor.Id)||sceneFailures.ContainsKey(monitor.Id)||!settings.WallpaperEnabled||
            !videos.TryGetValue(monitor.Id,out var active)||active.Entry.Id!=entry.Id||active.PauseReason.Length>0||
            !active.Surface.Alive||active.Surface is not ISceneWallpaperSurface surface)return false;
        // A property that went back to the author's value has to be sent too.
        var changed=new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        foreach(var property in author)
        {
            var before=previous.Properties.TryGetValue(property.Key,out var old)?old:property.Value;
            var after=replacement.Properties.TryGetValue(property.Key,out var next)?next:property.Value;
            if(before.GetRawText()!=after.GetRawText())changed[property.Key]=after.Clone();
        }
        if(changed.Count>0&&!surface.TryUpdateProperties(changed,()=>ReloadScene(monitor.Id,surface)))return false;
        videos[monitor.Id]=active with{Assignment=replacement};
        SaveAssignment(replacement);UpdateLockFeed();
        return true;
    }
    private void ReloadScene(string monitor,IVideoWallpaper surface)
    {
        if(disposed||!videos.TryGetValue(monitor,out var active)||active.Surface!=surface)return;
        try{OpenVideo(active.Entry,active.Assignment,active.Monitor);Status="Scene is loading in MayBi.";Tick();Changed?.Invoke();}
        catch(Exception ex){Fail(ex);}
    }
    // Changes only the given values of one wallpaper, at once and without restarting it. On a display where it is
    // not playing they are kept for its next time. Photos are drawn by Windows and go through Apply.
    internal void Adjust(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected,double? brightness=null,double? blur=null,double? volume=null,double? speed=null)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!SupportsAppearance(entry,selected)||entry.Kind=="Image")throw new NotSupportedException(Localization.Text("Visual adjustments are available for images, videos, sites and scenes playing in MayBi."));
        void Change(WallpaperAssignment look)
        {
            if(brightness is {} light)look.Brightness=WallpaperRenderOptions.Brightness(light);
            if(blur is {} radius)look.Blur=WallpaperRenderOptions.Blur(radius);
            if(volume is {} sound)look.Volume=double.IsFinite(sound)?Math.Clamp(sound,0,1):0;
            if(speed is {} rate&&entry.Kind=="Video")look.Speed=WallpaperRenderOptions.Speed(rate);
        }
        foreach(var monitor in selected)
        {
            var saved=settings.WallpaperAssignments.FirstOrDefault(a=>a.EntryId==entry.Id&&a.Monitor.Equals(monitor.Id,StringComparison.OrdinalIgnoreCase))
                ??FindPreferences(entry,[monitor])??new(){Monitor=monitor.Id,EntryId=entry.Id};
            Change(saved);Remember(saved);
            foreach(var video in new[]{videos.GetValueOrDefault(monitor.Id),pendingScenes.GetValueOrDefault(monitor.Id)?.Video})
            {
                if(video?.Entry.Id!=entry.Id)continue;
                Change(video.Assignment);ConfigureSurface(video.Surface,video.Assignment);
            }
        }
        UpdateLockFeed();
    }
    internal IReadOnlyList<RecentWallpaper> Recent()=>WallpaperRecentPolicy.List(settings);
    // The wallpapers on the screens stay in the strip: they are there now.
    internal void ClearRecent(){settings.WallpaperRecent.Clear();Changed?.Invoke();}
    // Puts a wallpaper back the way it was last on each of these displays.
    internal void PutBack(WallpaperEntry entry,IReadOnlyList<WallpaperMonitor> selected)
    {
        var available=ReadProperties(entry);
        foreach(var monitor in selected)
        {
            var own=FindPreferences(entry,[monitor])??new();
            var properties=own.Properties.Where(pair=>available.Any(p=>p.Key==pair.Key)).ToDictionary(pair=>pair.Key,pair=>pair.Value);
            if(SceneReady(entry))
                ApplyNativeScene(entry,[monitor],own.Placement is "Tile" or "Span"?"Fill":own.Placement,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,own.Volume,own.Brightness,own.Blur,properties);
            else Apply(entry,[monitor],own.Placement,own.Volume,properties,entry.Kind=="Engine"?1:own.Brightness,entry.Kind=="Engine"?0:own.Blur,own.Speed);
        }
    }
    private string LinkPictures=>Path.Combine(CacheRoot,"Wallpapers","Links");
    // Opens the address out of sight and answers with a picture of how it will look. Nothing is added yet.
    internal async System.Threading.Tasks.Task<WallpaperLinkPreview> PreviewLink(string address,System.Threading.CancellationToken cancellation=default)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var link=WallpaperLink.Parse(address);
        WallpaperLinkPreview.Clean(LinkPictures,settings);
        var screen=Monitors().OrderByDescending(m=>m.Primary).FirstOrDefault()?.Bounds.Size??new(1920,1080);
        return await WallpaperLinkPreview.OpenAsync(link,LinkPictures,WebData("preview",""),screen,cancellation);
    }
    // Adds the previewed link to the library, or renews the picture of the same address.
    internal WallpaperEntry AddLink(WallpaperLinkPreview preview)
    {
        string address=WallpaperLink.Parse(preview.Address).AbsoluteUri;
        if(settings.WallpaperLibrary.FirstOrDefault(e=>e.Path.Equals(address,StringComparison.OrdinalIgnoreCase)) is {} known){known.PreviewPath=preview.PicturePath;return known;}
        if(settings.WallpaperLibrary.Count>=1000)throw new InvalidOperationException(Localization.Text("The library can contain up to 1000 wallpapers."));
        var entry=new WallpaperEntry{Path=address,Kind="Web",Name=preview.Title,PreviewPath=preview.PicturePath,AddedAt=DateTime.UtcNow};
        settings.WallpaperLibrary.Add(entry);return entry;
    }
    internal static IReadOnlyList<WallpaperProperty> ReadProperties(WallpaperEntry entry)=>
        !WallpaperLink.IsLink(entry)&&Path.GetExtension(entry.Path).Equals(".json",StringComparison.OrdinalIgnoreCase)?WallpaperEngineClient.ReadProperties(entry.Path):Array.Empty<WallpaperProperty>();
    private Dictionary<string,JsonElement> WebProperties(IReadOnlyList<WallpaperProperty> available,IReadOnlyDictionary<string,JsonElement> values)
    {
        var overrides=WallpaperEngineClient.Validate(values.Where(x=>available.Any(p=>p.Key==x.Key)).ToDictionary(x=>x.Key,x=>x.Value),available);
        var result=available.ToDictionary(p=>p.Key,p=>overrides.TryGetValue(p.Key,out var value)?value:p.Value);
        // "Colors from music" lends the song's color to the wallpaper's own scheme color.
        // The saved choice is never changed, so turning it off restores the wallpaper.
        if(trackScheme is {} song&&result.ContainsKey(TrackSchemeKey))result[TrackSchemeKey]=JsonSerializer.SerializeToElement(TrackColorPolicy.SchemeColor(song));
        return result;
    }
    private const string TrackSchemeKey="schemecolor";
    private System.Windows.Media.Color? trackScheme;
    internal void SetTrackScheme(System.Windows.Media.Color? color)
    {
        if(trackScheme==color)return;
        trackScheme=color;
        foreach(var video in videos.Values.ToArray())
        {
            if(video.Entry.Kind!="Web"||video.Surface is not IWebWallpaperSurface surface||!surface.Alive)continue;
            try
            {
                var available=ReadProperties(video.Entry);
                if(available.Any(p=>p.Key==TrackSchemeKey))surface.SetProperties(WebProperties(available,video.Assignment.Properties));
            }
            catch(Exception ex){log(ex);}
        }
    }
    internal void Stop()
    {
        settings.WallpaperEnabled=wallpaperWasEnabled=false;manualPause=false;CloseVideos();Status="MayBi video wallpapers stopped. The Windows background is visible again.";Changed?.Invoke();
    }
    internal void Remove(WallpaperEntry entry)
    {
        foreach(var id in sceneFailures.Where(p=>p.Value.Entry.Id==entry.Id).Select(p=>p.Key).ToArray())ClearSceneFailure(id);
        foreach(var monitor in pendingScenes.Values.Where(scene=>scene.Video.Entry.Id==entry.Id).Select(scene=>scene.Video.Monitor.Id).ToArray())ClosePendingScene(monitor);
        foreach(var monitor in videos.Where(v=>v.Value.Entry.Id==entry.Id).Select(x=>x.Key).ToArray())CloseVideo(monitor);
        foreach(var monitor in recoveries.Where(pair=>pair.Value.Entry.Id==entry.Id).Select(pair=>pair.Key).ToArray()){recoveries.Remove(monitor);SiteAnswered(monitor);}
        settings.WallpaperAssignments.RemoveAll(a=>a.EntryId==entry.Id);
        settings.WallpaperProfiles.RemoveAll(a=>a.EntryId==entry.Id);
        settings.WallpaperLockProfiles.RemoveAll(a=>a.EntryId==entry.Id);
        settings.WallpaperRecent.RemoveAll(item=>item.EntryId==entry.Id);
        settings.WallpaperLibrary.RemoveAll(e=>e.Id==entry.Id);away.RemoveWhere(id=>!settings.WallpaperAssignments.Any(a=>a.Monitor.Equals(id,StringComparison.OrdinalIgnoreCase)));ConfigureMonitoring();Status="Removed from the library. Original files were kept.";Changed?.Invoke();
    }
    internal void RefreshDisplays()
    {
        SyncDisplays();ConfigureMonitoring();Tick();Changed?.Invoke();
    }
    private void SyncDisplays()
    {
        monitors=null;var current=Monitors();
        foreach(var id in sceneFailures.Keys.Where(id=>!current.Any(m=>m.Id==id)).ToArray())ClearSceneFailure(id);
        var alreadyPending=pendingScenes.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var pending in pendingScenes.Values.ToArray())
        {
            var monitor=pending.Video.Monitor;
            var replacement=current.FirstOrDefault(x=>x.Id==monitor.Id);
            if(replacement==null){ClosePendingScene(monitor.Id);continue;}
            if(replacement==monitor)continue;
            try{ReopenPendingScene(pending,replacement);}catch(Exception ex){Fail(ex);}
        }
        foreach(var pair in videos.ToArray())
        {
            var replacement=current.FirstOrDefault(x=>x.Id==pair.Key);
            if(replacement==null){CloseVideo(pair.Key);continue;}
            if(replacement==pair.Value.Monitor||alreadyPending.Contains(pair.Key)||sceneFailures.ContainsKey(pair.Key))continue;
            try{OpenVideo(pair.Value.Entry,pair.Value.Assignment,replacement);}catch(Exception ex){Fail(ex);}
        }
        foreach(var (id,site) in waitingSites.ToArray())
        {
            var replacement=current.FirstOrDefault(m=>m.Id==id);
            if(replacement==null)SiteAnswered(id);
            else if(replacement!=site.Monitor&&recoveries.TryGetValue(id,out var waiting))
            {
                // The display changed its size or place, and the picture has to follow.
                site.Cover?.Dispose();waitingSites[id]=(site.Attempts,SitePicture(waiting.Entry,waiting.Assignment,replacement),replacement);
            }
        }
        OpenReturned(current);
    }
    internal void Tick()
    {
        if(disposed||!NeedsTick)return;
        try
        {
            ReleaseRetired();
            CheckDisplays();
            RetryScenes();
            RunRecoveries();
            bool battery=settings.WallpaperPauseBattery&&desktop.OnBattery;
            // While MayBi's lock screen mod asks for frames, the wallpaper keeps playing under the lock.
            bool lockDemand=lockFeed?.Demanded==true;
            bool pauseForLock=locked&&settings.WallpaperPauseLocked&&!lockDemand;
            bool disconnected=sessionDisconnected;
            bool suspended=manualPause||pauseForLock||battery||systemSuspended||disconnected;
            bool busy=busyPolicy.Update(settings.WallpaperPauseBusy>0?desktop.Load():null,settings.WallpaperPauseBusy,Clock());
            var pending=pendingScenes.Values.ToArray();
            var watched=pending.Select(scene=>scene.Video.Monitor).Concat(videos.Values.Select(video=>video.Monitor))
                .DistinctBy(monitor=>monitor.Id,StringComparer.OrdinalIgnoreCase).ToArray();
            // Under the lock screen the desktop is not visible anyway; windows behind it must not pause the frames the lock asks for.
            bool coverageOn=!suspended&&!presentationHold&&!lockDemand;
            var covered=Coverage(watched,coverageOn&&settings.WallpaperPauseFullscreen,coverageOn&&settings.WallpaperPauseMaximized);
            var shared=covered.Values.FirstOrDefault(x=>x.Covered);
            var game=coverageOn&&settings.WallpaperPauseGames?GameScreen():null;
            bool promotedScene=false;
            void PauseForPolicy(ActiveVideo video,bool loading=false)
            {
                var covering=settings.WallpaperPausePerMonitor?covered[video.Monitor.Id]:shared;
                bool gameHere=game is {} screen&&(!settings.WallpaperPausePerMonitor||screen.IsEmpty||screen==video.Monitor.Bounds);
                bool parallaxBattery=video.Entry.Kind=="Image"&&settings.WallpaperParallaxPauseBattery&&desktop.OnBattery;
                video.PauseReason=manualPause?"Manual":systemSuspended?"SystemSuspended":disconnected?"SessionDisconnected":pauseForLock?"SessionLocked":battery||parallaxBattery?"Battery":video.Entry.Kind=="Image"&&settings.ReduceMotion?"ReduceMotion":covering?.Covered==true?covering.Reason:gameHere?"Game":busy&&!loading&&!lockDemand?"Busy":"";
                video.CoveringProcessId=covering?.Covered==true?covering.ProcessId:0;
                if(!loading&&sceneFailures.ContainsKey(video.Monitor.Id))video.PauseReason="SceneFallback";
                video.Surface.SetPaused(video.PauseReason.Length>0);
            }
            var now=Clock();
            foreach(var active in videos.Values.ToArray())
            {
                if(!videos.TryGetValue(active.Monitor.Id,out var current)||!ReferenceEquals(current,active))continue;
                if(!active.Surface.Alive)
                {
                    // Explorer restarted (its desktop windows went with it) or the renderer stopped.
                    CloseVideo(active.Monitor.Id);
                    if(sceneFailures.ContainsKey(active.Monitor.Id))continue;
                    // Parallax comes back quietly over the still picture, which stays on the desktop.
                    if(active.Entry.Kind=="Image"){ScheduleRecovery(active.Entry.Id,active.Monitor.Id);continue;}
                    Status=ScheduleRecovery(active.Entry.Id,active.Monitor.Id)?RestoringStatus:"Explorer restarted. Press Apply to resume this video.";
                    Changed?.Invoke();continue;
                }
                PauseForPolicy(active);
                if(active.Surface.IsOpened)SiteAnswered(active.Monitor.Id);
                if(Stalled(active,now))
                {
                    log(new TimeoutException("A video wallpaper stopped advancing for "+StallLimit.TotalSeconds+" seconds and is reopened."));
                    if(!ScheduleRecovery(active.Entry.Id,active.Monitor.Id)){active.ProgressAt=now;continue;}
                    recoveries.Remove(active.Monitor.Id);
                    try{OpenVideo(active.Entry,active.Assignment,active.Monitor,recovery:true);}
                    catch(Exception ex){CloseVideo(active.Monitor.Id);Fail(ex);}
                }
            }
            foreach(var scene in pending)
            {
                var candidate=scene.Video;
                string monitor=candidate.Monitor.Id;
                if(!candidate.Surface.Alive)
                {
                    SceneStopped(scene,candidate.Surface.Failure??new IOException(Localization.Text("The MayBi scene renderer stopped before sending a complete frame.")));
                    continue;
                }
                PauseForPolicy(candidate,loading:true);
                if(!candidate.Surface.IsOpened)continue;
                try{Promote(scene);promotedScene=true;}
                catch(Exception ex){ClosePendingScene(monitor);Fail(ex);}
            }
            var reactions=Reactions();foreach(var surface in SceneSurfaces())surface.React(reactions);
            MakeRoomForOtherSound();
            UpdatePlaybackStatus(promotedScene);WriteRuntimeStatus();
            ConfigureMonitoring();
        }catch(Exception ex){Fail(ex);}
    }
    private void Promote(PendingScene scene)
    {
        var candidate=scene.Video;
        if(scene.Settings is {} changes)
        {
            var previousAssignments=settings.WallpaperAssignments;
            var previousProfiles=settings.WallpaperProfiles;
            var previousRecent=settings.WallpaperRecent;
            string previousHost=settings.WallpaperSceneHostPath,previousAssets=settings.WallpaperSceneAssetsPath;
            bool previousEnabled=settings.WallpaperEnabled;
            bool updateHost=changes.HostPath!=null&&changes.Request>=lastAppliedSceneRequest;
            try
            {
                settings.WallpaperAssignments=[..previousAssignments];
                settings.WallpaperProfiles=[..previousProfiles];
                settings.WallpaperRecent=[..previousRecent];
                SaveAssignment(candidate.Assignment);
                if(updateHost){settings.WallpaperSceneHostPath=changes.HostPath!;settings.WallpaperSceneAssetsPath=changes.AssetsPath!;}
                settings.WallpaperEnabled=true;
                persistSceneSettings?.Invoke();
            }
            catch
            {
                settings.WallpaperAssignments=previousAssignments;settings.WallpaperProfiles=previousProfiles;settings.WallpaperRecent=previousRecent;
                settings.WallpaperSceneHostPath=previousHost;settings.WallpaperSceneAssetsPath=previousAssets;
                settings.WallpaperEnabled=previousEnabled;
                throw;
            }
            wallpaperWasEnabled=true;
            if(updateHost)lastAppliedSceneRequest=changes.Request;
        }
        string monitor=candidate.Monitor.Id;
        pendingScenes.Remove(monitor);
        if(sceneFailures.ContainsKey(monitor)){ClearSceneFailure(monitor);Status=sceneFailures.Values.FirstOrDefault()?.Message??RestoredStatus;}
        CloseVideo(monitor);
        videos[monitor]=candidate;UpdateLockFeed();
    }
    private void ConfigureMonitoring()
    {
        bool needed=(NeedsTick||away.Count>0)&&!disposed;
        if(needed){if(NeedsTick&&!timer.IsEnabled)timer.Start();if(!systemEvents){SystemEvents.DisplaySettingsChanged+=DisplaysChanged;SystemEvents.SessionSwitch+=SessionChanged;SystemEvents.PowerModeChanged+=PowerChanged;systemEvents=true;ReadSessionLock();}}
        else if(systemEvents){SystemEvents.DisplaySettingsChanged-=DisplaysChanged;SystemEvents.SessionSwitch-=SessionChanged;SystemEvents.PowerModeChanged-=PowerChanged;systemEvents=false;}
        if(disposed||!NeedsTick){timer.Stop();UpdatePlaybackStatus();WriteRuntimeStatus();}
    }
    private void UpdatePlaybackStatus(bool scenePromoted=false)
    {
        bool opened=videos.Count>0&&videos.Values.All(v=>v.Surface.IsOpened);
        string value=videos.Count==0?"No MayBi video wallpapers are running.":videos.Values.All(v=>v.PauseReason.Length==0)?opened?"Video is playing on the desktop.":"Video is loading.":videos.Values.Any(v=>v.PauseReason.Length==0)?"Video is paused on covered displays and playing on other displays.":
            videos.Values.Any(v=>v.PauseReason=="Manual")?"Video paused manually.":videos.Values.Any(v=>v.PauseReason=="SessionLocked")?"Video paused while Windows is locked.":videos.Values.Any(v=>v.PauseReason=="Battery")?"Video paused on battery power.":"Video paused while an app or game covers the display.";
        if(videos.Count>0&&videos.Values.All(v=>v.Entry.Kind=="Image"))
            value=videos.Values.Any(v=>v.PauseReason.Length==0)?"Parallax wallpaper follows the pointer.":"Parallax wallpaper is paused.";
        if(videos.Values.Any(v=>v.Assignment.NativeSceneApproved))
            value=videos.Values.All(v=>v.PauseReason.Length==0)?opened?"Animated wallpapers are playing in MayBi.":"Animated wallpapers are loading in MayBi.":
                videos.Values.Any(v=>v.PauseReason.Length==0)?"Animated wallpapers are paused on covered displays.":"Animated wallpapers are paused in MayBi.";
        if(videos.Count>0&&videos.Values.All(v=>v.PauseReason=="Busy"))value="Animated wallpapers are paused while the computer is busy.";
        if(videos.Count>0&&videos.Values.All(v=>v.PauseReason=="Game"))value="Animated wallpapers are paused during the game.";
        if(videos.Values.Any(v=>v.PauseReason=="SystemSuspended"))value="Animated wallpapers are paused while Windows sleeps.";
        else if(videos.Values.Any(v=>v.PauseReason=="SessionDisconnected"))value="Animated wallpapers are paused while the Windows session is disconnected.";
        bool loaded=(Status is "Video is loading. Windows codec support depends on the file." or "Web wallpaper is loading." or "Scene is loading in MayBi." or RestoringStatus or WaitingSiteStatus)&&pendingScenes.Count==0&&recoveries.Count==0&&opened;
        if(loaded)Status=Status is RestoringStatus or WaitingSiteStatus?RestoredStatus:"Wallpaper applied.";
        if(PlaybackStatus==value&&!loaded&&!scenePromoted)return;PlaybackStatus=value;Changed?.Invoke();
    }
    // The support file only needs to change when what it says changes. Writing it on every one-second
    // tick while a wallpaper plays meant 86,400 file replacements a day, each one scanned by antivirus.
    private const long RuntimeStatusHeartbeatMilliseconds=60_000;
    private string runtimeStatusState="";
    private long runtimeStatusWrittenAt;
    private void WriteRuntimeStatus()
    {
        if(runtimeStatusWriter==null)return;
        // Capture native surface state on its owning UI thread; serialization and
        // atomic file publication run on one coalescing background writer.
        var videosNow=videos.Values.Select(v=>new{MonitorIndex=v.Monitor.Index,v.PauseReason,v.CoveringProcessId,SceneFrames=v.RenderOptions,v.Assignment.Brightness,v.Assignment.Blur,v.Assignment.Speed,Surface=v.Surface.Snapshot}).ToArray();
        // Everything but the playback position, which moves on every tick by design.
        string state=settings.WallpaperEnabled+"|"+string.Join(";",videosNow.Select(v=>v with{Surface=v.Surface with{PositionSeconds=0}}));
        long now=Environment.TickCount64;
        if(state==runtimeStatusState&&runtimeStatusWrittenAt!=0&&now-runtimeStatusWrittenAt<RuntimeStatusHeartbeatMilliseconds)return;
        runtimeStatusState=state;runtimeStatusWrittenAt=now;
        var snapshot=new{UpdatedUtc=DateTimeOffset.UtcNow,ProcessId=Environment.ProcessId,Enabled=settings.WallpaperEnabled,Videos=videosNow};
        runtimeStatusWriter.Enqueue(snapshot);
    }

    private void DisplaysChanged(object? sender,EventArgs args)=>timer.Dispatcher.BeginInvoke(()=>{if(!disposed)try{CheckDisplaysSoon();RefreshDisplays();}catch(Exception ex){Fail(ex);}});
    // Lock and unlock arrive only while MayBi listens. Whenever it starts listening again, Windows is asked
    // for the real state, so a wallpaper started after an unlock it never heard of plays instead of
    // staying paused as "locked" (and one started under the lock waits for the unlock).
    private void ReadSessionLock()
    {
        if(desktop is not WallpaperDesktop)return;
        if(SessionLockState.Read() is {} now)locked=now;
    }
    internal void HandleSessionChange(SessionSwitchReason reason)
    {
        if(disposed)return;
        switch(reason)
        {
            case SessionSwitchReason.SessionLock:locked=true;break;
            case SessionSwitchReason.SessionUnlock:locked=false;break;
            case SessionSwitchReason.RemoteDisconnect:
            case SessionSwitchReason.ConsoleDisconnect:sessionDisconnected=true;break;
            case SessionSwitchReason.RemoteConnect:
            case SessionSwitchReason.ConsoleConnect:sessionDisconnected=false;break;
            default:return;
        }
        Tick();
    }
    internal void HandlePowerModeChange(PowerModes mode)
    {
        if(disposed)return;
        if(mode==PowerModes.Suspend)systemSuspended=true;
        else if(mode==PowerModes.Resume){systemSuspended=false;if(away.Count>0)CheckDisplaysSoon();}
        // StatusChange immediately rechecks AC/battery without resetting the
        // independent suspend, lock, connection or manual pause states.
        Tick();
    }
    private void PowerChanged(object sender,PowerModeChangedEventArgs args)=>timer.Dispatcher.BeginInvoke(()=>HandlePowerModeChange(args.Mode));
    private void SessionChanged(object sender,SessionSwitchEventArgs args)=>timer.Dispatcher.BeginInvoke(()=>HandleSessionChange(args.Reason));
    private void CloseVideo(string monitor){if(videos.Remove(monitor,out var video))video.Surface.Dispose();}
    private void ClosePendingScene(string monitor){if(pendingScenes.Remove(monitor,out var pending))pending.Video.Surface.Dispose();}
    private void CloseVideos(){foreach(var id in sceneFailures.Keys.ToArray())ClearSceneFailure(id);foreach(var id in waitingSites.Keys.ToArray())SiteAnswered(id);away.Clear();displayCheckAt=null;recoveries.Clear();recoveryHistory.Clear();foreach(var id in pendingScenes.Keys.ToArray())ClosePendingScene(id);foreach(var video in videos.Values)video.Surface.Dispose();videos.Clear();ReleaseRetired(all:true);UpdateLockFeed();ConfigureMonitoring();UpdatePlaybackStatus();WriteRuntimeStatus();}
    private void Fail(Exception ex){log(ex);Status=ex.Message;Changed?.Invoke();}
    public void Dispose(){if(disposed)return;disposed=true;CloseVideos();CloseLockFeed();runtimeStatusWriter?.Complete();windowChanges?.Dispose();windowChanges=null;}

    // Walking every window each second costs the most while a live wallpaper plays. The real desktop
    // reuses the last answer while no window has appeared, moved, changed state or come to the front.
    private WindowChangeSignal? windowChanges;
    private bool windowChangesTried;
    private IReadOnlyDictionary<string,WallpaperCoverage>? lastCoverage;
    private long lastCoverageVersion=-1;
    private string lastCoverageKey="";
    private DateTime lastCoverageAt=DateTime.MinValue;
    private IReadOnlyDictionary<string,WallpaperCoverage> Coverage(IReadOnlyList<WallpaperMonitor> monitors,bool fullscreen,bool maximized)
    {
        if(!fullscreen&&!maximized||monitors.Count==0)return desktop.CoverageForDisplays(monitors,fullscreen,maximized);
        if(!windowChangesTried&&desktop is WallpaperDesktop)
        {
            windowChangesTried=true;
            try{windowChanges=new WindowChangeSignal();if(!windowChanges.Live){windowChanges.Dispose();windowChanges=null;}}
            catch(Exception ex) when(ex is DllNotFoundException or EntryPointNotFoundException){windowChanges=null;}
        }
        string key=fullscreen+"|"+maximized+"|"+string.Join(";",monitors.Select(monitor=>monitor.Id+"@"+monitor.Bounds));
        var now=DateTime.UtcNow;
        if(lastCoverage!=null&&windowChanges is {} signal&&CoverageReuse.Allowed(signal.Live,signal.Version,lastCoverageVersion,key,lastCoverageKey,now,lastCoverageAt))
            return lastCoverage;
        long version=windowChanges?.Version??-1;
        var result=desktop.CoverageForDisplays(monitors,fullscreen,maximized);
        lastCoverage=result;lastCoverageVersion=version;lastCoverageKey=key;lastCoverageAt=now;
        return result;
    }
}
