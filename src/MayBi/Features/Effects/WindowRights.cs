using System;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// Windows keeps a normal-rights app from moving or reading windows of an app run as administrator (UIPI).
internal static class WindowRights
{
    private static readonly Lazy<bool> elevated=new(()=>
    {
        try{using var identity=WindowsIdentity.GetCurrent();return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);}
        catch(Exception){return false;}
    });
    internal static bool MayBiElevated=>elevated.Value;

    // True when the window belongs to a process MayBi may not touch: an administrator app while MayBi has normal rights.
    internal static bool BlockedForMayBi(IntPtr window)
    {
        if(window==IntPtr.Zero||MayBiElevated)return false;
        GetWindowThreadProcessId(window,out uint pid);
        return pid!=0&&Denied(pid);
    }

    // PROCESS_QUERY_INFORMATION | PROCESS_VM_READ: granted for any app of the same user at the same level,
    // refused with "access denied" for an elevated one.
    internal static bool Denied(uint pid)
    {
        using var process=OpenProcess(0x0410,false,pid);
        if(!process.IsInvalid)return false;
        return Marshal.GetLastWin32Error()==5;
    }

    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
}
