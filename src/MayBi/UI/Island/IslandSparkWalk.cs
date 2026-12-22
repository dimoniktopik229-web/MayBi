using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class OverlayWindow
{
    // Idle clock/date ink crossfades out for the short stage; active content
    // is excluded by the gate. Every captured opacity is restored on interruption.
    // This layer is decorative: the original buttons retain their native input
    // behavior, and no settings, timers or media state are changed by a walk.
    private readonly Canvas sparkWalkLayer=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed,ClipToBounds=true};
    private readonly AssistantOrb sparkWalker=new(){Character="Spark",Presentation=PetPresentation.FullCharacter,TrackPointerLocally=false,IsHitTestVisible=false,PreviewMode=true};
    private readonly Ellipse sparkWalkLight=new(){Width=66,Height=34,IsHitTestVisible=false,Fill=new RadialGradientBrush(Color.FromArgb(90,135,149,168),Colors.Transparent)};
    private readonly DispatcherTimer sparkWalkTimer=new(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(16)};
    private long sparkWalkStarted;
    private bool sparkWalkActive;
    private double sparkWalkOrigin,sparkWalkDestination,sparkWalkY,sparkWalkSize,sparkWalkHeadOpacity,sparkWalkDateOpacity,sparkWalkClockOpacity;
    internal bool IslandSparkWalkActive=>sparkWalkActive;
    internal Rect IslandSparkWalkBounds=>sparkWalkActive?new Rect(Canvas.GetLeft(sparkWalker),Canvas.GetTop(sparkWalker),sparkWalkSize,sparkWalkSize):Rect.Empty;
    private bool SparkWalkEnvironmentSafe=>IsVisible&&!app.WindowsSessionLocked&&!userHidden&&!environmentHidden&&!TuckRequested&&!dockEditing&&!expanded&&!peeking&&!assistantOpen&&!assistantPeeking&&!noticeShowing&&!FeedbackVisible&&IdleContent&&observedPowerTimer?.Due==null&&ActiveCountdown()==null&&!ClosedVoiceActivity&&app.Assistant.State==AssistantState.Idle&&!NativePopupOpen&&compact.Opacity>=.99&&closedAssistant.IsVisible&&(!IsMouseOver||DiagnosticRun);
    private bool CanPlayIslandSparkWalk=>!sparkWalkActive&&!closedAssistant.Asleep&&app.Settings.PetCharacter=="Spark"&&app.Settings.PetSparkIdleMotion&&app.Settings.PetLiveReactions&&app.Settings.PetRareReactions&&app.Settings.PetReactionChance>0&&!app.Settings.ReduceMotion&&!app.Settings.PetEditorReduceMotion&&Motion.Enabled&&SparkWalkEnvironmentSafe&&surface.SurfaceHeight>=32&&ClosedContentWidth>=160;
    private void InitializeIslandSparkWalk()
    {
        sparkWalkLayer.Children.Add(sparkWalkLight);sparkWalkLayer.Children.Add(sparkWalker);visuals.Children.Add(sparkWalkLayer);
        sparkWalkTimer.Tick+=(_,_)=>
        {
            if(!SparkWalkEnvironmentSafe||app.Settings.ReduceMotion||!Motion.Enabled||!DiagnosticRun&&PetIdleInput.Seconds()<2)
            {StopIslandSparkWalk();return;}
            RenderIslandSparkWalk((Environment.TickCount64-sparkWalkStarted)/1000d);
        };
        MouseEnter+=(_,_)=>StopIslandSparkWalk();PreviewMouseDown+=(_,_)=>StopIslandSparkWalk();PreviewKeyDown+=(_,_)=>StopIslandSparkWalk();
        IsVisibleChanged+=(_,_)=>{if(!IsVisible)StopIslandSparkWalk();};
        app.Updated+=CheckIslandSparkWalk;app.SettingsChanged+=StopIslandSparkWalk;
        Closed+=(_,_)=>{StopIslandSparkWalk();app.Updated-=CheckIslandSparkWalk;app.SettingsChanged-=StopIslandSparkWalk;};
    }
    private void CheckIslandSparkWalk(){if(sparkWalkActive&&!SparkWalkEnvironmentSafe)StopIslandSparkWalk();}
    private bool TryPlayIslandSparkWalk()
    {
        if(!CanPlayIslandSparkWalk)return false;
        sparkWalkLayer.Width=ClosedContentWidth;sparkWalkLayer.Height=surface.SurfaceHeight;
        sparkWalkLayer.Visibility=Visibility.Visible;sparkWalkLayer.UpdateLayout();
        sparkWalkSize=Math.Min(46,surface.SurfaceHeight-4);
        sparkWalker.Width=sparkWalker.Height=sparkWalkSize;
        var origin=closedAssistant.TranslatePoint(new Point(closedAssistant.ActualWidth/2,closedAssistant.ActualHeight/2),sparkWalkLayer);
        sparkWalkOrigin=Math.Clamp(origin.X-sparkWalkSize/2,4,sparkWalkLayer.Width-sparkWalkSize-4);
        double left=8,right=sparkWalkLayer.Width-sparkWalkSize-8;
        sparkWalkDestination=Math.Abs(left-sparkWalkOrigin)>Math.Abs(right-sparkWalkOrigin)?left:right;
        if(left>right||Math.Abs(sparkWalkDestination-sparkWalkOrigin)<42){sparkWalkLayer.Visibility=Visibility.Collapsed;return false;}
        sparkWalkY=Math.Max(0,surface.SurfaceHeight-sparkWalkSize-2);
        sparkWalkHeadOpacity=closedAssistant.Opacity;sparkWalkDateOpacity=idleDate.Opacity;sparkWalkClockOpacity=compactClock.Opacity;
        sparkWalker.Character="Spark";sparkWalker.ReduceMotion=false;sparkWalker.ApplyPetSettings();sparkWalker.PlayPetCue(PetCue.IslandWalk);
        sparkWalkStarted=Environment.TickCount64;sparkWalkActive=true;RenderIslandSparkWalk(0);sparkWalkTimer.Start();return true;
    }
    private void RenderIslandSparkWalk(double seconds)
    {
        if(!sparkWalkActive)return;
        if(seconds>=8.2){StopIslandSparkWalk();return;}
        double p=Math.Clamp(seconds/8.2,0,1);
        var (reveal,travel)=IslandSparkWalkMotion.Pose(p);
        double x=sparkWalkOrigin+(sparkWalkDestination-sparkWalkOrigin)*travel;
        // A small landing at the original CRT slot gives the limbs time to
        // unfold before the walk, then reverses the same materialization.
        Canvas.SetLeft(sparkWalker,x);Canvas.SetTop(sparkWalker,Math.Max(0,sparkWalkY-3*Math.Sin(reveal*Math.PI)));
        Canvas.SetLeft(sparkWalkLight,x+(sparkWalkSize-sparkWalkLight.Width)/2);
        Canvas.SetTop(sparkWalkLight,Math.Max(0,surface.SurfaceHeight-sparkWalkLight.Height));
        sparkWalkLight.Opacity=reveal;
        sparkWalker.Opacity=reveal;closedAssistant.Opacity=sparkWalkHeadOpacity*(1-reveal);idleDate.Opacity=sparkWalkDateOpacity*(1-reveal);compactClock.Opacity=sparkWalkClockOpacity*(1-reveal);
        sparkWalker.RenderTransformOrigin=new Point(.5,.48);sparkWalker.RenderTransform=new ScaleTransform(1-.14*(1-reveal),.78+.22*reveal);
        sparkWalker.SeekPetScene(p);
    }
    private void StopIslandSparkWalk()
    {
        sparkWalkTimer.Stop();if(!sparkWalkActive)return;sparkWalkActive=false;
        sparkWalker.StopCountdownGesture();sparkWalkLayer.Visibility=Visibility.Collapsed;sparkWalker.RenderTransform=Transform.Identity;
        closedAssistant.Opacity=sparkWalkHeadOpacity;idleDate.Opacity=sparkWalkDateOpacity;compactClock.Opacity=sparkWalkClockOpacity;
    }
    internal bool DiagnosticIslandSparkWalk(double seconds)
    {
        if(!DiagnosticRun)return false;
        if(!sparkWalkActive&&!TryPlayIslandSparkWalk())return false;
        sparkWalkTimer.Stop();RenderIslandSparkWalk(seconds);return sparkWalkActive;
    }
}

internal static class IslandSparkWalkMotion
{
    internal static (double Reveal,double Travel) Pose(double progress)
    {
        static double Ease(double t)
        {
            t=Math.Clamp(t,0,1);
            return t*t*(3-2*t);
        }
        double p=Math.Clamp(progress,0,1);
        double reveal=Ease(p/.13)*(1-Ease((p-.87)/.13));
        double travel=p<.16?0:p<.48?Ease((p-.16)/.32):p<.59?1:1-Ease((p-.59)/.28);
        return (reveal,travel);
    }
}
