using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed class NamedTimerState
{
    public Guid Id {get;set;}
    public string Name {get;set;}="";
    public Countdown Clock {get;set;}=new();
    public bool PlaySound {get;set;}=true;
    internal string Caption=>Name.Length==0?Localization.Text("Timer"):Name;
}

public sealed partial class SessionState
{
    public List<NamedTimerState> NamedTimers {get;set;}=[];
    public int NamedTimerVisibleRows {get;set;}=3;
}

internal readonly record struct TimerCompletion(Guid Id,string Name,DateTimeOffset Deadline,bool PlaySound,double Seconds=0);

internal static class NamedTimerSchedule
{
    internal const int Limit=12,NameLimit=80;
    internal const string ActivityPrefix="named-timer:";
    internal static string ActivityId(Guid id)=>ActivityPrefix+id.ToString("N");
    internal static bool IsTimer(string activityId)=>activityId.StartsWith(ActivityPrefix,StringComparison.Ordinal);

    internal static void Normalize(SessionState state)
    {
        // The independent legacy Timer and Focus fields remain the source of truth for old commands.
        state.NamedTimers??=[];
        state.NamedTimerVisibleRows=Math.Clamp(state.NamedTimerVisibleRows,1,3);
        var used=new HashSet<Guid>();
        state.NamedTimers.RemoveAll(timer=>timer==null||timer.Clock==null||!double.IsFinite(timer.Clock.DurationSeconds)||
            timer.Clock.DurationSeconds<=0||timer.Clock.DurationSeconds>86400||!double.IsFinite(timer.Clock.RemainingSeconds)||
            !timer.Clock.Running&&timer.Clock.RemainingSeconds<=0);
        foreach(var timer in state.NamedTimers)
        {
            if(timer.Id==Guid.Empty||!used.Add(timer.Id))
            {
                do{timer.Id=Guid.NewGuid();}while(!used.Add(timer.Id));
            }
            string name=new string((timer.Name??"").Where(character=>!char.IsControl(character)).Take(NameLimit).ToArray());
            timer.Name=name.Trim();
        }
    }

    internal static bool TryStart(SessionState state,string? name,double seconds,DateTimeOffset now,bool playSound,out Guid id)
    {
        id=Guid.Empty;
        name=(name??"").Trim();
        if(!double.IsFinite(seconds)||seconds<1||seconds>86400||state.NamedTimers.Count>=Limit||name.Length>NameLimit||name.Any(char.IsControl))return false;
        var clock=new Countdown();
        try{clock.Start(seconds,now);}catch(ArgumentOutOfRangeException){return false;}
        id=Guid.NewGuid();
        state.NamedTimers.Add(new(){Id=id,Name=name,Clock=clock,PlaySound=playSound});
        return true;
    }

    internal static bool TryToggle(SessionState state,Guid id,DateTimeOffset now)
    {
        var clock=state.NamedTimers.Find(timer=>timer.Id==id)?.Clock;
        if(clock==null||clock.Remaining(now)<=0)return false;
        if(clock.Running)clock.Pause(now);else clock.Resume(now);
        return true;
    }

    internal static bool TryCancel(SessionState state,Guid id,DateTimeOffset now)
        =>state.NamedTimers.RemoveAll(timer=>timer.Id==id&&timer.Clock.Remaining(now)>0)>0;

    internal static IOrderedEnumerable<NamedTimerState> Ordered(SessionState state,DateTimeOffset now)
        =>state.NamedTimers.OrderBy(timer=>timer.Clock.Deadline??DateTimeOffset.MaxValue).ThenBy(timer=>timer.Clock.Remaining(now));

    internal static TimerCompletion[] Complete(SessionState state,DateTimeOffset now)
    {
        if(!state.Timer.Running&&state.NamedTimers.Count==0)return [];
        var due=new List<TimerCompletion>();
        if(state.Timer.Deadline is {} legacyDeadline&&state.Timer.Complete(now))
            due.Add(new(Guid.Empty,"",legacyDeadline,true,state.Timer.DurationSeconds));
        state.NamedTimers.RemoveAll(timer=>
        {
            if(timer.Clock.Deadline is not {} deadline||!timer.Clock.Complete(now))return false;
            due.Add(new(timer.Id,timer.Name,deadline,timer.PlaySound,timer.Clock.DurationSeconds));
            return true;
        });
        return due.Count==0?[]:due.OrderBy(timer=>timer.Deadline).ToArray();
    }
}

public sealed partial class App
{
    internal bool TryStartNamedTimer(string? name,double seconds,bool playSound=true)
    {
        Dispatcher.VerifyAccess();
        if(!NamedTimerSchedule.TryStart(Session,name,seconds,DateTimeOffset.UtcNow,playSound,out _))return false;
        SaveSession();
        SparkTimerEvent(PetCue.TimerStart);
        return true;
    }

    internal void ToggleNamedTimer(Guid id)
    {
        if(NamedTimerSchedule.TryToggle(Session,id,DateTimeOffset.UtcNow)){SaveSession();SparkTimerEvent(Session.NamedTimers.Find(timer=>timer.Id==id)?.Clock.Running==true?PetCue.TimerResume:PetCue.TimerPause);}
        else CheckCountdowns();
    }

    internal void CancelNamedTimer(Guid id)
    {
        if(NamedTimerSchedule.TryCancel(Session,id,DateTimeOffset.UtcNow)){SaveSession();SparkTimerEvent(PetCue.TimerCancel);}
        else CheckCountdowns();
    }

    internal void ToggleNamedTimerSound(Guid id)
    {
        var timer=Session.NamedTimers.Find(entry=>entry.Id==id);
        if(timer==null)return;
        timer.PlaySound=!timer.PlaySound;
        SaveSession();
    }

    internal void OpenNamedTimers()=>overlay?.OpenFeaturePage("timer");

    private bool CompleteTimers(DateTimeOffset now)
    {
        var completed=NamedTimerSchedule.Complete(Session,now);
        if(completed.Length==0)return false;
        SparkTimerEvent(PetCue.TimerFinished);
        bool playSound=false;
        foreach(var timer in completed)
        {
            Tools?.RecordLocalActivity("timer-finished");
            if(TimerUnlockReminders.TryDefer(Session,timer,timerLockedSince,Settings.NotifyTimer))continue;
            string length=Localization.Format("Timer for {0}",ProgressText.TimeWords(timer.Seconds));
            PostNotice(new("timer",Localization.Text("Time's up"),timer.Name.Length==0?length:timer.Name,Reason:"timer:"+timer.Name));
            playSound|=timer.PlaySound;
        }
        if(playSound&&Settings.NotifyTimer&&!NotificationPolicy.Quiet(Settings,now))CountdownAudio.Play(Settings);
        return true;
    }
}
