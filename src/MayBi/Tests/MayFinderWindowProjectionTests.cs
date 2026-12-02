using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;
internal static class MayFinderWindowProjectionTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool result){if(!result)throw new InvalidOperationException("Assertion failed");}
        test("Projection CCD layouts preserve native path and complete mode union",()=>Assert(MayFinderProjection.InteropLayoutValid()));
        test("Projection diagnostics never reach injected native API",()=>
        {
            var api=new ProjectionApi();using var controller=new MayFinderProjection(true,api);
            controller.Status();controller.Preview(MayFinderProjectionMode.Clone,()=>throw new Exception());controller.Confirm();controller.Revert();
            Assert(api.Calls.Count==0&&api.Reads==0&&controller.NativeWriteCount==0&&!controller.PreviewActive);
        });
        test("Projection validation failure makes no display write",()=>
        {
            var api=new ProjectionApi{ValidationResult=50};using var controller=new MayFinderProjection(false,api);
            Assert(controller.Preview(MayFinderProjectionMode.Clone,()=>{}).Contains("недоступен",StringComparison.Ordinal));
            Assert(api.Calls.SequenceEqual(new[]{MayFinderProjection.Validate|2u})&&!controller.PreviewActive&&controller.NativeWriteCount==0);
        });
        test("Projection rejects an unknown topology before any native call",()=>
        {
            var api=new ProjectionApi();using var controller=new MayFinderProjection(false,api);controller.Preview((MayFinderProjectionMode)99,()=>{});
            Assert(api.Calls.Count==0&&api.Reads==0&&!controller.PreviewActive);
        });
        test("Projection preview validates topology and rollback restores exact active snapshot without saving",()=>
        {
            var api=new ProjectionApi();var before=api.Read();using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Clone,()=>{});Assert(controller.PreviewActive);
            controller.Revert();
            Assert(api.Calls.SequenceEqual(new[]{0x42u,0x82u,0xA0u})&&MayFinderProjection.SameConfiguration(api.Current,before)&&!controller.PreviewActive);
            Assert(api.Current.Modes[0].Data5==ulong.MaxValue&&controller.NativeWriteCount==2);
        });
        test("Projection explicit confirmation persists supplied preview only after user acceptance",()=>
        {
            var api=new ProjectionApi();using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Extend,()=>{});Assert(!api.Calls.Any(f=>(f&MayFinderProjection.Save)!=0));
            Assert(controller.Confirm()=="Проекция сохранена"&&!controller.PreviewActive&&api.Calls.Last()==0x2A0);
            int count=api.Calls.Count;controller.Revert();Assert(api.Calls.Count==count);
        });
        test("Projection failed persistence retains rollback and original snapshot",()=>
        {
            var api=new ProjectionApi{SaveResult=31};var before=api.Read();using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.External,()=>{});controller.Confirm();Assert(controller.PreviewActive);
            controller.Revert();Assert(!controller.PreviewActive&&MayFinderProjection.SameConfiguration(api.Current,before));
        });
        test("Projection failed apply still attempts exact rollback and exposes no confirmation",()=>
        {
            var api=new ProjectionApi{ApplyResult=31};var before=api.Current;using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Clone,()=>{});
            Assert(!controller.PreviewActive&&!controller.CanConfirm&&MayFinderProjection.SameConfiguration(api.Current,before)&&api.Calls.Last()==0xA0);
        });
        test("Projection failed rollback retains snapshot and permits an explicit retry",()=>
        {
            var api=new ProjectionApi{RestoreResult=31};var before=api.Current;using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Clone,()=>{});controller.Revert();Assert(controller.PreviewActive);
            api.RestoreResult=0;controller.Revert();Assert(!controller.PreviewActive&&MayFinderProjection.SameConfiguration(api.Current,before));
        });
        test("Projection read failure after apply immediately restores original snapshot",()=>
        {
            var api=new ProjectionApi{ThrowRead=2};var before=api.Current;using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Clone,()=>{});
            Assert(!controller.PreviewActive&&MayFinderProjection.SameConfiguration(api.Current,before)&&api.Calls.Last()==0xA0);
        });
        test("Projection refuses to persist when another actor changed the current configuration",()=>
        {
            var api=new ProjectionApi();using var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Clone,()=>{});api.Current=Fixture(99);
            Assert(controller.Confirm().Contains("изменился",StringComparison.Ordinal)&&controller.PreviewActive&&!api.Calls.Any(f=>(f&MayFinderProjection.Save)!=0));
        });
        test("Projection disposal restores an unconfirmed preview",()=>
        {
            var api=new ProjectionApi();var before=api.Current;var controller=new MayFinderProjection(false,api);
            controller.Preview(MayFinderProjectionMode.Internal,()=>{});controller.Dispose();
            Assert(!controller.PreviewActive&&MayFinderProjection.SameConfiguration(api.Current,before)&&api.Calls.Last()==0xA0);
        });
        test("Projection timeout restores snapshot and notifies once without physical displays",()=>Task.Run(async()=>
        {
            var api=new ProjectionApi();var before=api.Current;using var completed=new ManualResetEventSlim();int notified=0;
            using var controller=new MayFinderProjection(false,api,TimeSpan.FromMilliseconds(20));
            controller.Preview(MayFinderProjectionMode.Clone,()=>{Interlocked.Increment(ref notified);completed.Set();});
            Assert(await Task.Run(()=>completed.Wait(2000)));
            Assert(!controller.PreviewActive&&notified==1&&MayFinderProjection.SameConfiguration(api.Current,before)&&api.Calls.Last()==0xA0);
        }).GetAwaiter().GetResult());
        test("Window diagnostics block snap and every window action before injected API",()=>
        {
            var api=new WindowApi();var controller=new MayFinderWindowActions(true,api);controller.Snap();var target=controller.Capture(new IntPtr(5));controller.SetSnap(false);
            foreach(var action in Enum.GetValues<MayFinderWindowAction>())controller.Apply(target,action);
            Assert(api.Reads==0&&api.Applied.Count==0&&api.SnapWrites==0&&controller.NativeWriteCount==0);
        });
        test("Window actions retain explicit handle and reject replaced process identity",()=>
        {
            var api=new WindowApi();var controller=new MayFinderWindowActions(false,api);var target=controller.Capture(api.Target.Handle);
            Assert(controller.Apply(target,MayFinderWindowAction.Left).Contains("изменено",StringComparison.Ordinal)&&api.Applied.Single()==(api.Target.Handle,MayFinderWindowAction.Left));
            api.Target=api.Target with{ProcessId=99};controller.Apply(target,MayFinderWindowAction.Right);Assert(api.Applied.Count==1);
            api.Target=api.Target with{ProcessId=target!.ProcessId,ProcessStart=999};controller.Apply(target,MayFinderWindowAction.Maximize);Assert(api.Applied.Count==1&&controller.NativeWriteCount==1);
        });
        test("Window actions refuse vanished or missing targets without falling back to foreground",()=>
        {
            var api=new WindowApi{Missing=true};var controller=new MayFinderWindowActions(false,api);
            controller.Apply(new(new IntPtr(7),1,1,"Old"),MayFinderWindowAction.Restore);controller.Apply(null,MayFinderWindowAction.Left);
            Assert(api.Applied.Count==0&&controller.NativeWriteCount==0);
        });
        test("Window snap setting writes only explicit requested value and rereads actual state",()=>
        {
            var api=new WindowApi();var controller=new MayFinderWindowActions(false,api);controller.Snap();Assert(api.SnapWrites==0);
            controller.SetSnap(false);Assert(!api.Enabled&&api.SnapWrites==1&&!controller.Snap().Enabled);
        });
        test("Window half placement covers negative-coordinate monitors and odd widths exactly",()=>
        {
            var left=MayFinderWindowActions.Half(-1921,0,0,1040,false);var right=MayFinderWindowActions.Half(-1921,0,0,1040,true);
            Assert(left.X==-1921&&left.Width==960&&right.X==-961&&right.Width==961&&left.Width+right.Width==1921&&right.Height==1040);
        });
    }
    private static MayFinderProjection.Configuration Fixture(uint id)=>new(
        [new(){Source=new(){Id=id,ModeIndex=0},Target=new(){Id=id,ModeIndex=1,Available=1},Flags=1}],
        [new(){Type=1,Id=id,Data0=0x12345678,Data5=ulong.MaxValue},new(){Type=2,Id=id,Data4=0xFFEEDDCCBBAA9988}]);
    private sealed class ProjectionApi:MayFinderProjection.IApi
    {
        internal MayFinderProjection.Configuration Current=Fixture(1);
        internal readonly List<uint> Calls=[];
        internal int Reads,ValidationResult,ApplyResult,SaveResult,RestoreResult,ThrowRead;
        public MayFinderProjection.Configuration Read(){Reads++;if(Reads==ThrowRead)throw new InvalidOperationException("Injected read failure");return new(Current.Paths.ToArray(),Current.Modes.ToArray());}
        public int Topology(MayFinderProjectionMode mode,uint flags){Calls.Add(flags|(uint)mode);if(flags==MayFinderProjection.Validate)return ValidationResult;if(ApplyResult!=0)return ApplyResult;Current=Fixture((uint)mode+10);return 0;}
        public int Configure(MayFinderProjection.Configuration configuration,uint flags){Calls.Add(flags);if((flags&MayFinderProjection.Save)!=0){if(SaveResult!=0)return SaveResult;}else if(RestoreResult!=0)return RestoreResult;Current=configuration;return 0;}
    }
    private sealed class WindowApi:MayFinderWindowActions.IApi
    {
        internal MayFinderWindowTarget Target=new(new IntPtr(7),8,9,"Synthetic application");
        internal readonly List<(IntPtr,MayFinderWindowAction)> Applied=[];
        internal bool Enabled=true,Missing;
        internal int Reads,SnapWrites;
        public MayFinderSnapState Snap(){Reads++;return new(true,Enabled,Enabled?"включено":"выключено");}
        public bool SetSnap(bool enabled){SnapWrites++;Enabled=enabled;return true;}
        public MayFinderWindowTarget? Capture(IntPtr handle){Reads++;return !Missing&&Target.Handle==handle?Target:null;}
        public bool Apply(MayFinderWindowTarget target,MayFinderWindowAction action){Applied.Add((target.Handle,action));return true;}
    }
}
