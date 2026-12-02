using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;

namespace MayBi;

// This role exists only in the protected NativeAOT executable. It has no UI,
// user profile or arbitrary IPC commands. Its only GUI launch is the fixed
// configured client with a verified, non-elevated token of that same user.
internal static class NetworkCounterServiceHost
{
    internal const string Switch="--service";
    internal const string Name="MayBi";
    private static readonly ManualResetEventSlim Stop=new(false);
    private static readonly object Gate=new();
    private static readonly ServiceMainCallback MainCallback=ServiceMain;
    private static readonly HandlerCallback ControlCallback=Control;
    private static IntPtr statusHandle;
    private static Status status;
    private static NetworkCounterConfiguration? configuration;
    private static ServiceGuiLauncher? gui;
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void ServiceMainCallback(uint count,IntPtr arguments);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint HandlerCallback(uint control,uint type,IntPtr data,IntPtr context);
    [StructLayout(LayoutKind.Sequential)] private struct Entry {internal IntPtr Name,Main;}
    [StructLayout(LayoutKind.Sequential)] private struct Status {internal uint Type,State,Accepted,Win32Exit,SpecificExit,Checkpoint,WaitHint;}
    internal static bool ArgumentsValid(string[] args)=>args.Length==1&&args[0]==Switch;
    internal static int Run(NetworkCounterConfiguration config)
    {
        using var identity=WindowsIdentity.GetCurrent();using var process=Process.GetCurrentProcess();
        if(identity.User?.IsWellKnown(WellKnownSidType.LocalSystemSid)!=true||process.SessionId!=0)return 2;
        configuration=config;IntPtr name=Marshal.StringToHGlobalUni(Name);
        try
        {
            var table=new[]{new Entry{Name=name,Main=Marshal.GetFunctionPointerForDelegate(MainCallback)},new Entry()};
            return StartServiceCtrlDispatcher(table)?0:Marshal.GetLastWin32Error();
        }
        finally{Marshal.FreeHGlobal(name);GC.KeepAlive(MainCallback);GC.KeepAlive(ControlCallback);}
    }
    private static void ServiceMain(uint count,IntPtr arguments)
    {
        statusHandle=RegisterServiceCtrlHandlerEx(Name,ControlCallback,IntPtr.Zero);if(statusHandle==IntPtr.Zero)return;
        uint error=0;
        try
        {
            Publish(2,0,5000);
            if(configuration!=null){gui=new ServiceGuiLauncher(configuration);gui.Start();}
            if(!Stop.IsSet)Publish(4,0x85,0);
            RunLoop(new NetworkCounterNative(),milliseconds=>Stop.Wait(milliseconds),()=>Environment.TickCount64);
        }
        catch{error=1064;}
        finally{gui?.Dispose();gui=null;Publish(1,0,0,error);}
    }
    private static uint Control(uint control,uint type,IntPtr data,IntPtr context)
    {
        try
        {
            if(control is 1 or 5){Stop.Set();Publish(3,0,5000);return 0;}
            if(control==4){lock(Gate)SetServiceStatus(statusHandle,ref status);return 0;}
            if(control==14&&data!=IntPtr.Zero&&Marshal.ReadInt32(data)>=8){gui?.Session(type,unchecked((uint)Marshal.ReadInt32(data,4)));return 0;}
            return 120;
        }
        catch{return 1064;}
    }
    private static void Publish(uint state,uint accepted,uint hint,uint error=0)
    {
        lock(Gate)
        {
            if(state==4&&Stop.IsSet)return;
            status=new(){Type=0x10,State=state,Accepted=accepted,Win32Exit=error,Checkpoint=state is 2 or 3?1u:0,WaitHint=hint};
            SetServiceStatus(statusHandle,ref status);
        }
    }
    internal static void RunLoop(INetworkCounterApi api,Func<int,bool> wait,Func<long> now)
    {
        while(!wait(0))
        {
            int delay=2000;
            try{if(NetworkCounterWorker.EnablePass(api,now,now()+2000,()=>wait(0)))delay=30000;}
            catch(Exception error)when(error is InvalidOperationException or Win32Exception or UnauthorizedAccessException or System.IO.IOException){delay=30000;}
            if(wait(delay))return;
        }
    }
    [DllImport("advapi32.dll",EntryPoint="StartServiceCtrlDispatcherW",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool StartServiceCtrlDispatcher([In] Entry[] entries);
    [DllImport("advapi32.dll",EntryPoint="RegisterServiceCtrlHandlerExW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr RegisterServiceCtrlHandlerEx(string name,HandlerCallback callback,IntPtr context);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool SetServiceStatus(IntPtr handle,ref Status status);
}
