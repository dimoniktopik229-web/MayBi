using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;

namespace MayBi;

internal static class StartKeyboardDiagnostics
{
    internal static async Task Run(CornerStartWindow menu,Action<string,bool> check)
    {
        menu.Collapse();await Task.Delay(400);int maybi=0,windows=0;
        using var hook=new StartKeyHook(menu.Dispatcher,()=>{maybi++;if(menu.IsOpen)menu.Collapse();else menu.Open(false);},()=>windows++,true);
        await Task.Run(()=>SpinWait.SpinUntil(()=>hook.Active,2000));
        check("Native Start keyboard hook installs",hook.Active);if(!hook.Active)return;
        var foreground=Native.GetForegroundWindow();
        StartKeyHook.InjectForDiagnostic((0x5B,false),(0x5B,true));await Task.Delay(650);
        check("Native Win release opens MayBi once",maybi==1 && menu.IsOpen);
        check("Native Win mask suppresses the Windows menu",Native.GetForegroundWindow()==foreground);
        StartKeyHook.InjectForDiagnostic((0x5C,false),(0x5C,true));await Task.Delay(450);
        check("Native right Win release toggles MayBi",maybi==2 && !menu.IsOpen);
        StartKeyHook.InjectForDiagnostic((0x11,false),(0x5B,false),(0x5B,true),(0x11,true));await Task.Delay(250);
        check("Native Ctrl Win routes to Windows without MayBi",windows==1 && maybi==2);
        menu.Activate();StartKeyHook.OpenWindowsStart();await Task.Delay(3500);
        GetWindowThreadProcessId(Native.GetForegroundWindow(),out uint id);string name="";try{using var process=Process.GetProcessById((int)id);name=process.ProcessName;}catch{}
        var cls=new System.Text.StringBuilder(128);GetClassName(Native.GetForegroundWindow(),cls,128);
        var title=new System.Text.StringBuilder(128);GetWindowText(Native.GetForegroundWindow(),title,128);
        check("Native Start foreground evidence: "+name+" / "+cls+" / "+title,true);
        bool visibleStart=false;
        EnumWindows((window,_)=>
        {
            GetWindowThreadProcessId(window,out uint pid);string processName="";try{using var process=Process.GetProcessById((int)pid);processName=process.ProcessName;}catch{}
            if(!processName.Contains("StartMenu",StringComparison.OrdinalIgnoreCase))return true;
            DwmGetWindowAttribute(window,14,out int cloaked,4);Native.GetWindowRect(window,out var rect);
            check("Native Start host window: visible="+Native.IsWindowVisible(window)+" cloaked="+cloaked+" size="+(rect.Right-rect.Left)+"x"+(rect.Bottom-rect.Top),true);
            visibleStart|=Native.IsWindowVisible(window) && cloaked==0 && rect.Right>rect.Left && rect.Bottom>rect.Top;return true;
        },IntPtr.Zero);
        check("Native Windows Start view visible via shell "+WindowsStartShell.LastError.ToString("X8"),StartKeyHook.LastWindowsRequestSucceeded && WindowsStartShell.LastVisible);
        StartKeyHook.InjectForDiagnostic((0x1B,false),(0x1B,true));await Task.Delay(180);
    }
    // Native worker lifecycle without injecting any keyboard messages or
    // activating any real application. The main dispatcher is deliberately
    // unable to pump while waiting for the independent installer/uninstaller.
    internal static void RunWorker(CornerStartWindow menu,Action<string,bool> check)
    {
        int actions=0;
        using var hook=new StartKeyHook(menu.Dispatcher,()=>actions++,()=>actions++,diagnosticInput:true,initiallySuspended:true);
        check("Game-suspended Start keyboard hook starts uninstalled",!hook.Active&&!hook.Installed);
        hook.SetSuspended(false);
        bool installed=SpinWait.SpinUntil(()=>hook.Installed,2000);
        check("Start keyboard hook installs even while the WPF dispatcher cannot pump",installed&&hook.Active);
        hook.SetSuspended(true);
        check("Game keyboard pass-through becomes effective immediately",!hook.Active);
        check("Game suspension removes the native keyboard hook independently of WPF",SpinWait.SpinUntil(()=>!hook.Installed,2000));
        hook.SetSuspended(false);check("Leaving the game reinstalls Win replacement",SpinWait.SpinUntil(()=>hook.Active,2000));
        for(int i=0;i<24;i++){hook.SetSuspended(true);hook.SetSuspended(false);}
        hook.SetSuspended(true);
        check("Rapid foreground transitions settle without a native keyboard hook",SpinWait.SpinUntil(()=>!hook.Installed,2000)&&!hook.Active);
        hook.SetSuspended(false);check("Keyboard replacement can resume after rapid switching",SpinWait.SpinUntil(()=>hook.Active,2000));
        hook.Dispose();check("Shutdown removes the hook without waiting for WPF",SpinWait.SpinUntil(()=>!hook.Installed,2000)&&actions==0);
    }
    private delegate bool EnumWindow(IntPtr window,IntPtr data);
    [DllImport("user32.dll")]private static extern bool EnumWindows(EnumWindow callback,IntPtr data);
    [DllImport("dwmapi.dll")]private static extern int DwmGetWindowAttribute(IntPtr window,int attr,out int value,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(IntPtr window,System.Text.StringBuilder text,int max);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetClassName(IntPtr window,System.Text.StringBuilder text,int max);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint id);
}
