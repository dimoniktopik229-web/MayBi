using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Drawing=System.Drawing;

namespace MayBi;

// The dashed line around an area while it is being recorded. It lies outside the area, lets every click
// through and is hidden from captures, so it never gets into the video.
internal sealed class RecordingFrame:Window
{
    private const double Line=2;
    private readonly Drawing.Rectangle area;
    private IntPtr handle;

    internal static bool Wanted(CaptureSource source)=>source.Display==null&&source.Window==IntPtr.Zero&&source.Bounds.Width>0&&source.Bounds.Height>0;
    // Dash, gap and radius of the approved mockup: 6, 4 and 10 at a 2 px line. A dash array counts in lines.
    internal static Rectangle Outline()=>new(){Stroke=Brushes.White,StrokeThickness=Line,StrokeDashArray=new DoubleCollection{3,2},RadiusX=10,RadiusY=10,IsHitTestVisible=false};
    // The window in pixels: the area and one line around it.
    internal static Drawing.Rectangle Place(Drawing.Rectangle area,double scale)
    {
        int line=(int)Math.Ceiling(Line*scale);
        return Drawing.Rectangle.Inflate(area,line,line);
    }

    internal RecordingFrame(Drawing.Rectangle area)
    {
        this.area=area;
        Title="MayBi recording area";WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
        Background=Brushes.Transparent;ShowInTaskbar=false;ShowActivated=false;Topmost=true;Focusable=false;IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;Left=-32000;Top=-32000;Width=1;Height=1;
        Content=Outline();
        SourceInitialized+=(_,_)=>
        {
            handle=new WindowInteropHelper(this).Handle;
            // Click-through, layered, never activated, absent from Alt+Tab, not in the recording.
            SetWindowLong(handle,-20,GetWindowLong(handle,-20)|0x20|0x80000|0x08000000|0x80);
            SetWindowDisplayAffinity(handle,0x11);
            Apply();
        };
        // Moving onto the display of the area can change the scale: place it once more with the new one.
        DpiChanged+=(_,_)=>Dispatcher.BeginInvoke(new Action(Apply));
    }

    private void Apply()
    {
        if(handle==IntPtr.Zero)return;
        var place=Place(area,VisualTreeHelper.GetDpi(this).DpiScaleX);
        SetWindowPos(handle,new IntPtr(-1),place.Left,place.Top,place.Width,place.Height,0x0010);
    }

    [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern int SetWindowLong(IntPtr window,int index,int value);
    [DllImport("user32.dll")]private static extern bool SetWindowDisplayAffinity(IntPtr window,uint affinity);
    [DllImport("user32.dll")]private static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
}
