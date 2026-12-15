using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal sealed class StartSparkRimWindow : Window
{
    private readonly StartSparkRimSurface surface=new(){FixedUnit=34};
    private Rect workArea;
    private double scale;
    private bool upper,upperLane;
    private SparkLanding landing;
    internal double Duration=>SparkRimSequence.Duration(upper,landing);
    private IntPtr handle;
    internal bool EverActivated { get; private set; }
    internal StartSparkRimWindow()
    {
        Width=Height=100;
        Title=Localization.Text("Spark");
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize;
        ShowActivated=false; ShowInTaskbar=false; Topmost=true;
        AllowsTransparency=true; Background=Brushes.Transparent; IsHitTestVisible=false;
        Content=surface;
        Activated+=(_,_)=>EverActivated=true;
        SourceInitialized+=(_,_)=>{
            handle=new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle,-20,Native.GetWindowLong(handle,-20)|0x08000000|0x20|0x80);
            HwndSource.FromHwnd(handle)?.AddHook((IntPtr h,int msg,IntPtr w,IntPtr l,ref bool done)=>{
                if(msg==0x84){done=true;return new(-1);}
                if(msg==0x21){done=true;return new(3);}
                return IntPtr.Zero;
            });
        };
    }

    // Work area and position scale refer to the selected monitor. Native
    // coordinates keep a left-hand secondary screen and mixed DPI unambiguous.
    internal static Rect Strip(Rect work,double scale,bool right)
    {
        double width=Math.Min(work.Width,720*scale),height=Math.Min(work.Height,272*scale);
        return new(right?work.Right-width:work.Left,work.Bottom-height,width,height);
    }

    internal static Rect UpperLane(Rect work,double scale,bool right)
    {
        double width=Math.Min(work.Width,210*scale);
        return new(right?work.Right-width:work.Left,work.Top,width,work.Height);
    }

    internal void Place(Rect work,double positionScale,bool right,bool fromTop,SparkLanding variant=SparkLanding.Tumble)
    {
        workArea=work;scale=positionScale;upper=upperLane=fromTop;landing=variant;
        Rect box=upper?UpperLane(work,scale,right):Strip(work,scale,right);
        Width=box.Width/scale;Height=box.Height/scale;
        Opacity=0;
        Show();
        PlaceNative(box);
    }

    private void PlaceNative(Rect box)
    {
        Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(box.Left),(int)Math.Round(box.Top),
            (int)Math.Round(box.Width),(int)Math.Round(box.Height),0x10);
    }

    internal void ShowFrame(double progress,bool fromRight)
    {
        double seconds=Duration*Math.Clamp(progress,0,1);
        // Keep the upper window narrow while Spark descends. It becomes the
        // same small bottom strip as the other launch positions after landing.
        if(upperLane&&seconds>=SparkRimSequence.Entry(true,landing))
        {
            upperLane=false;
            Rect box=Strip(workArea,scale,fromRight);
            Width=box.Width/scale;Height=box.Height/scale;
            PlaceNative(box);
        }
        Opacity=Fade(seconds,Duration);
        surface.ShowFrame(seconds,fromRight,upper,landing);
    }

    internal static double Fade(double seconds,double duration) => StartSparkRimStory.Ease(
        Math.Min(seconds/.245,(duration-seconds)/.29));
}
