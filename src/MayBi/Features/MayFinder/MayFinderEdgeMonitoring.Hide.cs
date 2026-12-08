using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed partial class MayFinderEdgeMonitoring
{
    private sealed class PinFade:Animatable
    {
        internal static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(PinFade),new PropertyMetadata(1d));
        internal double Value {get=>(double)GetValue(ValueProperty);set=>SetValue(ValueProperty,value);}
        protected override Freezable CreateInstanceCore()=>new PinFade();
    }
    // A low-level mouse hook runs on the UI thread and can hold up the system
    // cursor while WPF is shaping an animated window. Poll only while a pin
    // needs its hover corridor; this never blocks delivery of physical input.
    private readonly DispatcherTimer pointerObserver=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
    private bool pointerObserverInitialized,diagnosticPointerOnly;
    private static Rect Display(Forms.Screen screen)=>new(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height);
    private void PromotePin(Pin pin,MonitoringPinHidePlan plan,Rect rest,Rect display,double scale)
    {
        if(pin.Host!=null||rest.IsEmpty)return;
        root.Children.Remove(pin.Wrapper);pin.Wrapper.Margin=new(0);pin.Wrapper.ClipToBounds=false;
        SetRailSurface(pin,false);
        pin.Host=new(pin.Wrapper,()=>PinContour(pin,false));pin.Host.Place(rest,PinSize(pin.Id),plan,display,scale);
        RefreshContour();
    }
    private void RestoreRailPin(Pin pin,int generation)
    {
        if(disposed||pin.CustomPosition||pin.Tucked||pin.HideGeneration!=generation||pin.Host==null)return;
        if(dragPin==pin){pin.PendingRestore=true;return;}pin.PendingRestore=false;
        var host=pin.Host;host.Content=null;pin.Host=null;pin.Wrapper.Margin=new(pin.RestOffset.X,pin.RestOffset.Y,0,0);pin.Wrapper.ClipToBounds=true;
        SetRailSurface(pin,app.Settings.MayFinderMonitoringJoined);root.Children.Add(pin.Wrapper);RefreshContour();host.Close();
    }
    private void ApplyPinHide(Pin pin,bool tuck,Rect rest,Rect display,double scale)
    {
        var plan=MayFinderMonitoringHide.Plan(display,rest,scale,PinSize(pin.Id));
        var offset=tuck?plan.Offset:new Vector();double opacity=tuck&&plan.Mode==MonitoringPinHideMode.Fade?0:1;
        if(pin.Tucked==tuck&&pin.HidePlan==plan&&
            VisibilityTransition.CanKeepDestination(pin.Slide.X,offset.X,VisibilityTransition.IsActive(pin.Slide,TranslateTransform.XProperty),Motion.Enabled)&&
            VisibilityTransition.CanKeepDestination(pin.Slide.Y,offset.Y,VisibilityTransition.IsActive(pin.Slide,TranslateTransform.YProperty),Motion.Enabled)&&
            VisibilityTransition.CanKeepDestination(pin.Fade.Value,opacity,VisibilityTransition.IsActive(pin.Fade,PinFade.ValueProperty),Motion.Enabled))return;
        pin.Tucked=tuck;pin.HidePlan=plan;int generation=++pin.HideGeneration;
        if(tuck)PromotePin(pin,plan,rest,display,scale);
        Action? completed=!tuck&&!pin.CustomPosition?()=>RestoreRailPin(pin,generation):null;
        bool horizontal=plan.Mode is MonitoringPinHideMode.Left or MonitoringPinHideMode.Right,fade=plan.Mode==MonitoringPinHideMode.Fade;
        VisibilityTransition.Go(pin.Slide,TranslateTransform.XProperty,offset.X,app.Settings,horizontal?completed:null);
        VisibilityTransition.Go(pin.Slide,TranslateTransform.YProperty,offset.Y,app.Settings,!horizontal&&!fade?completed:null);
        VisibilityTransition.Go(pin.Fade,PinFade.ValueProperty,opacity,app.Settings,fade?completed:null);
        ShapePin(pin);
    }
    private void UpdatePointerObserver()
    {
        if(diagnostics||disposed){StopPointerObserver();return;}
        bool needed=false;
        for(int i=0;i<pins.Count;i++)
        {
            var pin=pins[i];if(!pin.GameSuppressed&&(pin.Host?.IsVisible??IsVisible)&&WakeEnabled(pin.Id)&&(pin.Tucked||pin.PointerNearby)){needed=true;break;}
        }
        if(!needed){StopPointerObserver();return;}if(pointerObserver.IsEnabled)return;
        if(!pointerObserverInitialized){pointerObserverInitialized=true;pointerObserver.Tick+=(_,_)=>{if(Native.CursorPoint(out var point)&&TrackPointer(new(point.X,point.Y)))visibility.Request();};}
        pointerObserver.Start();
    }
    private Rect PointerWakeBounds(Pin pin,Rect rest,Rect display,double scale)
    {
        if(rest.IsEmpty||pin.HidePlan.Mode==MonitoringPinHideMode.Fade)return rest;
        // The hook observes this small corridor without adding it to the HWND
        // region. A peek can move away while the pointer travels toward rest.
        return MayFinderMonitoringHide.Presentation(rest,display,scale,pin.HidePlan);
    }
    private bool TrackPointer(Point point)
    {
        bool changed=false;
        for(int i=0;i<pins.Count;i++)
        {
            var pin=pins[i];bool inside=!pin.GameSuppressed&&(pin.Host?.IsVisible??IsVisible)&&WakeEnabled(pin.Id)&&pin.PointerBounds.Contains(point);
            if(inside==pin.PointerNearby)continue;pin.PointerNearby=inside;changed=true;
        }
        return changed;
    }
    private void StopPointerObserver()
    {pointerObserver.Stop();}
    internal void DiagnosticPointer(Point point)
    {
        if(!diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Synthetic pointer requires isolated diagnostics.");
        diagnosticPointerOnly=true;TrackPointer(point);UpdateVisibility();widgets.RegisterEdgeDemand(VisibleDemand);
    }
    internal (Vector Translation,double Opacity,double BackdropOpacity,Geometry Contour,Rect RestBounds,Rect Presentation) DiagnosticHideState(string id)
    {
        var pin=pins.Find(pin=>pin.Id==id)??throw new InvalidOperationException("Unknown diagnostic pin.");
        return(new(pin.Slide.X,pin.Slide.Y),pin.Fade.Value,pin.Host?.BackdropOpacity??1,PinContour(pin,pin.Host==null),PinPixelBounds(pin),pin.Host==null?lastBounds:MayFinderWindow.ScreenBounds(pin.Host));
    }
    internal void DiagnosticHideProgress(string id,double progress)
    {
        if(!diagnostics)throw new InvalidOperationException("Synthetic pin progress requires diagnostics.");
        var pin=pins.Find(pin=>pin.Id==id)??throw new InvalidOperationException("Unknown diagnostic pin.");
        VisibilityTransition.DiagnosticProgress(pin.Slide,TranslateTransform.XProperty,progress);VisibilityTransition.DiagnosticProgress(pin.Slide,TranslateTransform.YProperty,progress);VisibilityTransition.DiagnosticProgress(pin.Fade,PinFade.ValueProperty,progress);
    }
    internal Window DiagnosticPinWindow(string id)
    {if(!diagnostics)throw new InvalidOperationException("Pin windows require diagnostics.");var pin=pins.Find(pin=>pin.Id==id)??throw new InvalidOperationException("Unknown diagnostic pin.");return pin.Host??(Window)this;}
}
