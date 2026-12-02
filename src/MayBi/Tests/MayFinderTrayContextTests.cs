using System;
using System.Threading.Tasks;

namespace MayBi;

internal static class MayFinderTrayContextTests
{
    internal static void Run(Action<string,bool> test)
    {
        TestActionLanes(test);
        var identity=new MayFinderTrayBackend.IconIdentity(IntPtr.Zero,0,Guid.NewGuid());
        var item=new MayFinderTrayItem("synthetic","Synthetic selected tray registration",@"C:\Synthetic\RegisteredApp.exe",null,false,true,false,true){Identity=identity,ContextGeneration=999};
        var packet=new TrayCapturePacket(0,new IntPtr(0x123456),42,0x21,0x8001,null,identity.Guid);
        var owner=new TrayOwnerStamp(50,12345,51,"SyntheticOwner");var cache=new TrayCaptureCache();int queued=0;long generation=0;
        TrayContextTarget? Resolve(MayFinderTrayBackend.IconIdentity selected)=>cache.TryGet(selected,out var target)?target:null;
        Task<bool> Queue(TrayContextTarget target,int x,int y,long until){queued++;generation=target.Generation;return Task.FromResult(x==24&&y==48&&until==100);}
        bool Open(Func<TrayContextTarget,int,int,long,Task<bool>> dispatch,Func<uint,string>? path=null,Func<long>? clock=null)=>MayFinderTrayContext.Open(item,24,48,100,Resolve,path??(_=>item.ExecutablePath),dispatch,clock??(()=>0)).GetAwaiter().GetResult();
        test("Tray current context unknown capture never falls back to the primary application action",!Open(Queue)&&queued==0);
        cache.Observe(packet,true,owner,1);cache.Observe(packet with{Operation=4,Version=4},true,owner,1);
        test("Tray current context accepts a fresh callback captured after the panel snapshot without refreshing its list",Open(Queue)&&queued==1&&generation!=item.ContextGeneration&&!item.CanContext);
        queued=0;
        test("Tray current context rejects a captured owner executable different from the selected registration",!Open(Queue,_=>@"C:\Synthetic\AnotherApp.exe")&&queued==0);
        test("Tray current context expired resolution never queues a late callback",!Open(Queue,clock:()=>101)&&queued==0);
        long now=0;
        test("Tray current context preserves its deadline through slow owner validation",!Open(Queue,_=>{now=101;return item.ExecutablePath;},()=>now)&&queued==0);
        bool replaced=Open((target,x,y,until)=>{cache.Observe(packet,true,owner,1);return Task.FromResult(cache.TryGet(identity,out var current)&&current.Generation==target.Generation);});
        test("Tray current context rejects generation replacement between current lookup and native dispatch",!replaced);
        bool deleted=Open((target,x,y,until)=>{cache.RemoveWindow(target.Owner);return Task.FromResult(cache.TryGet(identity,out var current)&&current.Generation==target.Generation);});
        test("Tray current context rejects an owner deleted after lookup",!deleted);
        test("Tray current context a removed owner remains unavailable instead of using stale snapshot capabilities",!Open(Queue)&&queued==0);
        TrayContextRejection stage=TrayContextRejection.None;
        bool Trace(Func<uint,string> path,Func<long> clock)=>MayFinderTrayContext.Open(item,24,48,100,Resolve,path,Queue,clock,rejected:reason=>stage=reason).GetAwaiter().GetResult();
        test("Tray context diagnostics identify the selected protocol lookup rejection before dispatch",!Trace(_=>item.ExecutablePath,()=>0)&&stage==TrayContextRejection.ProtocolUnavailable&&queued==0);
        cache.Observe(packet,true,owner,1);stage=TrayContextRejection.None;
        test("Tray context diagnostics distinguish executable mismatch from an app ignoring a queued callback",!Trace(_=>@"C:\Synthetic\Wrong.exe",()=>0)&&stage==TrayContextRejection.SelectedOwnerMismatch&&queued==0);
        test("Tray context diagnostics preserve deadline expiry as the rejection stage",!Trace(_=>item.ExecutablePath,()=>101)&&stage==TrayContextRejection.DeadlineExpired&&queued==0);
    }

    private static void TestActionLanes(Action<string,bool> test)
    {
        var primary=new MayFinderTrayActionLane();var context=new MayFinderTrayActionLane();var accessible=new MayFinderTrayActionLane();
        var stalled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var waiting=primary.Run(Environment.TickCount64+200,()=>{started.SetResult(true);return stalled.Task;});
        bool entered=started.Task.Wait(2000);bool expired=!waiting.GetAwaiter().GetResult();int duplicateWorkers=0;
        bool refused=!primary.Run(Environment.TickCount64+1000,()=>{duplicateWorkers++;return Task.FromResult(true);}).GetAwaiter().GetResult();
        bool captured=context.Run(Environment.TickCount64+1000,()=>Task.FromResult(true)).GetAwaiter().GetResult();
        test("Tray a timed out default provider keeps one worker but cannot block captured context gestures",entered&&expired&&refused&&duplicateWorkers==0&&captured&&!stalled.Task.IsCompleted);
        var fallbackStarted=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fallback=context.Run(Environment.TickCount64+2000,()=>accessible.Run(Environment.TickCount64+200,()=>{fallbackStarted.SetResult(true);return stalled.Task;}));
        bool fallbackEntered=fallbackStarted.Task.Wait(2000);bool fallbackExpired=!fallback.GetAwaiter().GetResult();
        bool laterCaptured=context.Run(Environment.TickCount64+1000,()=>Task.FromResult(true)).GetAwaiter().GetResult();
        bool fallbackRefused=!accessible.Run(Environment.TickCount64+1000,()=>{duplicateWorkers++;return Task.FromResult(true);}).GetAwaiter().GetResult();
        test("Tray a stalled optional accessibility menu releases the context lane for the next captured menu",fallbackEntered&&fallbackExpired&&laterCaptured&&fallbackRefused&&duplicateWorkers==0&&!stalled.Task.IsCompleted);
        stalled.SetResult(true);
        test("Tray expired gestures remain unsuccessful after the provider eventually returns",!waiting.Result&&!fallback.Result);
        int lateCalls=0;
        test("Tray an expired action cannot start a late worker",!context.Run(Environment.TickCount64-1,()=>{lateCalls++;return Task.FromResult(true);}).GetAwaiter().GetResult()&&lateCalls==0);
        test("Tray a failed provider is contained within its gesture",!context.Run(Environment.TickCount64+1000,()=>throw new InvalidOperationException("Synthetic provider failure")).GetAwaiter().GetResult());
        test("Tray a completed failed provider permits another genuine gesture",context.Run(Environment.TickCount64+1000,()=>Task.FromResult(true)).GetAwaiter().GetResult());
    }
}
