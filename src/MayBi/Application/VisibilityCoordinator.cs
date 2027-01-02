using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed record VisibilitySnapshot(long Sequence,long Timestamp,IntPtr Foreground,IntPtr ExternalForeground,IntPtr RuleWindow,
    Rect Frame,Rect WindowBounds,string Monitor,bool Maximized,bool Eligible,bool Game=false,bool FullscreenManaged=false,bool FullscreenRevealed=false,bool Captioned=false,
    bool Forced=false,bool ForcedTuck=false)
{
    internal static readonly VisibilitySnapshot Empty=new(0,0,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,Rect.Empty,Rect.Empty,"",false,false);
    internal bool GameOn(Forms.Screen screen)=>GameOn(screen.DeviceName);
    // Unknown borderless games (and fullscreen video) should not keep costly
    // background UI sampling alive just because they have no recognised SDK.
    internal bool PauseBackgroundWork=>Eligible&&(Game||FullscreenManaged)&&!FullscreenRevealed;
    internal bool GameOn(string monitor)=>Eligible&&Game&&!FullscreenManaged&&Monitor==monitor;
    internal bool Covers(Forms.Screen screen,bool fullscreen,bool maximized)=>Covers(screen.DeviceName,new Rect(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height),new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height),fullscreen,maximized);
    internal bool Covers(string monitor,Rect display,Rect work,bool fullscreen,bool maximized)=>Eligible&&monitor==Monitor&&!FullscreenRevealed&&
        (maximized&&(Maximized||ContainsWithTolerance(Frame,work,2))||fullscreen&&ContainsWithTolerance(WindowBounds,display,0));
    private static bool ContainsWithTolerance(Rect outer,Rect inner,double tolerance)=>!outer.IsEmpty&&outer.Left<=inner.Left+tolerance&&outer.Top<=inner.Top+tolerance&&outer.Right>=inner.Right-tolerance&&outer.Bottom>=inner.Bottom-tolerance;
}

internal sealed class VisibilityDecisionPump
{
    private readonly Func<VisibilitySnapshot> capture;private readonly Action<Action> schedule;private readonly Action flush;private bool queued;
    internal VisibilitySnapshot Current {get;private set;}=VisibilitySnapshot.Empty;
    internal bool IsDispatching {get;private set;}
    internal event Action<VisibilitySnapshot>? Changed;
    internal VisibilityDecisionPump(Func<VisibilitySnapshot> capture,Action<Action> schedule){this.capture=capture;this.schedule=schedule;flush=Flush;}
    internal void Request(){if(queued||IsDispatching)return;queued=true;schedule(flush);}
    private void Flush(){queued=false;Publish(capture());}
    internal void Publish(VisibilitySnapshot snapshot){Current=snapshot;IsDispatching=true;try{Changed?.Invoke(snapshot);}finally{IsDispatching=false;}}
}

// Validate each distinct foreground candidate once per capture. The retained
// window is never trusted from an older capture: it might have disappeared
// under a transient shell window or after a virtual desktop switch.
internal readonly record struct VisibilityForegroundSelection(IntPtr External,IntPtr Retained,IntPtr Rule)
{
    internal static VisibilityForegroundSelection Resolve(IntPtr foreground,bool transient,IntPtr retained,Func<IntPtr,bool> isExternal)
    {
        if(!transient&&foreground!=IntPtr.Zero&&isExternal(foreground))return new(foreground,foreground,foreground);
        if(retained==IntPtr.Zero||!transient&&retained==foreground||!isExternal(retained))retained=IntPtr.Zero;
        return new(IntPtr.Zero,retained,transient?retained:IntPtr.Zero);
    }
}

// One foreground/location/minimize source and one coalesced UI decision turn for
// island, Finder, Start and pins. No continuously running visibility poll timer.
internal sealed class VisibilityCoordinator:IDisposable
{
    private static readonly ConditionalWeakTable<App,VisibilityCoordinator> instances=new();
    internal static VisibilityCoordinator For(App app)=>instances.GetValue(app,static owner=>new(owner));
    private readonly App app;private readonly bool isolated;private bool disposed;private long sequence;private IntPtr lastExternal,lastFront;private readonly VisibilityDecisionPump pump;
    private readonly ForegroundGameDetector games;
    private readonly FullscreenSurfaceVisibility fullscreen;
    private readonly NativeEvent callback;private IntPtr foregroundHook,locationHook,minimizeHook;
    internal VisibilitySnapshot Current=>pump.Current;
    internal bool IsDispatching=>pump.IsDispatching;
    // Why the window in front counts as a game ("Steam library", "Game engine"...), or null.
    internal string? GameReason(IntPtr window)=>disposed?null:games.Reason(window);
    internal event Action<VisibilitySnapshot>? Changed;
    // Windows reports every step of the pointer and of the caret as a move too, once for each hook that asked,
    // so the dock listens to this one instead of adding its own.
    internal event Action<uint,IntPtr>? WindowMoved;
    private delegate void NativeEvent(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time);
    [DllImport("user32.dll",EntryPoint="SetWinEventHook")]private static extern IntPtr Hook(uint first,uint last,IntPtr module,NativeEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll",EntryPoint="UnhookWinEvent")]private static extern bool Unhook(IntPtr hook);
    [DllImport("user32.dll",EntryPoint="IsZoomed")]private static extern bool Zoomed(IntPtr window);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]private static extern int FrameBounds(IntPtr window,int attribute,out Native.Rect rect,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]private static extern int Cloaked(IntPtr window,int attribute,out int value,int size);
    private VisibilityCoordinator(App app)
    {
        this.app=app;isolated=Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--isolated-diagnostics");callback=OnEvent;
        fullscreen=new(app,isolated,Request);
        pump=new(Capture,action=>app.Dispatcher.BeginInvoke(DispatcherPriority.Render,action));pump.Changed+=Publish;
        games=new(action=>{if(!disposed&&!app.Dispatcher.HasShutdownStarted)app.Dispatcher.BeginInvoke(DispatcherPriority.Background,action);},Request);
        app.SettingsChanged+=Request;app.Exit+=Exit;
        if(!isolated)
        {
            foregroundHook=Hook(3,3,IntPtr.Zero,callback,0,0,2);locationHook=Hook(0x800B,0x800B,IntPtr.Zero,callback,0,0,2);minimizeHook=Hook(0x16,0x17,IntPtr.Zero,callback,0,0,2);
            lastFront=WindowInFront();pump.Publish(Capture());Request();
        }
    }
    private void OnEvent(IntPtr hook,uint kind,IntPtr window,int objectId,int childId,uint thread,uint time)
    {
        if(objectId!=0||childId!=0)return;
        if(kind!=3)WindowMoved?.Invoke(kind,window);else if(!OwnPanel(window))lastFront=window;
        if(kind==0x800B&&window!=Native.GetForegroundWindow())return;Request();
    }
    // The window the person works in, for a panel of MayBi that gives the keyboard back when it closes. While the dock or the corner
    // is pressed Windows names no window, or the dock itself, so then it is the last one that was in front, the desktop too.
    internal IntPtr WindowInFront()
    {
        var now=Native.GetForegroundWindow();if(now!=IntPtr.Zero&&!OwnPanel(now))return now;
        return lastFront!=IntPtr.Zero&&Native.IsWindowVisible(lastFront)&&!Native.IsIconic(lastFront)?lastFront:IntPtr.Zero;
    }
    private static bool OwnPanel(IntPtr window)=>DockWindowCatalog.Identity(window).Pid==Environment.ProcessId&&(Native.GetWindowLong(window,-20)&0x80)!=0;
    internal void Request()
    {
        if(disposed||isolated||app.Dispatcher.HasShutdownStarted)return;pump.Request();
    }
    private VisibilitySnapshot Capture()
    {
        var foreground=Native.GetForegroundWindow();bool transient=Native.ForegroundIsTransientShellOrOwn(foreground);
        var selected=VisibilityForegroundSelection.Resolve(foreground,transient,lastExternal,Native.IsExternalWindow);
        var external=selected.External;lastExternal=selected.Retained;var rule=selected.Rule;
        bool eligible=rule!=IntPtr.Zero&&!(Cloaked(rule,14,out int hidden,4)==0&&hidden!=0);
        Rect frame=Rect.Empty,bounds=Rect.Empty;string monitor="";bool maximized=false;
        if(eligible&&Native.GetWindowRect(rule,out var raw))
        {
            bounds=Convert(raw);if(FrameBounds(rule,9,out var painted,Marshal.SizeOf<Native.Rect>())!=0)painted=raw;frame=Convert(painted);
            monitor=Forms.Screen.FromHandle(rule).DeviceName;maximized=Zoomed(rule);
        }
        bool game=games.IsGame(eligible?rule:IntPtr.Zero);
        bool captioned=eligible&&(Native.GetWindowLong(rule,-16)&0x00C00000)!=0;
        return ManageFullscreen(new(++sequence,Environment.TickCount64,foreground,external,rule,frame,bounds,monitor,maximized,eligible,game,Captioned:captioned));
    }
    private VisibilitySnapshot ManageFullscreen(VisibilitySnapshot snapshot)
    {
        if(app.InterfaceHidden)
        {
            fullscreen.Prepare(FullscreenSurfaceVisibility.Everywhere,IntPtr.Zero);
            return snapshot with{FullscreenManaged=true,FullscreenRevealed=fullscreen.Revealed,Forced=false,ForcedTuck=false};
        }
        // Maximized browsers on auto-hide-taskbar desktops can cover the exact
        // display rectangle while retaining their title frame. They keep the
        // existing maximized tuck preferences rather than the fullscreen mask.
        bool manual=app.Settings.VideoModeEnabled&&app.Settings.VideoHideSurfaces&&snapshot.Eligible;
        // No monitor lookup is needed on the normal captioned/disabled path.
        bool forced=app.Settings.ForcedHideMode!="Off"&&snapshot.Eligible&&ForcedHidden(snapshot);
        // With "hide the other panels" off, only the island leaves and nothing is masked.
        bool tuckOnly=forced&&!app.Settings.ForcedHideSurfaces&&!manual;
        manual|=forced&&!tuckOnly;
        var screen=manual||app.Settings.HideFullscreen&&snapshot.Eligible&&!snapshot.Captioned?Array.Find(Forms.Screen.AllScreens,item=>item.DeviceName==snapshot.Monitor):null;
        bool managed=screen!=null&&!tuckOnly&&(manual||app.Settings.HideFullscreen&&!snapshot.Captioned&&(snapshot with{FullscreenRevealed=false}).Covers(screen,true,false));
        fullscreen.Prepare(managed?snapshot.Monitor:"",snapshot.RuleWindow);
        return snapshot with{FullscreenManaged=managed,FullscreenRevealed=managed&&fullscreen.Revealed,Forced=forced&&managed,ForcedTuck=tuckOnly};
    }
    private bool ForcedHidden(VisibilitySnapshot snapshot)
    {
        var screen=Array.Find(Forms.Screen.AllScreens,item=>item.DeviceName==snapshot.Monitor);
        bool full=screen!=null&&!snapshot.Captioned&&(snapshot with{FullscreenRevealed=false}).Covers(screen,true,false);
        bool media=app.Settings.ForcedHideMode=="Media";
        return ForcedHidePolicy.Applies(app.Settings.ForcedHideMode,app.Settings.ForcedHideKinds,new(media?WindowProcess.Executable(snapshot.RuleWindow):"",
            full,snapshot.Game,media&&app.Media?.Playing==true,media?app.Media?.SourceId??"":""));
    }
    private static Rect Convert(Native.Rect rect)=>rect.Right>rect.Left&&rect.Bottom>rect.Top?new(rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top):Rect.Empty;
    private void Publish(VisibilitySnapshot snapshot)
    {
        if(!disposed)
        {
            app.SetGameForegroundPaused(app.Settings.VideoModeEnabled||snapshot.PauseBackgroundWork||app.GameBoost?.HoldsMayBiStill==true);
            Changed?.Invoke(snapshot);
            fullscreen.Apply(snapshot);
        }
    }
    internal void DiagnosticPublish(VisibilitySnapshot snapshot)
    {
        if(!isolated)throw new InvalidOperationException("Synthetic visibility requires isolated diagnostics.");pump.Publish(ManageFullscreen(snapshot));
    }
    internal void DiagnosticFullscreenPointer(Point point)
    {if(!isolated)throw new InvalidOperationException("Synthetic pointer requires isolated diagnostics.");fullscreen.TrackPointer(point,true);pump.Publish(ManageFullscreen(Current));}
    internal bool DiagnosticFullscreenCloaked(Window window)=>fullscreen.IsCloaked(window);
    internal System.Collections.Generic.IReadOnlyList<Rect> DiagnosticFullscreenWakeZones=>fullscreen.WakeZones;
    internal string DiagnosticFullscreenFocusEvidence=>fullscreen.FocusEvidence;
    private void Exit(object? sender,ExitEventArgs args)=>Dispose();
    public void Dispose()
    {
        if(disposed)return;disposed=true;app.SettingsChanged-=Request;app.Exit-=Exit;
        foreach(var hook in new[]{foregroundHook,locationHook,minimizeHook})if(hook!=IntPtr.Zero)Unhook(hook);
        foregroundHook=locationHook=minimizeHook=IntPtr.Zero;games.Dispose();fullscreen.Dispose();Changed=null;WindowMoved=null;
    }
}
