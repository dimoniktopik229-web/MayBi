using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal static class DockProcessTermination
{
    internal static long Capture(uint pid)
    {
        using var process=OpenProcess(0x1000,false,pid);
        return !process.IsInvalid&&GetProcessTimes(process,out long created,out _,out _,out _)?created:0;
    }
    internal static bool Allowed(uint pid,string path,string windowsDirectory)
    {
        if(pid<=4||pid==Environment.ProcessId||string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path))return false;
        string name=Path.GetFileNameWithoutExtension(path);
        if(name.Equals("MayBi",StringComparison.OrdinalIgnoreCase)||name.Equals("explorer",StringComparison.OrdinalIgnoreCase)||name.Equals("ApplicationFrameHost",StringComparison.OrdinalIgnoreCase))return false;
        string systemRoot=Path.GetFullPath(windowsDirectory).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar)+Path.DirectorySeparatorChar;
        return !Path.GetFullPath(path).StartsWith(systemRoot,StringComparison.OrdinalIgnoreCase);
    }
    internal static void End(DockWindow window)
    {
        // Retain this exact kernel object through validation and termination.
        // Never reopen by PID after checking its creation time or kill a tree.
        if(!DockWindowCatalog.Valid(window)||window.ProcessCreated==0)throw new InvalidOperationException("This window is no longer available.");
        using var process=OpenProcess(0x1000|0x1,false,window.Pid);
        if(process.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
        var path=new StringBuilder(32768);int size=path.Capacity;
        if(!GetProcessTimes(process,out long created,out _,out _,out _)||!QueryFullProcessImageName(process,0,path,ref size))throw new Win32Exception(Marshal.GetLastWin32Error());
        if(created!=window.ProcessCreated||!path.ToString().Equals(window.Path,StringComparison.OrdinalIgnoreCase)||!DockWindowCatalog.Valid(window))throw new InvalidOperationException("This window is no longer available.");
        if(!Allowed(window.Pid,path.ToString(),Environment.GetFolderPath(Environment.SpecialFolder.Windows)))throw new InvalidOperationException("This application cannot be ended from MayDock.");
        if(!TerminateProcess(process,1))throw new Win32Exception(Marshal.GetLastWin32Error());
    }
    [DllImport("kernel32.dll",SetLastError=true)]private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetProcessTimes(SafeProcessHandle process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder path,ref int size);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool TerminateProcess(SafeProcessHandle process,uint exitCode);
}
