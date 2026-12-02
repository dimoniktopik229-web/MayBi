using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// Presentation only: no timer, sample cache, native counter or hardware reader.
internal sealed class MayFinderFloatingPin:StableWindow
{
    private HwndSource? source;private readonly Func<Geometry> contour;private Rect last=Rect.Empty,restPixels=Rect.Empty;
    internal Rect PixelBounds=>restPixels;
    internal Point RestOrigin {get;private set;}
    internal Size PresentationSize {get;private set;}
    internal double BackdropOpacity {get;private set;}=1;
    internal Rect FirstVisibleBounds {get;private set;}=Rect.Empty;
    private readonly bool diagnostics=Array.Exists(Environment.GetCommandLineArgs(),arg=>arg=="--isolated-diagnostics");
    internal MayFinderFloatingPin(FrameworkElement child,Func<Geometry> contour)
    {
        this.contour=contour;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Content=child;
        MayFinderGlass.Attach(this,12,contour);
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000080);source=HwndSource.FromHwnd(handle);source?.AddHook(Message);};
        Closed+=(_,_)=>source?.RemoveHook(Message);
    }
    private IntPtr Message(IntPtr handle,int message,IntPtr wp,IntPtr lp,ref bool handled)
    {
        if(diagnostics&&FirstVisibleBounds.IsEmpty&&(message==0x18&&wp!=IntPtr.Zero||message==0x47)&&Native.IsWindowVisible(handle)&&Native.GetWindowRect(handle,out var rect))FirstVisibleBounds=new(rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
        if(message==0x21){handled=true;return new IntPtr(3);}return IntPtr.Zero;
    }
    internal void Place(Rect pixels,Size logicalSize,MonitoringPinHidePlan? hidePlan=null,Rect? display=null,double scale=1)
    {
        if(pixels.IsEmpty)return;restPixels=pixels;
        var presentation=hidePlan.HasValue&&display.HasValue?MayFinderMonitoringHide.Presentation(pixels,display.Value,scale,hidePlan.Value):pixels;
        RestOrigin=new((pixels.X-presentation.X)/scale,(pixels.Y-presentation.Y)/scale);
        PresentationSize=hidePlan.HasValue?new(presentation.Width/scale,presentation.Height/scale):logicalSize;
        if(Content is FrameworkElement child)child.Margin=new(RestOrigin.X,RestOrigin.Y,0,0);
        if(Width!=PresentationSize.Width)Width=PresentationSize.Width;if(Height!=PresentationSize.Height)Height=PresentationSize.Height;
        var handle=new WindowInteropHelper(this).EnsureHandle();
        var rounded=new Rect(Math.Round(presentation.X),Math.Round(presentation.Y),Math.Ceiling(presentation.Width),Math.Ceiling(presentation.Height));
        if(last!=rounded){Native.SetWindowPos(handle,new IntPtr(-1),(int)rounded.X,(int)rounded.Y,(int)rounded.Width,(int)rounded.Height,0x10);last=rounded;MayFinderGlass.Shape(this);}
        if(!IsVisible)Show();MayFinderGlass.Shape(this);
    }
    internal void FadeBackdrop(double opacity){BackdropOpacity=Math.Clamp(opacity,0,1);MayFinderGlass.Opacity(this,BackdropOpacity);}
    internal bool ContainsScreenPoint(Point point)=>IsVisible&&MayFinderGlass.Contains(this,PointFromScreen(point));
}
