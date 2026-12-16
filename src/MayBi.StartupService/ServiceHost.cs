using System.Runtime.InteropServices;

// Talks to the Service Control Manager directly, as ServiceBase did, so the host needs no
// System.ServiceProcess runtime: stop and session-change notifications only.
internal static class ServiceHost
{
    private const uint OwnProcess=0x10;
    private const uint StateStopped=1,StateStartPending=2,StateStopPending=3,StateRunning=4;
    private const uint AcceptStop=0x1,AcceptSessionChange=0x80;
    private const uint ControlStop=1,ControlInterrogate=4,ControlSessionChange=0xE;
    private const uint NoError=0,CallNotImplemented=120,ExceptionInService=1064;
    private static readonly ManualResetEventSlim Stop=new(false);
    private static readonly object Gate=new();
    private static readonly ServiceMainCallback MainCallback=ServiceMain;
    private static readonly HandlerCallback ControlCallback=Control;
    private static MayBiStartupService? service;
    private static IntPtr statusHandle;
    private static Status status;
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate void ServiceMainCallback(uint count,IntPtr arguments);
    [UnmanagedFunctionPointer(CallingConvention.Winapi)] private delegate uint HandlerCallback(uint control,uint type,IntPtr data,IntPtr context);
    [StructLayout(LayoutKind.Sequential)] private struct Entry {internal IntPtr Name,Main;}
    [StructLayout(LayoutKind.Sequential)] private struct Status {internal uint Type,State,Accepted,Win32Exit,SpecificExit,Checkpoint,WaitHint;}

    internal static int Run(MayBiStartupService host)
    {
        service=host;
        IntPtr name=Marshal.StringToHGlobalUni(MayBiStartupService.ServiceName);
        try
        {
            var table=new[]{new Entry{Name=name,Main=Marshal.GetFunctionPointerForDelegate(MainCallback)},new Entry()};
            if(StartServiceCtrlDispatcher(table))return 0;
            int error=Marshal.GetLastWin32Error();
            // 1063: started from a console rather than by the Service Control Manager.
            if(error==1063)Console.Error.WriteLine("MayBi.StartupService runs as the MayBiStartup Windows service. Use --self-test to check it.");
            return error;
        }
        finally{Marshal.FreeHGlobal(name);GC.KeepAlive(MainCallback);GC.KeepAlive(ControlCallback);}
    }

    private static void ServiceMain(uint count,IntPtr arguments)
    {
        statusHandle=RegisterServiceCtrlHandlerEx(MayBiStartupService.ServiceName,ControlCallback,IntPtr.Zero);
        if(statusHandle==IntPtr.Zero)return;
        uint error=NoError;
        try
        {
            Publish(StateStartPending,0,30000);
            service!.OnStart();
            Publish(StateRunning,AcceptStop|AcceptSessionChange,0);
            ServiceEventLog.Write("Service started successfully.",EventKind.Information,0);
            Stop.Wait();
            service.OnStop();
            ServiceEventLog.Write("Service stopped successfully.",EventKind.Information,0);
        }
        catch(Exception failure)
        {
            error=ExceptionInService;
            ServiceEventLog.Write($"Service failed (0x{failure.HResult:X8}).",EventKind.Error,0);
        }
        finally{Publish(StateStopped,0,0,error);}
    }

    private static uint Control(uint control,uint type,IntPtr data,IntPtr context)
    {
        try
        {
            switch(control)
            {
                case ControlStop:
                    Publish(StateStopPending,0,5000);
                    Stop.Set();
                    return NoError;
                case ControlInterrogate:
                    lock(Gate)SetServiceStatus(statusHandle,ref status);
                    return NoError;
                case ControlSessionChange:
                    // WTSSESSION_NOTIFICATION: DWORD cbSize, DWORD dwSessionId.
                    if(data==IntPtr.Zero)return NoError;
                    int session=Marshal.ReadInt32(data,4);
                    var reason=(SessionChangeReason)(int)type;
                    // As ServiceBase did, handle it off the control dispatcher thread.
                    ThreadPool.QueueUserWorkItem(_=>{try{service?.OnSessionChange(reason,session);}catch(Exception){}});
                    return NoError;
                default:
                    return CallNotImplemented;
            }
        }
        catch{return ExceptionInService;}
    }

    private static void Publish(uint state,uint accepted,uint hint,uint error=0)
    {
        lock(Gate)
        {
            if(state==StateRunning&&Stop.IsSet)return;
            status=new(){Type=OwnProcess,State=state,Accepted=accepted,Win32Exit=error,Checkpoint=state is StateStartPending or StateStopPending?1u:0,WaitHint=hint};
            SetServiceStatus(statusHandle,ref status);
        }
    }

    [DllImport("advapi32.dll",EntryPoint="StartServiceCtrlDispatcherW",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool StartServiceCtrlDispatcher([In] Entry[] entries);
    [DllImport("advapi32.dll",EntryPoint="RegisterServiceCtrlHandlerExW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern IntPtr RegisterServiceCtrlHandlerEx(string name,HandlerCallback callback,IntPtr context);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool SetServiceStatus(IntPtr handle,ref Status status);
}
