using System;
using System.Collections.Generic;

namespace MayBi;

internal sealed partial class MayBiTools
{
    private sealed record TimerActivityActions(Action Toggle,Action Cancel);
    private readonly Dictionary<Guid,TimerActivityActions> namedTimerActions=new();

    internal void RefreshNamedTimerActivities(DateTimeOffset now)
    {
        if(IsDisposed || App.Session.NamedTimers.Count==0&&namedTimerActions.Count==0)return;
        bool changed=false;
        var live=new HashSet<Guid>();
        foreach(var timer in App.Session.NamedTimers)
        {
            if(timer.Clock.Remaining(now)<=0)continue;
            Guid id=timer.Id;
            live.Add(id);
            if(!namedTimerActions.TryGetValue(id,out var actions))
            {
                actions=new(()=>App.ToggleNamedTimer(id),()=>App.CancelNamedTimer(id));
                namedTimerActions.Add(id,actions);
            }
            string time=(timer.Clock.Running?"":"Ⅱ ")+timer.Clock.Display(now);
            changed|=ActivityRegistry.Publish(NamedTimerSchedule.ActivityId(id),timer.Caption,"timer",time,timer.Caption,
                App.OpenNamedTimers,actions.Cancel,timer.Clock.Progress(now),new(timer.Clock.Deadline,timer.Clock.Running,actions.Toggle));
        }
        if(live.Count<namedTimerActions.Count)
        {
            var stale=new List<Guid>();
            foreach(Guid id in namedTimerActions.Keys)if(!live.Contains(id))stale.Add(id);
            foreach(Guid id in stale){namedTimerActions.Remove(id);changed|=ActivityRegistry.Remove(NamedTimerSchedule.ActivityId(id));}
        }
        if(changed)ActivityRegistry.SelectNextTimer(App.Settings);
        // The visible-row preference lives in the session rather than changing other activity categories.
        int rows=App.Session.NamedTimerVisibleRows;
        changed|=observedTimerRows!=rows;
        observedTimerRows=rows;
        if(changed)RaiseChanged();
    }

    private int observedTimerRows=3;
}
