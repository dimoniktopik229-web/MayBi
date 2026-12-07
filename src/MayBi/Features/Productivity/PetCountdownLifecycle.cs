using System;

namespace MayBi;

public sealed partial class App
{
    private void SparkTimerEvent(PetCue cue)
    {
        if(Settings.PetCharacter=="Spark")PetEvent(cue);
    }

    // Call only from actual runtime commands. Preview Countdown objects remain
    // independent and never publish into the live island.
    internal void ChangePetCountdown(Countdown clock,Action change)
    {
        var now=DateTimeOffset.UtcNow;
        bool running=clock.Running,active=clock.Remaining(now)>0;
        var run=clock.RunId;
        change();
        PetCue? cue=clock.DurationSeconds<=0&&active?PetCue.TimerCancel:
            clock.Running&&(!active||clock.RunId!=run)?PetCue.TimerStart:
            running&&!clock.Running&&clock.Remaining(now)>0?PetCue.TimerPause:
            !running&&clock.Running&&active?PetCue.TimerResume:null;
        if(cue is {} selected)SparkTimerEvent(selected);
    }
}
