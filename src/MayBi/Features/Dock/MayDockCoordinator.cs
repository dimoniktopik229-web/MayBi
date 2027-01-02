using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MayBi;

internal sealed partial class MayDockCoordinator:IDisposable
{
    private readonly App app;
    private readonly VisibilityCoordinator visibility;
    private readonly bool fixture,headless;
    private readonly DispatcherTimer debounce,refresh,wake;
    private readonly Dictionary<string,DockMonitorSession> sessions=new(StringComparer.OrdinalIgnoreCase);
    private DockDisplaySnapshot[] displays=[];
    private DockDisplaySnapshot[]? diagnosticDisplays;
    private readonly Dictionary<string,string> pinMatches=new(StringComparer.OrdinalIgnoreCase);
    private readonly List<IntPtr> eventHooks=[];
    private readonly DesktopEvent callback;
    private DockWindow[] windows=[];
    private bool disposed,reading,dirty,blocked,matching;
    private IntPtr foreground;
    private DockWindowIdentity lastForegroundEvent;
    private string foregroundMonitor="";
    private int windowActionSequence;
    private readonly HashSet<DockWindowIdentity> diagnosticActionWindows=[];
    internal Task<DockWindowActionResult>? DiagnosticLastWindowAction {get;private set;}
    private string pinSignature="";
    private string surfaceSettingsKey="";
    private static readonly System.Reflection.PropertyInfo[] surfaceSettings=typeof(Settings).GetProperties().Where(p=>p.CanRead&&(p.Name.StartsWith("MayStage",StringComparison.Ordinal)||p.Name.StartsWith("MayDock",StringComparison.Ordinal)&&p.Name is not ("MayDockCategoryOverrides" or "MayDockSavedLayouts" or "MayDockPreviousLayout" or "MayDockPreviousLibraryLayout")&&(!p.Name.StartsWith("MayDockLibrary",StringComparison.Ordinal)||p.Name=="MayDockLibraryEnabled"))).OrderBy(p=>p.Name,StringComparer.Ordinal).ToArray();
    internal static string SurfaceSettingsKey(Settings settings)=>JsonSerializer.Serialize(surfaceSettings.ToDictionary(p=>p.Name,p=>p.GetValue(settings)))+$"/{settings.GlassOpacity}/{GlassTransparency.PaletteKey(settings)}";
    internal IReadOnlyList<DockMonitorSession> Sessions=>sessions.Values.ToArray();
    internal MayDockWindow? Dock=>sessions.Values.Select(s=>s.Dock).FirstOrDefault(w=>w!=null);
    internal MayStageWindow? Stage=>sessions.Values.Select(s=>s.Stage).FirstOrDefault(w=>w!=null);
    private IEnumerable<DockSurface> Surfaces
    {
        get{foreach(var session in sessions.Values){if(session.Dock!=null)yield return session.Dock;if(session.Stage!=null)yield return session.Stage;}}
    }
    internal MayDockWindow? DockFor(DockSurface? source)
    {
        if(source!=null)return sessions.Values.FirstOrDefault(s=>ReferenceEquals(s.Settings,source.SurfaceSettings))?.Dock;
        if(Settings.MayDockIndependentDisplays&&!fixture&&Native.CursorPoint(out var pointer))
        {
            var screen=displays.FirstOrDefault(d=>d.Bounds.Contains(new Point(pointer.X,pointer.Y)));
            var local=sessions.Values.Select(s=>s.Dock).FirstOrDefault(d=>d?.Monitor==screen?.Id);if(local!=null)return local;
        }
        return Dock;
    }
    internal IMayDockSurfaceSettings SurfacePreferences(DockSurface? source)=>source?.SurfaceSettings??(Settings.MayDockIndependentDisplays?DockFor(null)?.SurfaceSettings:null)??Settings;
    internal DockDisplaySnapshot ResolveDisplay(string monitor)=>displays.FirstOrDefault(s=>s.Id.Equals(monitor,StringComparison.OrdinalIgnoreCase))??displays.FirstOrDefault(s=>s.Primary)??displays.First();
    internal Settings Settings=>app.Settings;
    internal DockWindow[] Windows=>windows;
    internal bool Fixture=>fixture;
    internal bool Headless=>headless;
    internal MayDockCoordinator(App app,bool fixture=false,bool headless=false,IReadOnlyList<DockDisplaySnapshot>? fixtureDisplays=null)
    {
        this.app=app;this.fixture=fixture;this.headless=headless;
        if(fixtureDisplays!=null)
        {
            RequireDisplayFixture();ValidateDisplayFixture(fixtureDisplays);diagnosticDisplays=fixtureDisplays.ToArray();
        }
        visibility=VisibilityCoordinator.For(app);callback=OnEvent;
        debounce=new(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(250)};debounce.Tick+=async(_,_)=>{debounce.Stop();await Read();};
        refresh=new(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromSeconds(8)};refresh.Tick+=(_,_)=>Request();
        wake=new(DispatcherPriority.Background,app.Dispatcher){Interval=TimeSpan.FromMilliseconds(110)};wake.Tick+=(_,_)=>WakeTick();
        app.SettingsChanged+=Configure;if(app.WindowsShell!=null)app.WindowsShell.Changed+=Configure;visibility.Changed+=OnVisibility;Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=DisplaysChanged;
        Configure();
    }
    private Native.Point lastWakePoint;private long lastWakeEvaluate;private bool wakePointKnown;
    // The 110 ms pointer poll only needs a full evaluation when the cursor moved,
    // a reveal gesture is in progress, or about once a second as a safety net.
    private void WakeTick()
    {
        long now=Environment.TickCount64;
        if(!fixture&&Native.CursorPoint(out var pt))
        {
            bool still=wakePointKnown&&pt.X==lastWakePoint.X&&pt.Y==lastWakePoint.Y;lastWakePoint=pt;wakePointKnown=true;
            if(still&&now-lastWakeEvaluate<1000&&sessions.Values.All(s=>!s.DockReveal.Overridden&&s.DockReveal.Entered==0&&s.DockReveal.Leave==0&&!s.StageReveal.Overridden&&s.StageReveal.Entered==0&&s.StageReveal.Leave==0))return;
        }
        lastWakeEvaluate=now;Evaluate(true);
    }
    private void DisplaysChanged(object? sender,EventArgs e)=>app.Dispatcher.BeginInvoke(new Action(()=>ConfigureSurfaces(true)));
    private void Configure(){ConfigureSurfaces(false);UpdateSurfaces();}
    private void ConfigureSurfaces(bool force)
    {
        if(disposed)return;
        if(force||!Settings.MayDockGenieAnimationEnabled||!Motion.Enabled)StopDockGenie();
        if(force||!Settings.MayDockGenieAnimationEnabled||!Settings.MayDockGenieAnimateRestore||!Motion.Enabled)
            dockGenieSnapshots.Clear();
        string key=SurfaceSettingsKey(Settings)+$"/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{Motion.Enabled}/{Motion.SimplifyEffects}/{app.WindowsShell?.Hidden}";
        if(!force&&key==surfaceSettingsKey){ConfigureLibrary();Evaluate();return;}
        displays=diagnosticDisplays??DockDisplaySnapshot.Read();
        if(displays.Length==0)throw new InvalidOperationException("At least one display snapshot is required.");
        var targets=DockMonitorPlanner.Targets(Settings,displays);
        foreach(var stale in sessions.Keys.Where(id=>!targets.Any(t=>t.Id.Equals(id,StringComparison.OrdinalIgnoreCase))).ToArray())
        {sessions[stale].Dispose();sessions.Remove(stale);}
        foreach(var target in targets)
        {
            if(sessions.TryGetValue(target.Id,out var previous)&&!ReferenceEquals(previous.Settings,target.Settings))
            {previous.Dispose();sessions.Remove(target.Id);}
            if(!sessions.TryGetValue(target.Id,out var session))sessions[target.Id]=session=new(target);
            if(session.Settings.MayDockEnabled&&session.Dock==null)session.Dock=new(this,app,session.Settings);
            if(!session.Settings.MayDockEnabled&&session.Dock!=null){session.Dock.DisposeSurface();session.Dock=null;session.DockReveal.Reset();}
            if(session.Settings.MayStageEnabled&&session.Stage==null)session.Stage=new(this,app,session.Settings);
            if(!session.Settings.MayStageEnabled&&session.Stage!=null){session.Stage.DisposeSurface();session.Stage=null;session.StageReveal.Reset();}
            session.Dock?.Configure();session.Stage?.Configure();
        }
        // New profiles become part of the key only after reconciliation.
        surfaceSettingsKey=SurfaceSettingsKey(Settings)+$"/{MayFinderAppearance.EffectiveStyle}/{Accessibility.HighContrast}/{Motion.Enabled}/{Motion.SimplifyEffects}/{app.WindowsShell?.Hidden}";
        ConfigureLibrary();if(!headless)ResolvePins();UpdateSurfaces();Evaluate();
        if(!fixture&&Surfaces.Any()&&eventHooks.Count==0)
        {
            visibility.WindowMoved-=OnWindowMoved;visibility.WindowMoved+=OnWindowMoved;
            const uint foregroundEvent=3,skipOwnProcess=2;
            foreach(var range in new[]{(foregroundEvent,foregroundEvent),(0x8000u,0x8003u),(0x800Cu,0x800Cu),(0x8017u,0x8018u)})
            {
                bool observesForeground=range.Item1==foregroundEvent;
                var handle=SetWinEventHook(range.Item1,range.Item2,IntPtr.Zero,callback,0,0,observesForeground?0:skipOwnProcess);
                if(handle==IntPtr.Zero)continue;
                eventHooks.Add(handle);
                if(observesForeground)lastForegroundEvent=DockWindowCatalog.Identity(Native.GetForegroundWindow());
            }
        }
        if(!Surfaces.Any())StopEvents();else Request();
    }
    private void RequireDisplayFixture()
    {
        if(!fixture||!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Synthetic displays require isolated diagnostics.");
    }
    private static void ValidateDisplayFixture(IReadOnlyList<DockDisplaySnapshot> value)
    {
        if(value.Count==0||value.Any(d=>!MayDockDisplayProfilePolicy.ValidMonitorId(d.Id)||d.Bounds.IsEmpty||d.WorkArea.IsEmpty||d.Bounds.Width<=0||d.Bounds.Height<=0||d.WorkArea.Width<=0||d.WorkArea.Height<=0||!double.IsFinite(d.Scale)||d.Scale<=0)||value.Select(d=>d.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=value.Count)
            throw new ArgumentException("Synthetic display snapshots require unique identities and valid geometry.");
    }
    internal void DiagnosticSetDisplays(params DockDisplaySnapshot[] value)
    {RequireDisplayFixture();ValidateDisplayFixture(value);diagnosticDisplays=value.ToArray();ConfigureSurfaces(true);}
    private void OnWindowMoved(uint type,IntPtr window)=>OnEvent(IntPtr.Zero,type,window,0,0,0,0);
    private void StopEvents(){visibility.WindowMoved-=OnWindowMoved;foreach(var hook in eventHooks)UnhookWinEvent(hook);eventHooks.Clear();lastForegroundEvent=default;dockGenieSnapshots.Clear();debounce.Stop();refresh.Stop();wake.Stop();}
    private void OnEvent(IntPtr hook,uint type,IntPtr hwnd,int obj,int child,uint thread,uint time)
    {
        if(disposed||obj!=0||child!=0)return;
        if(type is 0x17 or 0x8001) dockGenieSnapshots.Forget(hwnd); // Restored or destroyed.
        // The click transition can momentarily report no foreground. Keep the
        // event HWND itself, including MayBi and shell windows that replace it.
        if(type==3)lastForegroundEvent=DockWindowCatalog.Identity(hwnd);
        if(blocked||hwnd==IntPtr.Zero||type==3&&lastForegroundEvent.Pid==Environment.ProcessId)return;
        if(!Concerns(type,hwnd))return;
        if(type==3)foreach(var session in sessions.Values)session.Stage?.ObserveForeground(Native.GetForegroundWindow());
        // A move or a new title concerns one window; reading all of them up to four times a second was the dear part.
        if((type is 0x800B or 0x800C)&&Tracked(hwnd)){moved.Add(hwnd);Queue();}else Request();
    }
    private bool Tracked(IntPtr window)=>windows.Any(w=>w.Handle==window);
    // Every tooltip, menu and button of every program makes these events too. Only a window that is on the list
    // or can join it is worth a read.
    private bool Concerns(uint type,IntPtr window)=>type switch
    {
        // An invisible panel has no native thumbnail to reposition.
        0x800B=>Tracked(window)&&Surfaces.Any(s=>s.IsVisible),
        // A window that came without a title joins the list when it gets one.
        0x800C=>Tracked(window)?Surfaces.Any(s=>s.IsVisible):DockWindowCatalog.Listable(window),
        0x8000 or 0x8002 or 0x8018=>DockWindowCatalog.Listable(window),
        0x8001 or 0x8003 or 0x8017=>reading||Tracked(window),
        _=>true
    };
    internal DockWindowIdentity ObservedForegroundForDockPress()
    {
        var observed=lastForegroundEvent;
        return observed.Handle!=IntPtr.Zero&&DockWindowCatalog.Identity(observed.Handle)==observed&&!Native.IsIconic(observed.Handle)
            ?observed:default;
    }
    private void OnVisibility(VisibilitySnapshot state)
    {
        if(disposed)return;
        if(dockGenieMonitor is {} monitor&&DockPlacement.GameBlocked(state,monitor))StopDockGenie();
        if(foregroundMonitor!=state.Monitor){foregroundMonitor=state.Monitor;Request();}
        ObserveLibraryForeground(state);
        if(foreground!=state.Foreground){foreground=state.Foreground;foreach(var session in sessions.Values){session.Stage?.ObserveForeground(foreground);session.DockReveal.Reset();session.StageReveal.Reset();}UpdateSurfaces();Request();}
        Evaluate();
    }
    private bool readAll=true;
    private readonly HashSet<IntPtr> moved=[];
    private void Request(){readAll=true;Queue();}
    private void Queue()
    {
        if(disposed||fixture||blocked||!Surfaces.Any())return;
        if(reading){dirty=true;return;}
        if(debounce.IsEnabled)return;
        // A new window shows at once, as on the taskbar; a stream of changes is still read four times a second.
        debounce.Interval=TimeSpan.FromMilliseconds(Math.Clamp(250-(Environment.TickCount64-lastRead),30,250));debounce.Start();
    }
    private long lastRead;
    // The running programs are not in the dock yet, so it will still grow.
    internal bool SetupReading=>!disposed&&!fixture&&!blocked&&Surfaces.Any()&&(lastRead==0||matching);
    private async Task Read()
    {
        if(disposed||fixture||blocked||reading||!Surfaces.Any())return;
        dockGenieSnapshots.Prune(Environment.TickCount64);
        bool all=readAll||windows.Length==0;var only=moved.ToArray();readAll=false;moved.Clear();
        if(!all&&only.Length==0)return;
        reading=true;dirty=false;
        try
        {
            var result=all?await Task.Run(DockWindowCatalog.Read):null;
            var changed=all?null:await Task.Run(()=>only.ToDictionary(h=>h,DockWindowCatalog.Read));
            if(!disposed&&!blocked)
            {
                // An asynchronous catalog read may straddle a window closing
                // or minimizing. Revalidate before publishing; the queued
                // second read then adds newly created windows and metadata.
                windows=(result??windows.Select(w=>changed!.TryGetValue(w.Handle,out var now)?now:w).OfType<DockWindow>()).Select(DockWindowCatalog.RefreshState).OfType<DockWindow>().ToArray();ObserveLibraryForeground(visibility.Current,true);Library?.RefreshRibbon();UpdateSurfaces();Evaluate();
            }
        }
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
        finally{reading=false;lastRead=Environment.TickCount64;if(dirty&&!disposed)Queue();}
    }
    private async void ResolvePins()
    {
        var pins=sessions.Values.SelectMany(s=>s.Settings.MayDockPins).DistinctBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).OrderBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).Select(p=>new Shortcut{Name=p.Name,Target=p.Target,AppId=p.AppId}).ToArray();
        string signature=string.Join("|",pins.Select(DockPinPolicy.Identity));
        if(signature==pinSignature||matching)return;matching=true;pinSignature=signature;
        try
        {
            var resolved=await ShellWorker.Run(()=>pins.Select(p=>(Id:DockPinPolicy.Identity(p),Key:DockPinPolicy.MatchKey(p))).Where(x=>x.Key!=null).ToArray());
            if(disposed)return;pinMatches.Clear();foreach(var match in resolved)pinMatches[match.Id]=match.Key!;RebuildLibraryWindowKeys();ObserveLibraryForeground(visibility.Current,true);UpdateSurfaces();Evaluate();
        }
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
        finally{matching=false;if(!disposed&&string.Join("|",sessions.Values.SelectMany(s=>s.Settings.MayDockPins).DistinctBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).OrderBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).Select(DockPinPolicy.Identity))!=pinSignature)ResolvePins();}
    }
    private DockSender[] senders=[];
    private readonly HashSet<ExternalNotificationIdentity> readNotifications=[];
    private readonly Dictionary<IntPtr,uint> flashing=new();
    internal void CenterChanged(DockSender[] snapshot)
    {
        senders=snapshot.ToArray();
        var live=snapshot.Select(s=>s.Identity).ToHashSet();
        readNotifications.RemoveWhere(id=>!live.Contains(id));
        UpdateSurfaces();
        ResolveSenderTargets();
    }
    // AppId -> program, or "" when the shell knows none. Looked up once per app, off the UI thread.
    private readonly Dictionary<string,string> senderTargets=new(StringComparer.OrdinalIgnoreCase);
    private bool resolvingTargets;
    private async void ResolveSenderTargets()
    {
        if(resolvingTargets||fixture||headless)return;
        var wanted=senders.Where(DockAttention.NeedsTarget).Select(s=>s.Identity.AppId).Where(id=>!senderTargets.ContainsKey(id)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(wanted.Length==0)return;
        resolvingTargets=true;
        try
        {
            var found=await ShellWorker.Run(()=>wanted.Select(id=>(Id:id,Path:DockWindowCatalog.AppTarget(id)??"")).ToArray());
            if(disposed)return;
            foreach(var (id,path) in found)senderTargets[id]=path;
            UpdateSurfaces();
        }
        catch(Exception ex){if(!disposed)app.Store.Log(ex);}
        finally{resolvingTargets=false;}
        if(!disposed&&senders.Any(s=>DockAttention.NeedsTarget(s)&&!senderTargets.ContainsKey(s.Identity.AppId)))ResolveSenderTargets();
    }
    // A running window on another display can provide the exe for a .lnk pin.
    private void ResolveSenders()
    {
        for(int i=0;i<senders.Length;i++)
        {
            var sender=senders[i];
            if(sender.Exe.Length!=0||string.IsNullOrWhiteSpace(sender.Identity.AppId))continue;
            if(senderTargets.TryGetValue(sender.Identity.AppId,out var target)&&target.Length!=0){senders[i]=sender with{Exe=target};continue;}
            var win=windows.FirstOrDefault(w=>string.Equals(w.AppId,sender.Identity.AppId,StringComparison.OrdinalIgnoreCase)
                &&!string.IsNullOrWhiteSpace(w.Path));
            if(win!=null)senders[i]=sender with{Exe=win.Path};
        }
    }
    internal Dictionary<string,int> Counts(DockEntry[] entries)=>
        DockAttention.Counts(Settings,senders,entries,readNotifications,visibility.Current.Foreground,pinMatches);

    [DllImport("user32.dll")] private static extern bool RegisterShellHookWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool DeregisterShellHookWindow(IntPtr hwnd);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int RegisterWindowMessage(string name);
    internal void ListenForAttention(MayDockWindow dock)
    {
        if(fixture||headless)return;
        dock.SourceInitialized+=(_,_)=>
        {
            var hwnd=new System.Windows.Interop.WindowInteropHelper(dock).Handle;
            var source=System.Windows.Interop.HwndSource.FromHwnd(hwnd);
            int shell=RegisterWindowMessage("SHELLHOOK");
            if(source==null||shell==0||!RegisterShellHookWindow(hwnd))return;
            IntPtr Hook(IntPtr h,int message,IntPtr code,IntPtr target,ref bool handled)
            {
                if(message==shell&&code.ToInt64()==0x8006&&!disposed)
                    dock.Dispatcher.BeginInvoke(()=>Flash(target));
                return IntPtr.Zero;
            }
            source.AddHook(Hook);
            dock.Closed+=(_,_)=>{DeregisterShellHookWindow(hwnd);if(!source.IsDisposed)source.RemoveHook(Hook);};
        };
    }
    // Isolated previews only: the shell hook is not registered for fixtures.
    internal void DiagnosticFlash(IntPtr target){if(!fixture)throw new InvalidOperationException();Flash(target);}
    internal bool Attention(DockWindow w)=>flashing.TryGetValue(w.Handle,out var pid)&&pid==w.Pid;
    private void Flash(IntPtr target)
    {
        if(disposed||!Settings.DockAttentionBounce||target==IntPtr.Zero||target==Native.GetForegroundWindow())return;
        var state=visibility.Current;
        var window=windows.FirstOrDefault(w=>w.Handle==target);
        if(window==null||!flashing.TryAdd(target,window.Pid))return;
        UpdateSurfaces();
        bool full=state.FullscreenManaged||System.Windows.Forms.Screen.AllScreens.Any(d=>state.Covers(d,true,false));
        if(DockAttention.Bounce(true,state.Game||app.GameForegroundPaused,full,Settings.ReduceMotion||!Motion.Enabled||Accessibility.HighContrast))
            foreach(var session in sessions.Values)session.Dock?.Bounce(target);
    }
    private void UpdateSurfaces()
    {
        if(disposed)return;
        ResolveSenders();
        if(!Settings.DockAttentionBounce)flashing.Clear();
        foreach(var handle in flashing.Keys.ToArray())
            if(handle==visibility.Current.Foreground||!windows.Any(w=>w.Handle==handle&&Attention(w)))flashing.Remove(handle);
        foreach(var session in sessions.Values)
        {
            var s=session.Settings;var local=DockMonitorPlanner.WindowsFor(session.Target,windows);
            session.Dock?.SetEntries(session.Projection.Build(s.MayDockPins,pinMatches,local,s.MayDockShowRunning),visibility.Current.RuleWindow);
            session.Stage?.SetWindows(local,visibility.Current.RuleWindow);
        }
    }
    private void Evaluate(bool pointerTick=false)
    {
        if(disposed||headless)return;var snapshot=visibility.Current;EvaluateLibrary(snapshot);
        bool freeze=Surfaces.All(surface=>DockPlacement.GameBlocked(snapshot,surface.Monitor));
        bool previous=blocked;blocked=freeze;if(freeze){debounce.Stop();refresh.Stop();}else if(!fixture&&previous)Request();
        bool desktop=fixture?!snapshot.Eligible:DockWindowCatalog.Desktop(snapshot.Foreground);
        Native.Point pt=default;bool pointer=!fixture&&Native.CursorPoint(out pt);var point=new Point(pt.X,pt.Y);long now=Environment.TickCount64;
        bool needWake=false;
        foreach(var session in sessions.Values)
        {
            var s=session.Settings;var dock=session.Dock;var stage=session.Stage;
            if(dock!=null)
            {
                bool stopped=DockPlacement.GameBlocked(snapshot,dock.Monitor);
                bool normal=!stopped&&DockPlacement.NormallyVisible(s.MayDockVisibility,snapshot,dock.Monitor,dock.DesiredPixels,desktop)||!stopped&&app.StartHoldsDock(dock.Monitor);
                var state=session.DockReveal;
                bool reveal=CheckReveal(dock,normal,stopped,pointer,point,now,ref state.Overridden,ref state.Leave,ref state.Entered,s.MayDockEdge);
                dock.SetVisible(reveal||(!stopped&&Library?.IsVisible==true&&ReferenceEquals(LibraryDock,dock)),stopped);needWake|=!stopped&&!normal;
            }
            if(stage!=null)
            {
                bool stopped=DockPlacement.GameBlocked(snapshot,stage.Monitor),has=stage.HasStageContent;
                bool normal=has&&!stopped&&DockPlacement.StageNormallyVisible(s.MayStageVisibility,snapshot,stage.Monitor,stage.ScreenPixels,stage.WorkPixels,stage.DesiredPixels,desktop);
                var state=session.StageReveal;
                bool reveal=has&&CheckReveal(stage,normal,stopped,pointer,point,now,ref state.Overridden,ref state.Leave,ref state.Entered,s.MayStageEdge);
                bool libraryHere=Library?.IsVisible==true&&Library.Monitor==stage.Monitor;
                stage.SetVisible(reveal&&!libraryHere,stopped);needWake|=has&&!stopped&&!normal;
            }
        }
        // While the pointer waits at the edge the panel must not come a whole step late.
        static bool Waiting(DockRevealState state)=>state.Entered!=0&&!state.Overridden;
        var step=TimeSpan.FromMilliseconds(sessions.Values.Any(s=>Waiting(s.DockReveal)||Waiting(s.StageReveal))?30:110);
        if(wake.Interval!=step)wake.Interval=step;
        if(!fixture&&needWake){if(!wake.IsEnabled)wake.Start();}else wake.Stop();
        // A single periodic fallback for all visible panels. Hidden inventory
        // remains event-driven, even when other monitors run a game.
        if(!fixture&&!freeze&&Surfaces.Any(s=>s.IsVisible)){if(!refresh.IsEnabled){refresh.Start();Request();}}
        else refresh.Stop();
    }
    private static bool CheckReveal(DockSurface surface,bool normal,bool blocked,bool pointer,Point pt,long now,ref bool overridden,ref long leave,ref long entered,string edge)
    {
        if(blocked){overridden=false;leave=entered=0;return false;}
        if(normal){overridden=false;leave=entered=0;return true;}
        if(surface.IsActive||surface.MenuOpen||surface.Dragging||surface.Pressing){overridden=true;leave=0;return true;}
        if(!pointer)return overridden;
        bool inWake=DockPlacement.Wake(surface.DesiredPixels,surface.WorkPixels,edge,4*surface.Scale).Contains(pt)||DockPlacement.Wake(surface.DesiredPixels,surface.ScreenPixels,edge,4*surface.Scale).Contains(pt);
        if(inWake)
        {
            if(entered==0)entered=now;
            if(now-entered>=150||overridden){overridden=true;leave=0;}
        }
        else entered=0;
        if(overridden)
        {
            var area=surface.DesiredPixels;area.Inflate(14*surface.Scale,14*surface.Scale);
            if(area.Contains(pt)||inWake||surface.IsActive||surface.MenuOpen||surface.Dragging||surface.Pressing)leave=0;
            else if(leave==0)leave=now;
            else if(now-leave>=450){overridden=false;leave=0;}
        }
        return overridden;
    }
    internal void RefreshPins()=>UpdateSurfaces();
    internal void RefreshAfterAction(){visibility.Request();Request();}
    internal void RequestStageVisibility()=>visibility.Request();
    internal void Open(Shortcut shortcut)=>_=OpenAsync(shortcut);
    private async System.Threading.Tasks.Task OpenAsync(Shortcut shortcut)
    {
        if(fixture)return;
        bool opened=await app.Open(shortcut);if(disposed)return;
        if(opened)RecordLibraryLaunch(shortcut);
        RefreshAfterAction();
    }
    // Native fixture actions are opt-in, isolated, and confined to explicitly
    // registered same-process source windows. Ordinary fixture clicks stay inert.
    internal void DiagnosticEnableWindowActions(params DockWindow[] entries)
    {
        if(!fixture||!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics")||entries.Any(w=>w.Pid!=Environment.ProcessId||!DockWindowCatalog.Valid(w)))
            throw new InvalidOperationException("Native dock actions require isolated, same-process fixture windows.");
        diagnosticActionWindows.Clear();foreach(var window in entries)diagnosticActionWindows.Add(new(window.Handle,window.Pid));
    }
    internal void SelectActiveStageWindow(DockWindow window,DockWindowPress press)=>SelectWindow(window,true,press,minimizeOnly:true);
    internal async void SelectWindow(DockWindow window,bool minimizeIfActive=false,DockWindowPress? press=null,bool minimizeOnly=false,DockGenieAnchor? genie=null)
    {
        if(fixture)
        {
            DiagnosticLastWindowAction=null;
            if(!diagnosticActionWindows.Contains(new(window.Handle,window.Pid))||window.Pid!=Environment.ProcessId||!DockWindowCatalog.Valid(window))return;
        }
        var before=press?.Foreground??default;
        int sequence=++windowActionSequence;
        StopDockGenie();
        try
        {
            if(press is {} pressed)StageClickTrace.Press("select",pressed.Surface,new(window.Handle,window.Pid),DockWindowCatalog.Identity(Native.GetForegroundWindow()),pressed.Foreground);
            bool wasMinimized=genie.HasValue&&Native.IsIconic(window.Handle);
            DockGenieSnapshot? captured=null;
            if(genie is {} anchor&&DockGenieAllowed(anchor)&&DockWindowCatalog.Valid(window))
            {
                var current=DockWindowCatalog.Identity(Native.GetForegroundWindow());
                if(DockWindowActions.ShouldMinimize(window,minimizeIfActive,wasMinimized,current,current.Pid==Environment.ProcessId,before,press?.Surface??IntPtr.Zero))
                {
                    dockGenieSnapshots.Forget(window.Handle);
                    captured=await DockGenieSnapshot.TryCaptureAsync(window,anchor);
                    // Another app can take foreground while the capture is in flight.
                    // Do not let a deferred minimize become a fresh activation.
                    var after=DockWindowCatalog.Identity(Native.GetForegroundWindow());
                    if(!DockWindowActions.ShouldMinimize(window,minimizeIfActive,Native.IsIconic(window.Handle),after,after.Pid==Environment.ProcessId,before,press?.Surface??IntPtr.Zero))return;
                }
                else if(wasMinimized&&!minimizeOnly&&Settings.MayDockGenieAnimateRestore)
                {
                    var restore=new DockGenieRestoreRequest(sequence,current,before,(uint)Environment.ProcessId);
                    var cached=dockGenieSnapshots.Take(window,Environment.TickCount64);
                    if(cached!=null&&restore.CanAnimate&&DockGenieSnapshot.IsCurrent(window))
                    {
                        // Keep the real window minimized until the nonactivating overlay
                        // is gone. A newer click or a new foreground task wins.
                        var overlay=ShowDockGenie(window,cached,anchor,sequence,restore);
                        if(overlay!=null)await overlay.Finished;
                        if(!restore.Current(windowActionSequence,DockWindowCatalog.Identity(Native.GetForegroundWindow()))||
                            !DockGenieSnapshot.IsCurrent(window)||!Native.IsIconic(window.Handle))return;
                    }
                }
            }
            if(disposed||sequence!=windowActionSequence)return;
            var action=DockWindowCatalog.SelectAsync(window,minimizeIfActive,before,()=>!disposed&&sequence==windowActionSequence,press?.Surface??IntPtr.Zero,minimizeOnly);
            if(fixture)DiagnosticLastWindowAction=action;
            var result=await action;
            if(press is {} completed)
            {
                StageClickTrace.Result(completed.Surface,new(window.Handle,window.Pid),result,Native.IsIconic(window.Handle),DockWindowCatalog.Identity(Native.GetForegroundWindow()));
                if(!disposed&&sequence==windowActionSequence)
                    foreach(var stage in sessions.Values.Select(s=>s.Stage).OfType<MayStageWindow>())
                        if(new System.Windows.Interop.WindowInteropHelper(stage).Handle==completed.Surface)
                        {stage.ConfirmSelection(window,result.Status);if(!minimizeOnly)stage.ArrangeAfterSelection(window,result.Status);}
            }
            if(!disposed&&!fixture&&sequence==windowActionSequence)
            {
                // Show the confirmed minimized/restored state immediately,
                // while the normal event-driven catalog refresh gathers names
                // and other windows on a worker.
                windows=windows.Select(w=>w.Handle==window.Handle?DockWindowCatalog.RefreshState(w):w).OfType<DockWindow>().ToArray();
                UpdateSurfaces();Evaluate();
            }
            if(genie is {} origin&&sequence==windowActionSequence&&DockGenieAllowed(origin))
            {
                if(result.Status==DockWindowActionStatus.Minimized&&captured!=null)
                    AnimateMinimizedDockWindow(window,captured,origin,sequence);
            }
            if(!disposed&&!fixture&&!result.Succeeded&&result.Status!=DockWindowActionStatus.Superseded)
            {
                string detail=result.Status==DockWindowActionStatus.MinimizeNotConfirmed?"Windows did not allow this window to be minimized.":result.Status==DockWindowActionStatus.Unavailable?"This window is no longer available.":result.Status==DockWindowActionStatus.RestoreNotConfirmed?"Windows did not restore this window. It may be busy or restricted by Windows.":"Windows did not allow this window to become active.";
                app.Store.Log(new InvalidOperationException($"Window action {result.Status}: HWND={window.Handle}, PID={window.Pid}, restore accepted={result.RestoreAccepted}, foreground accepted={result.ForegroundAccepted}."));
                app.Notify(Localization.Text("Could not activate window"),window.Title+"\n"+Localization.Text(detail));
            }
        }
        catch(Exception ex){if(!disposed&&!fixture){app.Store.Log(ex);app.Notify(Localization.Text("Could not activate window"),window.Title);}}
        finally{if(!disposed)RefreshAfterAction();}
    }
    // One animation shows at a time and a newer action cancels an unfinished one, so only the last window
    // is animated. The others go down at once instead of being left open.
    internal void MinimizeAll(System.Collections.Generic.IReadOnlyList<DockWindow> windows,DockGenieAnchor? genie=null)
    {
        for(int i=0;i<windows.Count;i++)Minimize(windows[i],i==windows.Count-1?genie:null);
    }
    internal void Minimize(DockWindow window,DockGenieAnchor? genie=null)
    {
        int sequence=++windowActionSequence;StopDockGenie();
        if(!fixture)
        {
            if(genie is {} anchor&&DockGenieAllowed(anchor)){MinimizeWithDockGenie(window,anchor,sequence);return;}
            DockWindowCatalog.Minimize(window);
        }
        RefreshAfterAction();
    }
    // The list goes from the front window to the back one, so its first is the one used last.
    internal void Raise(IReadOnlyList<DockWindow> group){if(!fixture&&!disposed)DockWindowCatalog.Raise(group.FirstOrDefault(w=>!w.Minimized)??group[0]);}
    internal void CloseWindow(DockWindow window){windowActionSequence++;StopDockGenie();dockGenieSnapshots.Forget(window.Handle);if(!fixture)DockWindowCatalog.Close(window);RefreshAfterAction();}
    internal void EndApplication(DockWindow window)
    {
        windowActionSequence++;StopDockGenie();
        if(!fixture)
        {
            try{DockProcessTermination.End(window);}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                string detail=ex is InvalidOperationException?ex.Message:"Windows denied the request or the application is no longer available.";
                app.Notify(Localization.Text("Could not end application"),window.Title+"\n"+Localization.Text(detail));
            }
        }
        RefreshAfterAction();
    }
    internal void AddPin(Shortcut pin,int index=-1,DockSurface? source=null)
    {
        var s=SurfacePreferences(source);
        if(!DockPinPolicy.Valid(pin)||s.MayDockPins.Count>=60||s.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(DockPinPolicy.Identity(pin),StringComparison.OrdinalIgnoreCase)))return;
        var copy=new Shortcut{Name=pin.Name,Target=pin.Target,AppId=pin.AppId};
        if(index<0)s.MayDockPins.Add(copy);else s.MayDockPins.Insert(Math.Clamp(index,0,s.MayDockPins.Count),copy);app.ChangeSettings();
    }
    internal void RemovePin(string identity,DockSurface? source=null)
    {if(SurfacePreferences(source).MayDockPins.RemoveAll(p=>DockPinPolicy.Identity(p).Equals(identity,StringComparison.OrdinalIgnoreCase))>0)app.ChangeSettings();}
    internal void MovePin(string identity,int index,DockSurface? source=null)
    {if(DockPinPolicy.Move(SurfacePreferences(source).MayDockPins,identity,index))app.ChangeSettings();}
    internal void AddPaths(IEnumerable<string> paths,int index=-1,DockSurface? source=null)
    {
        if(fixture)return;bool changed=false;var s=SurfacePreferences(source);
        foreach(string path in paths.Take(60))
        {
            var pin=new Shortcut{Name=Path.GetFileNameWithoutExtension(path.TrimEnd('\\','/')),Target=path};
            if(!DockPinPolicy.Valid(pin)||!File.Exists(path)&&!Directory.Exists(path))continue;
            if(s.MayDockPins.Count<60&&!s.MayDockPins.Any(x=>DockPinPolicy.Identity(x).Equals(DockPinPolicy.Identity(pin),StringComparison.OrdinalIgnoreCase))){if(index<0)s.MayDockPins.Add(pin);else {index=Math.Clamp(index,0,s.MayDockPins.Count);s.MayDockPins.Insert(index++,pin);}changed=true;}
        }
        if(changed)app.ChangeSettings();
    }
    internal void PickApp(Window owner,DockSurface? source=null){if(!fixture)new AppPicker(owner,pin=>AddPin(pin,source:source??owner as DockSurface)).Show();}
    internal void PickFile(Window owner,DockSurface? source=null)
    {
        if(fixture)return;var picker=new Microsoft.Win32.OpenFileDialog{Title=Localization.Text("Add file or application"),Filter=Localization.Text("All files")+"|*.*",Multiselect=true};
        if(picker.ShowDialog(owner)==true)AddPaths(picker.FileNames,source:source??owner as DockSurface);
    }
    internal void PickFolder(Window owner,DockSurface? source=null)
    {
        if(fixture)return;var picker=new Microsoft.Win32.OpenFolderDialog{Title=Localization.Text("Add folder")};
        if(picker.ShowDialog(owner)==true)AddPaths([picker.FolderName],source:source??owner as DockSurface);
    }
    internal void OpenSettings(DockSurface? source=null)
    {
        app.ShowSettings("MayDock");
        if(Settings.MayDockIndependentDisplays&&source?.SurfaceSettings is MayDockDisplayProfile profile)app.ActiveSettingsWindow?.OpenMayDockProfile(profile.MonitorId);
    }
    internal void OpenStageSettings(MayStageWindow source)
    {
        app.ShowSettings("MayStage");
        if(Settings.MayDockIndependentDisplays&&source.SurfaceSettings is MayDockDisplayProfile profile)app.ActiveSettingsWindow?.OpenMayStageProfile(profile.MonitorId);
    }
    internal void MarkFind(bool open){foreach(var dock in sessions.Values.Select(s=>s.Dock).Append(Dock).Distinct())dock?.MarkFind(open);}
    internal void OpenStart()=>app.ToggleStartFromDock();
    // The dock on the wanted display, otherwise the first one there is.
    internal StartDockAnchor? StartAnchor(string monitor)
        =>(sessions.Values.Select(s=>s.Dock).FirstOrDefault(d=>d?.Monitor==monitor)??Dock)?.StartAnchor();
    internal void OpenRecycleBin()
    {if(!fixture)_=app.Launch(()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe","shell:RecycleBinFolder"){UseShellExecute=true})?.Dispose());}
    internal void SetFixture(DockWindow[] entries)
    {if(!fixture)throw new InvalidOperationException();windows=entries;UpdateSurfaces();Evaluate();}
    public void Dispose()
    {
        if(disposed)return;disposed=true;StopEvents();app.SettingsChanged-=Configure;if(app.WindowsShell!=null)app.WindowsShell.Changed-=Configure;visibility.Changed-=OnVisibility;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=DisplaysChanged;
        StopDockGenie();DisposeLibrary();foreach(var session in sessions.Values)session.Dispose();sessions.Clear();windows=[];
    }
    private delegate void DesktopEvent(IntPtr hook,uint type,IntPtr hwnd,int objectId,int childId,uint thread,uint time);
    [DllImport("user32.dll")]private static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,DesktopEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(IntPtr hook);
}

internal abstract class DockSurface:StableWindow
{
    protected readonly MayDockCoordinator coordinator;
    protected readonly App app;
    private IntPtr hwnd;
    private Rect lastPixels=Rect.Empty,slideStart=Rect.Empty,slideTarget=Rect.Empty;
    private Geometry? clippedSource;
    private Geometry clippedContour=Geometry.Empty;
    private Rect clippedBounds=Rect.Empty;
    private bool disposed,requestedVisible,sliding;
    private string screenEdge="Bottom";
    private readonly double fallbackRadius;
    private readonly DispatcherTimer slideTimer;
    private long slideStamp;
    private double slideDuration;
    protected virtual bool AnimateVisibility=>this is MayDockWindow or MayStageWindow;
    protected virtual Geometry SurfaceContour()=>Content is SurfaceBorder border?border.Contour:new RectangleGeometry(new Rect(0,0,Math.Max(1,ActualWidth),Math.Max(1,ActualHeight)),fallbackRadius,fallbackRadius);
    private string monitor="";
    internal string Monitor=>monitor;
    internal IMayDockSurfaceSettings SurfaceSettings {get;}
    internal Rect DesiredPixels {get;private set;}=Rect.Empty;
    internal Rect WorkPixels {get;private set;}=Rect.Empty;
    internal Rect ScreenPixels {get;private set;}=Rect.Empty;
    internal double Scale {get;private set;}=1;
    internal bool Sliding=>sliding;
    internal bool MenuOpen {get;set;}
    internal bool Dragging {get;set;}
    internal bool Pressing {get;set;}
    protected DockSurface(MayDockCoordinator coordinator,App app,bool transparent,double radius,bool nativeBackdrop=true,IMayDockSurfaceSettings? surfaceSettings=null)
    {
        this.coordinator=coordinator;this.app=app;SurfaceSettings=surfaceSettings??app.Settings;fallbackRadius=radius;slideTimer=new(DispatcherPriority.Render,Dispatcher){Interval=TimeSpan.FromMilliseconds(16)};slideTimer.Tick+=(_,_)=>SlideTick();WindowStyle=WindowStyle.None;AllowsTransparency=transparent;ResizeMode=ResizeMode.NoResize;
        Background=transparent?System.Windows.Media.Brushes.Transparent:UI.Brush("#1B2027");Topmost=true;ShowActivated=false;ShowInTaskbar=false;
        WindowStartupLocation=WindowStartupLocation.Manual;
        MayFinderGlass.Attach(this,radius,EffectiveContour,nativeBackdrop);
        SourceInitialized+=(_,_)=>
        {
            hwnd=new System.Windows.Interop.WindowInteropHelper(this).Handle;
            Native.SetWindowLong(hwnd,-20,Native.GetWindowLong(hwnd,-20)|0x80|(this is MayStageWindow?0x08000000:0));
            System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.AddHook(MouseActivation);
            PlaceAt(sliding?slideStart:DesiredPixels);
        };
        Closing+=(_,e)=>{if(!disposed&&!app.Quitting){e.Cancel=true;SetVisible(false);}};
    }
    private IntPtr MouseActivation(IntPtr window,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x21) // WM_MOUSEACTIVATE precedes WPF mouse/button handling.
        {
            if(this is MayStageWindow stage)
            {
                stage.CaptureMouseActivation(lparam);handled=true;return new(3); // MA_NOACTIVATE: previews keep the actual app foreground.
            }
            if(this is MayDockWindow dock&&dock.CaptureMouseActivation(window,lparam))
            {
                handled=true;return new(3); // MA_NOACTIVATE: keep the task foreground through the toggle click.
            }
        }
        else if(this is MayStageWindow stage)
        {
            if(message is 0x201 or 0x203)handled=stage.CaptureMouseDown(window,lparam);
            else if(message==0x202)handled=stage.CaptureMouseUp(window,lparam);
            else if(message==0x207)handled=stage.CaptureMiddleDown(lparam);
            else if(message==0x208)handled=stage.CaptureMiddleUp(lparam);
            else if(message==0x200)stage.TrackNativePress(lparam,(wparam.ToInt64()&1)!=0);
            else if(message is 0x215 or 0x1f||message==0x2a3&&!stage.KeepNativePressOnLeave)stage.CancelNativePress(); // capture changed, cancel mode, uncaptured mouse leave
        }
        return IntPtr.Zero;
    }
    protected void Layout(string monitor,string edge,double width,double height,bool respectTaskbar=true,double offsetX=0,double offsetY=0)
    {
        var screen=coordinator.ResolveDisplay(monitor);this.monitor=screen.Id;
        Scale=screen.Scale;ScreenPixels=screen.Bounds;WorkPixels=respectTaskbar&&app.WindowsShell?.Hidden!=true?screen.WorkArea:screen.Bounds;
        screenEdge=edge;var previous=DesiredPixels;DesiredPixels=DockPanelOptions.Offset(DockPlacement.Place(WorkPixels,width*Scale,height*Scale,edge,8*Scale),WorkPixels,offsetX*Scale,offsetY*Scale,8*Scale);
        // A window in sight takes its new place and size in one step. Width and Height would each resize and redraw it once more; they follow by themselves.
        if(previous!=DesiredPixels&&!sliding&&IsVisible&&hwnd!=IntPtr.Zero){PlaceAt(DesiredPixels);return;}
        Width=DesiredPixels.Width/Scale;Height=DesiredPixels.Height/Scale;
        if(previous==DesiredPixels)return;
        if(sliding)BeginSlide(requestedVisible,true);else if(IsVisible)PlaceAt(DesiredPixels);
    }
    protected double AvailableLength(string monitor,bool horizontal,bool respectTaskbar=true)
    {
        var target=coordinator.ResolveDisplay(monitor);
        var r=respectTaskbar&&app.WindowsShell?.Hidden!=true?target.WorkArea:target.Bounds;return (horizontal?r.Width:r.Height)/target.Scale-20;
    }
    private void PlaceAt(Rect target)
    {
        if(hwnd==IntPtr.Zero||target.IsEmpty||target==lastPixels)return;
        // Compare physical pixels: subpixel easing steps must not produce
        // repeated native moves at the end of a finite transition.
        target=new(Math.Round(target.X),Math.Round(target.Y),Math.Round(target.Width),Math.Round(target.Height));
        if(target==lastPixels)return;
        var previous=lastPixels;lastPixels=target;uint flags=0x10|0x200;if(!previous.IsEmpty)flags|=4;
        if(!previous.IsEmpty&&Math.Round(previous.Width)==Math.Round(target.Width)&&Math.Round(previous.Height)==Math.Round(target.Height))flags|=1;
        Native.SetWindowPos(hwnd,new(-1),(int)Math.Round(target.X),(int)Math.Round(target.Y),(int)Math.Round(target.Width),(int)Math.Round(target.Height),flags);
    }
    private Geometry EffectiveContour()
    {
        var shape=SurfaceContour();if(!sliding||lastPixels.IsEmpty||ScreenPixels.Contains(lastPixels))return shape;
        var intersection=Rect.Intersect(lastPixels,ScreenPixels);
        if(intersection.IsEmpty||intersection.Width<=0||intersection.Height<=0)return Geometry.Empty;
        var local=new Rect((intersection.X-lastPixels.X)/Scale,(intersection.Y-lastPixels.Y)/Scale,intersection.Width/Scale,intersection.Height/Scale);
        // Transparent magnification reserve may cross the edge before any
        // visible content does. Keep the original contour in that case.
        if(local.Contains(shape.Bounds))return shape;
        local=Rect.Intersect(local,shape.Bounds);
        if(local.IsEmpty||local.Width<=0||local.Height<=0)return Geometry.Empty;
        // Native move/size notifications and queued shape requests can ask
        // several times for the same clip. Preserve identity for Glass's
        // existing region cache instead of flattening it on each request.
        if(ReferenceEquals(shape,clippedSource)&&local==clippedBounds)return clippedContour;
        clippedSource=shape;clippedBounds=local;
        clippedContour=Geometry.Combine(shape,new RectangleGeometry(local),GeometryCombineMode.Intersect,null);
        if(clippedContour.CanFreeze)clippedContour.Freeze();return clippedContour;
    }
    private Rect HiddenPixels()=>DockPlacement.Hidden(DesiredPixels,ScreenPixels,screenEdge,2*Scale);
    private bool CanAnimate=>AnimateVisibility&&Motion.Enabled&&!Motion.SimplifyEffects&&!coordinator.Headless;
    private void BeginSlide(bool visible,bool retarget=false)
    {
        double remaining=retarget&&sliding?Math.Max(1,slideDuration-System.Diagnostics.Stopwatch.GetElapsedTime(slideStamp).TotalMilliseconds):0;
        slideStart=lastPixels.IsEmpty?(visible?HiddenPixels():DesiredPixels):lastPixels;slideTarget=visible?DesiredPixels:HiddenPixels();
        if(slideStart==slideTarget){FinishSlide();return;}
        slideTimer.Interval=TimeSpan.FromMilliseconds(1000d/Math.Clamp(Motion.ActionFrameLimit,30,180));
        // A reversed partial slide covers only its remaining distance. Layout
        // retargets keep the current deadline rather than repeatedly adding a
        // complete easing tail while source dimensions settle.
        slideDuration=remaining>0?remaining:DockPlacement.SlideDuration(slideStart,slideTarget,DesiredPixels,HiddenPixels(),SurfaceSettings.MayDockHideAnimationMs);
        slideStamp=System.Diagnostics.Stopwatch.GetTimestamp();sliding=true;
        if(!slideTimer.IsEnabled)slideTimer.Start();
    }
    private void SlideTick()
    {
        if(disposed||!sliding){slideTimer.Stop();return;}
        double t=System.Diagnostics.Stopwatch.GetElapsedTime(slideStamp).TotalMilliseconds/Math.Max(1,slideDuration);
        PlaceAt(DockPlacement.Interpolate(slideStart,slideTarget,t));
        if(t>=1)FinishSlide();
    }
    private void FinishSlide()
    {
        slideTimer.Stop();sliding=false;
        if(requestedVisible){PlaceAt(DesiredPixels);return;}
        BeforeHide();if(IsVisible)Hide();lastPixels=Rect.Empty;
    }
    internal void SetVisible(bool value,bool immediate=false)
    {
        if(disposed)return;
        if(immediate||!CanAnimate)
        {
            if(requestedVisible==value&&!sliding&&IsVisible==value)return;
            requestedVisible=value;slideTimer.Stop();sliding=false;
            if(value){if(!IsVisible)Show();lastPixels=Rect.Empty;PlaceAt(DesiredPixels);MayFinderGlass.Apply(this);}
            else if(IsVisible){BeforeHide();Hide();lastPixels=Rect.Empty;}
            return;
        }
        if(requestedVisible==value&&(sliding||IsVisible==value))return;
        requestedVisible=value;
        if(value)
        {
            if(!IsVisible){slideStart=HiddenPixels();lastPixels=Rect.Empty;sliding=true;Show();PlaceAt(slideStart);MayFinderGlass.Apply(this);}
            BeginSlide(true);
        }
        else if(IsVisible)
        {
            OnHideStarted();BeginSlide(false);
        }
    }
    protected virtual void OnHideStarted(){if(this is MayDockWindow)BeforeHide();}
    protected virtual void BeforeHide(){}
    internal virtual void DisposeSurface(){if(disposed)return;disposed=true;slideTimer.Stop();sliding=false;BeforeHide();Close();}
    protected void ShowMenu(FrameworkElement anchor,ContextMenu menu)
    {menu.PlacementTarget=anchor;menu.Background=MayFinderAppearance.Surface;menu.Foreground=MayFinderAppearance.Ink;menu.BorderBrush=MayFinderAppearance.Line;menu.Opened+=(_,_)=>MenuOpen=true;menu.Closed+=(_,_)=>MenuOpen=false;anchor.ContextMenu=menu;menu.IsOpen=true;}
}
