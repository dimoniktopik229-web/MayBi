using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal enum TaskbarGuardStep{Wait,Leave,Restore}

// What the guard does at each look. It never touches the taskbars while MayBi runs, and gives a restart
// (an update, a quick relaunch) time to take the hidden taskbars over before showing them itself.
internal static class TaskbarGuardPolicy
{
    internal static readonly TimeSpan Grace=TimeSpan.FromSeconds(10);
    internal static TaskbarGuardStep Decide(bool mayBiAlive,bool leaseExists,bool newInstance,TimeSpan sinceExit)=>
        !leaseExists?TaskbarGuardStep.Leave:
        mayBiAlive?TaskbarGuardStep.Wait:
        newInstance?TaskbarGuardStep.Leave:
        sinceExit<Grace?TaskbarGuardStep.Wait:TaskbarGuardStep.Restore;
}

// A crash handler gives the taskbars back, but a process that is ended by force (Task Manager, a power
// tool) runs no code at all. While MayBi keeps taskbars hidden, a small second MayBi process waits on it
// and, if it ends without showing them again, restores them from the same recovery record MayBi keeps.
internal static class TaskbarGuard
{
    internal const string Argument="--taskbar-guard";
    private const string InstanceMutex="Local\\MayBi.Desktop";
    private static Process? running;

    // In the guard process.
    internal static bool TryRun(string[] args)
    {
        if(args is not [Argument,var pidText,var directory])return false;
        Environment.ExitCode=Run(pidText,directory);
        return true;
    }

    private static int Run(string pidText,string directory)
    {
        try
        {
            if(!uint.TryParse(pidText,out uint pid)||pid==0||!Path.IsPathFullyQualified(directory)||!Directory.Exists(directory))return 2;
            using var parent=OpenProcess(Synchronize,false,pid);
            if(parent.IsInvalid)return 2;
            var lease=new WindowsTaskbarLease(directory);
            DateTime? ended=null;
            while(true)
            {
                bool alive=WaitForSingleObject(parent,ended==null?5000u:1000u)==Timeout;
                if(!alive)ended??=DateTime.UtcNow;
                switch(TaskbarGuardPolicy.Decide(alive,lease.Exists||SetupReturn.Waiting(directory),!alive&&NewInstance(),ended is {} at?DateTime.UtcNow-at:TimeSpan.Zero))
                {
                    case TaskbarGuardStep.Leave:return 0;
                    case TaskbarGuardStep.Restore:
                        // A quick setup that was cut off may have moved the Start button of Windows too.
                        if(SetupReturn.Waiting(directory))TaskbarAlign.Sync(new Store(directory),"Keep");
                        return new TaskbarVisibilitySession(new NativeTaskbarWindows(),lease).Restore()?0:1;
                }
            }
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or Win32Exception){return 1;}
    }

    // A MayBi started again holds the single-instance mutex and takes the recovery record over itself.
    internal static bool NewInstance()
    {
        if(!Mutex.TryOpenExisting(InstanceMutex,out var mutex))return false;
        mutex.Dispose();return true;
    }

    // In MayBi: one guard while taskbars are hidden. It leaves by itself once MayBi shows them again.
    internal static void Ensure(string directory)
    {
        try
        {
            if(running is {} guard){if(!guard.HasExited)return;guard.Dispose();running=null;}
            if(Environment.ProcessPath is not {} executable)return;
            var start=new ProcessStartInfo(executable){UseShellExecute=false,CreateNoWindow=true};
            start.ArgumentList.Add(Argument);start.ArgumentList.Add(Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));start.ArgumentList.Add(directory);
            running=Process.Start(start);
        }
        catch(Exception ex) when(ex is Win32Exception or InvalidOperationException or IOException){running=null;}
    }

    private const uint Synchronize=0x100000,Timeout=0x102;
    [DllImport("kernel32.dll",SetLastError=true)]private static extern SafeProcessHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
}
