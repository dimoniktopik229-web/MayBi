using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed record TimerReminderState(Guid TimerId,string Name,DateTimeOffset Deadline,bool PlaySound);

public sealed partial class SessionState
{
    public bool DeferTimerRemindersWhileLocked {get;set;}=true;
    public List<TimerReminderState> DeferredTimerReminders {get;set;}=[];
}

internal static class TimerUnlockReminders
{
    internal static void Normalize(SessionState session)
    {
        session.DeferredTimerReminders=(session.DeferredTimerReminders??[]).Where(reminder=>reminder!=null&&reminder.Name!=null)
            .DistinctBy(reminder=>(reminder.TimerId,reminder.Deadline)).OrderBy(reminder=>reminder.Deadline).ToList();
    }

    internal static bool TryDefer(SessionState session,TimerCompletion completion,DateTimeOffset? lockedSince,bool notificationsEnabled)
    {
        if(!session.DeferTimerRemindersWhileLocked||!notificationsEnabled||lockedSince is not {} start||completion.Deadline<start)return false;
        if(!session.DeferredTimerReminders.Any(reminder=>reminder.TimerId==completion.Id&&reminder.Deadline==completion.Deadline))
            session.DeferredTimerReminders.Add(new(completion.Id,completion.Name,completion.Deadline,completion.PlaySound));
        return true;
    }

    internal static TimerReminderState[] TryTake(SessionState session,Func<bool> persist)
    {
        var pending=session.DeferredTimerReminders;
        if(pending.Count==0)return [];
        // The durable consume happens before delivery. A failed write keeps the entire batch queued.
        session.DeferredTimerReminders=[];
        if(!persist()){session.DeferredTimerReminders=pending;return [];}
        return pending.OrderBy(reminder=>reminder.Deadline).ToArray();
    }

    internal static string Detail(IEnumerable<TimerReminderState> reminders,DateTimeOffset unlockedAt)
        =>string.Join("\n",reminders.Select(reminder=>Localization.Format("{0} · due at {1:g} · elapsed {2}",
            reminder.Name.Length==0?Localization.Text("Timer"):reminder.Name,reminder.Deadline.ToLocalTime(),
            Countdown.FormatSeconds(Math.Max(0,Math.Floor((unlockedAt-reminder.Deadline).TotalSeconds))))));
}

// Takes the queue once Windows is unlocked. A failed write is tried again a few times, further and further apart, until the next lock.
internal sealed class TimerReminderDelivery
{
    internal static readonly TimeSpan[] Delays=[TimeSpan.FromSeconds(5),TimeSpan.FromSeconds(30),TimeSpan.FromMinutes(2),TimeSpan.FromMinutes(10)];
    private int failures;
    private DateTimeOffset next;
    internal void Restart(){failures=0;next=default;}
    internal TimerReminderState[] Take(SessionState session,DateTimeOffset now,Func<bool> locked,Func<bool> persist)
    {
        if(session.DeferredTimerReminders.Count==0||now<next||locked())return [];
        var taken=TimerUnlockReminders.TryTake(session,persist);
        if(taken.Length>0)Restart();else next=failures<Delays.Length?now+Delays[failures++]:DateTimeOffset.MaxValue;
        return taken;
    }
}

public sealed partial class App
{
    private DateTimeOffset? timerLockedSince;
    private readonly TimerReminderDelivery reminderDelivery=new();

    private void ObserveTimerSessionTransition(bool locked,DateTimeOffset observedAt)
    {
        reminderDelivery.Restart();
        if(locked){timerLockedSince??=observedAt;return;}

        // A suspended heartbeat has not yet consumed deadlines reached before unlock.
        // Finish that interval before clearing the lock so none of those timers fire twice.
        bool completed=CompleteTimers(observedAt);
        timerLockedSince=null;
        if(Session.DeferredTimerReminders.Count==0)
        {
            if(completed)SaveSession();
            return;
        }

        DeliverTimerReminders(observedAt,()=>false,()=>PersistSessionData());
        Tools?.RefreshNamedTimerActivities(observedAt);
        PublishUpdate(RuntimeChange.Countdown);
    }

    // The heartbeat's part: what is still queued after a failed write or a restart of MayBi. The failed save has been told about once.
    private void RetryTimerReminders(DateTimeOffset now)
        =>DeliverTimerReminders(now,()=>WindowsSessionLocked||SessionLockState.Read()==true,()=>PersistSessionData(again:true));

    private void DeliverTimerReminders(DateTimeOffset observedAt,Func<bool> locked,Func<bool> persist)
    {
        var reminders=reminderDelivery.Take(Session,observedAt,locked,persist);
        if(reminders.Length==0||!Session.DeferTimerRemindersWhileLocked||!Settings.NotifyTimer)return;
        string title=Localization.Text(reminders.Length==1?"A timer finished while Windows was locked":"Timers finished while Windows was locked");
        PostNotice(new("timer",title,TimerUnlockReminders.Detail(reminders,observedAt)));
        if(reminders.Any(reminder=>reminder.PlaySound)&&!NotificationPolicy.Quiet(Settings,observedAt))CountdownAudio.Play(Settings);
    }
}
