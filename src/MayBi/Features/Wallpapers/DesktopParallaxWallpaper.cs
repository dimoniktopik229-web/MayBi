using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

// Parallax over an image wallpaper. Windows keeps showing the static picture; this
// own desktop child (same protocol as DesktopVideoWindow) only appears once the
// picture is ready and fades in over an identical still, so nothing flashes.
// Frames are drawn only while the picture is moving toward the pointer.
internal sealed class DesktopParallaxWallpaper:IVideoWallpaper
{
    private readonly WallpaperMonitor monitor;
    private readonly Action<Exception> failed;
    private readonly ParallaxScene scene=new();
    private readonly ParallaxDriver driver;
    private readonly Image still=new(){IsHitTestVisible=false,Stretch=Stretch.UniformToFill};
    private readonly Grid root=new(){Background=Brushes.Black,IsHitTestVisible=false};
    private readonly DispatcherTimer pointer=new(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(50)};
    private HwndSource? renderer;
    private IntPtr handle,parent;
    private bool disposed,paused,opened,shown;
    private int lastX=int.MinValue,lastY=int.MinValue;
    public bool Alive=>!disposed&&Native.IsWindow(handle)&&Native.IsWindow(parent)&&renderer!=null&&Native.IsWindow(renderer.Handle);
    public bool IsOpened=>opened;
    public WallpaperVideoSnapshot Snapshot
    {
        get
        {
            IntPtr actualParent=Native.GetParent(handle);var name=new System.Text.StringBuilder(128);Native.GetClassName(actualParent,name,name.Capacity);Native.GetWindowRect(handle,out var rect);
            var image=scene.Image as System.Windows.Media.Imaging.BitmapSource;
            return new(Alive,opened,paused,0,null,image?.PixelWidth??0,image?.PixelHeight??0,handle.ToInt64(),actualParent.ToInt64(),name.ToString(),
                Alive&&actualParent==parent&&name.ToString() is "Progman" or "WorkerW",rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
        }
    }
    internal DesktopParallaxWallpaper(string path,WallpaperMonitor monitor,string placement,ParallaxOptions options,Action<Exception> failed)
    {
        this.monitor=monitor;this.failed=failed;
        driver=new ParallaxDriver(scene){Pointer=PointerOffset};
        scene.Configure(options,placement);Configure(placement,0);
        scene.View.Opacity=0;
        root.Children.Add(still);root.Children.Add(scene.View);
        pointer.Tick+=(_,_)=>Poll();
        try
        {
            Attach();
            var parameters=new HwndSourceParameters("MayBi parallax wallpaper")
            {
                ParentWindow=handle,WindowStyle=0x40000000|0x10000000,ExtendedWindowStyle=0x08000000|0x20,
                Width=monitor.Bounds.Width,Height=monitor.Bounds.Height,HwndSourceHook=Message
            };
            renderer=new HwndSource(parameters){RootVisual=root};
            renderer.CompositionTarget.BackgroundColor=Colors.Black;
            Position();
        }
        catch{Dispose();throw;}
        // Decode and estimate depth off the UI thread; the host stays hidden meanwhile.
        int longSide=(int)Math.Ceiling(Math.Max(monitor.Bounds.Width,monitor.Bounds.Height)*1.35);
        var dispatcher=Dispatcher.CurrentDispatcher;
        Task.Run(()=>ParallaxPicture.Load(path,longSide)).ContinueWith(task=>dispatcher.BeginInvoke(()=>
        {
            if(disposed)return;
            if(task.Exception is {} error){failed(error.GetBaseException());return;}
            try{Show(task.Result);}catch(Exception ex){failed(ex);}
        }),TaskScheduler.Default);
    }
    private void Show(ParallaxPicture picture)
    {
        still.Source=picture.Image;scene.SetPicture(picture);
        Native.ShowWindow(handle,4); // SW_SHOWNOACTIVATE
        shown=true;opened=true;
        // The still matches what Windows shows; the 3D view eases in on top of it.
        scene.View.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(450)){EasingFunction=new QuadraticEase()});
        if(!paused)Resume();
    }
    public void Configure(string placement,double volume)
    {
        still.Stretch=placement=="Stretch"?Stretch.Fill:Stretch.UniformToFill;
        scene.Configure(scene.Options,placement);
    }
    public void ConfigureParallax(ParallaxOptions options)
    {
        if(disposed)return;
        scene.Configure(options,still.Stretch==Stretch.Fill?"Stretch":"Fill");
        lastX=int.MinValue;if(shown&&!paused)Poll();
    }
    public void SetPaused(bool value)
    {
        if(disposed||paused==value)return;paused=value;
        if(value){pointer.Stop();driver.Stop();}else if(shown)Resume();
    }
    private void Resume(){lastX=int.MinValue;pointer.Start();Poll();}
    private (double X,double Y)? PointerOffset()=>Native.GetCursorPos(out var point)?ParallaxMotion.Offset(monitor.Bounds,point.X,point.Y):null;
    // A cheap poll; vsync-paced frames start only when the pointer actually moved.
    private void Poll()
    {
        if(disposed||paused||!shown||!Native.GetCursorPos(out var point))return;
        if(Math.Abs(point.X-lastX)+Math.Abs(point.Y-lastY)<2)return;
        lastX=point.X;lastY=point.Y;
        var (x,y)=ParallaxMotion.Offset(monitor.Bounds,point.X,point.Y);
        driver.Target(x,y);
    }
    private void Attach()
    {
        IntPtr progman=Native.FindWindow("Progman",null);if(progman==IntPtr.Zero)throw DesktopUnavailable();
        Native.SendMessageTimeout(progman,0x052c,new IntPtr(0xd),new IntPtr(1),2,500,out _);
        IntPtr icons=Native.FindWindowEx(progman,IntPtr.Zero,"SHELLDLL_DefView",null);
        IntPtr worker=Native.FindWindowEx(progman,IntPtr.Zero,"WorkerW",null);
        bool raised=icons!=IntPtr.Zero&&worker!=IntPtr.Zero;
        if(!raised)Native.EnumWindows((window,_)=>
        {
            if(Native.FindWindowEx(window,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return true;
            worker=Native.FindWindowEx(IntPtr.Zero,window,"WorkerW",null);return false;
        },IntPtr.Zero);
        parent=raised?progman:worker;if(parent==IntPtr.Zero)throw DesktopUnavailable();
        uint extended=0x08000000|0x80|0x20;if(raised)extended|=0x80000;
        handle=Native.CreateWindowEx(extended,"STATIC","MayBi parallax wallpaper",0x40000000|0x02000000|0x04000000|4,0,0,monitor.Bounds.Width,monitor.Bounds.Height,parent,IntPtr.Zero,Native.GetModuleHandle(null),IntPtr.Zero);
        if(handle==IntPtr.Zero)throw StageFailure("Create parallax host");
        if(raised&&!Native.SetLayeredWindowAttributes(handle,0,255,2))throw StageFailure("Set parallax host opacity");
        if(!Native.SetWindowPos(handle,raised?icons:IntPtr.Zero,0,0,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x2))throw StageFailure("Place parallax host under icons");
    }
    private void Position()
    {
        var point=new Native.POINT{X=monitor.Bounds.Left,Y=monitor.Bounds.Top};Native.MapWindowPoints(IntPtr.Zero,parent,ref point,1);
        if(!Native.SetWindowPos(handle,IntPtr.Zero,point.X,point.Y,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x4))throw StageFailure("Size parallax host");
        if(renderer!=null&&!Native.SetWindowPos(renderer.Handle,IntPtr.Zero,0,0,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x4))throw StageFailure("Size parallax renderer");
    }
    private Win32Exception StageFailure(string stage)
    {
        int error=Marshal.GetLastPInvokeError();
        return new Win32Exception(error,new Win32Exception(error).Message+" ["+stage+"; host="+handle.ToInt64()+"; parent="+parent.ToInt64()+"]");
    }
    private static IntPtr Message(IntPtr hwnd,int message,IntPtr wparam,IntPtr lparam,ref bool handled)
    {
        if(message==0x21){handled=true;return new IntPtr(3);}
        if(message==0x84){handled=true;return new IntPtr(-1);}
        return IntPtr.Zero;
    }
    private static Exception DesktopUnavailable()=>new InvalidOperationException(Localization.Text("The Windows desktop layer is unavailable. Try again after Explorer has restarted."));
    public void Dispose()
    {
        if(disposed)return;disposed=true;pointer.Stop();driver.Dispose();
        if(handle!=IntPtr.Zero&&Native.IsWindow(handle))Native.ShowWindow(handle,0);
        root.Children.Clear();still.Source=null;renderer?.Dispose();renderer=null;
        if(handle!=IntPtr.Zero&&Native.IsWindow(handle))Native.DestroyWindow(handle);
        handle=IntPtr.Zero;parent=IntPtr.Zero;
    }
    private static class Native
    {
        internal delegate bool EnumProc(IntPtr window,IntPtr argument);
        [StructLayout(LayoutKind.Sequential)]internal struct POINT{internal int X,Y;}
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr FindWindow(string name,string? title);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string? title);
        [DllImport("user32.dll")]internal static extern bool EnumWindows(EnumProc callback,IntPtr argument);
        [DllImport("user32.dll",SetLastError=true)]internal static extern IntPtr SendMessageTimeout(IntPtr window,uint message,IntPtr wparam,IntPtr lparam,uint flags,uint timeout,out IntPtr result);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]internal static extern IntPtr CreateWindowEx(uint extended,string name,string title,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr argument);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr GetModuleHandle(string? name);
        [DllImport("user32.dll",SetLastError=true)]internal static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll",SetLastError=true)]internal static extern bool SetLayeredWindowAttributes(IntPtr window,uint color,byte alpha,uint flags);
        [DllImport("user32.dll")]internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32.dll")]internal static extern int MapWindowPoints(IntPtr from,IntPtr to,ref POINT point,uint count);
        [DllImport("user32.dll")]internal static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetCursorPos(out POINT point);
    }
}
