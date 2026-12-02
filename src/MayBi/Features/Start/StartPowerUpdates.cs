using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MayBi;

// Read Windows Update's own restart requirement, not the generic CBS reboot
// marker (which can also belong to an unrelated optional Windows feature).
internal static class StartPowerUpdates
{
    private static bool pending;
    internal static bool Cached=>System.Threading.Volatile.Read(ref pending);
    internal static Task<bool> Refresh()=>Task.Run(()=>
    {
        bool value=Read();System.Threading.Volatile.Write(ref pending,value);return value;
    });
    private static bool Read()
    {
        object? information=null;
        try
        {
            var type=Type.GetTypeFromProgID("Microsoft.Update.SystemInfo");
            if(type!=null){information=Activator.CreateInstance(type);return (bool)((dynamic)information!).RebootRequired;}
        }
        catch(Exception error)when(error is COMException or InvalidOperationException or UnauthorizedAccessException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException){}
        finally{if(information!=null&&Marshal.IsComObject(information))Marshal.FinalReleaseComObject(information);}
        try{using var key=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired");return key!=null;}
        catch(Exception error)when(error is UnauthorizedAccessException or System.Security.SecurityException){return false;}
    }
}
