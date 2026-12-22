using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

internal readonly record struct NetworkCounterWorkerArgs(int ParentPid,long ParentCreated,string Nonce);
internal sealed record NetworkCounterWorkerPolicy(string ClientPath,string UserSid);
internal sealed class NetworkCounterLease
{
    private long demand,scan=long.MinValue;
    internal NetworkCounterLease(long now)=>demand=now;
    internal void Demand(long now)=>demand=now;
    internal bool Expired(long now)=>now-demand>=30000;
    internal bool ScanDue(long now)
    {if(now-demand>4000||scan!=long.MinValue&&now-scan<2000)return false;scan=now;return true;}
}

// This executable role never constructs App, reads a profile or receives a
// command/connection address. Its only native write enables TcpDataEStats.
internal static class NetworkCounterWorker
{
    internal static bool TryHandle(string[] args,out int exitCode)
    {
        exitCode=2;if(!Array.Exists(args,a=>a.StartsWith(NetworkCounterAccess.WorkerSwitch,StringComparison.OrdinalIgnoreCase)))return false;
        if(TryParse(args,out var request))exitCode=Run(request);return true;
    }
    internal static bool TryParse(string[] args,out NetworkCounterWorkerArgs value)
        =>TryParse(args,NetworkCounterAccess.WorkerSwitch,out value);
    internal static bool TryParse(string[] args,string marker,out NetworkCounterWorkerArgs value)
    {
        value=default;
        if(args.Length!=4||args[0]!=marker||!int.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out int pid)||pid<=0||
            !long.TryParse(args[2],NumberStyles.None,CultureInfo.InvariantCulture,out long created)||created<=0||args[3].Length!=64)return false;
        foreach(char character in args[3])if(!char.IsAsciiHexDigit(character))return false;
        value=new(pid,created,args[3]);return true;
    }
    internal static bool ParentMatches(NetworkCounterWorkerArgs request,int pid,long created,string path,string ownPath,uint session,uint ownSession)=>
        request.ParentPid==pid&&request.ParentCreated==created&&session==ownSession&&path.Length>0&&path.Equals(ownPath,StringComparison.OrdinalIgnoreCase);
    internal static int Run(NetworkCounterWorkerArgs request,NetworkCounterWorkerPolicy? policy=null)
    {
        if(!OperatingSystem.IsWindows()||request.ParentPid==Environment.ProcessId)return 2;
        try
        {
            using var identity=WindowsIdentity.GetCurrent();if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))return 5;
            if(policy!=null&&identity.User?.Value!=policy.UserSid)return 5;
            using var parent=new ParentWait(request.ParentPid);
            if(!ValidParent(request,parent.SafeWaitHandle,policy))return 2;
            using var demand=EventWaitHandle.OpenExisting(NetworkCounterAccess.EventName(request.ParentPid,request.Nonce,"Demand"));
            using var stop=EventWaitHandle.OpenExisting(NetworkCounterAccess.EventName(request.ParentPid,request.Nonce,"Stop"));
            using var ready=EventWaitHandle.OpenExisting(NetworkCounterAccess.EventName(request.ParentPid,request.Nonce,"Ready"));
            using var error=EventWaitHandle.OpenExisting(NetworkCounterAccess.EventName(request.ParentPid,request.Nonce,"Error"));
            var lease=new NetworkCounterLease(Environment.TickCount64);var api=new NetworkCounterNative();
            using(var own=Process.GetCurrentProcess())NetworkCounterHandshake.Write(request.ParentPid,request.Nonce,new(Environment.ProcessId,own.StartTime.ToUniversalTime().Ticks,NetworkCounterProtection.Version));
            ready.Set();
            WaitHandle[] waits={stop,parent,demand};
            while(true)
            {
                int signaled=WaitHandle.WaitAny(waits,2000);long now=Environment.TickCount64;
                if(signaled is 0 or 1||lease.Expired(now)||!ValidParent(request,parent.SafeWaitHandle,policy))return 0;
                if(signaled==2)lease.Demand(now);
                if(lease.ScanDue(now))
                {
                    bool denied=EnablePass(api,()=>Environment.TickCount64,now+2000,()=>stop.WaitOne(0)||parent.WaitOne(0));
                    if(denied){error.Set();return 5;}
                }
            }
        }
        catch(Exception ex)when(ex is UnauthorizedAccessException or WaitHandleCannotBeOpenedException or System.ComponentModel.Win32Exception or InvalidOperationException or System.IO.IOException)
        {return 2;}
    }
    // The pass is independently tested with a fake API. Already-enabled flags
    // are never rewritten, and no path disables collection on exit.
    internal static bool EnablePass(INetworkCounterApi api,Func<long> now,long deadline,Func<bool> stop)
    {
        foreach(var connection in api.Connections())
        {
            if(stop()||now()>=deadline)break;
            if(connection.State!=5)continue;
            var enabled=api.CollectionEnabled(connection);
            if(enabled.Error==5)return true;
            if(enabled.Error!=0||enabled.Enabled)continue;
            if(stop()||now()>=deadline)break;
            uint result=api.Enable(connection);if(result is 5 or 1314)return true;
        }
        return false;
    }
    private static bool ValidParent(NetworkCounterWorkerArgs request,SafeWaitHandle handle,NetworkCounterWorkerPolicy? policy)
    {
        if(!GetProcessTimes(handle,out long created,out _,out _,out _))return false;
        var path=new StringBuilder(32768);int length=path.Capacity;
        return QueryFullProcessImageName(handle,0,path,ref length)&&ProcessIdToSessionId((uint)request.ParentPid,out uint session)&&ProcessIdToSessionId((uint)Environment.ProcessId,out uint ownSession)&&
            ParentMatches(request,request.ParentPid,DateTime.FromFileTimeUtc(created).Ticks,path.ToString(),policy?.ClientPath??Environment.ProcessPath??"",session,ownSession)&&
            (policy==null||ProcessUser(handle)==policy.UserSid);
    }
    internal static bool VerifyIdentity(NetworkCounterIdentity identity,string expectedPath,string expectedSid)
    {
        if(identity.Version!=NetworkCounterProtection.Version||identity.Pid<=0||identity.Created<=0)return false;
        try
        {
            using var process=new ParentWait(identity.Pid);var request=new NetworkCounterWorkerArgs(identity.Pid,identity.Created,"");
            if(!ValidParent(request,process.SafeWaitHandle,new(expectedPath,expectedSid)))return false;
            if(!OpenProcessToken(process.SafeWaitHandle,8,out var token))return false;
            using(token){return GetTokenInformationNumber(token,20,out uint elevated,sizeof(uint),out _)&&elevated!=0;}
        }
        catch(Exception error)when(error is System.ComponentModel.Win32Exception or UnauthorizedAccessException or InvalidOperationException){return false;}
    }
    internal static bool TrustedSetupParent(NetworkCounterWorkerArgs request,out string clientPath,out string userSid)
    {
        clientPath=Environment.ProcessPath??"";using var identity=WindowsIdentity.GetCurrent();userSid=identity.User?.Value??"";
        if(!new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator)||!NetworkCounterProtection.SidValid(userSid))return false;
        try{using var parent=new ParentWait(request.ParentPid);return ValidParent(request,parent.SafeWaitHandle,new(clientPath,userSid));}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    private static string? ProcessUser(SafeWaitHandle process)
    {
        if(!OpenProcessToken(process,8,out var token))return null;
        using(token)
        {
            GetTokenInformationBuffer(token,1,IntPtr.Zero,0,out int size);if(size<=0||size>65536)return null;var buffer=Marshal.AllocHGlobal(size);
            try{return GetTokenInformationBuffer(token,1,buffer,size,out _)?new SecurityIdentifier(Marshal.ReadIntPtr(buffer)).Value:null;}
            finally{Marshal.FreeHGlobal(buffer);}
        }
    }
    private sealed class ParentWait:WaitHandle
    {
        internal ParentWait(int pid)
        {SafeWaitHandle=OpenProcess(0x100000|0x1000,false,(uint)pid);if(SafeWaitHandle.IsInvalid)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());}
    }
    [DllImport("kernel32.dll",SetLastError=true)]private static extern SafeWaitHandle OpenProcess(uint access,bool inherit,uint pid);
    [DllImport("kernel32.dll")]private static extern bool GetProcessTimes(SafeWaitHandle process,out long created,out long exited,out long kernel,out long user);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]private static extern bool QueryFullProcessImageName(SafeWaitHandle process,uint flags,StringBuilder text,ref int length);
    [DllImport("kernel32.dll")]private static extern bool ProcessIdToSessionId(uint pid,out uint session);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool OpenProcessToken(SafeWaitHandle process,uint access,out SafeAccessTokenHandle token);
    [DllImport("advapi32.dll",EntryPoint="GetTokenInformation")]private static extern bool GetTokenInformationBuffer(SafeAccessTokenHandle token,int type,IntPtr buffer,int size,out int needed);
    [DllImport("advapi32.dll",EntryPoint="GetTokenInformation")]private static extern bool GetTokenInformationNumber(SafeAccessTokenHandle token,int type,out uint number,int size,out int needed);
}

// IPv6 connections keep both addresses with their scopes in V6; Local and Remote then stay zero.
internal sealed record NetworkTcpAddresses(UInt128 Local,uint LocalScope,UInt128 Remote,uint RemoteScope);
internal readonly record struct NetworkTcpConnection(uint Pid,uint State,uint Local,uint LocalPort,uint Remote,uint RemotePort,NetworkTcpAddresses? V6=null)
{
    internal string Key=>V6 is {} v6?$"{Pid}:{v6.Local:x}%{v6.LocalScope}:{LocalPort}:{v6.Remote:x}%{v6.RemoteScope}:{RemotePort}":$"{Pid}:{Local}:{LocalPort}:{Remote}:{RemotePort}";
}
internal readonly record struct NetworkTcpSample(uint Error,bool Enabled,ulong Sent=0,ulong Received=0);
internal interface INetworkCounterApi
{
    IReadOnlyList<NetworkTcpConnection> Connections();
    NetworkTcpSample Read(NetworkTcpConnection connection);
    NetworkTcpSample CollectionEnabled(NetworkTcpConnection connection);
    uint Enable(NetworkTcpConnection connection);
}
internal sealed class NetworkCounterNative:INetworkCounterApi
{
    [StructLayout(LayoutKind.Sequential)]private struct Row{internal uint State,Local,LocalPort,Remote,RemotePort;}
    [StructLayout(LayoutKind.Sequential)]private struct Owner{internal Row Row;internal uint Pid;}
    // MIB_TCP6ROW: state, address, scope, port, address, scope, port.
    internal const int Row6Size=52,Owner6Size=56;
    private const int V4=2,V6=23;
    public IReadOnlyList<NetworkTcpConnection> Connections()
    {
        var connections=Table(V4);
        // A PC with IPv6 switched off still reports its IPv4 connections.
        try{connections.AddRange(Table(V6));}catch(InvalidOperationException){}
        return connections;
    }
    internal static NetworkTcpConnection ReadOwner6(ReadOnlySpan<byte> row)
    {
        uint Number(ReadOnlySpan<byte> data,int at)=>BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
        return new(Number(row,52),Number(row,48),0,Number(row,20),0,Number(row,44),
            new(BinaryPrimitives.ReadUInt128BigEndian(row),Number(row,16),BinaryPrimitives.ReadUInt128BigEndian(row[24..]),Number(row,40)));
    }
    internal static byte[] Row6(NetworkTcpConnection c)
    {
        var row=new byte[Row6Size];var v6=c.V6!;
        void Number(int at,uint value)=>BinaryPrimitives.WriteUInt32LittleEndian(row.AsSpan(at),value);
        Number(0,c.State);BinaryPrimitives.WriteUInt128BigEndian(row.AsSpan(4),v6.Local);Number(20,v6.LocalScope);Number(24,c.LocalPort);
        BinaryPrimitives.WriteUInt128BigEndian(row.AsSpan(28),v6.Remote);Number(44,v6.RemoteScope);Number(48,c.RemotePort);
        return row;
    }
    private static List<NetworkTcpConnection> Table(int family)
    {
        int size=0;uint result=GetExtendedTcpTable(IntPtr.Zero,ref size,false,family,5,0);
        if(result is not 0 and not 122||size<=0||size>16*1024*1024)throw new InvalidOperationException("TCP table is unavailable.");
        for(int attempt=0;attempt<3;attempt++)
        {
            int allocated=size;var buffer=Marshal.AllocHGlobal(allocated);
            try
            {
                result=GetExtendedTcpTable(buffer,ref size,false,family,5,0);
                if(result==122&&size>allocated&&size<=16*1024*1024)continue;
                if(result!=0||size>allocated)throw new InvalidOperationException("TCP table is unavailable.");
                int count=Marshal.ReadInt32(buffer),stride=family==V6?Owner6Size:Marshal.SizeOf<Owner>();var connections=new List<NetworkTcpConnection>();
                for(int index=0;index<count&&4+(long)(index+1)*stride<=size;index++)
                {
                    if(family==V6){var row=new byte[Owner6Size];Marshal.Copy(buffer+4+index*stride,row,0,row.Length);connections.Add(ReadOwner6(row));continue;}
                    var value=Marshal.PtrToStructure<Owner>(buffer+4+index*stride);connections.Add(new(value.Pid,value.Row.State,value.Row.Local,value.Row.LocalPort,value.Row.Remote,value.Row.RemotePort));
                }
                return connections;
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        throw new InvalidOperationException("TCP table changed repeatedly.");
    }
    private static Row Native(NetworkTcpConnection c)=>new(){State=c.State,Local=c.Local,LocalPort=c.LocalPort,Remote=c.Remote,RemotePort=c.RemotePort};
    public NetworkTcpSample Read(NetworkTcpConnection connection)
    {
        var rw=new byte[1];var data=new byte[96];
        if(connection.V6!=null)return Sample(GetPerTcp6ConnectionEStats(Row6(connection),1,rw,0,1,IntPtr.Zero,0,0,data,0,(uint)data.Length),rw,data);
        var row=Native(connection);
        return Sample(GetPerTcpConnectionEStats(ref row,1,rw,0,1,IntPtr.Zero,0,0,data,0,(uint)data.Length),rw,data);
    }
    private static NetworkTcpSample Sample(uint result,byte[] rw,byte[] data)
    {
        return new(result,rw[0]!=0,result==0?BitConverter.ToUInt64(data,0):0,result==0?BitConverter.ToUInt64(data,16):0);
    }
    public NetworkTcpSample CollectionEnabled(NetworkTcpConnection connection)
    {
        var rw=new byte[1];
        if(connection.V6!=null)return new(GetPerTcp6ConnectionEStats(Row6(connection),1,rw,0,1,IntPtr.Zero,0,0,null,0,0),rw[0]!=0);
        var row=Native(connection);
        uint result=GetPerTcpConnectionEStats(ref row,1,rw,0,1,IntPtr.Zero,0,0,null,0,0);return new(result,rw[0]!=0);
    }
    public uint Enable(NetworkTcpConnection connection)
    {
        if(connection.V6!=null)return SetPerTcp6ConnectionEStats(Row6(connection),1,new byte[]{1},0,1,0);
        var row=Native(connection);return SetPerTcpConnectionEStats(ref row,1,new byte[]{1},0,1,0);
    }
    [DllImport("iphlpapi.dll")]private static extern uint GetExtendedTcpTable(IntPtr table,ref int size,bool order,int family,int tableClass,uint reserved);
    [DllImport("iphlpapi.dll")]private static extern uint GetPerTcpConnectionEStats(ref Row row,int type,byte[] rw,uint rwVersion,uint rwSize,IntPtr ros,uint rosVersion,uint rosSize,byte[]? rod,uint rodVersion,uint rodSize);
    [DllImport("iphlpapi.dll")]private static extern uint GetPerTcp6ConnectionEStats(byte[] row,int type,byte[] rw,uint rwVersion,uint rwSize,IntPtr ros,uint rosVersion,uint rosSize,byte[]? rod,uint rodVersion,uint rodSize);
    [DllImport("iphlpapi.dll")]private static extern uint SetPerTcp6ConnectionEStats(byte[] row,int type,byte[] rw,uint version,uint size,uint offset);
    [DllImport("iphlpapi.dll")]private static extern uint SetPerTcpConnectionEStats(ref Row row,int type,byte[] rw,uint version,uint size,uint offset);
}
