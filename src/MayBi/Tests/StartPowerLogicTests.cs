using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class StartPowerLogicTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Power flyout contour survives every width of its opening animation",()=>
        {
            // Narrow boxes put both tail limits on the same point; rounding once inverted them and threw.
            foreach(double anchorX in new[]{52.00751024123805,0.1,33.3,517.77})
            foreach(bool above in new[]{true,false})
            for(int step=0;step<=2000;step++)
            {
                double p=step/2000d,x=anchorX-18+(anchorX*0.37-(anchorX-18))*p,size=36+244*p;
                var geometry=StartPowerFlyoutContour.Create(new System.Windows.Rect(x,200,size,size),new System.Windows.Point(anchorX,above?600:100),above);
                Assert(!geometry.Bounds.IsEmpty);
            }
        });
        test("A restart confirmation does not carry over to shut down when the update stops waiting",()=>
        {
            var calls=new List<StartPowerAction>();
            using var timer=new StartPowerTimer(calls.Add,ex=>throw new Exception("Unexpected power test failure",ex));
            using var view=new StartPowerView(timer,StartPowerAction.UpdateRestart,()=>{},new StartPowerCapabilities(true,true,true,true),confirm:true,showTimer:false);
            view.Press();Assert(view.Armed&&calls.Count==0);
            view.UpdatesReady(false);Assert(!view.Armed&&view.Selected==StartPowerAction.Shutdown);
            view.Press();Assert(view.Armed&&calls.Count==0);
        });
        test("MayFinder strip buttons do nothing until the window in front has been read",()=>
        {
            var first=new DockWindow(new(11),1,@"C:\Fixture\A.exe","A","A","main",false);var second=first with{Handle=new(22),Pid=2};
            var strip=new MayFinderStripProgram();
            strip.Ask(first.Handle);strip.Read(first.Handle,first);Assert(strip.For(first.Handle)==first);
            // Closed right after switching to the second window, before its name arrived.
            Assert(strip.For(second.Handle)==null);
            strip.Ask(second.Handle);Assert(!strip.Read(first.Handle,first)&&strip.For(second.Handle)==null);
            strip.Read(second.Handle,second);Assert(strip.For(second.Handle)==second);
        });
        test("MayFinder extra strips trade places when the island moves to another monitor",()=>
        {
            var all=new[]{"one","two"};
            Assert(MayFinderWindow.OtherDisplays(all,"one").SequenceEqual(new[]{"two"}));
            Assert(MayFinderWindow.OtherDisplays(all,"two").SequenceEqual(new[]{"one"}));
        });
        test("MayStage forgets the leaving window's own entry after its title changed",()=>
        {
            var a=new DockWindow(new(31),1,@"C:\Fixture\Writer.exe","Writer","Document A","main",false);var b=a with{Handle=new(32),Title="Document B"};
            string app=MayStagePolicy.AppIdentity(a);
            var group=new MayStageWindowGroup();group.Members.Add(new(app,"Document A"));group.Members.Add(new(app,"Document B"));
            Assert(MayStagePolicy.Member(group,b with{Title="Renamed"},[a])==group.Members[1]);
        });
        test("Start power duration accepts exactly one day and rejects input outside each unit",()=>
        {
            foreach(var (unit,limit) in new[]{(StartPowerUnit.Seconds,86400),(StartPowerUnit.Minutes,1440),(StartPowerUnit.Hours,24)})
            {
                Assert(StartPowerDuration.TryParse(limit.ToString(System.Globalization.CultureInfo.InvariantCulture),unit,out var duration)&&duration==TimeSpan.FromDays(1));
                foreach(string invalid in new[]{(limit+1).ToString(System.Globalization.CultureInfo.InvariantCulture),"+1"," 1","1.5","2147483648",""})
                    Assert(!StartPowerDuration.TryParse(invalid,unit,out duration)&&duration==TimeSpan.Zero);
            }
        });
        test("Start power action menu supplies a distinct label for every action",()=>
        {
            var actions=Enum.GetValues<StartPowerAction>();
            Assert(actions.Select(StartPower.Name).Distinct(StringComparer.Ordinal).Count()==actions.Length);
            Assert(StartPower.Name(StartPowerAction.SignOut)=="Sign out"&&StartPower.Name(StartPowerAction.Lock)=="Lock");
            Assert(StartPower.Flags(StartPowerAction.Shutdown)==8&&StartPower.Flags(StartPowerAction.Restart)==4);
        });
        test("Start power immediate action reports failure and preserves a pending timer",()=>
        {
            var now=new DateTimeOffset(2026,12,10,15,0,0,TimeSpan.Zero);
            var actions=new List<StartPowerAction>();
            var errors=new List<Exception>();
            var failure=new InvalidOperationException("Fixture failure");
            using var timer=new StartPowerTimer(action=>
            {
                actions.Add(action);
                if(action==StartPowerAction.Lock)throw failure;
            },errors.Add,_=>0);
            timer.ScheduleDuration(StartPowerAction.Sleep,TimeSpan.FromSeconds(30),now,automatic:false);
            timer.RunNow(StartPowerAction.Lock);
            Assert(timer.Due==now.AddSeconds(30)&&timer.DurationSeconds==30&&errors.SequenceEqual(new[]{failure}));
            timer.Tick(now.AddSeconds(30).AddTicks(-1));
            Assert(actions.SequenceEqual(new[]{StartPowerAction.Lock}));
            timer.Tick(now.AddSeconds(30));
            timer.Tick(now.AddMinutes(1));
            Assert(timer.Due==null&&actions.SequenceEqual(new[]{StartPowerAction.Lock,StartPowerAction.Sleep}));
        });
        test("A power timer the PC slept through does nothing after waking",()=>
        {
            var now=new DateTimeOffset(2026,12,23,23,0,0,TimeSpan.Zero);var actions=new List<StartPowerAction>();
            using var timer=new StartPowerTimer(actions.Add,_=>{},_=>0);
            timer.ScheduleDuration(StartPowerAction.Shutdown,TimeSpan.FromMinutes(30),now,automatic:false);
            timer.Tick(now.AddHours(8));
            Assert(actions.Count==0&&timer.Due==null);
            // A short delay, for example a busy PC, still runs it.
            timer.ScheduleDuration(StartPowerAction.Sleep,TimeSpan.FromMinutes(30),now,automatic:false);
            timer.Tick(now.AddMinutes(35));
            Assert(actions.SequenceEqual(new[]{StartPowerAction.Sleep}));
        });
        test("A power timer continues after MayBi restarts, but not after a new sign-in",()=>
        {
            var now=new DateTimeOffset(2026,12,23,12,0,0,TimeSpan.Zero);var logon=now.AddHours(-3);var actions=new List<StartPowerAction>();
            using var first=new StartPowerTimer(actions.Add,_=>{},_=>0);first.ScheduleDuration(StartPowerAction.Shutdown,TimeSpan.FromMinutes(30),now,automatic:false);
            var saved=System.Text.Json.JsonSerializer.Deserialize<SessionState>(System.Text.Json.JsonSerializer.Serialize(new SessionState{PowerTimer=first.Saved(logon)}))!.PowerTimer;
            using var second=new StartPowerTimer(actions.Add,_=>{},_=>0);
            Assert(second.Resume(saved,now.AddMinutes(5),logon,automatic:false)&&second.Due==now.AddMinutes(30)&&second.DurationSeconds==1800&&second.Action==StartPowerAction.Shutdown);
            second.Tick(now.AddMinutes(30));Assert(actions.Count==1&&second.Saved(logon)==null);
            Assert(!second.Resume(saved,now.AddMinutes(5),logon.AddMinutes(20),automatic:false)&&second.Due==null);
            // Without a known sign-in the timer is neither kept nor brought back.
            Assert(!second.Resume(saved,now.AddMinutes(5),null,automatic:false)&&first.Saved(null)==null);
            Assert(SessionLockState.LogonTime() is not {} signedIn||signedIn<=DateTimeOffset.UtcNow&&signedIn==SessionLockState.LogonTime());
            Assert(second.Resume(saved,now.AddMinutes(31),logon,automatic:false)&&second.Due==now.AddMinutes(32)&&actions.Count==1);
            second.Cancel();Assert(!second.Resume(saved,now.AddHours(2),logon,automatic:false)&&!second.Resume(null,now,logon,automatic:false)&&!second.Resume(saved! with{Action="Explode"},now,logon,automatic:false));
        });
    }

    private static void Assert(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Unexpected Start power behavior.");
    }
}
