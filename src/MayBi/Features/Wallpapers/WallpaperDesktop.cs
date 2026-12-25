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
    Exception? Failure=>null;
    bool IsOpened=>Snapshot.Opened;
    // A shared drawing uses the existing decoder and playback owner. Consumers
    // may present it, but never open another player or control its audio/clock.
    System.Windows.Media.ImageSource? SharedImage=>null;
    WallpaperVideoSnapshot Snapshot=>new(Alive,false,false,0,null,0,0,0,0,"",false,0,0,0,0);
    void SetPaused(bool paused);
    void Configure(string placement,double volume);
    void ConfigureAppearance(double brightness,double blur,double speed=1){}
    void ConfigureParallax(ParallaxOptions options){}
}
internal interface ISceneWallpaperSurface:IVideoWallpaper
{
    // Changes scene properties while it keeps playing. False means the caller has to reopen the scene.
    bool TryUpdateProperties(IReadOnlyDictionary<string,JsonElement> changed,Action reload);
    void React(SceneReactions reactions){}
    void SetSong(SceneSong? song){}
}
internal interface IWebWallpaperSurface:IVideoWallpaper
{
    void SetProperties(IReadOnlyDictionary<string,JsonElement> properties);
}
internal interface IWallpaperDesktop
{
    IReadOnlyList<WallpaperMonitor> Monitors();
    void ApplyImage(string path,WallpaperMonitor monitor,string placement);
    IDisposable ShowCover(string path,WallpaperMonitor monitor,string placement);
    IVideoWallpaper CreateVideo(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed);
    IWebWallpaperSurface CreateWeb(string directory,string file,string data,WallpaperMonitor monitor,double volume,
        IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)=>throw new NotSupportedException();
    // A site or a video from the internet.
    IWebWallpaperSurface CreateLink(Uri link,string data,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed)=>throw new NotSupportedException();
    // False only when Windows is sure that there is no network.
    bool Online()=>true;
    IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed)=>throw new NotSupportedException();
    IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed,WallpaperRenderOptions options,IReadOnlyDictionary<string,JsonElement>? properties=null)=>CreateScene(executable,source,assets,monitor,placement,failed);
    IVideoWallpaper CreateParallax(string path,WallpaperMonitor monitor,string placement,ParallaxOptions options,Action<Exception> failed)=>throw new NotSupportedException();
    bool Covered(WallpaperMonitor monitor,bool fullscreen,bool maximized);
    WallpaperCoverage Coverage(WallpaperMonitor monitor,bool fullscreen,bool maximized)=>new(Covered(monitor,fullscreen,maximized),"CoveredWindow");
    IReadOnlyDictionary<string,WallpaperCoverage> CoverageForDisplays(IReadOnlyList<WallpaperMonitor> monitors,bool fullscreen,bool maximized)=>
        monitors.ToDictionary(monitor=>monitor.Id,monitor=>fullscreen||maximized?Coverage(monitor,fullscreen,maximized):new WallpaperCoverage(false),StringComparer.OrdinalIgnoreCase);
    bool OnBattery {get;}
    // Busiest of CPU and GPU, 0–100, or null while unknown. Read only when the busy pause is on.
    double? Load()=>null;
    // Whether another program is playing sound, or null while unknown. Read only when the wallpaper should make room for it.
    bool? OtherAudio()=>null;
    // The person's lock screen choice, read by the MayBi service (LockScreenInjector).
    void SetLockScreenSwitch(bool enabled){}
}

internal sealed class WallpaperDesktop:IWallpaperDesktop
{
    private readonly WallpaperLoadSampler load=new();
    public double? Load()=>load.Read();
    private readonly OtherAudioSampler audio=new();
    public bool? OtherAudio()=>audio.Read();
    public void SetLockScreenSwitch(bool enabled)
    {
        using var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(LockScreenInjector.UserKey);
        key.SetValue("Enabled",enabled?1:0,Microsoft.Win32.RegistryValueKind.DWord);
    }
    public bool OnBattery=>System.Windows.SystemParameters.PowerLineStatus==System.Windows.PowerLineStatus.Offline;
    public IReadOnlyList<WallpaperMonitor> Monitors()
    {
        var result=new List<WallpaperMonitor>();var desktop=Create();
        try
        {
            var screens=Forms.Screen.AllScreens;
            for(uint i=0;i<desktop.GetMonitorDevicePathCount();i++)
            {
                // Windows can include detached displays and a slot with no device path.
                if(desktop.GetMonitorDevicePathAt(i,out var id)!=0||string.IsNullOrWhiteSpace(id)||desktop.GetMonitorRECT(id,out var rect)!=0)continue;
                var bounds=Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom);
                if(bounds.Width<=0||bounds.Height<=0)continue;
                var screen=screens.FirstOrDefault(x=>x.Bounds==bounds);int index=screen==null?(int)i:Array.IndexOf(screens,screen);
                result.Add(new(id,(screen?.DeviceName??Localization.Text("Display"))+" · "+bounds.Width+" × "+bounds.Height,index,bounds,screen?.Primary??false));
            }
        }finally{Marshal.FinalReleaseComObject(desktop);}
        return result;
    }
    public IDisposable ShowCover(string path,WallpaperMonitor monitor,string placement)=>new DesktopSceneCover(path,monitor,placement);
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
    public IVideoWallpaper CreateParallax(string path,WallpaperMonitor monitor,string placement,ParallaxOptions options,Action<Exception> failed)=>new DesktopParallaxWallpaper(path,monitor,placement,options,failed);
    public IWebWallpaperSurface CreateWeb(string directory,string file,string data,WallpaperMonitor monitor,double volume,
        IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)=>new DesktopWebWallpaper(directory,file,data,monitor,volume,properties,failed);
    public IWebWallpaperSurface CreateLink(Uri link,string data,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed)=>new DesktopWebWallpaper(link,data,monitor,placement,volume,failed);
    public bool Online()=>System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable();
    public IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed)=>new DesktopSceneWallpaper(executable,source,assets,monitor,placement,failed);
    public IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed,WallpaperRenderOptions options,IReadOnlyDictionary<string,JsonElement>? properties=null)=>new DesktopSceneWallpaper(executable,source,assets,monitor,placement,failed,options,properties);
    public bool Covered(WallpaperMonitor monitor,bool fullscreen,bool maximized)=>Coverage(monitor,fullscreen,maximized).Covered;
    public WallpaperCoverage Coverage(WallpaperMonitor monitor,bool fullscreen,bool maximized)=>
        CoverageForDisplays([monitor],fullscreen,maximized)[monitor.Id];

    public IReadOnlyDictionary<string,WallpaperCoverage> CoverageForDisplays(
        IReadOnlyList<WallpaperMonitor> monitors,bool fullscreen,bool maximized)
    {
        var uncovered = new WallpaperCoverage(false);
        var result = monitors.ToDictionary(monitor => monitor.Id, _ => uncovered, StringComparer.OrdinalIgnoreCase);
        if (monitors.Count == 0 || (!fullscreen && !maximized)) return result;

        var remaining = monitors.ToList();
        var className = new System.Text.StringBuilder(128);
        Native.EnumWindows((window, _) =>
        {
            if (!Native.IsWindowVisible(window) || Native.IsIconic(window) || !Native.GetWindowRect(window, out var rect))
                return true;

            var bounds = Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
            bool? zoomed = null;
            WallpaperCoverage? match = null;
            for (int index = remaining.Count - 1; index >= 0; index--)
            {
                var monitor = remaining[index];
                var display = monitor.Bounds;
                if (!bounds.IntersectsWith(display)) continue;

                bool fillsDisplay = fullscreen && bounds.Left <= display.Left + 2 &&
                    bounds.Top <= display.Top + 2 && bounds.Right >= display.Right - 2 && bounds.Bottom >= display.Bottom - 2;
                if (!fillsDisplay && (!maximized || Rectangle.Intersect(bounds, display).Width < display.Width * .9 ||
                    !(zoomed ??= Native.IsZoomed(window)))) continue;

                if (match == null)
                {
                    // Shell classification and the DWM query are only needed for a covering window.
                    className.Clear();
                    Native.GetClassName(window, className, className.Capacity);
                    if (className.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                        return true;
                    Native.DwmGetWindowAttribute(window, 14, out int cloaked, sizeof(int));
                    if (cloaked != 0) return true;
                    // A click-through layered window that fills the screen is an overlay (game bar,
                    // voice-chat or GPU overlays, screen effects): the desktop stays visible under it,
                    // so it must not freeze the wallpaper.
                    if (IsOverlay(Native.GetWindowLongPtr(window, -20).ToInt64())) return true;

                    Native.GetWindowThreadProcessId(window, out uint pid);
                    match = new(true, maximized && (zoomed ??= Native.IsZoomed(window)) ? "Maximized" : "Fullscreen", pid);
                }
                result[monitor.Id] = match;
                remaining.RemoveAt(index);
            }
            return remaining.Count != 0;
        }, IntPtr.Zero);
        return result;
    }
    // WS_EX_LAYERED together with WS_EX_TRANSPARENT: input passes through to what is below.
    internal static bool IsOverlay(long extendedStyle) => (extendedStyle & 0x80020) == 0x80020;
    private static IDesktopWallpaper Create()=>(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))!)!;

    // Microsoft IDesktopWallpaper ABI. Remaining methods are kept in vtable order.
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor,[MarshalAs(UnmanagedType.LPWStr)]string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitor);
        [PreserveSig]int GetMonitorDevicePathAt(uint index,[MarshalAs(UnmanagedType.LPWStr)]out string? monitor);
        uint GetMonitorDevicePathCount();
        [PreserveSig]int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string monitor,out Native.RECT rect);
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
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]internal static extern IntPtr GetWindowLongPtr(IntPtr window,int index);
    }
}
