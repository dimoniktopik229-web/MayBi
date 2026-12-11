using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class StartPowerLogicTests
{
    internal static void Run(Action<string,Action> test)
    {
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
    }

    private static void Assert(bool condition)
    {
        if(!condition)throw new InvalidOperationException("Unexpected Start power behavior.");
    }
}
