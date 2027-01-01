using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media.Animation;

namespace MayBi;

internal static class VisibilityTransition
{
    private static readonly CubicEase Ease=CreateEase();
    private static CubicEase CreateEase(){var ease=new CubicEase{EasingMode=EasingMode.EaseOut};ease.Freeze();return ease;}
    internal static double Duration(Settings settings)=>Math.Max(0,settings.AnimationMs);
    private sealed class State {internal int Generation;internal bool Active;internal double Destination,Duration;internal AnimationClock? Clock;}
    private static readonly ConditionalWeakTable<Animatable,Dictionary<DependencyProperty,State>> states=new();
    private static State GetState(Animatable target,DependencyProperty property)
    {var properties=states.GetOrCreateValue(target);if(!properties.TryGetValue(property,out var state))properties[property]=state=new();return state;}
    // A remembered destination alone is not evidence that the surface reached it.
    // A cancellation intentionally freezes the current frame, so the next
    // decision must be allowed to continue toward the same destination.
    internal static bool CanKeepDestination(double current,double destination,bool moving,bool motionEnabled)=>
        moving?motionEnabled:Math.Abs(current-destination)<.001;
    internal static bool IsActive(Animatable target,DependencyProperty property)=>
        states.TryGetValue(target,out var properties)&&properties.TryGetValue(property,out var state)&&state.Active;
    internal static void Cancel(Animatable target,DependencyProperty property)
    {
        var state=GetState(target,property);state.Generation++;state.Active=false;
        double current=(double)target.GetValue(property);target.SetValue(property,current);target.BeginAnimation(property,null);state.Clock?.Controller?.Remove();state.Clock=null;
    }
    // Sampling the effective value before replacing its clock makes rapid
    // foreground/hover reversals continuous instead of restarting from an end.
    internal static bool Go(Animatable target,DependencyProperty property,double destination,Settings settings,Action? completed=null)
    {
        var state=GetState(target,property);double duration=Duration(settings);
        if(state.Active&&state.Destination==destination&&state.Duration==duration&&Motion.Enabled)return true;
        double from=(double)target.GetValue(property);target.SetValue(property,from);target.BeginAnimation(property,null);state.Clock?.Controller?.Remove();state.Clock=null;
        int generation=++state.Generation;state.Destination=destination;state.Duration=duration;state.Active=false;
        if(!Motion.Enabled||duration<=0||Math.Abs(from-destination)<.001){target.SetValue(property,destination);completed?.Invoke();return false;}
        state.Active=true;
        var animation=new DoubleAnimation(from,destination,TimeSpan.FromMilliseconds(duration)){EasingFunction=Ease,FillBehavior=FillBehavior.HoldEnd};
        Timeline.SetDesiredFrameRate(animation,Math.Clamp(Motion.ActionFrameLimit,15,360));
        var clock=(AnimationClock)animation.CreateClock(true);state.Clock=clock;
        clock.Completed+=(_,_)=>
        {
            if(state.Generation!=generation)return;state.Active=false;
            target.SetValue(property,destination);target.BeginAnimation(property,null);state.Clock=null;completed?.Invoke();
        };
        target.ApplyAnimationClock(property,clock);return true;
    }
    internal static void DiagnosticProgress(Animatable target,DependencyProperty property,double progress)
    {var state=GetState(target,property);state.Clock?.Controller?.SeekAlignedToLastTick(TimeSpan.FromMilliseconds(state.Duration*Math.Clamp(progress,0,1)),TimeSeekOrigin.BeginTime);}
    internal static int? DiagnosticFrameRate(Animatable target,DependencyProperty property)
    {var clock=GetState(target,property).Clock;return clock==null?null:Timeline.GetDesiredFrameRate(clock.Timeline);}
}
