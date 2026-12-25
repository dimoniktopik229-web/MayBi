using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace MayBi;

// Approved mockup mk63-spark: a soft shadow on the ground, and one pose flowing into the next.
internal sealed partial class AssistantOrb
{
    private const double SparkPoseMilliseconds=340,SparkShadowReach=1.7;
    private static readonly DependencyProperty SparkPoseProgressProperty=DependencyProperty.Register(
        "SparkPoseProgress",typeof(double),typeof(AssistantOrb),new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsRender));
    private static readonly Brush sparkBodyShadow=SparkShadow(.50),sparkFootShadow=SparkShadow(.55);
    private SparkPose sparkGoal,sparkFrom,sparkDrawn;
    private bool sparkPoseKnown,sparkPoseBlending,sparkPoseWaiting;
    // Lets the diagnostics draw an exact moment between two poses.
    internal double? SparkPoseProgressForDiagnostics {get;set;}
    internal bool SparkPoseChanging=>sparkPoseBlending;

    private struct SparkPose
    {
        internal PetCue? Cue;
        internal double RightArm,LeftArm,ArmLength,Step,Antenna,LeftEye,RightEye,EyeY,Open,Mouth,SymbolOpacity,SideOpacity,SideRise;
        internal bool Happy,Thinking,Picture;
        internal string[] Symbol,Side;
        internal Brush Ink;
        internal readonly bool SameEyes(in SparkPose other)=>Happy==other.Happy&&LeftEye==other.LeftEye&&RightEye==other.RightEye&&EyeY==other.EyeY;
        internal readonly bool SamePose(in SparkPose other)=>Cue==other.Cue&&Picture==other.Picture&&SameEyes(other);
    }

    // Arms, feet and antenna travel; eyes, mouth and symbols change places while the eyes are closed.
    private SparkPose BlendSparkPose(in SparkPose goal,bool animate)
    {
        bool changed=sparkPoseKnown&&!goal.SamePose(sparkGoal);
        bool soft=animate&&IsLoaded&&IsVisible&&(!ScenePaused||SparkPoseProgressForDiagnostics!=null);
        sparkGoal=goal;sparkPoseKnown=true;
        if(changed&&soft)
        {
            sparkFrom=sparkDrawn;sparkPoseBlending=true;
            if(SparkPoseProgressForDiagnostics==null&&!sparkPoseWaiting)
            {
                // Rendering must not start an animation itself: this frame still shows the old pose.
                sparkPoseWaiting=true;Dispatcher.BeginInvoke(DispatcherPriority.Render,StartSparkPose);
            }
        }
        double q=SparkPoseProgressForDiagnostics??(sparkPoseWaiting?0:(double)GetValue(SparkPoseProgressProperty));
        if(!soft||q>=1)sparkPoseBlending=false;
        if(!sparkPoseBlending)return sparkDrawn=goal;
        double e=q<=0?0:q*q*(3-2*q);
        double Mix(double from,double to)=>from+(to-from)*e;
        var pose=goal;
        pose.RightArm=Mix(sparkFrom.RightArm,goal.RightArm);pose.LeftArm=Mix(sparkFrom.LeftArm,goal.LeftArm);pose.ArmLength=Mix(sparkFrom.ArmLength,goal.ArmLength);
        pose.Step=Mix(sparkFrom.Step,goal.Step);pose.Antenna=Mix(sparkFrom.Antenna,goal.Antenna);
        bool before=e<.5;
        if(!goal.Picture&&!sparkFrom.Picture&&(!goal.SameEyes(sparkFrom)||sparkFrom.Open<1))
        {
            pose.Open=before?sparkFrom.Open*(1-2*e):2*e-1;
            if(before)
            {
                pose.LeftEye=sparkFrom.LeftEye;pose.RightEye=sparkFrom.RightEye;pose.EyeY=sparkFrom.EyeY;pose.Happy=sparkFrom.Happy;
                pose.Mouth=sparkFrom.Mouth;pose.Thinking=sparkFrom.Thinking;pose.Ink=sparkFrom.Ink;
            }
        }
        if(before&&sparkFrom.SymbolOpacity>0){pose.Symbol=sparkFrom.Symbol;pose.SymbolOpacity=sparkFrom.SymbolOpacity*(1-2*e);}
        if(before&&sparkFrom.SideOpacity>0){pose.Side=sparkFrom.Side;pose.SideOpacity=sparkFrom.SideOpacity*(1-2*e);pose.SideRise=sparkFrom.SideRise;}
        return sparkDrawn=pose;
    }
    private void StartSparkPose()
    {
        sparkPoseWaiting=false;
        // Zero is also the resting value until the clock's first tick; the end value is held.
        SetValue(SparkPoseProgressProperty,0d);
        BeginAnimation(SparkPoseProgressProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(SparkPoseMilliseconds)));
    }

    private static Brush SparkShadow(double strength)
    {
        var stops=new GradientStopCollection();
        for(int i=0;i<=10;i++)
        {
            double r=i/10d*SparkShadowReach,alpha=i==10?0:strength*Math.Exp(-1.6*r*r);
            stops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(alpha*255),0,0,0),i/10d));
        }
        var brush=new RadialGradientBrush(stops);brush.Freeze();return brush;
    }
    // Drawn on the ground: a jump leaves it behind, a raised foot makes its own part paler.
    private void DrawSparkShadow(DrawingContext dc,double step,double leftLift,double rightLift)
    {
        if(Accessibility.HighContrast)return;
        void Patch(Brush brush,double x,double y,double rx,double ry)=>dc.DrawEllipse(brush,null,new Point(x+countdownShift.X,y),rx*SparkShadowReach,ry*SparkShadowReach);
        Patch(sparkBodyShadow,50,96.6,30,5.2);
        dc.PushOpacity(1-leftLift/4.2);Patch(sparkFootShadow,40+step*2,96.2,10.5,2.3);dc.Pop();
        dc.PushOpacity(1-rightLift/4.2);Patch(sparkFootShadow,59+step*2,96.2,11,2.3);dc.Pop();
    }
}
