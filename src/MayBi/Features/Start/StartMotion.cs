using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace MayBi;

internal static class StartMotion
{
    internal static void Pace(Timeline animation)=>Timeline.SetDesiredFrameRate(animation,Math.Clamp(Motion.ActionFrameLimit,30,240));
    internal static void To(Animatable target,DependencyProperty property,double value,int milliseconds)
    {
        double current=(double)target.GetValue(property);target.BeginAnimation(property,null);target.SetValue(property,value);
        if(!Motion.Enabled||Math.Abs(current-value)<.001)return;
        var animation=new DoubleAnimation(current,value,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};Pace(animation);animation.Freeze();target.BeginAnimation(property,animation);
    }
}
