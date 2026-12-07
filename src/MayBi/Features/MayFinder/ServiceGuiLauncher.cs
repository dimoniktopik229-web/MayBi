using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// A fixed launch of the configured MayBi client in its own user's interactive
// session. Never run a desktop client with the service's SYSTEM token.
internal sealed class ServiceGuiLauncher:IDisposable
{
    private readonly NetworkCounterConfiguration config;
    private readonly AutoResetEvent wake=new(false);
    private readonly ManualResetEvent stop=new(false);
    private readonly object gate=new();
    private readonly HashSet<uint> pending=new(),launched=new();
    private readonly Dictionary<uint,int> attempts=new();
    private readonly Thread thread;
    internal ServiceGuiLauncher(NetworkCounterConfiguration config)
    {this.config=config;thread=new Thread(Run){IsBackground=true,Name="MayBi user session launcher"};}
    internal void Start(){thread.Start();wake.Set();}
    internal void Session(uint kind,uint session)
    {
        if(session==0)return;
        lock(gate){if(kind==6){launched.Remove(session);pending.Remove(session);attempts.Remove(session);}else if(kind==5)pending.Add(session);}
        wake.Set();
    }
    internal static bool Eligible(uint session,string expectedSid,string actualSid,bool elevated)=>session>0&&!elevated&&!string.IsNullOrEmpty(expectedSid)&&actualSid==expectedSid;
    private void Run()
    {
        // Startup also covers a service installed/restarted after the user logged in.
        if(WTSEnumerateSessions(IntPtr.Zero,0,1,out var sessions,out uint count))
        {
            try{int size=Marshal.SizeOf<SessionInfo>();for(int i=0;i<count&&i<256;i++){var entry=Marshal.PtrToStructure<SessionInfo>(sessions+i*size);if(entry.Id>0&&entry.State==0)lock(gate)pending.Add(entry.Id);}}
            finally{WTSFreeMemory(sessions);}
        }
        while(!stop.WaitOne(0))
        {
            uint[] targets;lock(gate){targets=new uint[pending.Count];pending.CopyTo(targets);pending.Clear();}
            foreach(uint session in targets)
            {
                lock(gate){if(launched.Contains(session))continue;}
                bool success=false;try{success=Launch(session);}catch(Exception error)when(error is UnauthorizedAccessException or IOException or System.ComponentModel.Win32Exception or InvalidOperationException){}
                lock(gate)
                {
                    if(success){launched.Add(session);attempts.Remove(session);}
                    else if(attempts.GetValueOrDefault(session)<4){attempts[session]=attempts.GetValueOrDefault(session)+1;pending.Add(session);}
                }
            }
            // Sleep until a session event unless a failed launch is waiting for its 2 s retry.
            bool retry;lock(gate)retry=pending.Count>0;
            if(WaitHandle.WaitAny(new WaitHandle[]{stop,wake},retry?2000:Timeout.Infinite)==0)return;
        }
    }
    private bool Launch(uint session)
    {
        if(stop.WaitOne(0)||!File.Exists(config.ClientPath)||!WTSQueryUserToken(session,out var sessionToken))return false;
        using(sessionToken)
        {
            SafeAccessTokenHandle? linked=null;
            try
            {
                var source=sessionToken;
                if(!GetTokenNumber(source,20,out uint elevated,4,out _))return false;
                if(elevated!=0)
                {
                    if(!GetLinkedToken(source,19,out IntPtr limited,IntPtr.Size,out _)||limited==IntPtr.Zero)return false;
                    linked=new SafeAccessTokenHandle(limited);source=linked;
                }
                if(!DuplicateTokenEx(source,0x02000000,IntPtr.Zero,2,1,out var primary))return false;
                using(primary)
                using(var identity=new WindowsIdentity(primary.DangerousGetHandle()))
                {
                    if(!GetTokenNumber(primary,20,out uint high,4,out _)||!GetTokenNumber(primary,12,out uint actualSession,4,out _)||actualSession!=session||!Eligible(session,config.UserSid,identity.User?.Value??"",high!=0))return false;
                    if(!CreateEnvironmentBlock(out var environment,primary,false))return false;
                    try
                    {
                        if(stop.WaitOne(0))return false;
                        var startup=new Startup{Size=Marshal.SizeOf<Startup>(),Desktop="winsta0\\default",Flags=1,Show=4};
                        var command=new StringBuilder("\""+config.ClientPath+"\" --background");
                        if(!CreateProcessAsUser(primary,config.ClientPath,command,IntPtr.Zero,IntPtr.Zero,false,0x400,environment,Path.GetDirectoryName(config.ClientPath),ref startup,out var process))return false;
                        CloseHandle(process.Thread);CloseHandle(process.Process);return true;
                    }
                    finally{DestroyEnvironmentBlock(environment);}
                }
            }
            finally{linked?.Dispose();}
        }
    }
    public void Dispose(){stop.Set();wake.Set();if(thread.IsAlive&&!thread.Join(3000))return;stop.Dispose();wake.Dispose();}
    [StructLayout(LayoutKind.Sequential)]private struct SessionInfo{internal uint Id;internal IntPtr Station;internal uint State;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]private struct Startup{internal int Size;internal string? Reserved,Desktop,Title;internal uint X,Y,Width,Height,XChars,YChars,Fill,Flags;internal ushort Show,ReservedSize;internal IntPtr ReservedBytes,Input,Output,Error;}
    [StructLayout(LayoutKind.Sequential)]private struct ProcessInfo{internal IntPtr Process,Thread;internal uint Pid,Tid;}
    [DllImport("wtsapi32.dll",EntryPoint="WTSEnumerateSessionsW",SetLastError=true)]private static extern bool WTSEnumerateSessions(IntPtr server,int reserved,int version,out IntPtr sessions,out uint count);
    [DllImport("wtsapi32.dll")]private static extern void WTSFreeMemory(IntPtr memory);
    [DllImport("wtsapi32.dll",SetLastError=true)]private static extern bool WTSQueryUserToken(uint session,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll",EntryPoint="GetTokenInformation",SetLastError=true)]private static extern bool GetTokenNumber(SafeAccessTokenHandle token,int kind,out uint value,int size,out int needed);
    [DllImport("advapi32.dll",EntryPoint="GetTokenInformation",SetLastError=true)]private static extern bool GetLinkedToken(SafeAccessTokenHandle token,int kind,out IntPtr value,int size,out int needed);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool DuplicateTokenEx(SafeAccessTokenHandle token,uint access,IntPtr attributes,int level,int type,out SafeAccessTokenHandle duplicate);
    [DllImport("userenv.dll",SetLastError=true)]private static extern bool CreateEnvironmentBlock(out IntPtr environment,SafeAccessTokenHandle token,bool inherit);
    [DllImport("userenv.dll")]private static extern bool DestroyEnvironmentBlock(IntPtr environment);
    [DllImport("advapi32.dll",EntryPoint="CreateProcessAsUserW",CharSet=CharSet.Unicode,SetLastError=true)]private static extern bool CreateProcessAsUser(SafeAccessTokenHandle token,string application,StringBuilder command,IntPtr processAttributes,IntPtr threadAttributes,bool inherit,uint flags,IntPtr environment,string? directory,ref Startup startup,out ProcessInfo process);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}
