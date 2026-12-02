using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using Forms=System.Windows.Forms;

namespace MayBi;

internal sealed record WallpaperMonitor(string Id,string Name,int Index,Rectangle Bounds,bool Primary);
internal sealed record WallpaperCoverage(bool Covered,string Reason="",uint ProcessId=0);
internal sealed record WallpaperVideoSnapshot(bool Alive,bool Opened,bool Paused,double PositionSeconds,double? DurationSeconds,int VideoWidth,int VideoHeight,long WindowHandle,long ParentHandle,string ParentClass,bool AttachedToDesktop,int Left,int Top,int Width,int Height);
internal interface IVideoWallpaper:IDisposable
{
    bool Alive {get;}
    // A shared drawing uses the existing decoder and playback owner. Consumers
    // may present it, but never open another player or control its audio/clock.
    System.Windows.Media.ImageSource? SharedImage=>null;
    WallpaperVideoSnapshot Snapshot=>new(Alive,false,false,0,null,0,0,0,0,"",false,0,0,0,0);
    void SetPaused(bool paused);
    void Configure(string placement,double volume);
}
internal interface IWebWallpaperSurface:IVideoWallpaper
{
    void SetProperties(IReadOnlyDictionary<string,JsonElement> properties);
}
internal interface IWallpaperDesktop
{
    IReadOnlyList<WallpaperMonitor> Monitors();
    void ApplyImage(string path,WallpaperMonitor monitor,string placement);
    IVideoWallpaper CreateVideo(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed);
    IWebWallpaperSurface CreateWeb(string directory,string file,string data,WallpaperMonitor monitor,double volume,
        IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)=>throw new NotSupportedException();
    IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed)=>throw new NotSupportedException();
    bool Covered(WallpaperMonitor monitor,bool fullscreen,bool maximized);
    WallpaperCoverage Coverage(WallpaperMonitor monitor,bool fullscreen,bool maximized)=>new(Covered(monitor,fullscreen,maximized),"CoveredWindow");
    bool OnBattery {get;}
}

internal sealed class WallpaperDesktop:IWallpaperDesktop
{
    public bool OnBattery=>System.Windows.SystemParameters.PowerLineStatus==System.Windows.PowerLineStatus.Offline;
    public IReadOnlyList<WallpaperMonitor> Monitors()
    {
        var result=new List<WallpaperMonitor>();var desktop=Create();
        try
        {
            var screens=Forms.Screen.AllScreens;
            for(uint i=0;i<desktop.GetMonitorDevicePathCount();i++)
            {
                string id=desktop.GetMonitorDevicePathAt(i);desktop.GetMonitorRECT(id,out var rect);var bounds=Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom);
                if(bounds.Width<=0||bounds.Height<=0)continue;
                var screen=screens.FirstOrDefault(x=>x.Bounds==bounds);int index=screen==null?(int)i:Array.IndexOf(screens,screen);
                result.Add(new(id,(screen?.DeviceName??Localization.Text("Display"))+" · "+bounds.Width+" × "+bounds.Height,index,bounds,screen?.Primary??false));
            }
        }finally{Marshal.FinalReleaseComObject(desktop);}
        return result;
    }
    public void ApplyImage(string path,WallpaperMonitor monitor,string placement)
    {
        var desktop=Create();try
        {
            // IDesktopWallpaper placement is global, while images are per monitor.
            // The UI explains this Windows limitation before Apply.
            desktop.SetPosition((uint)Array.IndexOf(new[]{"Center","Tile","Stretch","Fit","Fill","Span"},placement));desktop.SetWallpaper(monitor.Id,path);
        }finally{Marshal.FinalReleaseComObject(desktop);}
    }
    public IVideoWallpaper CreateVideo(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed)=>new DesktopVideoWindow(path,monitor,placement,volume,failed);
    public IWebWallpaperSurface CreateWeb(string directory,string file,string data,WallpaperMonitor monitor,double volume,
        IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)=>new DesktopWebWallpaper(directory,file,data,monitor,volume,properties,failed);
    public IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed)=>new DesktopSceneWallpaper(executable,source,assets,monitor,placement,failed);
    public bool Covered(WallpaperMonitor monitor,bool fullscreen,bool maximized)=>Coverage(monitor,fullscreen,maximized).Covered;
    public WallpaperCoverage Coverage(WallpaperMonitor monitor,bool fullscreen,bool maximized)
    {
        if(!fullscreen&&!maximized)return new(false);
        WallpaperCoverage covered=new(false);Native.EnumWindows((window,_)=>
        {
            if(!Native.IsWindowVisible(window)||Native.IsIconic(window))return true;
            var name=new System.Text.StringBuilder(128);Native.GetClassName(window,name,name.Capacity);if(name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")return true;
            Native.DwmGetWindowAttribute(window,14,out int cloaked,sizeof(int));if(cloaked!=0)return true;
            if(!Native.GetWindowRect(window,out var rect))return true;
            var bounds=Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom);if(!bounds.IntersectsWith(monitor.Bounds))return true;
            bool fills=bounds.Left<=monitor.Bounds.Left+2&&bounds.Top<=monitor.Bounds.Top+2&&bounds.Right>=monitor.Bounds.Right-2&&bounds.Bottom>=monitor.Bounds.Bottom-2;
            bool zoomed=Native.IsZoomed(window);
            if(fullscreen&&fills || maximized&&zoomed&&Rectangle.Intersect(bounds,monitor.Bounds).Width>=monitor.Bounds.Width*.9)
            {Native.GetWindowThreadProcessId(window,out uint pid);covered=new(true,zoomed&&maximized?"Maximized":"Fullscreen",pid);return false;}return true;
        },IntPtr.Zero);return covered;
    }
    private static IDesktopWallpaper Create()=>(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))!)!;

    // Microsoft IDesktopWallpaper ABI. Remaining methods are kept in vtable order.
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor,[MarshalAs(UnmanagedType.LPWStr)]string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string monitor,out Native.RECT rect);
        void SetBackgroundColor(uint color);uint GetBackgroundColor();void SetPosition(uint position);uint GetPosition();
        void SetSlideshow(IntPtr items);IntPtr GetSlideshow();void SetSlideshowOptions(uint options,uint ticks);void GetSlideshowOptions(out uint options,out uint ticks);
        void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)]string monitor,uint direction);uint GetStatus();void Enable([MarshalAs(UnmanagedType.Bool)]bool enabled);
    }
    internal static class Native
    {
        internal delegate bool EnumProc(IntPtr hwnd,IntPtr arg);
        [StructLayout(LayoutKind.Sequential)]internal struct RECT{internal int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")]internal static extern bool EnumWindows(EnumProc callback,IntPtr parameter);
        [DllImport("user32.dll")]internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool IsZoomed(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rect);
        [DllImport("user32.dll")]internal static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,System.Text.StringBuilder name,int length);
        [DllImport("dwmapi.dll")]internal static extern int DwmGetWindowAttribute(IntPtr window,uint attribute,out int value,int size);
    }
}
