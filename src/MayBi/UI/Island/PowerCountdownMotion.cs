using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;
internal enum PowerCountdownMood { Calm,Worried,Panic,Burst }
internal static class PowerCountdownState
{
    internal static PowerCountdownMood Mood(double seconds)=>seconds<=5?PowerCountdownMood.Burst:seconds<=10?PowerCountdownMood.Panic:seconds<=30?PowerCountdownMood.Worried:PowerCountdownMood.Calm;
}
internal sealed partial class PowerCountdownDrop
{
    private DateTimeOffset? lastDue;
    private long lastSessionId;
    private PowerCountdownMood? lastMood;
    private bool burstPlayed;
    internal PowerCountdownMood? DisplayedMood=>lastMood;
    internal int BurstCount {get;private set;}
    private void AnimateMood(PowerCountdownMood mood)
    {
        lastMood=mood;
        if(mood==PowerCountdownMood.Burst&&!burstPlayed){burstPlayed=true;BurstCount++;}
    }
    private void StopFace(){scale.BeginAnimation(ScaleTransform.ScaleYProperty,null);time.BeginAnimation(OpacityProperty,null);}
}

internal static class PowerCountdownAnimation
{
    internal static Geometry Shape(double progress,TimerAppearance mode)
    {
        double p=Math.Clamp(progress,0,1),width=mode switch{TimerAppearance.Liquid=>32+64*p,TimerAppearance.Spring=>48+48*p,_=>96};
        double height=32*(mode==TimerAppearance.Quiet?1:1+.08*Math.Sin(p*Math.PI));
        if(mode==TimerAppearance.Spring&&progress>1)height=32*(1-.8*(Math.Min(1.2,progress)-1));
        if(mode!=TimerAppearance.Liquid){var oval=new RectangleGeometry(new Rect((96-width)/2,(38-height)/2,width,height),height/2,height/2);oval.Freeze();return oval;}
        double l=(96-width)/2,r=96-l,wave=3*Math.Sin(p*Math.PI),top=3-wave,bottom=35+wave;
        var shape=new StreamGeometry();using(var c=shape.Open())
        {
            c.BeginFigure(new(l+16,top),true,true);
            c.BezierTo(new(l+16+(width-32)/3,top+wave*2),new(r-16-(width-32)/3,top+wave*.3),new(r-16,top),true,false);
            c.BezierTo(new(r-7,top),new(r,10),new(r,19),true,false);
            c.BezierTo(new(r,28),new(r-7,bottom),new(r-16,bottom),true,false);
            c.BezierTo(new(r-16-(width-32)/3,bottom-wave*2),new(l+16+(width-32)/3,bottom),new(l+16,bottom),true,false);
            c.BezierTo(new(l+7,bottom),new(l,28),new(l,19),true,false);
            c.BezierTo(new(l,10),new(l+7,top),new(l+16,top),true,false);
        }
        shape.Freeze();return shape;
    }
    internal static DoubleAnimationBase Reveal(double from,double to,int milliseconds,TimerAppearance mode)
    {
        DoubleAnimationBase animation;
        if(mode==TimerAppearance.Spring&&to==1)
        {
            var spring=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(650),FillBehavior=FillBehavior.Stop};
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(1.18,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(300)),new CubicEase{EasingMode=EasingMode.EaseOut}));
            spring.KeyFrames.Add(new EasingDoubleKeyFrame(.9,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(450))));spring.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(650))));animation=spring;
        }
        else animation=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(milliseconds)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        StartMotion.Pace(animation);return animation;
    }

    internal static double DodgeOffset(double p)
    {
        p=Math.Clamp(p,0,1);if(p<=.5)return -3*(1-Math.Pow(1-p*2,3));
        double q=(p-.5)*2,e=q<.5?4*q*q*q:1-Math.Pow(-2*q+2,3)/2;
        return -3*(1-e);
    }

    internal static void Dodge(TranslateTransform target)
    {
        target.BeginAnimation(TranslateTransform.YProperty,null);target.Y=0;if(!Motion.Enabled)return;
        var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromMilliseconds(2600),FillBehavior=FillBehavior.Stop};
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(-3,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1300)),new CubicEase{EasingMode=EasingMode.EaseOut}));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2600)),new CubicEase{EasingMode=EasingMode.EaseInOut}));StartMotion.Pace(animation);target.BeginAnimation(TranslateTransform.YProperty,animation);
    }
}
