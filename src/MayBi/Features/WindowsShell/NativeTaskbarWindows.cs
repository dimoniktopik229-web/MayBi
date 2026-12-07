using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal sealed class NativeTaskbarWindows : ITaskbarWindows
{
    internal static bool IsTaskbarClass(string name)=>name is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
    public TaskbarWindow[] Capture()
    {
        var result=new List<TaskbarWindow>();
        EnumWindows((window,_)=>{if(Describe(window) is {} item)result.Add(item);return true;},IntPtr.Zero);
        return result.ToArray();
    }
    public bool IsCurrent(TaskbarWindow window)=>Describe(window.Handle) is {} current && current.Owner==window.Owner && current.ClassName==window.ClassName;
    public bool SetVisible(TaskbarWindow window,bool visible)
    {
        if(!IsCurrent(window))return false;
        ShowWindow(window.Handle,visible?8:0); // SW_SHOWNA / SW_HIDE: never activate the taskbar.
        return !IsWindow(window.Handle) || IsWindowVisible(window.Handle)==visible;
    }
    private static readonly string ExplorerPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
    private static TaskbarWindow? Describe(IntPtr window)
    {
        if(!IsWindow(window) || GetAncestor(window,2)!=window)return null;
        var name=new StringBuilder(128);GetClassName(window,name,name.Capacity);
        if(!IsTaskbarClass(name.ToString()))return null;
        GetWindowThreadProcessId(window,out uint pid);
        if(pid==0)return null;
        try
        {
            using var processHandle=OpenProcess(0x1000,false,pid);
            if(processHandle.IsInvalid)return null;
            var image=new StringBuilder(1024);int length=image.Capacity;
            if(!QueryFullProcessImageName(processHandle,0,image,ref length) || !string.Equals(image.ToString(),ExplorerPath,StringComparison.OrdinalIgnoreCase))return null;
            using var process=Process.GetProcessById((int)pid);
            return new(window,new(pid,process.StartTime.ToUniversalTime().Ticks),IsWindowVisible(window),name.ToString());
        }
        catch{return null;}
    }
    private delegate bool EnumWindowProc(IntPtr window,IntPtr state);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindowProc callback,IntPtr state);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")]private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr window,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,StringBuilder name,int length);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("user32.dll")]private static extern bool ShowWindow(IntPtr window,int command);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder name,ref int length);
}
