using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

// Own opaque Win32 desktop child containing a WPF video child. WPF owns the
// renderer's styles, while the separate host owns the layered desktop style.
// No Explorer window is restyled, hidden or replaced, and no foreground fallback
// is used when the desktop protocol is unavailable.
internal sealed class DesktopVideoWindow:IVideoWallpaper
{
    private readonly MediaPlayer media=new();
    private readonly VideoDrawing video=new(){Rect=new(0,0,1,1)};
    private readonly DrawingImage sharedImage;
    private readonly Image presenter=new(){IsHitTestVisible=false};
    private readonly WallpaperMonitor monitor;
    private readonly Action<Exception> failed;
    private readonly Border root=new(){Background=Brushes.Black,IsHitTestVisible=false};
    private HwndSource? renderer;
    private IntPtr handle,parent;
    private bool disposed,paused,opened;
    internal bool LayeredChildRenderer=>renderer!=null&&Native.GetParent(renderer.Handle)==handle&&(Native.GetWindowLongPtr(handle,-20).ToInt64()&0x80000)!=0;
    internal static bool IsHandleAlive(long value)=>Native.IsWindow(new IntPtr(value));
    public bool Alive=>!disposed&&Native.IsWindow(handle)&&Native.IsWindow(parent)&&renderer!=null&&Native.IsWindow(renderer.Handle);
    public bool IsOpened=>opened;
    public ImageSource? SharedImage=>disposed?null:sharedImage;
    public WallpaperVideoSnapshot Snapshot
    {
        get
        {
            IntPtr actualParent=Native.GetParent(handle);var name=new System.Text.StringBuilder(128);Native.GetClassName(actualParent,name,name.Capacity);Native.GetWindowRect(handle,out var rect);
            return new(Alive,opened,paused,disposed?0:media.Position.TotalSeconds,!disposed&&media.NaturalDuration.HasTimeSpan?media.NaturalDuration.TimeSpan.TotalSeconds:null,
                media.NaturalVideoWidth,media.NaturalVideoHeight,handle.ToInt64(),actualParent.ToInt64(),name.ToString(),Alive&&actualParent==parent&&name.ToString() is "Progman" or "WorkerW",rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
        }
    }
    internal DesktopVideoWindow(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed)
        :this(path,monitor,placement,volume,failed,IntPtr.Zero){}
    internal static DesktopVideoWindow CreateIsolated(string path,WallpaperMonitor monitor,IntPtr syntheticParent,Action<Exception> failed)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Native host checks require isolated diagnostics.");
        Native.GetWindowThreadProcessId(syntheticParent,out uint pid);
        if(syntheticParent==IntPtr.Zero||pid!=Environment.ProcessId)throw new InvalidOperationException("Native host checks require an owned synthetic parent.");
        return new(path,monitor,"Fit",0,failed,syntheticParent);
    }
    private DesktopVideoWindow(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed,IntPtr syntheticParent)
    {
        this.monitor=monitor;this.failed=failed;
        // VideoDrawing can be presented by both desktop and Library. MediaPlayer
        // remains the single decoder, audio owner and playback clock.
        video.Player=media;sharedImage=new(video);presenter.Source=sharedImage;
        media.MediaOpened+=(_,_)=>
        {
            if(disposed)return;
            // Without the codec Windows can still open the file, with sound and no picture.
            if(!media.HasVideo&&VideoCodecHint.Extension(path)!=null){media.Close();failed(VideoCodecHint.Failure(path,null));return;}
            opened=true;video.Rect=new(0,0,Math.Max(1,media.NaturalVideoWidth),Math.Max(1,media.NaturalVideoHeight));if(paused)media.Pause();else media.Play();
            // The host stays hidden until the decoder has a picture, so the previous wallpaper
            // (kept frozen by the controller) is replaced without a black flash.
            if(Native.IsWindow(handle))Native.ShowWindow(handle,4); // SW_SHOWNOACTIVATE
        };
        media.MediaEnded+=(_,_)=>{if(disposed)return;media.Position=TimeSpan.Zero;if(!paused)media.Play();};
        media.MediaFailed+=(_,args)=>{if(disposed)return;media.Close();failed(VideoCodecHint.Failure(path,args.ErrorException));};
        try
        {
            if(syntheticParent==IntPtr.Zero)Attach();else{parent=syntheticParent;CreateHost(IntPtr.Zero,true);}Configure(placement,volume);root.Child=presenter;
            var parameters=new HwndSourceParameters("MayBi wallpaper video")
            {
                ParentWindow=handle,WindowStyle=0x40000000|0x10000000,ExtendedWindowStyle=0x08000000|0x20,
                Width=monitor.Bounds.Width,Height=monitor.Bounds.Height,HwndSourceHook=Message
            };
            renderer=new HwndSource(parameters){RootVisual=root};
            renderer.CompositionTarget.BackgroundColor=Colors.Black;
            Position();
            media.Open(new Uri(path,UriKind.Absolute));media.Play();
        }
        catch{Dispose();throw;}
    }
    public void Configure(string placement,double volume)
    {
        presenter.Stretch=placement switch{"Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.UniformToFill};
        media.Volume=Math.Clamp(volume,0,1);media.IsMuted=volume<=0;
    }
    public void ConfigureAppearance(double brightness,double blur,double speed=1)
    {
        if(disposed)return;WallpaperAppearance.Configure(presenter,brightness,blur);media.SpeedRatio=WallpaperRenderOptions.Speed(speed);
    }
    public void SetPaused(bool value)
    {
        if(disposed||paused==value)return;paused=value;if(value)media.Pause();else if(opened)media.Play();
    }
    private void Attach()
    {
        IntPtr progman=Native.FindWindow("Progman",null);if(progman==IntPtr.Zero)throw DesktopUnavailable();
        // Protocol inspection only; no third-party renderer/source is incorporated:
        // https://github.com/rocksdanister/lively/blob/core-separation/src/Lively/Lively/Core/WinDesktopCore.cs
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
        CreateHost(raised?icons:IntPtr.Zero,raised);
    }
    private void CreateHost(IntPtr after,bool raised)
    {
        uint extended=0x08000000|0x80|0x20;if(raised)extended|=0x80000;
        handle=Native.CreateWindowEx(extended,"STATIC","MayBi wallpaper",0x40000000|0x02000000|0x04000000|4,0,0,monitor.Bounds.Width,monitor.Bounds.Height,parent,IntPtr.Zero,Native.GetModuleHandle(null),IntPtr.Zero);
        if(handle==IntPtr.Zero)throw StageFailure("Create desktop host",raised);
        // WPF resets WS_EX_LAYERED on an ordinary HwndSource/Window. Applying it
        // to this separate native host keeps the opaque raised-desktop surface.
        if(raised&&!Native.SetLayeredWindowAttributes(handle,0,255,2))throw StageFailure("Set desktop host opacity",raised);
        if(!Native.SetWindowPos(handle,after,0,0,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x2))throw StageFailure("Place desktop host under icons",raised);
    }
    private void Position()
    {
        var point=new Native.POINT{X=monitor.Bounds.Left,Y=monitor.Bounds.Top};Native.MapWindowPoints(IntPtr.Zero,parent,ref point,1);
        if(!Native.SetWindowPos(handle,IntPtr.Zero,point.X,point.Y,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x4))throw StageFailure("Size desktop host",false);
        if(renderer!=null&&!Native.SetWindowPos(renderer.Handle,IntPtr.Zero,0,0,monitor.Bounds.Width,monitor.Bounds.Height,0x10|0x4))throw StageFailure("Size video renderer",false);
    }
    private Win32Exception StageFailure(string stage,bool raised)
    {
        int error=Marshal.GetLastPInvokeError();
        var exception=new Win32Exception(error);
        return new Win32Exception(error,exception.Message+" ["+stage+"; raised="+raised+"; host="+handle.ToInt64()+"; parent="+parent.ToInt64()+"]");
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
        if(disposed)return;disposed=true;media.Stop();media.Close();video.Player=null;presenter.Source=null;
        if(handle!=IntPtr.Zero&&Native.IsWindow(handle))Native.ShowWindow(handle,0);
        root.Child=null;renderer?.Dispose();renderer=null;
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
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]internal static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
        [DllImport("user32.dll")]internal static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32.dll")]internal static extern int MapWindowPoints(IntPtr from,IntPtr to,ref POINT point,uint count);
        [DllImport("user32.dll")]internal static extern bool DestroyWindow(IntPtr window);
    }
}
