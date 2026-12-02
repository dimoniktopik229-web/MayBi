using System;

namespace MayBi;

internal static class IslandCountdownPolicy
{
    internal static Countdown? Select(Countdown focus,bool focusEnabled,Countdown timer,bool timerEnabled,DateTimeOffset now)
    {
        bool hasFocus=focusEnabled && focus.Remaining(now)>0,hasTimer=timerEnabled && timer.Remaining(now)>0;
        // A running timer should not disappear behind a paused focus session.
        // Keep the established focus-first order when both share a running state.
        if(hasFocus && focus.Running)return focus;
        if(hasTimer && timer.Running)return timer;
        return hasFocus?focus:hasTimer?timer:null;
    }

    internal static string Name(Countdown clock,bool focus)=>Localization.Text(focus?(clock.Phase=="break"?"Break":"Focus"):"Timer");

    // The capsule is narrow; a leading pause mark preserves room for the time.
    internal static string ClosedSummary(Countdown clock,bool focus,DateTimeOffset now)
        =>(clock.Running?"":"Ⅱ ")+Name(clock,focus)+"  "+clock.Display(now);

    internal static string PreviewLabel(Countdown clock,bool focus,DateTimeOffset now)
        =>Name(clock,focus)+(clock.Remaining(now)>0 && !clock.Running?Localization.Text(" · paused"):"");
}
