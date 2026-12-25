using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left,Top,Right,Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
    [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
    [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] internal static extern IntPtr GetDesktopWindow();
    [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point point,uint flags);
    [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor,int type,out uint x,out uint y);
    [DllImport("user32.dll")] internal static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] internal static extern int SetWindowLong(IntPtr hwnd,int index,int value);
    [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Point point);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct DisplayMode
    {
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string DeviceName;
        public ushort SpecVersion,DriverVersion,Size,DriverExtra;public uint Fields;
        public int PositionX,PositionY;public uint Orientation,FixedOutput;
        public short Color,Duplex,YResolution,TTOption,Collate;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string FormName;
        public ushort LogPixels;public uint BitsPerPel,PelsWidth,PelsHeight,DisplayFlags,DisplayFrequency,ICMMethod,ICMIntent,MediaType,DitherType,Reserved1,Reserved2,PanningWidth,PanningHeight;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool EnumDisplaySettings(string device,int mode,ref DisplayMode settings);
    internal static uint RefreshRate(Forms.Screen screen)
    {var mode=new DisplayMode{Size=(ushort)Marshal.SizeOf<DisplayMode>(),DeviceName="",FormName=""};return EnumDisplaySettings(screen.DeviceName,-1,ref mode)?mode.DisplayFrequency:0;}
    [DllImport("user32.dll")] internal static extern IntPtr SetWindowsHookEx(int id,HookProc callback,IntPtr module,uint thread);
    [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook,int code,IntPtr wparam,IntPtr lparam);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string? name);
    internal delegate IntPtr HookProc(int code,IntPtr wparam,IntPtr lparam);
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Auto)] private struct Memory
    { public uint Length,Load; public ulong TotalPhysical,AvailablePhysical,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,Extended; }
    [DllImport("kernel32.dll",CharSet=CharSet.Auto)] private static extern bool GlobalMemoryStatusEx(ref Memory memory);
    private static long lastIdle,lastTotal;
    public static (double cpu,double used,double total) SystemUsage()
    {
        double cpu=0;
        if(GetSystemTimes(out var idle,out var kernel,out var user))
        {
            var total=kernel+user; var delta=total-lastTotal;
            if(lastTotal!=0 && delta>0) cpu=Math.Clamp(100.0*(delta-(idle-lastIdle))/delta,0,100);
            lastIdle=idle;lastTotal=total;
        }
        var mem=new Memory{Length=(uint)Marshal.SizeOf<Memory>()};
        GlobalMemoryStatusEx(ref mem);
        return(cpu,(mem.TotalPhysical-mem.AvailablePhysical)/1073741824.0,mem.TotalPhysical/1073741824.0);
    }
    internal static string? FollowMonitor;
    private static long pointerStamp=long.MinValue;
    private static Point cachedPointer;
    private static bool pointerValid;
    internal static bool CursorPoint(out Point point)
    {long now=Environment.TickCount64;if(pointerStamp==long.MinValue || now-pointerStamp>=50){pointerValid=GetCursorPos(out cachedPointer);pointerStamp=now;}point=cachedPointer;return pointerValid;}
    public static Forms.Screen ChooseScreen(Settings settings)
    {
        var screens=Forms.Screen.AllScreens;var primary=Forms.Screen.PrimaryScreen??screens[0];
        string target=MonitorFollowPolicy.Target(System.Array.ConvertAll(screens,s=>s.DeviceName),primary.DeviceName,settings.DisplayMode,settings.Monitor,FollowMonitor);
        // Selection and lookup must share one monitor snapshot. Repeated
        // AllScreens calls allocate and can even straddle a display change.
        foreach(var s in screens) if(s.DeviceName==target) return s;
        return primary;
    }
    public static double Scale(Forms.Screen screen)
    {
        var monitor=MonitorFromPoint(new(){X=screen.Bounds.Left+screen.Bounds.Width/2,Y=screen.Bounds.Top+screen.Bounds.Height/2},2);
        return GetDpiForMonitor(monitor,0,out var x,out _)==0 ? x/96.0 : 1;
    }
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint processId);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd,uint flags);
    internal static IntPtr ExternalForegroundWindow()
    {var window=GetForegroundWindow();return IsExternalWindow(window)?window:IntPtr.Zero;}
    internal static bool IsExternalWindow(IntPtr window)
    {
        if(window==IntPtr.Zero || window==GetShellWindow() || window==GetDesktopWindow() || !IsWindowVisible(window) || IsIconic(window))return false;
        GetWindowThreadProcessId(window,out uint process);if(process==Environment.ProcessId)return false;
        var name=new System.Text.StringBuilder(128);GetClassName(window,name,128);
        return name.ToString() is not ("WorkerW" or "Progman" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }
    public static bool FullscreenOn(Forms.Screen screen,IntPtr own)=>IsFullscreenWindow(screen,GetForegroundWindow(),own);
    internal static bool ShouldHideOn(Forms.Screen screen,IntPtr window,bool fullscreen,bool maximized)
    {
        if(!IsExternalWindow(window) || IsCloaked(window) || MonitorFromWindow(window,2)!=MonitorFromPoint(new(){X=screen.Bounds.Left+screen.Bounds.Width/2,Y=screen.Bounds.Top+screen.Bounds.Height/2},2))return false;
        return (maximized && (IsZoomed(window) || FillsWorkArea(screen,window))) || (fullscreen && IsFullscreenWindow(screen,window,IntPtr.Zero));
    }
    // Custom-frame apps and snap layouts can fill the work area without reporting WS_MAXIMIZE.
    internal static bool FillsWorkArea(Forms.Screen screen,IntPtr hwnd)
    {
        if(DwmGetWindowAttribute(hwnd,9,out var r,Marshal.SizeOf<Rect>())!=0 && !GetWindowRect(hwnd,out r))return false;
        return CoversArea(r,screen.WorkingArea,2);
    }
    internal static bool CoversArea(Rect window,System.Drawing.Rectangle area,int tolerance)=>window.Left<=area.Left+tolerance && window.Top<=area.Top+tolerance && window.Right>=area.Right-tolerance && window.Bottom>=area.Bottom-tolerance;
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out Rect value,int size);
    [DllImport("dwmapi.dll",EntryPoint="DwmGetWindowAttribute")] private static extern int DwmGetCloaked(IntPtr hwnd,int attribute,out int value,int size);
    // Windows on another virtual desktop stay "visible" but are cloaked and cover nothing.
    private static bool IsCloaked(IntPtr hwnd)=>DwmGetCloaked(hwnd,14,out int cloaked,sizeof(int))==0 && cloaked!=0;
    // Taskbar, tray overflow, Start/search and MayBi's own windows sit above apps without uncovering them.
    internal static bool ForegroundIsTransientShellOrOwn()=>ForegroundIsTransientShellOrOwn(GetForegroundWindow());
    internal static bool ForegroundIsTransientShellOrOwn(IntPtr window)
    {
        if(window==IntPtr.Zero)return true;
        GetWindowThreadProcessId(window,out uint process);if(process==Environment.ProcessId)return true;
        var name=new System.Text.StringBuilder(128);GetClassName(window,name,128);
        return name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "NotifyIconOverflowWindow" or "TopLevelWindowForOverflowXamlIsland" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow";
    }
    internal static bool IsFullscreenWindow(Forms.Screen screen,IntPtr hwnd,IntPtr own)
    {
        if(hwnd==own || !IsExternalWindow(hwnd) || !GetWindowRect(hwnd,out var r))return false;
        var b=screen.Bounds;return r.Left<=b.Left && r.Top<=b.Top && r.Right>=b.Right && r.Bottom>=b.Bottom;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int max);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    internal static void DarkTitleBar(Window window)=>TitleBar(window,true);
    internal static void TitleBar(Window window,bool dark)
    {var handle=new WindowInteropHelper(window).Handle;if(handle==IntPtr.Zero)return;int value=dark?1:0;DwmSetWindowAttribute(handle,20,ref value,sizeof(int));}
}

internal sealed class OutsideClick : IDisposable
{
    internal const int MouseMove = 0x0200, LeftDown = 0x0201, LeftUp = 0x0202, RightDown = 0x0204;
    private readonly Window window;
    private readonly Dispatcher dispatcher;
    private readonly Action close;
    private readonly Func<System.Windows.Point, bool>? contains, additionalScreenArea;
    private readonly Action? pointerMoved;
    private readonly bool isolatedSynthetic;
    private bool pointerWakeEnabled;
    private int pointerQueued, disposed;

    public OutsideClick(Window window, Action close, Func<System.Windows.Point, bool>? contains = null,
        Action? pointerMoved = null, Func<System.Windows.Point, bool>? additionalScreenArea = null, bool isolatedSynthetic = false)
    {
        if (isolatedSynthetic && !Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--isolated-diagnostics"))
            throw new InvalidOperationException("Synthetic outside clicks require isolated diagnostics.");
        this.window = window;
        dispatcher = window.Dispatcher;
        this.close = close;
        this.contains = contains;
        this.pointerMoved = pointerMoved;
        this.additionalScreenArea = additionalScreenArea;
        this.isolatedSynthetic = isolatedSynthetic;
        if (!isolatedSynthetic) MouseInput.Shared.Add(Receive);
    }

    internal void SetPointerWakeEnabled(bool enabled) => Volatile.Write(ref pointerWakeEnabled, enabled);

    private void Receive(int message, Native.Point position)
    {
        if (Volatile.Read(ref disposed) != 0) return;
        if (message == MouseMove)
        {
            if (pointerMoved == null || !Volatile.Read(ref pointerWakeEnabled) ||
                Interlocked.Exchange(ref pointerQueued, 1) != 0) return;
            dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(WakePointer));
        }
        else if (message is LeftDown or RightDown)
        {
            dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() => DismissIfOutside(position)));
        }
    }

    private void WakePointer()
    {
        Volatile.Write(ref pointerQueued, 0);
        if (Volatile.Read(ref disposed) == 0 && Volatile.Read(ref pointerWakeEnabled)) pointerMoved?.Invoke();
    }

    private void DismissIfOutside(Native.Point position)
    {
        if (Volatile.Read(ref disposed) != 0 ||
            !Native.GetWindowRect(new WindowInteropHelper(window).Handle, out var rect)) return;
        var point = new System.Windows.Point(position.X, position.Y);
        bool withinBounds = position.X >= rect.Left && position.X < rect.Right &&
            position.Y >= rect.Top && position.Y < rect.Bottom;
        if (withinBounds && (contains == null || contains(window.PointFromScreen(point)))) return;
        if (additionalScreenArea?.Invoke(point) != true && Volatile.Read(ref disposed) == 0) close();
    }

    internal void InjectForDiagnostic(int message, Native.Point position)
    {
        if (!isolatedSynthetic) throw new InvalidOperationException("Synthetic outside clicks require an isolated observer.");
        Receive(message, position);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 0 && !isolatedSynthetic)
            MouseInput.Shared.Remove(Receive);
    }

    // One mouse observer for the whole app, on its own thread: Windows waits for it on every movement.
    internal sealed class MouseInput
    {
        internal static readonly MouseInput Shared = new();
        private readonly object sync = new();
        private readonly Native.HookProc callback;
        private Action<int, Native.Point>? observers;
        private Dispatcher? inputDispatcher;
        private IntPtr hook;

        private MouseInput()
        {
            callback = Handle;
            var thread = new Thread(Run) { IsBackground = true, Name = "MayBi outside mouse input" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        internal void Add(Action<int, Native.Point> observer) => Change(observer, add: true);
        internal void Remove(Action<int, Native.Point> observer) => Change(observer, add: false);

        private void Change(Action<int, Native.Point> observer, bool add)
        {
            lock (sync)
            {
                bool wasEmpty = observers == null;
                var updated = add ? observers + observer : observers - observer;
                Volatile.Write(ref observers, updated);
                if (wasEmpty == (updated == null)) return;
            }
            Volatile.Read(ref inputDispatcher)?.BeginInvoke(DispatcherPriority.Send, new Action(UpdateHook));
        }

        private void Run()
        {
            Volatile.Write(ref inputDispatcher, Dispatcher.CurrentDispatcher);
            try
            {
                UpdateHook();
                Dispatcher.Run();
            }
            catch (Exception) { /* A stopped observer must leave Windows input available. */ }
            finally
            {
                Volatile.Write(ref inputDispatcher, null);
                RemoveHook();
            }
        }

        private void UpdateHook()
        {
            if (Volatile.Read(ref observers) == null) RemoveHook();
            else if (hook == IntPtr.Zero) hook = Native.SetWindowsHookEx(14, callback, Native.GetModuleHandle(null), 0);
        }

        private void RemoveHook()
        {
            if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
            hook = IntPtr.Zero;
        }

        private IntPtr Handle(int code, IntPtr message, IntPtr data)
        {
            if (code < 0) return Native.CallNextHookEx(hook, code, message, data);
            int kind = message.ToInt32();
            var targets = Volatile.Read(ref observers);
            if (targets != null && kind is MouseMove or LeftDown or LeftUp or RightDown)
            {
                // Windows waits for this callback. Copy the coordinates before
                // returning and leave all hit testing and dismissal to WPF.
                try { targets(kind, Marshal.PtrToStructure<Native.Point>(data)); }
                catch (Exception) { /* An observer failure must leave Windows input available. */ }
            }
            return Native.CallNextHookEx(hook, code, message, data);
        }
    }
}
