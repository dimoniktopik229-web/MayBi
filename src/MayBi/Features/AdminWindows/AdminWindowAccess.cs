using System;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

public sealed partial class Settings
{
    // Move, minimize and pin windows of programs that run as administrator, through a helper the MayBi service starts.
    // Not part of a shared setup: every person confirms this on their own PC.
    public bool AdminWindowsEnabled {get;set;}
}

// NeedsService: not installed or stopped. NeedsUpdate: an older service, or one set up for another MayBi.
// OpenFolder: MayBi is in a folder anyone can write to, so another program could take its place.
internal enum AdminWindowState{Off,Connecting,Working,NeedsService,NeedsUpdate,OpenFolder,NoAdministrator,Unavailable}

// MayBi's side. MayBi stays an ordinary program and asks for one of the listed actions, only for a window Windows does not let it touch.
internal static class AdminWindowAccess
{
    private static readonly object gate=new();
    private static CancellationTokenSource? running;
    private static AdminWindowLink? link;
    private static AdminWindowState state;
    internal static event Action? Changed; // on any thread
    internal static AdminWindowState State{get{lock(gate)return state;}}

    internal static void Configure(bool enabled)
    {
        CancellationTokenSource? start=null;
        lock(gate)
        {
            if(enabled==(running!=null))return;
            if(enabled)running=start=new();else{running!.Cancel();running=null;link?.Dispose();link=null;}
        }
        Set(enabled?AdminWindowState.Connecting:AdminWindowState.Off,start);
        if(start!=null)_=Task.Run(()=>Keep(start));
    }
    // After the person pressed "Yes" in the Windows question.
    internal static async Task<NetworkCounterSetupResult> RequestSetup()
    {
        var result=await NetworkCounterSetup.Request(false);bool enabled;
        lock(gate)enabled=running!=null;
        if(enabled){Configure(false);Configure(true);}
        return result;
    }
    private static void Set(AdminWindowState value,CancellationTokenSource? owner)
    {
        lock(gate){if(owner!=null&&owner!=running||state==value)return;state=value;}
        Changed?.Invoke();
    }

    private static async Task Keep(CancellationTokenSource owner)
    {
        int pause=2000;
        try
        {
            while(!owner.IsCancellationRequested)
            {
                var (found,opened)=await Connect(owner.Token).ConfigureAwait(false);
                if(opened!=null)
                {
                    lock(gate){if(owner!=running){opened.Dispose();return;}link=opened;}
                    pause=2000;Set(found,owner);
                    await opened.Closed.WaitAsync(owner.Token).ConfigureAwait(false);
                    lock(gate)if(link==opened)link=null;
                    Set(AdminWindowState.Connecting,owner);
                }
                else{Set(found,owner);pause=Math.Min(pause*2,60000);}
                await Task.Delay(pause,owner.Token).ConfigureAwait(false);
            }
        }
        catch(OperationCanceledException){}
    }
    private static async Task<(AdminWindowState,AdminWindowLink?)> Connect(CancellationToken stop)
    {
        if(!NetworkCounterSetup.Supported)return (AdminWindowState.Unavailable,null);
        var service=NetworkCounterService.Inspect();
        if(!service.Installed||!service.Running||!NetworkCounterProtection.TryRead(out var configuration)||configuration==null)return (AdminWindowState.NeedsService,null);
        string own=Environment.ProcessPath??"";
        if(!AdminWindowCaller.ProtectedFile(own))return (AdminWindowState.OpenFolder,null);
        if(NetworkCounterAccess.LaunchesOtherCopy(configuration.ClientPath,own)||NetworkCounterSetup.PayloadOutdated())return (AdminWindowState.NeedsUpdate,null);
        // Exactly the rights the service gives: a name that somebody else opened is not answered by the service process.
        var pipe=new NamedPipeClientStream(".",AdminWindowProtocol.PipeName(configuration.UserSid),PipeAccessRights.ReadData|PipeAccessRights.WriteData|PipeAccessRights.ReadAttributes|PipeAccessRights.WriteAttributes|PipeAccessRights.ReadPermissions|PipeAccessRights.Synchronize,
            PipeOptions.Asynchronous,TokenImpersonationLevel.Identification,HandleInheritability.None);
        try
        {
            await pipe.ConnectAsync(3000,stop).ConfigureAwait(false);
            if(!GetNamedPipeServerProcessId(pipe.SafePipeHandle,out uint server)||server!=service.Pid){pipe.Dispose();return (AdminWindowState.Unavailable,null);}
            var answer=new byte[AdminWindowProtocol.ReplySize];using var limit=CancellationTokenSource.CreateLinkedTokenSource(stop);limit.CancelAfter(8000);
            await pipe.ReadExactlyAsync(answer,limit.Token).ConfigureAwait(false);
            var result=(AdminWindowResult)BitConverter.ToUInt32(answer);
            if(result==AdminWindowResult.Ready)return (AdminWindowState.Working,new(pipe));
            pipe.Dispose();return (result==AdminWindowResult.NoAdministrator?AdminWindowState.NoAdministrator:AdminWindowState.Unavailable,null);
        }
        catch(Exception error)when(error is IOException or TimeoutException or UnauthorizedAccessException or OperationCanceledException)
        {pipe.Dispose();stop.ThrowIfCancellationRequested();return (AdminWindowState.Unavailable,null);}
    }

    // Can MayBi work with this window, by itself or with the helper?
    internal static bool Reaches(IntPtr window)=>!WindowRights.BlockedForMayBi(window)||State==AdminWindowState.Working;
    internal static bool Move(IntPtr window,int x,int y)=>Ask(window,AdminWindowAction.Move,1,x,y);
    internal static bool Place(IntPtr window,int x,int y,int width,int height)=>Ask(window,AdminWindowAction.Move,0,x,y,width,height);
    internal static bool Minimize(IntPtr window)=>Ask(window,AdminWindowAction.State,0);
    internal static bool Maximize(IntPtr window)=>Ask(window,AdminWindowAction.State,1);
    internal static bool Restore(IntPtr window)=>Ask(window,AdminWindowAction.State,2);
    internal static bool Topmost(IntPtr window,bool on)=>Ask(window,AdminWindowAction.Topmost,on?1u:0);
    private static bool Ask(IntPtr window,AdminWindowAction action,uint option,int x=0,int y=0,int width=0,int height=0)
    {
        AdminWindowLink? open;lock(gate)open=link;
        if(open==null||!WindowRights.BlockedForMayBi(window))return false;
        GetWindowThreadProcessId(window,out uint pid);long created=pid==0?0:DockProcessTermination.Capture(pid);
        var request=new AdminWindowRequest(action,window.ToInt64(),pid,created,option,x,y,width,height);
        // The helper closes on a request outside the list, so check it here first.
        return AdminWindowProtocol.Read(AdminWindowProtocol.Write(request))!=null&&open.Ask(request)==AdminWindowResult.Done;
    }
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(IntPtr window,out uint pid);
    [DllImport("kernel32.dll")]private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
}

public partial class App
{
    // The one question from Windows, then the island says that it worked. For the switch in the settings.
    internal async Task<NetworkCounterSetupResult> ConfirmAdminWindows()
    {
        var result=await AdminWindowAccess.RequestSetup();if(!result.Success)return result;
        for(int i=0;i<60&&AdminWindowAccess.State is AdminWindowState.Connecting;i++)await Task.Delay(250);
        if(AdminWindowAccess.State==AdminWindowState.Working)PostNotice(new("rights",Localization.Text("MayBi has the rights"),Localization.Text("Administrator windows now move, minimize and pin like the others"),null,"MayBi"));
        return result;
    }
}

internal sealed class AdminWindowLink(Stream stream):IDisposable
{
    private readonly object asking=new();
    private readonly TaskCompletionSource closed=new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task Closed=>closed.Task;
    // One small question and answer inside this PC. If the helper does not answer at once, the link is dropped rather than MayBi held up.
    internal AdminWindowResult Ask(AdminWindowRequest request,int milliseconds=250)
    {
        lock(asking)
        {
            if(closed.Task.IsCompleted)return AdminWindowResult.Failed;
            try
            {
                using var limit=new CancellationTokenSource(milliseconds);var answer=new byte[AdminWindowProtocol.ReplySize];
                Exchange(request,answer,limit.Token).GetAwaiter().GetResult();
                return (AdminWindowResult)BitConverter.ToUInt32(answer);
            }
            catch(Exception error)when(error is IOException or OperationCanceledException or ObjectDisposedException or InvalidOperationException){Dispose();return AdminWindowResult.Failed;}
        }
    }
    private async Task Exchange(AdminWindowRequest request,byte[] answer,CancellationToken stop)
    {
        await stream.WriteAsync(AdminWindowProtocol.Write(request),stop).ConfigureAwait(false);
        await stream.ReadExactlyAsync(answer,stop).ConfigureAwait(false);
    }
    public void Dispose(){stream.Dispose();closed.TrySetResult();}
}
