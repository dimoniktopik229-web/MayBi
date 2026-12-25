using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The approved mockup's transparent layers are retained as separate native WPF
// drawings. Feet never occur in the body image; only these two feet are drawn.
internal sealed partial class AssistantOrb
{
    internal const double IslandHeadMagnification=1.28;
    internal double SparkHeadMagnification {get;init;}=1;
    private bool sparkPoke,sparkPuzzled;
    private long sparkLastPoke;
    private void SparkPoke()
    {
        sparkPuzzled=Environment.TickCount64-sparkLastPoke<650;sparkLastPoke=Environment.TickCount64;
        StartPetScene(PetCue.Notification,null,null,1100);sparkPoke=true;InvalidateVisual();
    }
    private static ImageSource SparkImage(string name)
    {
        var image=new BitmapImage();image.BeginInit();
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.UriSource=new Uri("pack://application:,,,/Assets/Spark/"+name+".png");image.EndInit();
        image.Freeze();return image;
    }
    private static readonly ImageSource sparkBody=SparkImage("body"),sparkFace=SparkImage("faceplate"),sparkAntenna=SparkImage("antenna"),sparkLeftFoot=SparkImage("left-foot"),sparkRightFoot=SparkImage("right-foot"),sparkArm=SparkImage("arm-broad");
    private static readonly Brush sparkScreen=Ink("#151618"),sparkAmber=Ink("#FFC86F");
    internal static Rect SparkRect(double x,double y,double width,double height)=>new(x/12.78,y/12.3,width/12.78,height/12.3);
    private void DrawSpark(DrawingContext dc)
    {
        double size=Math.Min(ActualWidth,ActualHeight);if(size<=0)return;
        bool animate=!reduceMotion&&Motion.Enabled;
        var preferences=PreviewSettings??(Application.Current as App)?.Settings;
        double p=SceneProgress,b=Pulse(p,.05,.45,.98);
        bool scene=sceneCue!=null&&p<1;
        bool walking=scene&&sceneCue is PetCue.Drag or PetCue.IdlePlay or PetCue.IslandWalk;
        double step=walking&&animate?Math.Sin(p*Math.PI*8):0;
        bool sleeping=scene&&sceneCue==PetCue.Idle||asleep&&!scene&&state==AssistantState.Idle&&!pressed;
        bool happy=state is not (AssistantState.Thinking or AssistantState.Error) && (music||preferences?.PetEditorMood=="Happy"||scene&&sceneCue is PetCue.Wake or PetCue.AppLaunch or PetCue.Music or PetCue.TimerCancel or PetCue.TimerFinished or PetCue.TimerResume);
        bool surprised=pressed||state is AssistantState.Listening or AssistantState.Approval||scene&&sceneCue is PetCue.Notification or PetCue.TimerStart or PetCue.WindowMaximized;
        bool puzzled=scene&&sparkPoke&&sparkPuzzled;
        bool timerUrgent=countdownMood is PowerCountdownMood.Panic or PowerCountdownMood.Burst;
        surprised|=timerUrgent;
        happy|=scene&&sceneCue==PetCue.TimerFinished;
        // An event colors only a resting, awake face; talking and the last timer seconds keep theirs.
        bool resting=state==AssistantState.Idle&&!sleeping&&!timerUrgent;
        bool screenFace=resting&&!screen.ShowsCounts&&screen.Face!=SparkFace.Calm;
        surprised|=screenFace&&screen.Face==SparkFace.Notice;happy|=screenFace&&screen.Face==SparkFace.Ready;
        bool curious=hovered||preferences?.PetEditorMood=="Curious";
        if(asleep&&sleeping)happy=false;
        bool focused=state is AssistantState.Thinking or AssistantState.Error||scene&&sceneCue is PetCue.CpuPeak or PetCue.Search or PetCue.Drag;
        Brush ink=Accessibility.HighContrast?SystemColors.WindowTextBrush:state==AssistantState.Error?errorEdge:screenFace?SparkFaceInk(screen.Face):sparkAmber;
        string[] glyph=scene?SparkFaceGlyph(sceneCue):[];
        double symbolOpacity=glyph.Length==0||timerUrgent?0:Math.Clamp(Math.Min((p-.16)/.14,(.88-p)/.14),0,1);
        // Counts and the warning sign take the eyes' place, but never cover a scene's own symbol.
        bool screenPicture=resting&&glyph.Length==0&&(screen.ShowsCounts||screen.Face==SparkFace.Alarm||screen.Weather!=SparkWeather.None);
        bool carrying=scene&&sceneCue==PetCue.Download,wiping=scene&&sceneCue==PetCue.CpuPeak;
        double wave=happy&&scene&&animate?-60*b+12*Math.Sin(p*16)*b:0;
        double EyeHeight(bool left)=>scene&&sceneCue==PetCue.TimerPause?1.4:sleeping?1.1:puzzled?(left?6.4:2.4):happy?4:surprised?7.2:focused?3.5:curious?(left?6.4:4):5.6;
        bool playing=p>0&&p<1;string[] side=playing?SparkSideGlyph():[];
        var pose=BlendSparkPose(new SparkPose
        {
            Cue=scene?sceneCue:null,Step=step,ArmLength=wiping?28:15.3,
            RightArm=wiping?-145*b:carrying?35*b:scene&&sceneCue==PetCue.IdlePlay?-40*b:wave+step*12,LeftArm=carrying?35*b:-step*12,
            Antenna=animate&&scene?Math.Sin(p*18)*8*b:0,
            LeftEye=EyeHeight(true),RightEye=EyeHeight(false),EyeY=sleeping?48.2:47.5,Happy=happy,Open=1,Ink=ink,
            Mouth=sleeping?.22:.55,Thinking=state==AssistantState.Thinking,Picture=screenPicture,Symbol=glyph,SymbolOpacity=symbolOpacity,
            Side=side,SideOpacity=side.Length==0?0:animate?Math.Min(1,Math.Min(p/.13,(1-p)/.15)):1,SideRise=sceneCue==PetCue.Idle&&animate?4*b:0
        },animate);
        dc.PushTransform(new ScaleTransform(size/100,size/100));
        dc.PushTransform(new TranslateTransform((ActualWidth-size)/2*100/size,(ActualHeight-size)/2*100/size));
        bool headOnly=Presentation==PetPresentation.IslandHead&&!(scene&&sceneCue==PetCue.IslandWalk);
        string? accessory=CurrentSparkAccessory(preferences);sparkAccessoryDrawn=accessory;
        var accessoryLook=SparkAccessoryArt.Look(accessory);
        double accessoryFit=headOnly?1:SparkAccessoryFit(accessoryLook),accessoryLimit=double.NegativeInfinity;
        // Stays pushed for the rest of the drawing, like the transforms below.
        if(accessoryFit<1)dc.PushTransform(new ScaleTransform(accessoryFit,accessoryFit,50,97));
        double leftLift=Math.Max(0,pose.Step)*3,rightLift=Math.Max(0,-pose.Step)*3;
        if(!headOnly)DrawSparkShadow(dc,pose.Step,leftLift,rightLift);
        dc.PushTransform(countdownShift);dc.PushTransform(idlePose);dc.PushTransform(lift);dc.PushTransform(squash);
        // Grow the island head upwards: its CRT stays above the lower edge,
        // including hover at 28 DIP. The antenna may meet the upper edge.
        if(headOnly)
        {
            double zoom=SparkHeadMagnification;
            double headScale=1.34*zoom;
            double top=4-8*zoom-85*Math.Max(0,zoom-1.08);
            dc.PushTransform(new MatrixTransform(new Matrix(headScale,0,0,headScale,50-67*zoom,top)));
            // A hat may come close to the island's upper edge, never far past it.
            accessoryLimit=(.5-top)/headScale;
        }
        if(!headOnly)
        {
        // Feet animate in opposition; the body never contains duplicate boots.
        SparkLayer(dc,sparkLeftFoot,SparkRect(391,1017,229,168),pose.Step*9,0,-leftLift,40,83);
        SparkLayer(dc,sparkRightFoot,SparkRect(624,1017,244,168),pose.Step*9,0,-rightLift,60,83);
        dc.DrawRoundedRectangle(edge,null,new Rect(43,68,14,6),1,1);
        dc.PushTransform(new ScaleTransform(-1,1,50,0));
        SparkLayer(dc,sparkArm,new Rect(64.5,71.4,12.8,15.3),pose.LeftArm,0,0,68,74);dc.Pop();
        SparkLayer(dc,sparkArm,new Rect(64.5,71.4,12.8,pose.ArmLength),pose.RightArm,0,0,68,74);
        dc.DrawImage(sparkBody,SparkRect(378,861,513,163));
        }
        // Head follows the existing retained gaze/lean animation, while torso and
        // feet stay planted. Reusing the transforms also preserves idle glances.
        dc.PushTransform(lean);
        thinkingTilt.Angle=state==AssistantState.Thinking && rendering && animate?Math.Sin(phase*2.3)*5:0;
        dc.PushTransform(thinkingTilt);
        dc.PushTransform(new ScaleTransform(1,1,50,68));
        dc.DrawImage(sparkFace,SparkRect(253,258,765,609));
        SparkLayer(dc,sparkAntenna,SparkRect(230,70,191,193),pose.Antenna,0,0,30,21);
        if(accessoryLook!=null)DrawSparkAccessory(dc,accessoryLook,!headOnly,pose.Antenna,accessoryLimit);
        dc.DrawRoundedRectangle(Accessibility.HighContrast?SystemColors.WindowBrush:sparkScreen,null,new Rect(33,34.7,34,26.6),5,5);
        if(screenPicture)DrawSparkScreen(dc,screen,size<SparkBadgeSize);
        dc.PushOpacity(screenPicture?0:1-pose.SymbolOpacity);
        for(int i=0;i<2;i++)
        {
            double x=i==0?45:55,y=pose.EyeY,open=pose.Open;
            dc.PushTransform(gaze);
            // Original blink transforms use the old face eye centers; remap their
            // scale around each CRT eye, retaining native animation clocks.
            dc.PushTransform(new TranslateTransform(x-35-(i==1?30:0),y-41));
            dc.PushTransform(i==0?leftLid:rightLid);
            dc.PushTransform(new TranslateTransform(-x+35+(i==1?30:0),-y+41));
            if(pose.Happy)
            {
                double corner=Math.Max(.5,2*open),arch=Math.Max(.5,1.2*open);
                dc.DrawRectangle(pose.Ink,null,new Rect(x-2.5,y,1.1,corner));dc.DrawRectangle(pose.Ink,null,new Rect(x-1.4,y-1.2*open,2.8,arch));dc.DrawRectangle(pose.Ink,null,new Rect(x+1.4,y,1.1,corner));
            }
            else
            {
                double h=Math.Max(.9,(i==0?pose.LeftEye:pose.RightEye)*open);
                dc.DrawRectangle(pose.Ink,null,new Rect(x-1.6,y-h/2,3.2,h));
                if(h>2)dc.DrawRectangle(pose.Ink,null,new Rect(x-2.1,y-h/2+.8,4.2,h-1.6));
            }
            dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        }
        if(pose.Thinking)
        {
            for(int i=0;i<3;i++)
            {
                double alpha=rendering && animate?.35+.65*(.5+.5*Math.Sin(phase*4-i*1.5)):.7;
                dc.PushOpacity(alpha);dc.DrawRectangle(pose.Ink,null,new Rect(45+i*4,55,2,1.5));dc.Pop();
            }
        }
        else {dc.PushOpacity(pose.Mouth);dc.DrawRectangle(pose.Ink,null,new Rect(49,54,2,1.1));dc.Pop();}
        dc.Pop();
        if(pose.SymbolOpacity>0)DrawSparkFaceCue(dc,ink,pose.Symbol,pose.SymbolOpacity);
        if(countdownMood is PowerCountdownMood.Worried or PowerCountdownMood.Panic or PowerCountdownMood.Burst)
        {
            // A CRT progress strip accelerates by actual remaining seconds, not
            // a decorative loop; the final five seconds have a distinct face.
            int bars=countdownMood==PowerCountdownMood.Burst?Math.Clamp(countdownSecond,1,5):countdownMood==PowerCountdownMood.Panic?4:3;
            for(int n=0;n<bars;n++)dc.DrawRectangle(ink,null,new Rect(40+n*4,57,2.5,1));
            if(countdownMood==PowerCountdownMood.Burst){dc.DrawRectangle(ink,null,new Rect(40,42,6,1));dc.DrawRectangle(ink,null,new Rect(53,42,6,1));}
        }
        if(headOnly&&scene&&sceneCue==PetCue.TimerFinished&&animate&&b>.05)
        {
            dc.PushOpacity(b);
            SparkLayer(dc,sparkArm,new Rect(63,55,14,12),-55+12*Math.Sin(p*23),0,0,69,60);
            dc.Pop();
        }
        dc.Pop();dc.Pop();
        if(!headOnly){DrawSparkSceneEffects(dc,ink);DrawSparkSide(dc,ink,pose);}
        if(headOnly)dc.Pop();
        dc.Pop();dc.Pop();dc.Pop();dc.Pop();
        if(live)dc.DrawEllipse(ink,new Pen(sparkScreen,1),new Point(78,83),3,3);
        dc.Pop();dc.Pop();
    }
    private static string[] SparkFaceGlyph(PetCue? cue)=>cue switch
    {
        PetCue.TimerPause=>["11011","11011","11011","11011"],
        PetCue.TimerResume or PetCue.AppLaunch=>["100","110","111","110","100"],
        PetCue.TimerFinished=>["00001","00010","10100","01000"],
        PetCue.TimerStart=>["11111","01010","00100","01010","11111"],
        PetCue.WindowMaximized=>["111111","100001","100001","111111"],
        PetCue.WindowRestored=>["011111","010001","111101","100111","111100"],
        PetCue.WindowFocus=>["110011","100001","001100","100001","110011"],
        _=>[]
    };

    private static void DrawSparkFaceCue(DrawingContext dc,Brush ink,string[] glyph,double opacity)
    {
        // At the native 26 DIP size this glyph takes over the CRT for one beat.
        const double px=3.6;
        double x=50-glyph[0].Length*px/2,y=48-glyph.Length*px/2;
        dc.PushOpacity(opacity);
        for(int row=0;row<glyph.Length;row++)for(int col=0;col<glyph[row].Length;col++)
            if(glyph[row][col]=='1')dc.DrawRectangle(ink,null,new Rect(x+col*px,y+row*px,px,px));
        dc.Pop();
    }
    // Spark owns its props: the generic orb's smooth white arms are deliberately
    // not drawn over the robot's actual segmented arms.
    private void DrawSparkSceneEffects(DrawingContext dc,Brush ink)
    {
        double p=SceneProgress;if(p<=0||p>=1)return;
        double reach=Pulse(p,.05,.45,.98);
        bool quiet=reduceMotion||!Motion.Enabled;
        dc.PushOpacity(quiet?1:Math.Min(1,Math.Min(p/.13,(1-p)/.15)));
        if(sceneCue==PetCue.Download)
        {
            Brush cardboard=Accessibility.HighContrast?SystemColors.WindowBrush:Ink("#B69B6C");
            dc.DrawRectangle(sparkScreen,null,new Rect(36,68,28,21));
            dc.DrawRectangle(cardboard,null,new Rect(37,69,26,19));
            dc.DrawRectangle(sparkScreen,null,new Rect(49,69,2,7));
            dc.DrawRectangle(sparkScreen,null,new Rect(37,75,26,1));
            dc.DrawRectangle(ink,null,new Rect(48,78,4,2));
            dc.DrawRectangle(ink,null,new Rect(46,80,8,2));
            dc.DrawRectangle(ink,null,new Rect(48,82,4,2));
        }
        else if(sceneCue==PetCue.CpuPeak)
        {
            // The cloth follows the end of the lifted real right arm.
            double angle=-145*reach*Math.PI/180;
            double x=68+4*Math.Cos(angle)-25*Math.Sin(angle),y=74+4*Math.Sin(angle)+25*Math.Cos(angle);
            Brush cloth=Accessibility.HighContrast?ink:Ink("#A9CBD1");
            dc.DrawRectangle(sparkScreen,null,new Rect(x-4,y-2,9,5));
            dc.DrawRectangle(cloth,null,new Rect(x-3,y-1,7,3));
            for(int i=0;i<2;i++){double q=quiet?.4:(p+i*.3)%1;dc.DrawRectangle(cloth,null,new Rect(79+i*5,28+q*15,2,3));}
        }
        else if(sceneCue==PetCue.IdlePlay)
        {
            double x=77+8*reach,y=88-(quiet?0:Math.Abs(Math.Sin(p*Math.PI*3))*12);
            Brush ball=Accessibility.HighContrast?ink:Ink("#AFC3AE");
            dc.DrawRectangle(sparkScreen,null,new Rect(x-5,y-3,10,7));dc.DrawRectangle(sparkScreen,null,new Rect(x-3,y-5,6,11));
            dc.DrawRectangle(ball,null,new Rect(x-4,y-2,8,5));dc.DrawRectangle(ball,null,new Rect(x-2,y-4,4,9));
            dc.DrawRectangle(sparkScreen,null,new Rect(x-3,y-1,6,1));
        }
        dc.Pop();
    }
    // Small amber pixel glyphs stay close to the antenna and match the
    // CRT eyes. Their distinct silhouettes also survive native size.
    private string[] SparkSideGlyph()=>sceneCue switch
    {
        PetCue.Idle=>["111","001","010","100","111"],
        PetCue.Music=>["011","010","010","110","110"],
        PetCue.Minute=>["111","101","111"],
        PetCue.Search=>["1110","1010","1110","0001"],
        PetCue.Notification or PetCue.TimerStart=>["010","010","010","000","010"],
        PetCue.Menu=>["100","110","111","110","100"],
        PetCue.AppLaunch or PetCue.Wake=>["010","111","010"],
        PetCue.Sneeze=>["101","010","101"],
        PetCue.Jail=>["10101","11111","10101","11111","10101"],
        PetCue.Bubbles or PetCue.TimerCancel=>["0110","1001","1001","0110"],
        PetCue.Stretch=>["010","111","010","010"],
        PetCue.Drag=>["101","010","101"],
        _=>rareScene==PetRareScene.StarBurst?["00100","10101","01110","10101","00100"]:rareScene==PetRareScene.BubbleTrick?["0110","1001","1001","0110"]:[]
    };
    private static void DrawSparkSide(DrawingContext dc,Brush ink,in SparkPose pose)
    {
        if(pose.SideOpacity<=0||pose.Side.Length==0)return;
        const double px=1.8;double x=76,y=18-pose.SideRise;
        dc.PushOpacity(pose.SideOpacity);
        for(int row=0;row<pose.Side.Length;row++)for(int column=0;column<pose.Side[row].Length;column++)if(pose.Side[row][column]=='1')dc.DrawRectangle(ink,null,new Rect(x+column*px,y+row*px,px,px));
        dc.Pop();
    }
    private static void SparkLayer(DrawingContext dc,ImageSource image,Rect rect,double angle,double x,double y,double cx,double cy)
    {
        dc.PushTransform(new TranslateTransform(x,y));dc.PushTransform(new RotateTransform(angle,cx,cy));dc.DrawImage(image,rect);dc.Pop();dc.Pop();
    }
}

