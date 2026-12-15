using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal sealed class StartSparkRimWindow : Window
{
    private readonly StartSparkRimSurface surface=new();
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

    internal void Place(Rect work,double scale,bool right)
    {
        Rect box=Strip(work,scale,right);
        Width=box.Width/scale;Height=box.Height/scale;
        Opacity=0;
        Show();
        Native.SetWindowPos(handle,new IntPtr(-1),(int)Math.Round(box.Left),(int)Math.Round(box.Top),
            (int)Math.Round(box.Width),(int)Math.Round(box.Height),0x10);
    }

    internal void ShowFrame(double progress,bool fromRight)
    {
        double seconds=StartSparkRimStory.End*Math.Clamp(progress,0,1);
        Opacity=Fade(seconds);
        surface.ShowFrame(seconds,fromRight);
    }

    internal static double Fade(double seconds) => StartSparkRimStory.Ease(
        Math.Min(seconds/.245,(StartSparkRimStory.End-seconds)/.29));
}
