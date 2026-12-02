using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace MayBi;

// An owned native child below Explorer's icons. Explorer styles are never changed.
internal sealed class DesktopWallpaperLayer:IDisposable
{
    internal IntPtr Handle {get;private set;}
    internal IntPtr Parent {get;private set;}
    internal bool Alive=>Handle!=IntPtr.Zero&&Native.IsWindow(Handle)&&Native.IsWindow(Parent)&&Native.GetParent(Handle)==Parent;
    internal DesktopWallpaperLayer(WallpaperMonitor monitor,IntPtr syntheticParent=default)
    {
        try
        {
            if(syntheticParent!=IntPtr.Zero)
            {
                if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics")||!OwnedBy(syntheticParent,Environment.ProcessId))throw new InvalidOperationException("An owned isolated parent is required.");
                Parent=syntheticParent;
                Handle=Native.CreateWindowEx(0x08000000|0x80|0x20,"STATIC","MayBi isolated web wallpaper",0x40000000|0x02000000|0x04000000,0,0,monitor.Bounds.Width,monitor.Bounds.Height,Parent,IntPtr.Zero,Native.GetModuleHandle(null),IntPtr.Zero);
                if(Handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastPInvokeError());
                return;
            }
            IntPtr progman=Native.FindWindow("Progman",null);if(progman==IntPtr.Zero)throw Unavailable();
            Native.SendMessageTimeout(progman,0x052c,new IntPtr(0xd),new IntPtr(1),2,500,out _);
            IntPtr icons=Native.FindWindowEx(progman,IntPtr.Zero,"SHELLDLL_DefView",null);
            IntPtr worker=Native.FindWindowEx(progman,IntPtr.Zero,"WorkerW",null);bool raised=icons!=IntPtr.Zero&&worker!=IntPtr.Zero;
            if(!raised)Native.EnumWindows((window,_)=>
            {
                if(Native.FindWindowEx(window,IntPtr.Zero,"SHELLDLL_DefView",null)==IntPtr.Zero)return true;
                worker=Native.FindWindowEx(IntPtr.Zero,window,"WorkerW",null);return false;
            },IntPtr.Zero);
            Parent=raised?progman:worker;if(Parent==IntPtr.Zero)throw Unavailable();
            uint extended=0x08000000|0x80|0x20;if(raised)extended|=0x80000;
            Handle=Native.CreateWindowEx(extended,"STATIC","MayBi web wallpaper",0x40000000|0x02000000|0x04000000|4,0,0,monitor.Bounds.Width,monitor.Bounds.Height,Parent,IntPtr.Zero,Native.GetModuleHandle(null),IntPtr.Zero);
            if(Handle==IntPtr.Zero)throw new Win32Exception(Marshal.GetLastPInvokeError());
            if(raised&&!Native.SetLayeredWindowAttributes(Handle,0,255,2))throw new Win32Exception(Marshal.GetLastPInvokeError());
            var point=new Native.POINT{X=monitor.Bounds.Left,Y=monitor.Bounds.Top};Native.MapWindowPoints(IntPtr.Zero,Parent,ref point,1);
            if(!Native.SetWindowPos(Handle,raised?icons:IntPtr.Zero,point.X,point.Y,monitor.Bounds.Width,monitor.Bounds.Height,0x10))throw new Win32Exception(Marshal.GetLastPInvokeError());
        }
        catch{Dispose();throw;}
    }
    internal void Show(){if(!Alive)throw Unavailable();Native.ShowWindow(Handle,4);}
    internal void Hide(){if(Handle!=IntPtr.Zero&&Native.IsWindow(Handle))Native.ShowWindow(Handle,0);}
    internal WallpaperVideoSnapshot Snapshot(bool opened,bool paused)
    {
        var name=new StringBuilder(128);Native.GetClassName(Parent,name,name.Capacity);Native.GetWindowRect(Handle,out var rect);
        return new(Alive,opened,paused,0,null,rect.Right-rect.Left,rect.Bottom-rect.Top,Handle.ToInt64(),Parent.ToInt64(),name.ToString(),Alive&&name.ToString() is "Progman" or "WorkerW",rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
    }
    internal static bool OwnedBy(IntPtr handle,int processId){Native.GetWindowThreadProcessId(handle,out uint owner);return handle!=IntPtr.Zero&&Native.IsWindow(handle)&&owner==(uint)processId;}
    internal static (int Width,int Height) ClientSize(IntPtr handle){if(!Native.GetClientRect(handle,out var rect))throw Unavailable();return(Math.Max(1,rect.Right-rect.Left),Math.Max(1,rect.Bottom-rect.Top));}
    public void Dispose(){Hide();if(Handle!=IntPtr.Zero&&Native.IsWindow(Handle))Native.DestroyWindow(Handle);Handle=Parent=IntPtr.Zero;}
    private static Exception Unavailable()=>new InvalidOperationException(Localization.Text("The Windows desktop layer is unavailable. Try again after Explorer has restarted."));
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
        [DllImport("user32.dll")]internal static extern IntPtr GetParent(IntPtr window);
        [DllImport("user32.dll")]internal static extern bool GetWindowRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll")]internal static extern bool GetClientRect(IntPtr window,out RECT rectangle);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]internal static extern int GetClassName(IntPtr window,StringBuilder name,int length);
        [DllImport("user32.dll")]internal static extern bool ShowWindow(IntPtr window,int command);
        [DllImport("user32.dll")]internal static extern int MapWindowPoints(IntPtr from,IntPtr to,ref POINT point,uint count);
        [DllImport("user32.dll")]internal static extern bool DestroyWindow(IntPtr window);
    }
}
