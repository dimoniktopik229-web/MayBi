using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

internal enum PetRareScene { TimerFeint, StarBurst, BubbleTrick }

// One finite, seekable timeline drives posture and effects in both the island and
// the preview. No delayed tasks or independent particle timers survive a scene.
internal sealed partial class AssistantOrb
{
    private static readonly DependencyProperty SceneProgressProperty=DependencyProperty.Register(
        "SceneProgress",typeof(double),typeof(AssistantOrb),new PropertyMetadata(1d,(d,_)=>((AssistantOrb)d).SceneFrame()));
    private PetCue? sceneCue;
    private PowerCountdownMood? scenePhase;
    private PetRareScene? rareScene;
    private int sceneDuration=1600;
    private System.Windows.Threading.DispatcherTimer? staticSceneFinish;
    internal event Action<double>? SceneChanged;
    internal double SceneProgress=>(double)GetValue(SceneProgressProperty);
    internal bool PreviewMode {get;set;}
    internal bool ScenePaused {get;private set;}
    private static double Pulse(double p,double begin,double peak,double end)
    {
        if(p<=begin||p>=end)return 0;
        double t=p<peak?(p-begin)/(peak-begin):(end-p)/(end-peak);
        return t*t*(3-2*t);
    }
    internal void StartPetScene(PetCue? cue,PowerCountdownMood? phase,PetRareScene? rare,int duration)
    {
        sparkPoke=false;
        StopCountdownGesture();StopIdle();sceneCue=cue;scenePhase=phase;rareScene=rare;
        countdownGesture=true;sceneDuration=duration;RunPetScene(0);
    }
    private void RunPetScene(double from)
    {
        if(StaticDesktopScene||reduceMotion||!Motion.Enabled)
        {
            // One static expression and one finite expiry event. No scene
            // animation, particle clock or rendering callback in reduced motion.
            ScenePaused=true;petGestureUntil=Environment.TickCount64+sceneDuration;
            BeginAnimation(SceneProgressProperty,null);SetValue(SceneProgressProperty,.52);SceneFrame();
            if(PreviewMode)return;
            staticSceneFinish??=new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background,Dispatcher);
            staticSceneFinish.Interval=TimeSpan.FromMilliseconds(sceneDuration);staticSceneFinish.Tick-=StaticSceneFinished;staticSceneFinish.Tick+=StaticSceneFinished;staticSceneFinish.Start();return;
        }
        ScenePaused=false;petGestureUntil=Environment.TickCount64+(long)(sceneDuration*(1-from));
        var animation=new DoubleAnimation(from,1,TimeSpan.FromMilliseconds(Math.Max(1,sceneDuration*(1-from)))){FillBehavior=FillBehavior.HoldEnd};
        animation.Completed+=(_,_)=>{if(SceneProgress>=.999&&!ScenePaused)RefreshIdle();};
        BeginAnimation(SceneProgressProperty,animation);
    }
    internal void SeekPetScene(double progress)
    {
        if(!PreviewMode||!countdownGesture)return;
        BeginAnimation(SceneProgressProperty,null);ScenePaused=true;petGestureUntil=long.MaxValue;
        SetValue(SceneProgressProperty,Math.Clamp(progress,0,1));SceneFrame();
    }
    internal void ResumePetScene(){if(PreviewMode&&countdownGesture)RunPetScene(SceneProgress>=.999?0:SceneProgress);}
    private void StopPetScene()
    {
        staticSceneFinish?.Stop();
        BeginAnimation(SceneProgressProperty,null);sceneCue=null;scenePhase=null;rareScene=null;
        ScenePaused=false;SetValue(SceneProgressProperty,1d);
    }
    private void StaticSceneFinished(object? sender,EventArgs args){staticSceneFinish?.Stop();StopCountdownGesture();InvalidateVisual();}
    private void SceneFrame()
    {
        if(sceneCue==null&&scenePhase==null&&rareScene==null)return;
        double p=SceneProgress,a=Pulse(p,0,.22,.48),b=Pulse(p,.18,.52,.9),c=Pulse(p,.5,.72,1);
        double x=0,y=0,sx=1,sy=1,angle=0,gx=0,gy=0,eye=EyeScale,ll=1,rl=1;
        if(rareScene is PetRareScene.TimerFeint)
        {
            if(p<.25){gx=10*Math.Sin(p/.25*Math.PI*2);eye*=.75;}
            else if(p<.48){double wind=Pulse(p,.25,.4,.52);x=-8*wind;angle=-18*wind;sx+=.18*wind;sy-=.2*wind;gx=10;}
            else {double q=(p-.48)/.52,aa=Pulse(q,0,.22,.48),bb=Pulse(q,.18,.52,.9),cc=Pulse(q,.5,.72,1);gx=10*aa;eye*=1-.5*aa;x=-7*aa+10*bb-5*cc;angle=-18*aa+22*bb;sy-=.22*aa+.12*bb;sx+=.18*aa-.15*bb;ll=1-.95*cc;}
        }
        else if(rareScene is PetRareScene.StarBurst)
        {sx=1+.25*a-.22*b;sy=1-.3*a-.18*b;y=-13*b;angle=18*b-12*c;eye*=1+.25*b;}
        else if(rareScene is PetRareScene.BubbleTrick)
        {y=-9*b;angle=-14*a+12*c;gx=8*b;gy=-12*b;sx-=.18*b;sy-=.18*b;ll=1-.9*c;}
        else if(scenePhase!=null)
        {
            bool final=scenePhase==PowerCountdownMood.Burst,panic=scenePhase==PowerCountdownMood.Panic;
            switch(countdownPack)
            {
                case PowerReactionPack.Sleepy:angle=(final?26:18)*b;y=8*b;eye*=1-(final?.9:.55)*b;sy-=.12*b;break;
                case PowerReactionPack.Spring:
                    sx+=.22*a-.18*b+.12*c;sy-=.3*a+.2*b+.16*c;
                    y=-(final?13:panic?11:5)*b;eye*=1+.25*b;break;
                case PowerReactionPack.Ninja:
                    x=-8*a+(final?13:10)*b-5*c;angle=-18*a+24*b;sy-=.25*b;sx-=.2*b;gx=13*b;eye*=1-.45*b;break;
                default:angle=-15*a+20*b;y=-6*b;sx+=.15*b;sy-=.2*b;eye*=1+.35*b;break;
            }
        }
        else switch(sceneCue)
        {
            case PetCue.WindowFocus:gx=-8*a+8*b;gy=-3*b;eye*=1+.12*b;break;
            case PetCue.WindowMaximized:gy=-9*b;eye*=1+.3*b;ll=1-.7*c;break;
            case PetCue.WindowRestored:gx=7*b;eye*=1-.35*b;angle=5*b;break;
            case PetCue.TimerPause:eye*=1-.55*b;gy=3*b;break;
            case PetCue.TimerResume:eye*=1+.22*b;gx=6*b;break;
            case PetCue.TimerFinished:ll=1-.9*c;y=-4*b;break;
            case PetCue.IslandWalk:gx=8*Math.Sin(p*Math.PI*2);y=-2*Math.Abs(Math.Sin(p*Math.PI*12));break;
            case PetCue.Menu:gx=13*b;angle=18*b;sy-=.08*b;break;
            case PetCue.Search:gy=-14*b;gx=-8*a+8*c;eye*=1-.3*a;sy-=.1*b;break;
            case PetCue.AppLaunch:ll=1-.96*b;y=-6*b;sx+=.12*a;sy-=.1*a;break;
            case PetCue.Minute:gx=-13*b;angle=-12*b;rl=1-.9*c;break;
            case PetCue.Music:angle=18*Math.Sin(p*4*Math.PI)*Math.Sin(p*Math.PI);y=-9*(a+c);sx+=.1*(a+c);sy-=.12*(a+c);break;
            case PetCue.Drag:angle=-24*a+23*b-12*c;x=-6*a+7*b;sy-=.12*b;gx=-10*b;break;
            case PetCue.Idle:eye*=1-.96*b;angle=24*b;sy-=.12*b;y=6*b;break;
            case PetCue.Wake:eye*=1+.4*b;y=-3*b;sy+=.07*b;break;
            case PetCue.Notification:gx=12*b;gy=-12*b;angle=-14*a+12*b;sx-=.15*b;sy-=.15*b;break;
            case PetCue.Stretch:sy+=.12*b;sx-=.23*b;y=0;eye*=1-.8*b;break;
            case PetCue.Sneeze:sy-=.25*a;sx+=.2*a;angle=-14*a+22*b;y=7*b;eye*=1-.95*b;break;
            case PetCue.TimerStart:eye*=1+.3*a;gx=10*a;x=3*Math.Sin(p*55)*b;angle=4*Math.Sin(p*55)*b;sy-=.08*a;break;
            case PetCue.Jail:gx=8*b;angle=7*b;eye*=1+.15*b;break;
            case PetCue.CpuPeak:gy=-5*b;gx=8*b;eye*=1-.48*b;angle=-7*b;sy-=.05*b;break;
            case PetCue.Download:y=-4*b;gx=7*b;gy=6*b;eye*=1+.14*b;angle=-5*a+5*c;break;
            case PetCue.IdlePlay:gx=13*b;gy=10*b;ll=1-.7*c;x=-3*a+4*c;angle=7*b;break;
            case PetCue.TimerCancel:
                switch(countdownPack){case PowerReactionPack.Sleepy:eye*=1+.5*b;y=-6*b;break;case PowerReactionPack.Spring:sy-=.2*b;sx+=.2*b;break;case PowerReactionPack.Ninja:x=-13*a+7*b;angle=-12*a;ll=1-.9*c;break;default:sy-=.1*b;eye*=1-.65*b;break;}break;
            case PetCue.Bubbles:gy=-13*b;angle=14*b;sx-=.18*b;sy-=.18*b;break;
        }
        if(StaticDesktopScene||reduceMotion||!Motion.Enabled){x=y=angle=0;sx=sy=1;}
        countdownShift.X=x;lift.Y=y;squash.ScaleX=sx;squash.ScaleY=sy;lean.Angle=angle;
        // The scenes are drawn for large eyes. On Spark's small screen the same look goes no further than following the pointer.
        if(character=="Spark"){gx=Math.Clamp(gx/13,-1,1)*SparkGazeX;gy=Math.Clamp(gy/13,-1,1)*SparkGazeY;}
        gaze.X=gx;gaze.Y=gy;expression.ScaleY=eye;leftLid.ScaleY=ll;rightLid.ScaleY=rl;
        InvalidateVisual();SceneChanged?.Invoke(p);
    }
    private void DrawSceneEffects(DrawingContext dc)
    {
        double p=SceneProgress;if(p<=0||p>=1)return;
        bool particles=rareScene==PetRareScene.StarBurst||(scenePhase==PowerCountdownMood.Burst&&countdownPack==PowerReactionPack.Spring);
        bool bubbles=rareScene==PetRareScene.BubbleTrick||sceneCue==PetCue.Bubbles;
        bool trail=scenePhase==PowerCountdownMood.Burst&&countdownPack==PowerReactionPack.Ninja;
        var ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:eyes;
        var pen=new Pen(ink,3.6){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
        if(sceneCue is PetCue.CpuPeak or PetCue.Download or PetCue.IdlePlay)DrawDesktopSceneEffects(dc,sceneCue.Value,p,ink,StaticDesktopScene);
        dc.PushOpacity(Math.Min(1,Math.Sin(p*Math.PI)*1.5));
        if(particles&&(rareScene!=PetRareScene.StarBurst||p>.28))
        {
            double spread=Pulse(p,.12,.65,1);
            for(int i=0;i<10;i++)
            {
                double t=i*Math.PI/5+.2,r=34+12*spread,x=50+Math.Cos(t)*r,y=50+Math.Sin(t)*r;
                if(i%2==0)dc.DrawEllipse(ink,null,new(x,y),2.8,2.8);
                else {dc.DrawLine(pen,new(x-3,y-3),new(x+3,y+3));dc.DrawLine(pen,new(x-3,y+3),new(x+3,y-3));}
            }
        }
        if(bubbles&&p>.12&&p<.88)for(int i=0;i<2;i++){double q=(p*.9+i*.23)%1;dc.DrawEllipse(null,pen,new(83+i*9,80-62*q),5+i*2,5+i*2);}
        if(trail||rareScene==PetRareScene.TimerFeint)
        {for(int i=0;i<3;i++)dc.DrawLine(pen,new(3,35+i*13),new(24,29+i*13));if(p>.42&&p<.8){dc.DrawLine(pen,new(84,20),new(94,28));dc.DrawLine(pen,new(92,16),new(89,33));}}
        if(sceneCue==PetCue.Idle||scenePhase!=null&&countdownPack==PowerReactionPack.Sleepy)
        {for(int i=0;i<2;i++){double x=66+i*12,y=23-i*15-6*p;dc.DrawLine(pen,new(x,y),new(x+8,y));dc.DrawLine(pen,new(x+8,y),new(x,y+8));dc.DrawLine(pen,new(x,y+8),new(x+8,y+8));}}
        if(sceneCue==PetCue.Music)
        {for(int i=0;i<2;i++){double x=9+i*76,y=24+6*Math.Sin(p*4*Math.PI+i);dc.DrawEllipse(ink,null,new(x,y+8),4,3);dc.DrawLine(pen,new(x+3,y+8),new(x+3,y-4));dc.DrawLine(pen,new(x+3,y-4),new(x+8,y-2));}}
        if(sceneCue==PetCue.Search)for(int i=0;i<3;i++)dc.DrawEllipse(ink,null,new(30+i*20,7+3*Math.Sin(p*5+i)),2.5,2.5);
        if(sceneCue==PetCue.Notification||sceneCue==PetCue.AppLaunch)
        {double x=sceneCue==PetCue.Notification?84:15,y=15;dc.DrawLine(pen,new(x-7,y),new(x+7,y));dc.DrawLine(pen,new(x,y-7),new(x,y+7));}
        if(sceneCue==PetCue.Jail)
        {
            double reveal=Math.Min(1,p/.2)*Math.Min(1,(1-p)/.12),spread=12*Math.Clamp((p-.65)/.25,0,1);
            dc.PushOpacity(reveal);var bars=new Pen(Accessibility.HighContrast?SystemColors.WindowTextBrush:UI.Brush("#B4BDC8"),3.8);
            for(int i=-1;i<=1;i++){double bx=50+i*(23+spread);dc.DrawLine(bars,new(bx,3),new(bx,97));}
            dc.DrawLine(bars,new(13,5),new(87,5));dc.DrawLine(bars,new(13,95),new(87,95));
            foreach(int i in new[]{-1,1}){double hx=50+i*(23+spread);dc.DrawRoundedRectangle(body,bars,new(hx-8,51,16,13),6,6);for(int finger=0;finger<3;finger++)dc.DrawLine(new Pen(eyes,1.6),new(hx-4+finger*4,53),new(hx-4+finger*4,58));}dc.Pop();
        }
        if(sceneCue==PetCue.Drag&&p>.5){for(int i=0;i<3;i++){double t=i*Math.PI*2/3+p*12;double xx=50+30*Math.Cos(t),yy=10+5*Math.Sin(t);dc.DrawEllipse(ink,null,new(xx,yy),2.7,2.7);}}
        if(sceneCue==PetCue.TimerStart){dc.DrawLine(pen,new(8,22),new(4,12));dc.DrawLine(pen,new(18,14),new(16,5));}
        if(sceneCue==PetCue.TimerCancel){for(int i=0;i<3;i++)dc.DrawEllipse(null,pen,new(76+i*7,58-i*8),2+4*p,2+4*p);}
        if(sceneCue==PetCue.Menu){dc.DrawLine(pen,new(85,11),new(90,5));dc.DrawLine(pen,new(91,21),new(98,18));}
        if(sceneCue==PetCue.Minute){dc.DrawEllipse(null,pen,new(14,14),8,8);dc.DrawLine(pen,new(14,14),new(14,8));dc.DrawLine(pen,new(14,14),new(19,16));}
        if(sceneCue==PetCue.Sneeze)for(int i=0;i<5;i++){double q=Pulse(p,.2,.6,1);dc.DrawEllipse(ink,null,new(58+i*8*q,60+(i-2)*8*q),2.5,2.5);}
        if(sceneCue is PetCue.Stretch or PetCue.Drag){dc.DrawLine(pen,new(5,25),new(12,14));dc.DrawLine(pen,new(86,81),new(95,70));}
        dc.Pop();
    }
}
