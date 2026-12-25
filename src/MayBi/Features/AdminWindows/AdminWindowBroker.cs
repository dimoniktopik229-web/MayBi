using System;
using System.ComponentModel;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// Part of the MayBi service. It opens one pipe that only the owner's account on this PC can reach, checks that MayBi itself is
// on the other end, and hands the pipe to the window helper. The service never reads a request and never acts on a window.
internal static class AdminWindowBroker
{
    internal static void Run(Func<int,bool> wait,NetworkCounterConfiguration configuration)
    {
        while(!wait(0))
        {
            try{Serve(wait,configuration);}
            catch(Exception error)when(error is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
            {AdminWindowLog.Write("MayBi window helper is unavailable: "+error.GetType().Name+" 0x"+error.HResult.ToString("X8")+".");if(wait(5000))return;}
            if(wait(250))return;
        }
    }

    // Read and write only: the account may not add a pipe of its own under this name. Nobody comes in over the network.
    internal static PipeSecurity Security(string sid)
    {
        var security=new PipeSecurity();security.SetSecurityDescriptorSddlForm("O:SYG:SYD:P(D;;GA;;;NU)(A;;GA;;;SY)(A;;0x120183;;;"+sid+")");return security;
    }

    private static void Serve(Func<int,bool> wait,NetworkCounterConfiguration configuration)
    {
        Launched? helper=null;
        // FirstPipeInstance: refuse to run behind a pipe somebody else opened under this name.
        using(var pipe=NamedPipeServerStreamAcl.Create(AdminWindowProtocol.PipeName(configuration.UserSid),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.FirstPipeInstance,256,256,Security(configuration.UserSid)))
        {
            // Not asynchronous: a pipe tied to this process's own completion port could not be used by the helper.
            pipe.WaitForConnection();if(wait(0))return;
            var refused=AdminWindowResult.WrongCaller;
            if(GetNamedPipeClientProcessId(pipe.SafePipeHandle,out uint pid)&&AdminWindowCaller.Verify(pid,configuration) is {} caller)
                using(caller)
                {
                    if(AdminWindowTokens.ForHelper(caller.Session,configuration.UserSid) is {} token)using(token)helper=Launch(token,caller.Pid,pipe.SafePipeHandle);
                    else refused=AdminWindowResult.NoAdministrator;
                }
            if(helper==null)
            {
                if(refused==AdminWindowResult.WrongCaller)AdminWindowLog.Write("MayBi window helper refused a program that is not the installed MayBi.");
                pipe.Write(BitConverter.GetBytes((uint)refused));pipe.WaitForPipeDrain();return;
            }
        }
        // The pipe now lives in the helper only: it breaks as soon as MayBi closes. Closing the job ends the helper.
        using(helper)while(helper.Running)if(wait(200))return;
    }

    private sealed class Launched(SafeProcessHandle process,SafeFileHandle job):IDisposable
    {
        internal bool Running=>WaitForSingleObject(process,0)==258;
        public void Dispose(){job.Dispose();process.Dispose();}
    }

    private static Launched Launch(SafeAccessTokenHandle token,uint caller,SafePipeHandle pipe)
    {
        static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
        var job=CreateJobObject(IntPtr.Zero,null);IntPtr attributes=IntPtr.Zero,list=IntPtr.Zero,environment=IntPtr.Zero;Information started=default;bool kept=false;
        try
        {
            Check(!job.IsInvalid);
            // One process and no children; the helper ends when the service does.
            var limits=new JobLimits{Flags=0x2000|0x8,Processes=1};
            Check(SetInformationJobObject(job,9,ref limits,Marshal.SizeOf<JobLimits>()));
            // Only the pipe is inherited, nothing else the service has open.
            Check(SetHandleInformation(pipe,1,1));
            IntPtr size=IntPtr.Zero;InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);
            attributes=Marshal.AllocHGlobal(size);bool ready=InitializeProcThreadAttributeList(attributes,1,0,ref size);
            if(!ready){Marshal.FreeHGlobal(attributes);attributes=IntPtr.Zero;}Check(ready);
            list=Marshal.AllocHGlobal(IntPtr.Size);Marshal.WriteIntPtr(list,pipe.DangerousGetHandle());
            Check(UpdateProcThreadAttribute(attributes,0,0x20002,list,IntPtr.Size,IntPtr.Zero,IntPtr.Zero));
            // Windows' own variables, not the account's.
            Check(CreateEnvironmentBlock(out environment,IntPtr.Zero,false));
            var desktop=Marshal.StringToHGlobalUni("winsta0\\default");
            try
            {
                var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop=desktop,Attributes=attributes};
                var command=new StringBuilder("\""+NetworkCounterProtection.WorkerPath+"\" "+AdminWindowProtocol.HelperSwitch+" "+caller+" "+pipe.DangerousGetHandle().ToInt64());
                Check(CreateProcessAsUser(token,NetworkCounterProtection.WorkerPath,command,IntPtr.Zero,IntPtr.Zero,true,0x4|0x400|0x80000|0x08000000,environment,Environment.SystemDirectory,ref startup,out started));
            }
            finally{Marshal.FreeHGlobal(desktop);}
            if(!AssignProcessToJobObject(job,started.Process)||ResumeThread(started.Thread)==uint.MaxValue){int error=Marshal.GetLastWin32Error();TerminateProcess(started.Process,1);throw new Win32Exception(error);}
            kept=true;return new(new SafeProcessHandle(started.Process,true),job);
        }
        finally
        {
            if(attributes!=IntPtr.Zero){DeleteProcThreadAttributeList(attributes);Marshal.FreeHGlobal(attributes);}
            if(list!=IntPtr.Zero)Marshal.FreeHGlobal(list);if(environment!=IntPtr.Zero)DestroyEnvironmentBlock(environment);
            if(started.Thread!=IntPtr.Zero)CloseHandle(started.Thread);
            if(!kept){if(started.Process!=IntPtr.Zero)CloseHandle(started.Process);job.Dispose();}
        }
    }
    [StructLayout(LayoutKind.Sequential)]private struct Startup{internal int Size;internal IntPtr Reserved,Desktop,Title;internal int X,Y,Width,Height,CharsX,CharsY,Fill,Flags;internal short Show,ReservedSize;internal IntPtr ReservedData,Input,Output,Error,Attributes;}
    [StructLayout(LayoutKind.Sequential)]private struct Information{internal IntPtr Process,Thread;internal uint Pid,ThreadId;}
    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    [StructLayout(LayoutKind.Sequential)]private struct JobLimits{internal long ProcessTime,JobTime;internal uint Flags;internal IntPtr Minimum,Maximum;internal uint Processes;internal IntPtr Affinity;internal uint Priority,Scheduling;internal ulong Io0,Io1,Io2,Io3,Io4,Io5;internal IntPtr ProcessMemory,JobMemory,PeakProcess,PeakJob;}
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint pid);
    [DllImport("kernel32.dll",EntryPoint="CreateJobObjectW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern SafeFileHandle CreateJobObject(IntPtr security,string? name);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref JobLimits value,int size);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool AssignProcessToJobObject(SafeFileHandle job,IntPtr process);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool SetHandleInformation(SafePipeHandle handle,uint mask,uint flags);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll")]private static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("userenv.dll",SetLastError=true)]private static extern bool CreateEnvironmentBlock(out IntPtr block,IntPtr token,bool inherit);
    [DllImport("userenv.dll")]private static extern bool DestroyEnvironmentBlock(IntPtr block);
    [DllImport("advapi32.dll",EntryPoint="CreateProcessAsUserW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool CreateProcessAsUser(SafeAccessTokenHandle token,string application,StringBuilder command,IntPtr process,IntPtr thread,bool inherit,uint flags,IntPtr environment,string directory,ref Startup startup,out Information information);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32.dll")]private static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")]private static extern uint WaitForSingleObject(SafeProcessHandle process,uint milliseconds);
}

internal static class AdminWindowTokens
{
    // The administrator half of the owner's own sign-in, without the Administrators group and without privileges.
    // Null when the account is not an administrator on this PC: then there is nothing to give.
    internal static SafeAccessTokenHandle? ForHelper(uint session,string sid)
    {
        if(!WTSQueryUserToken(session,out var user))throw new Win32Exception(Marshal.GetLastWin32Error());
        using(user)
        {
            if(AdminWindowCaller.TokenUser(user)!=sid)return null;
            if(Number(user,20)!=0)return Reduce(user,sid); // Windows' account control is off
            if(Number(user,18)!=3||Linked(user) is not {} full)return null;
            using(full)return AdminWindowCaller.TokenUser(full)==sid&&Number(full,20)!=0?Reduce(full,sid):null;
        }
    }
    internal static uint Number(SafeAccessTokenHandle token,int kind)
    {
        IntPtr buffer=Marshal.AllocHGlobal(4);
        try{return AdminWindowCaller.GetTokenInformation(token,kind,buffer,4,out _)?(uint)Marshal.ReadInt32(buffer):0;}finally{Marshal.FreeHGlobal(buffer);}
    }
    private static SafeAccessTokenHandle? Linked(SafeAccessTokenHandle token)
    {
        IntPtr buffer=Marshal.AllocHGlobal(IntPtr.Size);
        try{return AdminWindowCaller.GetTokenInformation(token,19,buffer,IntPtr.Size,out _)?new(Marshal.ReadIntPtr(buffer)):null;}finally{Marshal.FreeHGlobal(buffer);}
    }
    internal static SafeAccessTokenHandle Reduce(SafeAccessTokenHandle full,string sid)
    {
        static void Check(bool ok){if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());}
        Check(DuplicateTokenEx(full,0xF01FF,IntPtr.Zero,2,1,out var primary));
        using(primary)
        {
            using var administrators=new Pinned(Bytes(new SecurityIdentifier("S-1-5-32-544")));using var user=new Pinned(Bytes(new SecurityIdentifier(sid)));
            var disabled=new SidAttributes{Sid=administrators.Address};
            Check(CreateRestrictedToken(primary,1,1,ref disabled,0,IntPtr.Zero,0,IntPtr.Zero,out var reduced));
            bool ready=false;
            try
            {
                // New objects of the helper belong to the account, since the Administrators group is no longer usable.
                var owner=user.Address;Check(SetTokenInformation(reduced,4,ref owner,IntPtr.Size));
                var list=new RawSecurityDescriptor("D:(A;;GA;;;SY)(A;;GA;;;"+sid+")").DiscretionaryAcl!;var acl=new byte[list.BinaryLength];list.GetBinaryForm(acl,0);
                using var access=new Pinned(acl);var address=access.Address;Check(SetTokenInformation(reduced,6,ref address,IntPtr.Size));
                ready=true;return reduced;
            }
            finally{if(!ready)reduced.Dispose();}
        }
    }
    private static byte[] Bytes(SecurityIdentifier sid){var data=new byte[sid.BinaryLength];sid.GetBinaryForm(data,0);return data;}
    private sealed class Pinned(byte[] data):IDisposable{private GCHandle handle=GCHandle.Alloc(data,GCHandleType.Pinned);internal IntPtr Address=>handle.AddrOfPinnedObject();public void Dispose()=>handle.Free();}
    [StructLayout(LayoutKind.Sequential)]private struct SidAttributes{internal IntPtr Sid;internal uint Attributes;}
    [DllImport("wtsapi32.dll",SetLastError=true)]private static extern bool WTSQueryUserToken(uint session,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool DuplicateTokenEx(SafeAccessTokenHandle token,uint access,IntPtr attributes,int level,int type,out SafeAccessTokenHandle copy);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool CreateRestrictedToken(SafeAccessTokenHandle token,uint flags,uint disableCount,ref SidAttributes disable,uint deleteCount,IntPtr delete,uint restrictCount,IntPtr restrict,out SafeAccessTokenHandle reduced);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool SetTokenInformation(SafeAccessTokenHandle token,int kind,ref IntPtr value,int size);
}
