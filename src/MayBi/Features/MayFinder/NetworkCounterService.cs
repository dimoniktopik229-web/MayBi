using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal sealed record NetworkCounterServiceState(bool Installed,bool Running,uint Pid=0,uint NativeState=1);
internal sealed record NetworkCounterServiceDefinition(uint Type,uint Start,uint Error,string Command,string Account,string Display,string Security);
internal interface INetworkCounterServiceApi
{
    NetworkCounterServiceDefinition? Read();
    NetworkCounterServiceState State();
    void Create(string command,string security);
    void Start();
    void Stop();
    void Delete();
}
internal static class NetworkCounterService
{
    internal static Func<INetworkCounterServiceApi>? TestFactory;
    internal static string Command=>"\""+NetworkCounterProtection.WorkerPath+"\" "+NetworkCounterServiceHost.Switch;
    internal const string Security="O:BAG:BAD:P(A;;GA;;;SY)(A;;GA;;;BA)(A;;0x20005;;;AU)";
    private static INetworkCounterServiceApi Api()=>TestFactory?.Invoke()??new Native();
    internal static bool DefinitionValid(NetworkCounterServiceDefinition value)=>value.Type==0x10&&value.Start==2&&value.Error==1&&value.Command==Command&&value.Account.Equals("LocalSystem",StringComparison.OrdinalIgnoreCase)&&value.Display==NetworkCounterServiceHost.Name&&SecurityValid(value.Security);
    internal static bool SecurityValid(string sddl)
    {
        try
        {
            var value=new RawSecurityDescriptor(sddl);if(value.Owner?.Value is not "S-1-5-18" and not "S-1-5-32-544"||value.DiscretionaryAcl==null)return false;
            bool read=false;
            foreach(GenericAce raw in value.DiscretionaryAcl)
            {
                if(raw is not CommonAce ace||ace.AceQualifier!=AceQualifier.AccessAllowed)continue;
                if(ace.SecurityIdentifier.Value is "S-1-5-18" or "S-1-5-32-544")continue;
                if(ace.SecurityIdentifier.Value!="S-1-5-11"||(ace.AccessMask&~0x20005)!=0)return false;
                read|=(ace.AccessMask&0x20005)==0x20005;
            }
            return read;
        }
        catch(ArgumentException){return false;}
    }
    internal static NetworkCounterServiceState Inspect()
    {
        try
        {
            if(!NetworkCounterProtection.TryRead(out _))return new(false,false);
            var api=Api();var value=api.Read();if(value==null||!DefinitionValid(value))return new(false,false);return api.State();
        }
        catch(Exception error)when(error is Win32Exception or InvalidOperationException or UnauthorizedAccessException or IOException){return new(false,false);}
    }
    // Called only by the explicit, validated elevated setup role.
    internal static NetworkCounterServiceState Prepare()
    {
        var api=Api();var definition=api.Read();if(definition==null)return new(false,false);
        if(!DefinitionValid(definition))throw new InvalidOperationException("Refusing to change an unrecognized service.");
        var previous=api.State();try{StopAndWait(api);return previous;}catch{if(previous.Running)try{api.Start();}catch(Win32Exception){}throw;}
    }
    internal static void Migrate(Action stopFallback,Action writePayload,Action restorePayload,Action retireFallback)
    {
        var previous=Prepare();bool committed=false;
        try{stopFallback();writePayload();InstallAndStart();committed=true;}
        finally
        {
            if(!committed){RollbackBeforeFiles(previous);restorePayload();RestoreRunning(previous);}
        }
        // A leftover validated fallback is harmless; a working service is already committed.
        try{retireFallback();}catch(Exception error)when(error is COMException or IOException or UnauthorizedAccessException or InvalidOperationException){}
    }
    internal static void InstallAndStart()
    {
        var api=Api();var definition=api.Read();
        if(definition==null)api.Create(Command,Security);else if(!DefinitionValid(definition))throw new InvalidOperationException("Refusing to replace an unrecognized service.");
        if(api.Read() is not {} installed||!DefinitionValid(installed))throw new InvalidOperationException("Service installation was not verified.");
        api.Start();Wait(api,true);
    }
    internal static void RollbackBeforeFiles(NetworkCounterServiceState previous)
    {
        var api=Api();if(api.Read() is not {} definition)return;
        if(!DefinitionValid(definition))throw new InvalidOperationException("Refusing to roll back an unrecognized service.");
        StopAndWait(api);if(!previous.Installed)api.Delete();
    }
    internal static void RestoreRunning(NetworkCounterServiceState previous)
    {if(previous.Installed&&previous.Running){var api=Api();api.Start();Wait(api,true);}}
    internal static void Remove()
    {
        var api=Api();var definition=api.Read();if(definition==null)return;
        if(!DefinitionValid(definition))throw new InvalidOperationException("Refusing to remove an unrecognized service.");
        StopAndWait(api);api.Delete();
    }
    private static void StopAndWait(INetworkCounterServiceApi api){if(api.State().Running)api.Stop();Wait(api,false);}
    private static void Wait(INetworkCounterServiceApi api,bool running)
    {
        long deadline=Environment.TickCount64+10000;
        while(true){var state=api.State();if(running?state.Running:!state.Installed||state.NativeState==1)return;if(Environment.TickCount64>=deadline)throw new InvalidOperationException("Service state did not settle.");Thread.Sleep(100);}
    }
    private sealed class Handle:SafeHandleZeroOrMinusOneIsInvalid
    {public Handle():base(true){}protected override bool ReleaseHandle()=>CloseServiceHandle(handle);}
    [StructLayout(LayoutKind.Sequential)] private struct Config{internal uint Type,Start,Error;internal IntPtr Command,Group;internal uint Tag;internal IntPtr Dependencies,Account,Display;}
    [StructLayout(LayoutKind.Sequential)] private struct Status{internal uint Type,State,Accepted,Win32Exit,SpecificExit,Checkpoint,WaitHint,Pid,Flags;}
    private sealed class Native:INetworkCounterServiceApi
    {
        private static Handle Manager(uint rights){var value=OpenSCManager(null,null,rights);if(value.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());return value;}
        private static Handle? Service(Handle manager,uint rights)
        {var value=OpenService(manager,NetworkCounterServiceHost.Name,rights);if(!value.IsInvalid)return value;int error=Marshal.GetLastWin32Error();value.Dispose();if(error==1060)return null;throw new Win32Exception(error);}
        public NetworkCounterServiceDefinition? Read()
        {
            using var manager=Manager(1);using var service=Service(manager,0x20005);if(service==null)return null;
            QueryServiceConfig(service,IntPtr.Zero,0,out uint needed);if(needed==0||needed>65536)throw new Win32Exception(Marshal.GetLastWin32Error());
            IntPtr buffer=Marshal.AllocHGlobal((int)needed);
            try
            {
                if(!QueryServiceConfig(service,buffer,needed,out _))throw new Win32Exception(Marshal.GetLastWin32Error());var config=Marshal.PtrToStructure<Config>(buffer);
                QueryServiceObjectSecurity(service,7,null,0,out uint securitySize);if(securitySize==0||securitySize>65536)throw new Win32Exception(Marshal.GetLastWin32Error());
                var security=new byte[securitySize];if(!QueryServiceObjectSecurity(service,7,security,securitySize,out _))throw new Win32Exception(Marshal.GetLastWin32Error());
                if(!string.IsNullOrEmpty(Marshal.PtrToStringUni(config.Group))||!string.IsNullOrEmpty(Marshal.PtrToStringUni(config.Dependencies)))throw new InvalidOperationException("Unexpected service dependencies.");
                return new(config.Type,config.Start,config.Error,Marshal.PtrToStringUni(config.Command)??"",Marshal.PtrToStringUni(config.Account)??"",Marshal.PtrToStringUni(config.Display)??"",new RawSecurityDescriptor(security,0).GetSddlForm(AccessControlSections.All));
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        public NetworkCounterServiceState State()
        {
            using var manager=Manager(1);using var service=Service(manager,4);if(service==null)return new(false,false);
            if(!QueryServiceStatusEx(service,0,out var status,(uint)Marshal.SizeOf<Status>(),out _))throw new Win32Exception(Marshal.GetLastWin32Error());
            return new(true,status.State==4,status.Pid,status.State);
        }
        public void Create(string command,string security)
        {
            using var manager=Manager(3);using var service=CreateService(manager,NetworkCounterServiceHost.Name,NetworkCounterServiceHost.Name,0xf01ff,0x10,2,1,command,null,IntPtr.Zero,null,"LocalSystem",null);
            if(service.IsInvalid)throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var raw=new RawSecurityDescriptor(security);var bytes=new byte[raw.BinaryLength];raw.GetBinaryForm(bytes,0);
                if(!SetServiceObjectSecurity(service,7,bytes))throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            catch{DeleteService(service);throw;}
        }
        public void Start(){using var manager=Manager(1);using var service=Service(manager,0x10)??throw new InvalidOperationException();if(!StartService(service,0,IntPtr.Zero)&&Marshal.GetLastWin32Error()!=1056)throw new Win32Exception(Marshal.GetLastWin32Error());}
        public void Stop(){using var manager=Manager(1);using var service=Service(manager,0x20)??throw new InvalidOperationException();if(!ControlService(service,1,out _)&&Marshal.GetLastWin32Error()!=1062)throw new Win32Exception(Marshal.GetLastWin32Error());}
        public void Delete(){using var manager=Manager(1);using var service=Service(manager,0x10000);if(service!=null&&!DeleteService(service))throw new Win32Exception(Marshal.GetLastWin32Error());}
    }
    [DllImport("advapi32.dll",EntryPoint="OpenSCManagerW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern Handle OpenSCManager(string? machine,string? database,uint access);
    [DllImport("advapi32.dll",EntryPoint="OpenServiceW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern Handle OpenService(Handle manager,string name,uint access);
    [DllImport("advapi32.dll",EntryPoint="CreateServiceW",CharSet=CharSet.Unicode,SetLastError=true)] private static extern Handle CreateService(Handle manager,string name,string display,uint access,uint type,uint start,uint error,string command,string? group,IntPtr tag,string? dependencies,string? account,string? password);
    [DllImport("advapi32.dll",EntryPoint="QueryServiceConfigW",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceConfig(Handle service,IntPtr config,uint size,out uint needed);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceObjectSecurity(Handle service,uint information,byte[]? security,uint size,out uint needed);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool SetServiceObjectSecurity(Handle service,uint information,byte[] security);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool QueryServiceStatusEx(Handle service,int info,out Status status,uint size,out uint needed);
    [DllImport("advapi32.dll",EntryPoint="StartServiceW",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool StartService(Handle service,uint argc,IntPtr args);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool ControlService(Handle service,uint control,out Status status);
    [DllImport("advapi32.dll",SetLastError=true)] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool DeleteService(Handle service);
    [DllImport("advapi32.dll")] [return:MarshalAs(UnmanagedType.Bool)] private static extern bool CloseServiceHandle(IntPtr service);
}
