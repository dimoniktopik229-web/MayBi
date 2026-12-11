using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Ordinary-user observer lifetime is independent of the WPF windows. Only live,
// accepted registrations authorize dispatch; no callback/version is read from disk.
internal static class TrayCaptureBroker
{
    internal const string Switch="--tray-observer",StatusSwitch="--tray-observer-status",StopSwitch="--stop-tray-observer";
    internal static bool IsObserver=>Array.IndexOf(Environment.GetCommandLineArgs(),Switch)>=0;
    private const uint Magic=0x3154424D;
    private const int Size=64;
    private static readonly object launchGate=new();
    private static long lastLaunch=-5001;
    private static string PipeName=>"MayBi.TrayObserver."+Process.GetCurrentProcess().SessionId;
    internal static bool TryHandle(string[] args,out int exit)
    {
        exit=2;
        if(args.Length==0||args[0] is not (Switch or StatusSwitch or StopSwitch))return false;
        if(!OrdinaryPeer((uint)Environment.ProcessId))return true;
        if(args.Length==1&&args[0]==Switch){exit=Run().GetAwaiter().GetResult();return true;}
        if(args.Length==1&&args[0]==StopSwitch){RequestStop();exit=0;return true;}
        if(args.Length==2&&args[0]==StatusSwitch)
        {try{File.WriteAllText(Path.GetFullPath(args[1]),JsonSerializer.Serialize(Snapshot(),new JsonSerializerOptions{WriteIndented=true}));exit=0;}catch(IOException){}return true;}
        return true;
    }
    internal static void RequestStop(){try{using var stop=EventWaitHandle.OpenExisting("Local\\MayBi.TrayObserver.Stop");stop.Set();}catch(WaitHandleCannotBeOpenedException){}}
    internal static void StopForUpdate()
    {
        RequestStop();
        for(int attempt=0;attempt<30;attempt++)
        {try{using var wait=EventWaitHandle.OpenExisting("Local\\MayBi.TrayObserver.Stop");}catch(WaitHandleCannotBeOpenedException){return;}Thread.Sleep(50);}
    }
    internal static async Task EnsureReady()
    {
        if(IsObserver)return;
        if((await Exchange(0,default,0,0,0,Environment.TickCount64+100)).Success){ForeignOwner=null;return;}
        // An observer left by MayBi from another folder holds the shared slot but answers
        // only its own copy, which leaves this one without a tray. Ask it to leave,
        // unless that other copy is still running.
        if(await ForeignObserver().ConfigureAwait(false))StopForUpdate();
        if(ForeignOwner!=null)return;
        lock(launchGate)
        {
            long now=Environment.TickCount64;
            if(now-lastLaunch>5000)
            {
                lastLaunch=now;
                try{var start=new ProcessStartInfo(Environment.ProcessPath!){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};start.ArgumentList.Add(Switch);Process.Start(start)?.Dispose();}
                catch(Exception error)when(error is System.ComponentModel.Win32Exception or IOException or InvalidOperationException){}
            }
        }
        long deadline=Environment.TickCount64+750;
        while(Environment.TickCount64<deadline)
        {if((await Exchange(0,default,0,0,0,Math.Min(deadline,Environment.TickCount64+100))).Success)return;await Task.Delay(35);}
    }
    private static async Task<bool> ForeignObserver()
    {
        try
        {
            using var pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            using var cancellation=new CancellationTokenSource(150);
            await pipe.ConnectAsync(cancellation.Token).ConfigureAwait(false);
            if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(),out uint server))return false;
            using var process=Process.GetProcessById((int)server);
            ForeignOwner=null;
            if(process.MainModule?.FileName is not {} path||!OtherCopy(path,Environment.ProcessPath))return false;
            var others=new List<string?>();
            foreach(var other in Process.GetProcessesByName("MayBi"))
                using(other)
                    if(other.Id!=process.Id&&other.Id!=Environment.ProcessId&&other.SessionId==process.SessionId)others.Add(PathOf(other));
            if(!HostRunning(path,others))return true;
            ForeignOwner=path;return false;
        }
        catch(Exception error)when(error is IOException or OperationCanceledException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException){return false;}
    }
    // Set while a running MayBi from another folder owns the observer.
    internal static string? ForeignOwner{get;private set;}
    // An unreadable path may be the host, so it keeps the observer alive.
    internal static bool HostRunning(string observer,IEnumerable<string?> otherMayBiPaths)
        =>otherMayBiPaths.Any(path=>path==null||string.Equals(path,observer,StringComparison.OrdinalIgnoreCase));
    private static string? PathOf(Process process)
    {
        try{return process.MainModule?.FileName;}
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception){return null;}
    }
    internal static bool OtherCopy(string observer,string? own)=>own!=null&&!string.Equals(observer,own,StringComparison.OrdinalIgnoreCase);
    internal static bool TryGet(MayFinderTrayBackend.IconIdentity identity,out TrayContextTarget target)
    {var reply=Exchange(1,identity,0,0,0,Environment.TickCount64+200).GetAwaiter().GetResult();target=reply.Target;return reply.Success;}
    internal static async Task<bool> Context(MayFinderTrayBackend.IconIdentity identity,long generation,int x,int y,long deadline)
        =>(await Exchange(2,identity,generation,x,y,deadline>0?deadline:Environment.TickCount64+1500)).Success;
    internal static async Task ReportRejection(MayFinderTrayBackend.IconIdentity identity,TrayContextRejection rejection)
    {if(rejection!=TrayContextRejection.None)await Exchange(2,identity,0,0,0,Environment.TickCount64+200,rejection).ConfigureAwait(false);}
    internal static async Task ReportSnapshot(int items,int contexts)
    {await Exchange(4,default,0,items,contexts,Environment.TickCount64+200).ConfigureAwait(false);}
    internal static async Task ReportAccessibleMenu(TrayAccessibleMenuResult result)
    {await Exchange(4,default,0,result.Matches,result.HResult,Environment.TickCount64+200,accessible:result).ConfigureAwait(false);}
    internal static object Snapshot()
    {
        var result=Exchange(3,default,0,0,0,Environment.TickCount64+400).GetAwaiter().GetResult();
        if(result.Json!=null){try{return JsonSerializer.Deserialize<JsonElement>(result.Json);}catch(JsonException){}}
        return new{Enabled=false,Status="Observer unavailable"};
    }
    internal static bool ValidRequest(ReadOnlySpan<byte> bytes)=>bytes.Length==Size&&BinaryPrimitives.ReadUInt32LittleEndian(bytes)==Magic&&bytes[4]<=4&&
        (bytes[4]!=2||bytes[5]<=3&&bytes[6]<=(byte)TrayContextRejection.DeadlineExpired&&(bytes[5]==3?bytes[6]!=0:bytes[6]==0))&&
        (bytes[4]!=4||ValidDiagnostic(bytes));
    private static bool ValidDiagnostic(ReadOnlySpan<byte> bytes)
    {
        int first=BinaryPrimitives.ReadInt32LittleEndian(bytes[48..]),second=BinaryPrimitives.ReadInt32LittleEndian(bytes[52..]);
        return bytes[5]==0&&bytes[6]==0&&bytes[7]==0&&first is >=0 and <=8192&&second>=0&&second<=first||
            bytes[5]==1&&bytes[6]<=(byte)TrayAccessibleMenuStage.WorkerBusyOrDeadline&&bytes[7]<=2&&first is >=0 and <=2;
    }
    // op2 modes: 1 = addressed foreground grant succeeded; 2 = grant refused;
    // 3 = bounded client rejection diagnostic only. Mode 0 (old client) cannot dispatch.
    // A refused grant still dispatches: the client already granted foreground to
    // the icon owner itself, and Windows refuses forwarded grants after any mouse
    // movement. Blocking here turned ordinary right-clicks into "menu unavailable".
    internal static bool DispatchAuthorized(byte mode,byte rejection)=>mode is 1 or 2&&rejection==0;
    private readonly record struct Reply(bool Success,TrayContextTarget Target,string? Json=null);
    private static async Task<Reply> Exchange(byte operation,MayFinderTrayBackend.IconIdentity identity,long generation,int x,int y,long deadline,TrayContextRejection rejection=TrayContextRejection.None,TrayAccessibleMenuResult? accessible=null)
    {
        if(Environment.TickCount64>=deadline)return default;
        try
        {
            using var cancellation=new CancellationTokenSource(TimeSpan.FromMilliseconds(Math.Clamp(deadline-Environment.TickCount64,1,1600)));
            using var pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
            await pipe.ConnectAsync(cancellation.Token).ConfigureAwait(false);
            if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle.DangerousGetHandle(),out uint server)||!OrdinaryPeer(server))return default;
            var request=new byte[Size];BinaryPrimitives.WriteUInt32LittleEndian(request,Magic);request[4]=operation;
            if(operation==2)
            {
                request[5]=rejection!=TrayContextRejection.None?(byte)3:
                    TrayContextForeground.GrantBroker(operation,server,true,AllowSetForegroundWindow)?(byte)1:(byte)2;
                request[6]=(byte)rejection;
            }
            if(operation==4&&accessible is {} diagnostics){request[5]=1;request[6]=(byte)diagnostics.Stage;request[7]=(byte)diagnostics.Attempts;}
            BinaryPrimitives.WriteInt64LittleEndian(request.AsSpan(8),identity.Window.ToInt64());BinaryPrimitives.WriteUInt32LittleEndian(request.AsSpan(16),identity.Uid);identity.Guid.TryWriteBytes(request.AsSpan(20,16));
            BinaryPrimitives.WriteInt64LittleEndian(request.AsSpan(40),generation);BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(48),x);BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(52),y);BinaryPrimitives.WriteInt64LittleEndian(request.AsSpan(56),deadline);
            await pipe.WriteAsync(request,cancellation.Token).ConfigureAwait(false);
            var response=new byte[Size];await pipe.ReadExactlyAsync(response,cancellation.Token).ConfigureAwait(false);
            if(BinaryPrimitives.ReadUInt32LittleEndian(response)!=Magic)return default;
            if(operation==3)
            {
                int length=BinaryPrimitives.ReadInt32LittleEndian(response.AsSpan(60));if(length is <=0 or >65536)return default;
                var text=new byte[length];await pipe.ReadExactlyAsync(text,cancellation.Token).ConfigureAwait(false);return new(response[4]!=0,default,Encoding.UTF8.GetString(text));
            }
            var target=new TrayContextTarget(new IntPtr(BinaryPrimitives.ReadInt64LittleEndian(response.AsSpan(8))),BinaryPrimitives.ReadUInt32LittleEndian(response.AsSpan(16)),BinaryPrimitives.ReadUInt32LittleEndian(response.AsSpan(20)),BinaryPrimitives.ReadUInt32LittleEndian(response.AsSpan(24)),new(BinaryPrimitives.ReadUInt32LittleEndian(response.AsSpan(28)),BinaryPrimitives.ReadInt64LittleEndian(response.AsSpan(32))),BinaryPrimitives.ReadInt64LittleEndian(response.AsSpan(40)),BinaryPrimitives.ReadInt64LittleEndian(response.AsSpan(48)));
            return new(response[4]!=0,target);
        }
        catch(Exception error)when(error is IOException or OperationCanceledException or UnauthorizedAccessException or InvalidOperationException or System.ComponentModel.Win32Exception){return default;}
    }
    private static async Task<int> Run()
    {
        using var singleton=new Semaphore(1,1,"Local\\MayBi.TrayObserver");if(!singleton.WaitOne(0))return 0;
        using var stop=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\MayBi.TrayObserver.Stop");stop.Reset();
        using var cancellation=new CancellationTokenSource();
        var stopping=ThreadPool.RegisterWaitForSingleObject(stop,(_,_)=>{try{cancellation.Cancel();}catch(ObjectDisposedException){}},null,Timeout.Infinite,true);
        try
        {
            await TrayCaptureHost.StartReady(false).ConfigureAwait(false);
            while(!cancellation.IsCancellationRequested)
            {
                using var pipe=new NamedPipeServerStream(PipeName,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly,4096,4096);
                await pipe.WaitForConnectionAsync(cancellation.Token).ConfigureAwait(false);
                try
                {
                    using var transaction=CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);transaction.CancelAfter(1600);
                    var request=new byte[Size];await pipe.ReadExactlyAsync(request,transaction.Token).ConfigureAwait(false);
                    if(!ValidRequest(request)||!GetNamedPipeClientProcessId(pipe.SafePipeHandle.DangerousGetHandle(),out uint client)||!OrdinaryPeer(client))continue;
                    var identity=new MayFinderTrayBackend.IconIdentity(new IntPtr(BinaryPrimitives.ReadInt64LittleEndian(request.AsSpan(8))),BinaryPrimitives.ReadUInt32LittleEndian(request.AsSpan(16)),new Guid(request.AsSpan(20,16)));
                    byte op=request[4];bool success=op is 0 or 3 or 4;TrayContextTarget target=default;string? json=null;
                    if(op==1)success=TrayCaptureHost.TryGet(identity,out target);
                    // A delayed/stalled observer window must not hold the only
                    // pipe forever. Host dispatch independently honors the same
                    // deadline even after this bounded transaction has ended.
                    if(op==2)
                    {
                        bool authorized=DispatchAuthorized(request[5],request[6]);
                        string stage=authorized?(request[5]==1?"BrokerForegroundGranted":"BrokerForegroundDeniedDispatching"):request[5]==3?"Client"+((TrayContextRejection)request[6]).ToString():request[5]==2?"BrokerForegroundDenied":"BrokerForegroundGrantMissing";
                        TrayCaptureHost.ReportContextStage(identity,stage);
                        if(authorized)success=await TrayCaptureHost.Context(identity,BinaryPrimitives.ReadInt64LittleEndian(request.AsSpan(40)),BinaryPrimitives.ReadInt32LittleEndian(request.AsSpan(48)),BinaryPrimitives.ReadInt32LittleEndian(request.AsSpan(52)),Math.Min(Environment.TickCount64+1500,BinaryPrimitives.ReadInt64LittleEndian(request.AsSpan(56)))).WaitAsync(transaction.Token).ConfigureAwait(false);
                    }
                    if(op==3)json=JsonSerializer.Serialize(TrayCaptureHost.GetSnapshot());
                    if(op==4)
                    {
                        int first=BinaryPrimitives.ReadInt32LittleEndian(request.AsSpan(48)),second=BinaryPrimitives.ReadInt32LittleEndian(request.AsSpan(52));
                        if(request[5]==0)TrayCaptureHost.ReportSnapshot(first,second);
                        else TrayCaptureHost.ReportAccessibleMenu(new((TrayAccessibleMenuStage)request[6],second,request[7],first));
                    }
                    var response=new byte[Size];BinaryPrimitives.WriteUInt32LittleEndian(response,Magic);response[4]=success?(byte)1:(byte)0;
                    BinaryPrimitives.WriteInt64LittleEndian(response.AsSpan(8),target.Owner.ToInt64());BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(16),target.Uid);BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(20),target.Callback);BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(24),target.Version);BinaryPrimitives.WriteUInt32LittleEndian(response.AsSpan(28),target.Process.Pid);BinaryPrimitives.WriteInt64LittleEndian(response.AsSpan(32),target.Process.Created);BinaryPrimitives.WriteInt64LittleEndian(response.AsSpan(40),target.Generation);BinaryPrimitives.WriteInt64LittleEndian(response.AsSpan(48),target.Epoch);
                    byte[] extra=json==null?Array.Empty<byte>():Encoding.UTF8.GetBytes(json);if(extra.Length>65536)continue;BinaryPrimitives.WriteInt32LittleEndian(response.AsSpan(60),extra.Length);
                    await pipe.WriteAsync(response,transaction.Token).ConfigureAwait(false);if(extra.Length>0)await pipe.WriteAsync(extra,transaction.Token).ConfigureAwait(false);
                }
                catch(Exception error)when(error is IOException or OperationCanceledException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){}
            }
        }
        catch(OperationCanceledException){}
        finally{stopping.Unregister(null);TrayCaptureHost.Stop();singleton.Release();}
        return 0;
    }
    // Pipe ACLs bind the user; the process path, session and token also bind the
    // endpoint to this MayBi installation at ordinary privilege, never SYSTEM.
    private static bool OrdinaryPeer(uint pid)
    {
        try
        {
            using var process=Process.GetProcessById((int)pid);
            if(process.SessionId<=0||process.SessionId!=Process.GetCurrentProcess().SessionId||!string.Equals(process.MainModule?.FileName,Environment.ProcessPath,StringComparison.OrdinalIgnoreCase))return false;
            if(!OpenProcessToken(process.Handle,8,out var token))return false;
            try{return GetTokenInformation(token,20,out uint elevated,4,out _)&&elevated==0;}finally{CloseHandle(token);}
        }
        catch(Exception error)when(error is InvalidOperationException or System.ComponentModel.Win32Exception or ArgumentException){return false;}
    }
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetNamedPipeServerProcessId(IntPtr pipe,out uint pid);
    [DllImport("kernel32.dll",SetLastError=true)]private static extern bool GetNamedPipeClientProcessId(IntPtr pipe,out uint pid);
    [DllImport("user32.dll",SetLastError=true)]private static extern bool AllowSetForegroundWindow(uint pid);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("advapi32.dll",SetLastError=true)]private static extern bool GetTokenInformation(IntPtr token,int kind,out uint value,int length,out int needed);
    [DllImport("kernel32.dll")]private static extern bool CloseHandle(IntPtr handle);
}
