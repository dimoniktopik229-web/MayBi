using System;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class NamedTimerTests
{
    internal static void Run(Action<string,Action> test)
    {
        var now=new DateTimeOffset(2026,11,29,12,0,0,TimeSpan.Zero);
        static void Assert(bool value){if(!value)throw new InvalidOperationException("Named timer invariant failed.");}

        test("Named timer session opens legacy timer and focus deadlines losslessly",()=>
        {
            var session=JsonSerializer.Deserialize<SessionState>("""
                {"Timer":{"Deadline":"2026-11-29T12:02:00+00:00","RemainingSeconds":120,"DurationSeconds":120},
                 "Focus":{"RemainingSeconds":88,"DurationSeconds":150,"Phase":"work"}}
                """)!;
            NamedTimerSchedule.Normalize(session);
            Assert(session.NamedTimers.Count==0 && session.Timer.Remaining(now)==120 && session.Timer.Running);
            Assert(!session.Focus.Running && session.Focus.Remaining(now)==88 && session.Focus.Phase=="work");
        });
        test("Named timers retain independent deadlines, pause, sound choice and ID after persistence",()=>
        {
            var session=new SessionState();session.Timer.Start(20,now);
            Assert(NamedTimerSchedule.TryStart(session,"Oven",120,now,true,out Guid oven));
            Assert(NamedTimerSchedule.TryStart(session," Call ",60,now,false,out Guid call));
            Assert(oven!=call && oven!=Guid.Empty && call!=Guid.Empty);
            Assert(NamedTimerSchedule.Ordered(session,now).First().Id==call);
            Assert(NamedTimerSchedule.TryToggle(session,call,now.AddSeconds(3)));
            var restored=JsonSerializer.Deserialize<SessionState>(JsonSerializer.Serialize(session))!;
            NamedTimerSchedule.Normalize(restored);
            var selected=restored.NamedTimers.Single(x=>x.Id==call);
            Assert(selected.Name=="Call"&&!selected.PlaySound&&!selected.Clock.Running&&selected.Clock.Remaining(now.AddHours(1))==57);
            Assert(restored.Timer.Running&&restored.NamedTimers.Single(x=>x.Id==oven).Clock.Deadline==now.AddSeconds(120));
            Assert(NamedTimerSchedule.TryToggle(restored,call,now.AddSeconds(40))&&selected.Clock.Deadline==now.AddSeconds(97));
            Assert(NamedTimerSchedule.TryCancel(restored,oven,now.AddSeconds(98))&&restored.NamedTimers.Single().Id==call);
        });
        test("Named timer scheduler consumes each due timer once in deadline order with its original deadline",()=>
        {
            var session=new SessionState();session.Timer.Start(15,now);
            Assert(NamedTimerSchedule.TryStart(session,"Oven",20,now,true,out var oven));
            Assert(NamedTimerSchedule.TryStart(session,"Call",10,now,false,out var call));
            Assert(!NamedTimerSchedule.TryToggle(session,call,now.AddSeconds(11))&&!NamedTimerSchedule.TryCancel(session,call,now.AddSeconds(11)));
            var due=NamedTimerSchedule.Complete(session,now.AddMinutes(1));
            Assert(due.Select(x=>x.Id).SequenceEqual(new[]{call,Guid.Empty,oven}));
            Assert(due[0].Deadline==now.AddSeconds(10)&&!due[0].PlaySound&&due[1].Name==""&&due[2].PlaySound);
            Assert(!session.Timer.Running&&session.NamedTimers.Count==0&&NamedTimerSchedule.Complete(session,now.AddMinutes(2)).Length==0);
        });
        test("Starting a named timer rejects invalid input and full collections without resetting live timers",()=>
        {
            var session=new SessionState();session.Timer.Start(42,now);
            foreach(double duration in new[]{double.NaN,0,86401})Assert(!NamedTimerSchedule.TryStart(session,"test",duration,now,true,out _));
            Assert(!NamedTimerSchedule.TryStart(session,"title\nline",60,now,true,out _));
            for(int i=0;i<NamedTimerSchedule.Limit;i++)Assert(NamedTimerSchedule.TryStart(session,null,60,now,true,out _));
            Assert(!NamedTimerSchedule.TryStart(session,"Overflow",60,now,true,out _)&&session.Timer.Remaining(now)==42);
        });
        test("Named timer carousel shows the earliest deadline while preserving explicit browsing",()=>
        {
            var registry=new MayBiActivityRegistry();var settings=new Settings();
            string early=NamedTimerSchedule.ActivityId(Guid.NewGuid()),late=NamedTimerSchedule.ActivityId(Guid.NewGuid());
            Action command=()=>{};
            registry.Publish("power-countdown","Power","timer","00:40","",command,null,null);
            registry.Publish(late,"Oven","timer","00:40","Oven",command,command,0,new(now.AddSeconds(40),true,command));
            registry.Publish(early,"Call","timer","00:20","Call",command,command,0,new(now.AddSeconds(20),true,command));
            Assert(registry.SelectNextTimer(settings)&&registry.Front(settings)?.Id==early);
            Assert(registry.Ordered(settings).Select(x=>x.Id).SequenceEqual(new[]{early,late,"power-countdown"}));
            registry.Cycle(settings,1);
            Assert(registry.Front(settings)?.Id==late&&!registry.SelectNextTimer(settings));
            registry.Remove(late);
            Assert(registry.SelectNextTimer(settings)&&registry.Front(settings)?.Id==early);
        });
        test("Named timer reminders defer only observed locked deadlines and retain them after a failed write",()=>
        {
            var session=new SessionState();
            var early=new TimerCompletion(Guid.NewGuid(),"Earlier",now.AddSeconds(-1),true);
            var late=new TimerCompletion(Guid.NewGuid(),"Call",now.AddSeconds(60),false);
            Assert(!TimerUnlockReminders.TryDefer(session,early,now,true));
            Assert(!TimerUnlockReminders.TryDefer(session,late,null,true));
            Assert(!TimerUnlockReminders.TryDefer(session,late,now,false));
            Assert(TimerUnlockReminders.TryDefer(session,late,now,true));
            var resumed=JsonSerializer.Deserialize<SessionState>(JsonSerializer.Serialize(session))!;
            TimerUnlockReminders.Normalize(resumed);
            Assert(TimerUnlockReminders.TryTake(resumed,()=>false).Length==0&&resumed.DeferredTimerReminders.Count==1);
            var reminder=TimerUnlockReminders.TryTake(resumed,()=>resumed.DeferredTimerReminders.Count==0);
            Assert(reminder.Length==1&&reminder[0].Name=="Call"&&reminder[0].Deadline==late.Deadline&&!reminder[0].PlaySound);
            Assert(TimerUnlockReminders.TryTake(resumed,()=>true).Length==0);
        });
        test("Reminders whose queue could not be saved are tried again while Windows stays unlocked and come once",()=>
        {
            SessionState Queue(){var waiting=new SessionState();TimerUnlockReminders.TryDefer(waiting,new(Guid.NewGuid(),"Call",now.AddSeconds(60),false),now,true);return waiting;}
            // One heartbeat a second; the write works from the given attempt on.
            (int Delivered,int Writes) Beat(TimerReminderDelivery delivery,SessionState session,int from,int seconds,int works,Func<int,bool>? locked=null)
            {
                int delivered=0,writes=0;
                for(int second=from;second<from+seconds;second++)
                    delivered+=delivery.Take(session,now.AddSeconds(second),()=>locked?.Invoke(second)==true,()=>++writes>=works).Length;
                return (delivered,writes);
            }
            Assert(Beat(new(),Queue(),0,3600,2)==(1,2));                                  // one failure, no new unlock
            var stuck=Queue();var delivery=new TimerReminderDelivery();
            Assert(Beat(delivery,stuck,0,7200,int.MaxValue)==(0,1+TimerReminderDelivery.Delays.Length)&&stuck.DeferredTimerReminders.Count==1);
            delivery.Restart();Assert(Beat(delivery,stuck,7200,60,1)==(1,1));             // the next unlock starts over
            var paused=Queue();
            Assert(Beat(new(),paused,0,600,2,second=>second>0)==(0,1)&&paused.DeferredTimerReminders.Count==1);   // locked again before the second try
            // The file still holds the queue when MayBi starts again.
            var restarted=JsonSerializer.Deserialize<SessionState>(JsonSerializer.Serialize(paused))!;TimerUnlockReminders.Normalize(restarted);
            Assert(Beat(new(),restarted,700,60,1)==(1,1));
        });
        test("Named timer reminders group simultaneous completions with their original times",()=>
        {
            var session=new SessionState();
            var first=new TimerCompletion(Guid.NewGuid(),"Call",now.AddSeconds(10),true);
            var next=new TimerCompletion(Guid.NewGuid(),"Oven",now.AddSeconds(20),true);
            TimerUnlockReminders.TryDefer(session,next,now,true);
            TimerUnlockReminders.TryDefer(session,first,now,true);
            TimerUnlockReminders.TryDefer(session,first,now,true);
            var reminders=TimerUnlockReminders.TryTake(session,()=>true);
            Assert(reminders.Length==2&&reminders[0].Deadline==first.Deadline&&reminders[1].Deadline==next.Deadline);
            string summary=TimerUnlockReminders.Detail(reminders,now.AddSeconds(82));
            Assert(summary.Contains("Call",StringComparison.Ordinal)&&summary.Contains("Oven",StringComparison.Ordinal)&&summary.Contains("01:12",StringComparison.Ordinal)&&summary.Contains("01:02",StringComparison.Ordinal));
        });
    }
}
