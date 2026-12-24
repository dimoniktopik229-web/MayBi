using System;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

// One answer to "is something shown in full screen right now" for the glow, the cursor trail, focus dimming,
// hot corners and the live lock screen.
internal static class FullscreenForeground
{
    // A window that covers its whole display: a game, a video, a presentation. Not MayBi itself, the desktop
    // or the taskbar, and not a maximized window with a title bar, which covers the display when the taskbar hides.
    internal static bool Now()
    {
        IntPtr window=GetForegroundWindow();
        if(window==IntPtr.Zero||!GetWindowRect(window,out var rect))return false;
        GetWindowThreadProcessId(window,out uint process);
        if(process==(uint)Environment.ProcessId)return false;
        var name=new StringBuilder(64);GetClassName(window,name,name.Capacity);
        var info=new MonitorInfo{Size=Marshal.SizeOf<MonitorInfo>()};
        if(!GetMonitorInfo(MonitorFromWindow(window,2),ref info))return false;
        bool titled=(GetWindowLong(window,-16)&0x00C00000)==0x00C00000;
        return Covers(name.ToString(),rect,info.Monitor,titled&&IsZoomed(window));
    }
    internal static bool Covers(string type,Bounds window,Bounds display,bool maximizedWithTitle)=>!maximizedWithTitle&&
        type is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or
            // Task View, Alt+Tab, Start and search also cover the display. Store apps stand in ApplicationFrameWindow.
            "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "TaskSwitcherWnd" or "ForegroundStaging" or "Windows.UI.Core.CoreWindow")&&
        window.Left<=display.Left&&window.Top<=display.Top&&window.Right>=display.Right&&window.Bottom>=display.Bottom;

    [StructLayout(LayoutKind.Sequential)]internal struct Bounds{internal int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)]private struct MonitorInfo{internal int Size;internal Bounds Monitor,Work;internal int Flags;}
    [DllImport("user32.dll")]private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out Bounds bounds);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder name,int length);
    [DllImport("user32.dll")]private static extern int GetWindowLong(IntPtr window,int index);
    [DllImport("user32.dll")]private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr MonitorFromWindow(IntPtr window,uint flags);
    [DllImport("user32.dll")]private static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
}
