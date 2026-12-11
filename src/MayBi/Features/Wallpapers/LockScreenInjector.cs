using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace MayBi;

// Runs inside the protected MayBi service (LocalSystem, session 0). Loads
// MayBi.LockScreen.dll, MayBi's own lock screen host, into LogonUI.exe so the
// live wallpaper plays on the real lock screen and on the sign-in screen after
// boot, without Windhawk.
//
// Safety:
// - only the DLL inside the service's protected Program Files folder is loaded;
// - only when the signed-in owner turned the feature on in MayBi (HKCU switch,
//   mirrored to HKLM so it also applies before anyone signs in);
// - if LogonUI.exe crashes twice in a row while the host is loaded, however long
//   it ran first, the service stops loading it (HKLM\SOFTWARE\MayBi\LockScreen
//   Disabled=1) and the normal Windows picture comes back. A LogonUI.exe that
//   ends normally (the PC was unlocked) resets the count. Turning the switch off
//   and on in MayBi clears it too.
internal static class LockScreenInjector
{
    internal const string DllName="MayBi.LockScreen.dll",DataFolder="LockScreenData";
    internal const string MachineKey=@"SOFTWARE\MayBi\LockScreen",UserKey=@"Software\MayBi\LockScreen";
    private const int MaxFailures=2;
    internal static string DllPath=>Path.Combine(NetworkCounterProtection.DirectoryPath,DllName);
    internal static string DataPath=>Path.Combine(NetworkCounterProtection.DirectoryPath,DataFolder);

    private sealed class Watched
    {
        internal required IntPtr Handle;
        internal required bool Hosted;   // MayBi's host is loaded in this LogonUI.exe
    }

    // Crash count after a watched LogonUI.exe ended. Only processes that carried
    // the host count. A crash (NTSTATUS error code) adds one, however late it came;
    // a normal exit, such as after unlocking, means the host was fine and resets it.
    internal static int NextFailures(int failures,bool hosted,uint exitCode)
    {
        if(!hosted)return failures;
        return exitCode>=0xC0000000?Math.Max(0,failures)+1:0;
    }

    // A frozen lock screen does not crash, so the crash count never sees it; the user
    // can only hold the power button. While the host is loaded the service keeps the
    // current boot's id in PendingBoot. A graceful stop (shutdown, restart, update)
    // clears it. If it is still there from an earlier boot, the PC was reset while the
    // host was loaded, and that counts like a crash.
    private const string PendingValue="PendingBoot";
    internal static bool UncleanEnd(uint? pendingBoot,uint? currentBoot)=>pendingBoot is uint pending&&currentBoot is uint current&&pending!=current;

    internal static void Run(Func<int,bool> wait,string userSid)
    {
        var watched=new Dictionary<int,Watched>();
        int lastSwitch=-1;
        bool? pendingWritten=null;
        CheckUncleanEnd();
        try
        {
            while(!wait(0))
            {
                bool enabled=false;
                try
                {
                    int value=SyncSwitch(userSid);
                    if(value==1&&lastSwitch==0)ClearFailures();   // turned on again: try once more
                    lastSwitch=value;
                    enabled=value==1&&!Disabled()&&Prepared();
                    var running=LogonUiProcesses();
                    Review(watched,running);
                    if(enabled)
                        foreach(int pid in running)
                            if(!watched.ContainsKey(pid))Load(pid,watched);
                    pendingWritten=UpdatePending(watched,pendingWritten);
                }
                catch(Exception error)when(error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException or System.Security.SecurityException)
                {Status("LastError",error.GetType().Name+": "+error.Message);}
                if(wait(enabled?400:3000))break;
            }
        }
        finally
        {
            foreach(var item in watched.Values)CloseHandle(item.Handle);
            ClearPending();   // the service stops normally: not a reset
        }
    }

    private static uint? BootId()
    {
        try
        {
            using var key=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters");
            return key?.GetValue("BootId") is int id?unchecked((uint)id):null;
        }
        catch(Exception error)when(error is System.Security.SecurityException or UnauthorizedAccessException or IOException){return null;}
    }

    private static void CheckUncleanEnd()
    {
        try
        {
            using var key=Registry.LocalMachine.CreateSubKey(MachineKey);
            if(key.GetValue(PendingValue) is not int stored)return;
            if(!UncleanEnd(unchecked((uint)stored),BootId()))return;   // same boot (service restart) or unknown: not counted
            key.DeleteValue(PendingValue,false);
            int failures=NextFailures(key.GetValue("Failures") is int n?n:0,true,0xC0000000);
            key.SetValue("Failures",failures,RegistryValueKind.DWord);
            Status("LastCrash",$"The PC was reset while the lock screen host was loaded ({failures}/{MaxFailures}).");
            if(failures>=MaxFailures)
            {
                key.SetValue("Disabled",1,RegistryValueKind.DWord);
                Status("LastEvent","Lock screen host turned off after the PC was reset twice while it was loaded.");
            }
        }
        catch(Exception error)when(error is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
    }

    private static bool? UpdatePending(Dictionary<int,Watched> watched,bool? written)
    {
        bool hosted=false;foreach(var item in watched.Values)if(item.Hosted&&item.Handle!=IntPtr.Zero){hosted=true;break;}
        if(written==hosted)return written;
        if(!hosted){ClearPending();return false;}
        if(BootId() is not uint boot)return written;   // no boot id: nothing to compare later
        using var key=Registry.LocalMachine.CreateSubKey(MachineKey);
        key.SetValue(PendingValue,unchecked((int)boot),RegistryValueKind.DWord);
        return true;
    }

    private static void ClearPending()
    {
        try{using var key=Registry.LocalMachine.OpenSubKey(MachineKey,true);key?.DeleteValue(PendingValue,false);}
        catch(Exception error)when(error is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
    }

    // 1 = on, 0 = off. The user's own choice wins while their profile is loaded.
    private static int SyncSwitch(string userSid)
    {
        int? user=null;
        try
        {
            using var key=Registry.Users.OpenSubKey(userSid+"\\"+UserKey);
            if(key?.GetValue("Enabled") is int value)user=value==1?1:0;
        }
        catch(Exception error)when(error is System.Security.SecurityException or UnauthorizedAccessException or IOException){}
        using var machine=Registry.LocalMachine.CreateSubKey(MachineKey);
        if(user is int choice)
        {
            if(machine.GetValue("Enabled") is not int stored||stored!=choice)machine.SetValue("Enabled",choice,RegistryValueKind.DWord);
            return choice;
        }
        return machine.GetValue("Enabled") is int saved&&saved==1?1:0;
    }

    private static bool Disabled()
    {
        using var machine=Registry.LocalMachine.OpenSubKey(MachineKey);
        return machine?.GetValue("Disabled") is int value&&value!=0;
    }

    private static void ClearFailures()
    {
        using var machine=Registry.LocalMachine.CreateSubKey(MachineKey);
        machine.SetValue("Disabled",0,RegistryValueKind.DWord);machine.SetValue("Failures",0,RegistryValueKind.DWord);
        Status("LastEvent","Turned on again, crash counter cleared.");
    }

    private static void Status(string name,string text)
    {
        try
        {
            using var machine=Registry.LocalMachine.CreateSubKey(MachineKey+"\\Status");
            machine.SetValue(name,DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+text,RegistryValueKind.String);
        }
        catch(Exception error)when(error is UnauthorizedAccessException or IOException or System.Security.SecurityException){}
    }

    // The host and its data folder must sit in the protected service folder.
    private static bool Prepared()
    {
        if(!File.Exists(DllPath)||!NetworkCounterProtection.SafePath(DllPath,false))return false;
        if(!Directory.Exists(DataPath))Directory.CreateDirectory(DataPath);   // inherits the protected folder's ACL
        return NetworkCounterProtection.SafePath(DataPath,true);
    }

    private static HashSet<int> LogonUiProcesses()
    {
        var result=new HashSet<int>();
        foreach(var process in Process.GetProcessesByName("LogonUI"))
        {
            using(process)result.Add(process.Id);
        }
        return result;
    }

    // Counts LogonUI crashes while the host was loaded.
    private static void Review(Dictionary<int,Watched> watched,HashSet<int> running)
    {
        foreach(var pair in new List<KeyValuePair<int,Watched>>(watched))
        {
            var item=pair.Value;
            if(item.Handle==IntPtr.Zero){if(!running.Contains(pair.Key))watched.Remove(pair.Key);continue;}
            if(WaitForSingleObject(item.Handle,0)!=0)continue;   // still running
            uint code=GetExitCodeProcess(item.Handle,out uint exit)?exit:0;
            CloseHandle(item.Handle);watched.Remove(pair.Key);
            if(!item.Hosted)continue;
            using var key=Registry.LocalMachine.CreateSubKey(MachineKey);
            int before=key.GetValue("Failures") is int n?n:0;
            int failures=NextFailures(before,true,code);
            if(failures!=before)key.SetValue("Failures",failures,RegistryValueKind.DWord);
            if(failures==0)continue;
            Status("LastCrash",$"LogonUI.exe ended with 0x{code:X8} ({failures}/{MaxFailures}).");
            if(failures>=MaxFailures)
            {
                key.SetValue("Disabled",1,RegistryValueKind.DWord);
                Status("LastEvent","Lock screen host turned off after repeated LogonUI.exe crashes.");
            }
        }
    }

    private static void Load(int pid,Dictionary<int,Watched> watched)
    {
        const uint Access=0x0002|0x0008|0x0010|0x0020|0x0400|0x00100000; // CREATE_THREAD|VM_OPERATION|VM_READ|VM_WRITE|QUERY_INFORMATION|SYNCHRONIZE
        IntPtr process=OpenProcess(Access,false,pid);
        if(process==IntPtr.Zero){Status("LastError",$"OpenProcess({pid}) failed: {Marshal.GetLastWin32Error()}");watched[pid]=new(){Handle=OpenProcess(0x00101000,false,pid),Hosted=false};return;}
        var item=new Watched{Handle=process,Hosted=false};
        watched[pid]=item;
        if(!IsWow64Process(process,out bool wow)||wow)return;
        if(HasModule(process)){item.Hosted=true;return;}   // already there, for example after a service restart: still guarded
        string path=DllPath+"\0";
        byte[] bytes=Encoding.Unicode.GetBytes(path);
        IntPtr remote=VirtualAllocEx(process,IntPtr.Zero,(UIntPtr)bytes.Length,0x3000,0x04);
        if(remote==IntPtr.Zero){Status("LastError","VirtualAllocEx failed: "+Marshal.GetLastWin32Error());return;}
        bool free=true;
        try
        {
            if(!WriteProcessMemory(process,remote,bytes,(UIntPtr)bytes.Length,out _)){Status("LastError","WriteProcessMemory failed: "+Marshal.GetLastWin32Error());return;}
            IntPtr loadLibrary=GetProcAddress(GetModuleHandle("kernel32.dll"),"LoadLibraryW");
            IntPtr thread=CreateRemoteThread(process,IntPtr.Zero,UIntPtr.Zero,loadLibrary,remote,0,out _);
            if(thread==IntPtr.Zero){Status("LastError","CreateRemoteThread failed: "+Marshal.GetLastWin32Error());return;}
            try
            {
                if(WaitForSingleObject(thread,10_000)!=0){free=false;item.Hosted=true;Status("LastError","LoadLibrary in LogonUI.exe did not finish in time.");return;}   // it may still load: keep guarding
                GetExitCodeThread(thread,out uint loaded);
                if(loaded==0){Status("LastError","LogonUI.exe could not load the lock screen host.");return;}
                item.Hosted=true;
                Status("LastLoad",$"Loaded into LogonUI.exe pid {pid}.");
            }
            finally{CloseHandle(thread);}
        }
        finally{if(free)VirtualFreeEx(process,remote,UIntPtr.Zero,0x8000);}
    }

    private static bool HasModule(IntPtr process)
    {
        var modules=new IntPtr[1024];
        if(!EnumProcessModulesEx(process,modules,modules.Length*IntPtr.Size,out int needed,0x02))return false;
        int count=Math.Min(needed/IntPtr.Size,modules.Length);
        var name=new char[1024];
        for(int index=0;index<count;index++)
        {
            uint length=GetModuleFileNameEx(process,modules[index],name,name.Length);
            if(length>0&&length<name.Length&&string.Equals(new string(name,0,(int)length),DllPath,StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }

    [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr OpenProcess(uint access,bool inherit,int pid);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool IsWow64Process(IntPtr process,[MarshalAs(UnmanagedType.Bool)] out bool wow64);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr VirtualAllocEx(IntPtr process,IntPtr address,UIntPtr size,uint type,uint protect);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool VirtualFreeEx(IntPtr process,IntPtr address,UIntPtr size,uint type);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr written);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern IntPtr CreateRemoteThread(IntPtr process,IntPtr attributes,UIntPtr stack,IntPtr start,IntPtr parameter,uint flags,out uint threadId);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern uint WaitForSingleObject(IntPtr handle,uint milliseconds);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetExitCodeThread(IntPtr thread,out uint code);
    [DllImport("kernel32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr GetModuleHandle(string name);
    [DllImport("kernel32.dll",CharSet=CharSet.Ansi,SetLastError=true)] private static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll",EntryPoint="K32EnumProcessModulesEx",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool EnumProcessModulesEx(IntPtr process,[Out] IntPtr[] modules,int size,out int needed,uint filter);
    [DllImport("kernel32.dll",EntryPoint="K32GetModuleFileNameExW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern uint GetModuleFileNameEx(IntPtr process,IntPtr module,[Out] char[] name,int size);
}
