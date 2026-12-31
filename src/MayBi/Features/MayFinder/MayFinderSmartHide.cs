using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;
internal static class MayFinderHidePolicy
{
    internal const double Edge=3;
    internal static bool Hide(bool available,bool engaged,bool coveringMode,Rect capsule,Rect foreground)=>available&&!engaged&&(coveringMode||!foreground.IsEmpty&&capsule.IntersectsWith(foreground));
    internal static double Offset(double height,bool hide)=>hide?-Math.Max(0,height-Edge):0;
    internal static bool DismissOnSwitch(bool open,bool pairing,bool external,IntPtr openedOver,IntPtr active)=>open&&!pairing&&external&&active!=IntPtr.Zero&&active!=openedOver;
}
internal sealed partial class MayFinderWindow
{
    private delegate void FinderEvent(IntPtr hook,uint type,IntPtr hwnd,int objectId,int childId,uint thread,uint time);
    private FinderEvent? finderEvent=null;
    private IntPtr finderForegroundHook=IntPtr.Zero,finderLocationHook=IntPtr.Zero;
    private readonly DispatcherTimer hideDebounce=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(110)};
    private readonly TranslateTransform trafficSlide=new(),toolsSlide=new();
    private bool trafficTucked,toolsTucked;private double trafficTuckDestination=double.NaN,toolsTuckDestination=double.NaN;
    private VisibilityCoordinator? finderVisibility;
    internal bool? DiagnosticVisibilityEngaged {get;set;}
    internal (bool Left,bool Controls) AutomaticTuckState=>(trafficTucked,toolsTucked);
    private IntPtr openedOver;
    private MayFinderTrayMenuSession? trayContext;
    private readonly DispatcherTimer traySwitchDelay=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(80)};
    private IntPtr pendingTrayForeground;
    private bool fullscreenMasked;
    private void HandleFinderForeground(IntPtr window,bool defer=true,bool? sampledExternal=null)
    {
        if(window!=Native.GetForegroundWindow())return;
        if(trayContext?.OwnsForeground(window)==true)
        {traySwitchDelay.Stop();pendingTrayForeground=IntPtr.Zero;return;}
        // Chromium announces foreground just before MENUPOPUPSTART. Wait only
        // for a fresh popup on the exact captured owner thread, never an app main window.
        if(defer&&trayContext?.PendingForeground(window)==true)
        {pendingTrayForeground=window;traySwitchDelay.Stop();traySwitchDelay.Start();return;}
        // The normal decision already classified this exact foreground HWND.
        // Deferred responses still sample fresh state after the existing guard.
        bool external=sampledExternal??(Native.IsExternalWindow(window)&&!Native.ForegroundIsTransientShellOrOwn(window));
        if(external){lastExternal=window;if(Strip)ShowStripProgram();}
        if(MayFinderHidePolicy.DismissOnSwitch(page.Length>0,panels.PairingInProgress,external,openedOver,window))HidePanel();
    }
    private void BeginTrayContext(TrayContextTarget target,Point anchor)
    {
        traySwitchDelay.Stop();pendingTrayForeground=IntPtr.Zero;trayContext?.Dispose();trayContext=null;
        if(disposed||diagnostics||page!="tray"||!flyout.IsVisible)return;
        var bounds=ScreenBounds(flyout);
        var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)anchor.X,(int)anchor.Y)).WorkingArea;
        trayContext=MayFinderTrayMenuSession.Start(target,bounds,anchor,new Rect(area.X,area.Y,area.Width,area.Height));
    }
    private void InitializeSmartHide()
    {
        hideDebounce.Tick+=(_,_)=>{hideDebounce.Stop();UpdateSmartHide();};
        traySwitchDelay.Tick+=(_,_)=>{traySwitchDelay.Stop();var window=pendingTrayForeground;pendingTrayForeground=IntPtr.Zero;HandleFinderForeground(window,false);};
        foreach(var capsule in new[]{traffic,tools})
        {
            var slide=capsule==traffic?trafficSlide:toolsSlide;
            slide.Changed+=(_,_)=>{if(capsule.IsLoaded)MayFinderGlass.Shape(capsule);};
            capsule.MouseEnter+=(_,_)=>{hideDebounce.Stop();UpdateSmartHide();};capsule.MouseLeave+=(_,_)=>QueueSmartHide();
        }
        finderVisibility=VisibilityCoordinator.For(app);finderVisibility.Changed+=SharedFinderVisibilityChanged;
        UpdateSmartHide();
    }
    private void QueueSmartHide(){if(disposed)return;finderVisibility?.Request();}
    private void SharedFinderVisibilityChanged(VisibilitySnapshot snapshot)
    {
        if(disposed)return;
        var panelHost=flyout.IsVisible?flyout:tools;
        bool entering=snapshot.FullscreenManaged&&!snapshot.FullscreenRevealed&&System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(panelHost).Handle).DeviceName==snapshot.Monitor;
        if(entering&&!fullscreenMasked)
        {
            MayFinderDevicePicker.DismissForHost(flyout);
            HidePanel();flyout.Hide();notices?.Hide();activitySurface?.CloseReel();
            if(Mouse.Captured is DependencyObject captured&&Window.GetWindow(captured) is Window owner&&(owner==traffic||owner==tools||owner==flyout))Mouse.Capture(null);
        }
        fullscreenMasked=entering;
        if(island.GameSuppressed)
        {
            HidePanel();flyout.Hide();notices?.Hide();activitySurface?.SetVisible(false);traffic.Hide();tools.Hide();
            VisibilityTransition.Cancel(trafficSlide,TranslateTransform.YProperty);VisibilityTransition.Cancel(toolsSlide,TranslateTransform.YProperty);return;
        }
        HandleFinderForeground(snapshot.Foreground,sampledExternal:snapshot.ExternalForeground!=IntPtr.Zero&&snapshot.ExternalForeground==snapshot.Foreground);UpdateSmartHide();
    }
    private void UpdateSmartHide()
    {
        if(disposed||island.GameSuppressed||app.DesktopLibraryVisible)return;if(diagnostics&&(finderVisibility?.Current.Sequence??0)==0)return;
        var visibility=finderVisibility??=VisibilityCoordinator.For(app);if(!visibility.IsDispatching){visibility.Request();return;}
        var snapshot=visibility.Current;if(snapshot.ExternalForeground!=IntPtr.Zero)lastExternal=snapshot.ExternalForeground;
        var foreground=snapshot.RuleWindow;var frame=snapshot.Frame;
        if(Strip){HideStrip(snapshot);return;}
        if(app.Settings.MayFinderCapsuleTransparency>0)StripEnvironment(snapshot,StripScreen());
        foreach(var capsule in new[]{traffic,tools})
        {
            if(!capsule.IsLoaded||capsule.Content is not FrameworkElement surface)continue;
            var bounds=ScreenBounds(capsule);if(bounds.IsEmpty)continue;
            var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(bounds.X+bounds.Width/2),(int)bounds.Y));
            bool engaged=snapshot.FullscreenRevealed&&snapshot.Monitor==screen.DeviceName||(diagnostics&&DiagnosticVisibilityEngaged.HasValue?DiagnosticVisibilityEngaged.Value:capsule.IsMouseOver||page.Length>0||quickMenu?.IsOpen==true||panels.PairingInProgress);
            bool automatic=capsule==traffic?app.Settings.MayFinderLeftCapsuleAutoHide:app.Settings.MayFinderControlsAutoHide;
            bool hidden=MayFinderHidePolicy.Hide(island.IsVisible&&automatic,engaged,snapshot.Covers(screen,app.Settings.HideFullscreen,app.Settings.HideMaximized),bounds,frame);
            ApplyCapsuleTuck(capsule,hidden);
        }
    }
    private void ApplyCapsuleTuck(Window capsule,bool hidden)
    {
        if(capsule.Content is not FrameworkElement surface)return;
        var slide=capsule==traffic?trafficSlide:toolsSlide;surface.RenderTransform=slide;
        bool prior=capsule==traffic?trafficTucked:toolsTucked;
        if(capsule==traffic)trafficTucked=hidden;else toolsTucked=hidden;
        double destination=Strip&&(capsule==traffic?stripLeft:stripRight) is {} side?MayFinderHidePolicy.Offset(side.Box.Y+side.Box.Height,hidden):MayFinderHidePolicy.Offset(capsule.ActualHeight,hidden),previousDestination=capsule==traffic?trafficTuckDestination:toolsTuckDestination;
        if(prior==hidden&&Math.Abs(previousDestination-destination)<.001&&
            VisibilityTransition.CanKeepDestination(slide.Y,destination,VisibilityTransition.IsActive(slide,TranslateTransform.YProperty),Motion.Enabled))return;
        if(capsule==traffic)trafficTuckDestination=destination;else toolsTuckDestination=destination;
        VisibilityTransition.Go(slide,TranslateTransform.YProperty,destination,app.Settings);
        MayFinderGlass.Shape(capsule);
    }
    internal void DiagnosticSmartHide(bool hidden)
    {if(!diagnostics)throw new InvalidOperationException("Smart-hide fixtures require isolated diagnostics.");ApplyCapsuleTuck(traffic,hidden);ApplyCapsuleTuck(tools,hidden);}
    internal Rect SmartHideVisibleBounds=>SmartContour(tools).Bounds;
    private static Geometry SmartContour(Window window)
    {
        if(window.Content is not SurfaceBorder border)return Geometry.Empty;
        if(border.RenderTransform is not TranslateTransform slide||Math.Abs(slide.Y)<.01)return border.Contour;
        var shifted=border.Contour.Clone();shifted.Transform=new TranslateTransform(0,slide.Y);
        return Geometry.Combine(shifted,new RectangleGeometry(new Rect(0,0,Math.Max(1,window.ActualWidth),Math.Max(1,window.ActualHeight))),GeometryCombineMode.Intersect,null);
    }
    private void StopSmartHide(){GC.KeepAlive(finderEvent);if(finderVisibility!=null)finderVisibility.Changed-=SharedFinderVisibilityChanged;finderVisibility=null;traySwitchDelay.Stop();hideDebounce.Stop();if(finderForegroundHook!=IntPtr.Zero)FinderUnhook(finderForegroundHook);if(finderLocationHook!=IntPtr.Zero)FinderUnhook(finderLocationHook);VisibilityTransition.Cancel(trafficSlide,TranslateTransform.YProperty);VisibilityTransition.Cancel(toolsSlide,TranslateTransform.YProperty);}
    [DllImport("user32.dll",EntryPoint="SetWinEventHook")]private static extern IntPtr FinderHook(uint first,uint last,IntPtr module,FinderEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll",EntryPoint="UnhookWinEvent")]private static extern bool FinderUnhook(IntPtr hook);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]private static extern int FinderCloak(IntPtr window,int attribute,out int value,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")]private static extern int FinderFrame(IntPtr window,int attribute,out Native.Rect value,int size);
}
