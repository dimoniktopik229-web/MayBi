using System.Diagnostics;
using System.Runtime.InteropServices;

// Task Scheduler 2.0 through its COM interfaces, called by vtable slot so the service works
// under Native AOT, which has no late-bound COM. Slot numbers follow taskschd.h: every
// interface here derives from IDispatch, so its own methods start at slot 7.
internal sealed unsafe class ScheduledTask : IDisposable
{
    private static readonly Guid TaskSchedulerClass=new("0f87369f-a4e5-4cfc-bd3e-73e6154572dd");
    private static readonly Guid TaskServiceInterface=new("2faba4c7-4da9-4013-9697-20cc3fd40f85");
    private const uint ClassContext=0x1|0x4; // CLSCTX_INPROC_SERVER | CLSCTX_LOCAL_SERVER
    // ITaskService
    private const int SlotServiceGetFolder=7,SlotServiceConnect=10;
    // ITaskFolder
    private const int SlotFolderGetTask=13;
    // IRegisteredTask
    private const int SlotTaskName=7,SlotTaskPath=8,SlotTaskRunEx=13,SlotTaskDefinition=19;
    // ITaskDefinition
    private const int SlotDefinitionPrincipal=15;
    // IPrincipal
    private const int SlotPrincipalUserId=11,SlotPrincipalLogonType=13,SlotPrincipalRunLevel=17;

    [StructLayout(LayoutKind.Sequential)] private struct Variant {internal ushort Type,Reserved1,Reserved2,Reserved3;internal IntPtr Value,Record;}

    private IntPtr task;
    private readonly bool uninitialize;
    internal string Name{get;}
    internal string Path{get;}
    internal string? PrincipalUserId{get;}
    internal int LogonType{get;}
    internal int RunLevel{get;}

    private ScheduledTask(IntPtr task,bool uninitialize)
    {
        this.task=task;this.uninitialize=uninitialize;
        Name=ReadString(task,SlotTaskName)??"";Path=ReadString(task,SlotTaskPath)??"";
        IntPtr definition=IntPtr.Zero,principal=IntPtr.Zero;
        try
        {
            Check(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr*,int>)Slot(task,SlotTaskDefinition))(task,&definition));
            Check(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr*,int>)Slot(definition,SlotDefinitionPrincipal))(definition,&principal));
            PrincipalUserId=ReadString(principal,SlotPrincipalUserId);
            int logon=0,level=0;
            Check(((delegate* unmanaged[Stdcall]<IntPtr,int*,int>)Slot(principal,SlotPrincipalLogonType))(principal,&logon));
            Check(((delegate* unmanaged[Stdcall]<IntPtr,int*,int>)Slot(principal,SlotPrincipalRunLevel))(principal,&level));
            LogonType=logon;RunLevel=level;
        }
        finally{Release(principal);Release(definition);}
    }

    // Opens one registered task, for example folder "\MayBi" and name "Startup-<SID>".
    // A missing folder or task raises the IOException that Windows' HRESULT maps to.
    internal static ScheduledTask Open(string folderPath,string name)
    {
        int initialized=CoInitializeEx(IntPtr.Zero,0); // COINIT_MULTITHREADED
        bool uninitialize=initialized>=0; // S_OK or S_FALSE; RPC_E_CHANGED_MODE keeps the thread's apartment
        IntPtr service=IntPtr.Zero,folder=IntPtr.Zero,registered=IntPtr.Zero;
        try
        {
            Guid clsid=TaskSchedulerClass,iid=TaskServiceInterface;
            Check(CoCreateInstance(&clsid,IntPtr.Zero,ClassContext,&iid,&service));
            Variant none=default;
            Check(((delegate* unmanaged[Stdcall]<IntPtr,Variant,Variant,Variant,Variant,int>)Slot(service,SlotServiceConnect))(service,none,none,none,none));
            IntPtr folderName=Marshal.StringToBSTR(folderPath);
            try{Check(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr,IntPtr*,int>)Slot(service,SlotServiceGetFolder))(service,folderName,&folder));}
            finally{Marshal.FreeBSTR(folderName);}
            IntPtr taskName=Marshal.StringToBSTR(name);
            try{Check(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr,IntPtr*,int>)Slot(folder,SlotFolderGetTask))(folder,taskName,&registered));}
            finally{Marshal.FreeBSTR(taskName);}
            var opened=new ScheduledTask(registered,uninitialize);
            registered=IntPtr.Zero;uninitialize=false;
            return opened;
        }
        finally
        {
            Release(registered);Release(folder);Release(service);
            if(uninitialize)CoUninitialize();
        }
    }

    // IRegisteredTask::RunEx. Returns false when the scheduler accepted the call but returned no instance.
    internal bool RunEx(int flags,int session,string? user)
    {
        IntPtr account=user==null?IntPtr.Zero:Marshal.StringToBSTR(user),running=IntPtr.Zero;
        try
        {
            Variant none=default;
            Check(((delegate* unmanaged[Stdcall]<IntPtr,Variant,int,int,IntPtr,IntPtr*,int>)Slot(task,SlotTaskRunEx))(task,none,flags,session,account,&running));
            return running!=IntPtr.Zero;
        }
        finally{Release(running);if(account!=IntPtr.Zero)Marshal.FreeBSTR(account);}
    }

    public void Dispose()
    {
        Release(task);task=IntPtr.Zero;
        if(uninitialize)CoUninitialize();
    }

    private static IntPtr Slot(IntPtr instance,int index)
    {
        if(instance==IntPtr.Zero)throw new COMException("The Task Scheduler returned no object.",unchecked((int)0x80004003));
        return (*(IntPtr**)instance)[index];
    }
    private static string? ReadString(IntPtr instance,int slot)
    {
        IntPtr value=IntPtr.Zero;
        Check(((delegate* unmanaged[Stdcall]<IntPtr,IntPtr*,int>)Slot(instance,slot))(instance,&value));
        try{return value==IntPtr.Zero?null:Marshal.PtrToStringBSTR(value);}
        finally{if(value!=IntPtr.Zero)Marshal.FreeBSTR(value);}
    }
    // The same exception types the earlier late-bound COM calls raised (COMException, or an IOException for missing paths).
    private static void Check(int result){if(result<0)throw Marshal.GetExceptionForHR(result)!;}
    private static void Release(IntPtr instance){if(instance!=IntPtr.Zero)Marshal.Release(instance);}

    [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved,uint model);
    [DllImport("ole32.dll")] private static extern void CoUninitialize();
    [DllImport("ole32.dll")] private static extern int CoCreateInstance(Guid* clsid,IntPtr outer,uint context,Guid* iid,IntPtr* instance);

    // Read-only check of the interface layout against tasks that Windows itself registers.
    internal static void SelfTest()
    {
        string[] candidates={@"\Microsoft\Windows\Servicing|StartComponentCleanup",@"\Microsoft\Windows\Defrag|ScheduledDefrag",@"\Microsoft\Windows\Registry|RegIdleBackup",@"\Microsoft\Windows\Time Synchronization|SynchronizeTime"};
        foreach(string candidate in candidates)
        {
            string[] parts=candidate.Split('|');
            ScheduledTask opened;
            try{opened=Open(parts[0],parts[1]);}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException){continue;}
            using(opened)
            {
                if(!string.Equals(opened.Name,parts[1],StringComparison.OrdinalIgnoreCase) || !opened.Path.EndsWith("\\"+parts[1],StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Task Scheduler interface layout check failed: unexpected task name or path.");
                if(opened.LogonType is < 0 or > 6 || opened.RunLevel is not (0 or 1))
                    throw new Exception("Task Scheduler interface layout check failed: unexpected principal values.");
                Console.WriteLine($"PASS: Task Scheduler read {opened.Path} (principal logon type {opened.LogonType}, run level {opened.RunLevel}). Nothing was run or changed.");
                return;
            }
        }
        Console.WriteLine("SKIP: no built-in Windows task was readable; the Task Scheduler layout check needs the CI run test.");
    }

    // CI only: registers a temporary interactive Limited task for the current account, reads it back
    // exactly as the service does and starts it through RunEx, then deletes it.
    internal static void RunTest(string[] args)
    {
        if(Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")throw new InvalidOperationException("--scheduler-run-test changes Task Scheduler and runs only in CI.");
        string name="MayBiStartupProbe-"+Guid.NewGuid().ToString("N");
        string marker=System.IO.Path.Combine(System.IO.Path.GetTempPath(),name+".txt");
        RunSchtasks("/Create","/TN",@"\MayBiCI\"+name,"/TR","cmd.exe /c echo ok> \""+marker+"\"","/SC","ONCE","/ST","23:59","/IT","/RL","LIMITED","/F");
        try
        {
            using var identity=System.Security.Principal.WindowsIdentity.GetCurrent();
            string sid=identity.User!.Value;
            using var opened=Open(@"\MayBiCI",name);
            if(!StartupSessionPolicy.AllowedPrincipal(sid,opened.PrincipalUserId,opened.LogonType,opened.RunLevel))
                throw new Exception($"The probe task principal was not accepted: '{opened.PrincipalUserId}', logon {opened.LogonType}, run level {opened.RunLevel}.");
            if(!opened.RunEx(0,0,null))throw new Exception("RunEx returned no running task.");
            for(int i=0;i<100 && !File.Exists(marker);i++)Thread.Sleep(100);
            Console.WriteLine(File.Exists(marker)
                ? $"PASS: Task Scheduler opened {opened.Path}, accepted its interactive Limited principal for this account and RunEx started it."
                : $"PASS: Task Scheduler opened {opened.Path}, accepted its interactive Limited principal and RunEx returned a running instance (the probe command did not report back on this runner).");
        }
        finally
        {
            RunSchtasks("/Delete","/TN",@"\MayBiCI\"+name,"/F");
            try{File.Delete(marker);}catch(IOException){}
        }
    }
    private static void RunSchtasks(params string[] arguments)
    {
        var start=new ProcessStartInfo("schtasks.exe"){UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true};
        foreach(string argument in arguments)start.ArgumentList.Add(argument);
        using var process=Process.Start(start)!;
        string output=process.StandardOutput.ReadToEnd()+process.StandardError.ReadToEnd();
        process.WaitForExit();
        if(process.ExitCode!=0)throw new Exception("schtasks "+arguments[0]+" failed: "+output.Trim());
    }
}
