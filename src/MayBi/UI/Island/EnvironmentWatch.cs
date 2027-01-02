using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace MayBi;

// Maximize, restore, minimize and foreground switches re-evaluate automatic tucking right away
// instead of waiting for the two-second runtime tick.
public sealed partial class OverlayWindow
{
    private delegate void WinEventProc(IntPtr hook,uint eventType,IntPtr hwnd,int idObject,int idChild,uint thread,uint time);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint eventMin,uint eventMax,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    private const uint EventForeground=0x0003,EventMinimizeStart=0x0016,EventMinimizeEnd=0x0017,EventLocationChange=0x800B,OutOfContextSkipOwnProcess=0x0000|0x0002;
    private readonly DispatcherTimer environmentDebounce=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(120)};
    private WinEventProc? environmentCallback=null;
    private IntPtr foregroundHook=IntPtr.Zero,minimizeHook=IntPtr.Zero,locationHook=IntPtr.Zero;
    private bool revealOverride;
    private VisibilityCoordinator? environmentVisibility;
    private bool gameSuppressed;
    private bool fullscreenMasked,forcedAway;
    private bool ForcedAway=>environmentVisibility?.Current is {} now&&(now.Forced&&!now.FullscreenRevealed||now.ForcedTuck)&&
        now.Monitor==Native.ChooseScreen(app.Settings).DeviceName;
    // The alert at the front waits, unexpired, until forced hiding ends.
    private bool NoticeHeld=>ForcedAway&&app.Notifications.Current is {} notice&&!ForcedHidePolicy.Passes(app.Settings,notice);
    private void PromotePassingNotice()
    {if(ForcedAway&&!noticeShowing)app.Notifications.Promote(notice=>ForcedHidePolicy.Passes(app.Settings,notice));}
    // Lets the island, and nothing else, out of the mask while a passing alert is on it.
    internal bool PassingNotice=>noticeShowing&&!hintShown;
    private readonly PetWindowReactionTracker petWindowReactions = new();
    internal bool GameSuppressed=>gameSuppressed;
    internal bool HiddenByFullscreen=>gameSuppressed||fullscreenMasked;
    internal void SetGameVisualPause(bool paused)
    {if(paused){StopLiveRendering();liveTick.Stop();}else ConfigureLiveActivity();}
    internal bool? DiagnosticVisibilityEngaged {get;set;}
    private bool EnvironmentRulesActive=>app.Settings.HideMaximized || app.Settings.HideFullscreen;
    private void InitializeEnvironmentWatch()
    {
        FullscreenSurfaceVisibility.Register(this,()=>surface.Contour);
        environmentDebounce.Tick+=(_,_)=>{environmentDebounce.Stop();if(IsLoaded && !displayRecoveryDisposed)CheckEnvironment();};
        environmentVisibility=VisibilityCoordinator.For(app);environmentVisibility.Changed+=SharedEnvironmentChanged;
        app.SettingsChanged+=ConfigureEnvironmentWatch;ConfigureEnvironmentWatch();
    }
    internal void QueueEnvironmentCheck(){if(displayRecoveryDisposed)return;environmentVisibility?.Request();}
    private void SharedEnvironmentChanged(VisibilitySnapshot snapshot)
    {
        if(!IsLoaded||displayRecoveryDisposed)return;
        ObserveModeContrastEnvironment(snapshot);
        var screen=Native.ChooseScreen(app.Settings);
        bool masked=snapshot.FullscreenManaged&&!snapshot.FullscreenRevealed&&snapshot.Monitor==screen.DeviceName;
        if(masked&&!fullscreenMasked)
        {
            Collapse();StopHoverTimers();
            if(IsMouseCaptureWithin)System.Windows.Input.Mouse.Capture(null);
        }
        fullscreenMasked=masked;
        bool suppress=snapshot.GameOn(screen)&&!snapshot.ForcedTuck;
        bool away=ForcedAway;
        if(forcedAway!=away)
        {
            forcedAway=away;
            // Alerts that waited while MayBi was hidden arrive now.
            if(!away)Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(RefreshNotice));
        }
        if(gameSuppressed!=suppress)
        {
            gameSuppressed=suppress;
            if(suppress)
            {
                Collapse();outside?.Dispose();outside=null;motion.Dispose();tuckMotion.Dispose();CancelSynchronizedTuck();
                StopLiveRendering();liveTick.Stop();StopHoverTimers();pointerCheck.Stop();StopFollowSlide();ClearFeedback();
                Hide();RefreshActivitiesVisibility();
            }
            else if(!userHidden)
            {
                // Resume from the settled compact shape, never from an old
                // partially expanded frame that was hidden during play.
                motion.Snap(surface,IslandSurface.SurfaceWidthProperty,ClosedSurfaceWidth);
                motion.Snap(surface,IslandSurface.SurfaceHeightProperty,app.Settings.Height);
                motion.Snap(surface,IslandSurface.GlassLiftProperty,0);
                Show();ConfigureDisplayFollow();ConfigureLiveActivity();Update();RefreshActivitiesVisibility();
            }
        }
        if(!gameSuppressed)CheckEnvironment();
        if (!app.DiagnosticMode && !DiagnosticRun && petWindowReactions.Observe(snapshot, screen.DeviceName) is PetCue cue)
            app.PetEvent(cue);
    }
    private void ConfigureEnvironmentWatch()=>environmentVisibility?.Request();
    private void EnvironmentEvent(IntPtr hook,uint eventType,IntPtr hwnd,int idObject,int idChild,uint thread,uint time)
    {
        // Location changes fire for every moving window and caret; only the active window's frame matters.
        if(idObject!=0 || idChild!=0)return;
        if(eventType==EventLocationChange && hwnd!=Native.GetForegroundWindow())return;
        QueueEnvironmentCheck();
    }
    private void StopEnvironmentWatch()
    {
        foreach(var hook in new[]{foregroundHook,minimizeHook,locationHook})if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
        foregroundHook=minimizeHook=locationHook=IntPtr.Zero;environmentDebounce.Stop();
        if(environmentVisibility!=null)environmentVisibility.Changed-=SharedEnvironmentChanged;environmentVisibility=null;CancelSynchronizedTuck();
        GC.KeepAlive(environmentCallback);
    }
    // An override created by opening the panel lasts only while it is open; closing it lets
    // "Tuck above maximized/fullscreen apps" apply again to the same app.
    private void ReleaseRevealOverride()
    {
        if(!revealOverride)return;
        revealOverride=false;visibilityOverride=IntPtr.Zero;QueueEnvironmentCheck();
    }
}
