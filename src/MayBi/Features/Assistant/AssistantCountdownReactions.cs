using System;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class AssistantOrb
{
    private readonly TranslateTransform countdownShift=new();
    private long petGestureUntil;
    internal bool CanPlayAmbientCue=>CanPlayCountdownScene&&Environment.TickCount64>=petGestureUntil;
    private bool countdownGesture;
    private long countdownSession;
    private PowerReactionPack countdownPack;
    private bool countdownHadTimer;
    internal PowerReactionPack CountdownPack=>countdownPack;
    private PowerCountdownMood? EffectiveCountdownMood=>state==AssistantState.Idle&&!hovered&&!pressed&&countdownMood!=PowerCountdownMood.Calm?countdownMood:null;
    internal bool CanPlayCountdownScene=>IsLoaded&&IsVisible&&state==AssistantState.Idle&&!hovered&&!pressed&&!reduceMotion&&Motion.Enabled;
    private double CountdownEyeHeight=>countdownPack switch
    {
        PowerReactionPack.Sleepy=>countdownMood==PowerCountdownMood.Burst?3:countdownMood==PowerCountdownMood.Panic?20:15,
        PowerReactionPack.Spring=>countdownMood==PowerCountdownMood.Burst?22:countdownMood==PowerCountdownMood.Panic?36:26,
        PowerReactionPack.Ninja=>countdownMood==PowerCountdownMood.Burst?12:17,
        _=>countdownMood==PowerCountdownMood.Worried?23:countdownMood==PowerCountdownMood.Panic?35:30
    };
    internal void ResetCountdownSession(){StopCountdownGesture();countdownSession=0;countdownMood=null;countdownHadTimer=false;countdownSecond=int.MinValue;expression.BeginAnimation(ScaleTransform.ScaleYProperty,null);expression.ScaleY=EyeScale;RefreshIdle();InvalidateVisual();}
    internal void CountdownSession(long id,PowerReactionPack pack)
    {
        if(countdownSession==id)return;StopCountdownGesture();countdownSession=id;countdownPack=pack;countdownMood=PowerCountdownMood.Calm;countdownSecond=int.MinValue;countdownHadTimer=true;TimerAcknowledgement();
    }
    private void TimerAcknowledgement(bool cancellation=false)
    {
        if(!CanPlayCountdownScene)return;
        StartPetScene(cancellation?PetCue.TimerCancel:PetCue.TimerStart,null,null,cancellation?1600:2600);
    }
    internal void StopCountdownGesture()
    {
        petGestureUntil=0;StopPetScene();countdownGesture=false;
        countdownShift.BeginAnimation(TranslateTransform.XProperty,null);countdownShift.X=0;
        expression.BeginAnimation(ScaleTransform.ScaleYProperty,null);expression.ScaleY=EyeScale;
        foreach(var property in new[]{ScaleTransform.ScaleXProperty,ScaleTransform.ScaleYProperty}){squash.BeginAnimation(property,null);squash.SetValue(property,1d);}
        lean.BeginAnimation(RotateTransform.AngleProperty,null);lean.Angle=0;lift.BeginAnimation(TranslateTransform.YProperty,null);lift.Y=0;
        gaze.BeginAnimation(TranslateTransform.XProperty,null);gaze.BeginAnimation(TranslateTransform.YProperty,null);gaze.X=gaze.Y=0;
        leftLid.BeginAnimation(ScaleTransform.ScaleYProperty,null);rightLid.BeginAnimation(ScaleTransform.ScaleYProperty,null);leftLid.ScaleY=rightLid.ScaleY=1;
        requestedX=requestedY=double.NaN;RefreshIdle();
    }
    private void PlayCountdownPhase(PowerCountdownMood mood)
    {
        StartPetScene(null,mood,null,countdownPack==PowerReactionPack.Sleepy?2300:1800);
    }
    internal int CountdownScenes {get;private set;}
    internal void PlayCountdownScene(PetRareScene scene=PetRareScene.TimerFeint)
    {
        if(!CanPlayCountdownScene)return;
        CountdownScenes++;StartPetScene(null,null,scene,scene==PetRareScene.TimerFeint?4600:scene==PetRareScene.BubbleTrick?3800:3400);
    }
}
