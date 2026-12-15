using System;
using System.IO;
using System.Windows.Media.Media3D;

namespace MayBi;

internal enum SparkLanding { Clean, Tumble }
internal enum SparkFace { Tracking, Question, Delight, Alarm, Dazed }
internal readonly record struct SparkRimMoment(StartSparkRimPose Pose,double ActingClock,double PixelReveal,
    double EntryLean,SparkFace Face=SparkFace.Tracking,double Roll=0,double Impact=0);

internal static class SparkRimSequence
{
    private const double Chase=26.2, Exit=4.45, Home=.88, RunStart=1.72;
    private const double CatchTime=25.85, PixelStartY=2.37;
    private static readonly (double Time,double Value)[] Path =
    [
        (0,0),(1.55,.43),(2.02,.49),(2.79,.49),(4.33,.94),(5.15,1),
        (6.8,.66),(7.17,.60),(7.75,.60),(9.70,.13),
        (11.85,.59),(12.86,.80),(13.68,.80),(15.60,.34),
        (16.22,.29),(17.03,.29),(18.99,.71),(19.56,.82),(20.4,.85),
        (21.19,.98),(23.08,.56),(23.82,.53),(24.53,.35),(Chase,.45)
    ];
    private static readonly (double Time,double Value)[] Look =
    [
        (0,38),(.65,78),(1.48,35),(3.1,23),(3.64,80),(4.29,38),(5.18,26),
        (5.6,-76),(6.85,-62),(7.12,-24),(7.8,-22),(8.25,-81),(9.45,-74),
        (9.81,78),(10.40,39),(10.72,25),(11.30,78),(12.6,58),(12.93,19),
        (13.72,24),(14.08,-76),(15.6,-67),(16.27,-24),(17.02,-22),
        (17.35,80),(19.10,58),(19.48,28),(20.26,69),(21.03,73),
        (21.45,-78),(22.74,-63),(23.01,-22),(23.8,-24),(24.2,-69),
        (24.9,32),(25.79,30),(Chase,19)
    ];
    // Pixel is a continuous prop, not a sprite spawned afresh for every beat.
    // Signed crossings happen above the head envelope.
    private static readonly (double Time,double Value)[] Offset =
    [
        (0,1.12),(.75,1.43),(1.53,1.20),(2.12,.84),(2.89,.79),(3.38,1.32),
        (4.48,1.06),(5.18,.90),(5.65,-1.18),(6.68,-1.42),(7.42,-.83),
        (8.1,-1.28),(9.45,-1.16),(9.97,1.36),(10.85,.87),
        (11.47,1.47),(12.76,1.13),(13.35,.85),(13.93,-1.22),
        (15.44,-1.30),(16.63,-.81),(17.32,1.33),(18.8,1.16),(19.91,.84),
        (20.8,1.2),(21.43,-1.45),(22.7,-1.18),(23.45,-.83),
        (24.27,-1.1),(24.99,.98),(25.34,.91),(CatchTime,.91)
    ];
    private static readonly (double Time,double Value)[] Height =
    [
        (0,PixelStartY),(.66,1.77),(1.50,1.02),(2.15,2.16),(2.87,2.77),(3.22,2.48),
        (4.06,1.14),(4.82,2.66),(5.85,2.70),(6.60,1.88),(7.47,2.52),
        (8.18,2.40),(9.32,1.58),(9.63,2.71),(10.21,2.75),(10.94,1.39),
        (11.59,1.91),(12.65,2.60),(14.18,2.74),(15.09,1.53),(16.62,2.71),
        (17.65,2.75),(18.71,1.17),(19.89,2.58),(20.76,2.65),(21.65,2.70),
        (22.57,1.28),(23.42,2.60),(24.49,2.73),(25.06,2.71),(25.21,.98),(25.51,.34),(CatchTime,.34)
    ];
    // Each reach has its own anticipation, flight arc and weight on touchdown.
    private static readonly (double Takeoff,double Touchdown,double Peak)[] Leaps =
    [
        (1.73,2.38,.39),(2.49,3.14,.42),(4.39,5.17,.40),(7.07,7.85,.43),
        (10.50,11.29,.37),(12.91,13.72,.42),(16.24,17.03,.42),
        (19.47,20.33,.38),(23.04,23.87,.42)
    ];

    internal static double Entry(bool fromTop,SparkLanding landing=SparkLanding.Tumble)=>
        fromTop?(landing==SparkLanding.Tumble?4.64:4.22):(landing==SparkLanding.Tumble?3.13:2.78);
    internal static double Duration(bool fromTop,SparkLanding landing=SparkLanding.Tumble)=>Entry(fromTop,landing)+Chase+Exit;
    private static double S(double t,double a,double b)=>StartSparkRimStory.Ease((t-a)/(b-a));
    private static double P(double t,double a,double m,double b)=>StartSparkRimRig.Pulse(t,a,m,b);
    private static double Arc(double t,double a,double b,double h)
    { double u=Math.Clamp((t-a)/(b-a),0,1);return 4*h*u*(1-u); }

    private static double Value((double Time,double Value)[] keys,double t)
    {
        for(int i=1;i<keys.Length;i++)if(t<=keys[i].Time)
        {
            var a=keys[i-1];var b=keys[i];
            return a.Value+(b.Value-a.Value)*S(t,a.Time,b.Time);
        }
        return keys[^1].Value;
    }

    private static (double X,double Speed,double Steps) Track(double t)
    {
        double progress=0;
        for(int i=1;i<Path.Length;i++)
        {
            var a=Path[i-1];var b=Path[i];
            double dt=b.Time-a.Time,d=b.Value-a.Value;
            double q=Math.Clamp((t-a.Time)/dt,0,1);
            if(t<=b.Time)return(a.Value+d*StartSparkRimStory.Ease(q),d*6*q*(1-q)/dt,
                progress+Math.Abs(d)*StartSparkRimStory.Ease(q));
            progress+=Math.Abs(d);
        }
        return (Path[^1].Value,0,progress);
    }

    internal static SparkRimMoment At(StartSparkRimBounds b,double t,bool right,bool top,SparkLanding landing=SparkLanding.Tumble)
    {
        double entry=Entry(top,landing),k=t-entry;
        StartSparkRimPose Pose(double x,double jump,double yaw,double gaze,double tilt,double walk,double phase,double reach,
            Point3D pix,Point3D grip,bool caught,string beat)
        {
            // Position expressed from the chosen corner, independent of the window's width.
            if(right){x=b.W-x;pix.X=b.W-pix.X;grip.X=b.W-grip.X;yaw=-yaw;gaze=-gaze;}
            return new(x,jump,yaw,gaze,tilt,walk,phase,reach,pix,grip,caught,beat);
        }
        Point3D Prop(double px,double py)=>new(Math.Clamp(px,.079,b.W-.079),Math.Clamp(py,.15,b.H-.081),.39);
        if(k<0)
        {
            bool stunt=landing==SparkLanding.Tumble;
            double stand=top?Math.Max(.22,b.H-1.89):.22;
            double x=Home, lift=stand, spread=0, roll=0, impact=0, lean=0, slide=0, step=0;
            double look=26*P(t,.18,.57,1.09)+19*S(t,1.1,entry);
            double yaw=38*S(t,1.30,entry),entryTilt=11*P(t,.41,.90,1.37);
            var face=t<.44?SparkFace.Tracking:t<.96?SparkFace.Question:t<1.59?SparkFace.Delight:SparkFace.Tracking;
            string beat=t<.55?"Pixel enters":t<1.6?"Curiosity and delight":"Leaving the ledge";
            if(top)
            {
                double startDrop=stunt?2.43:1.91,ground=stunt?3.80:3.55;
                double down=Math.Clamp((t-startDrop)/(ground-startDrop),0,1);
                lift=stand*(1-.08*S(t,1.55,startDrop)-.92*Math.Pow(down,stunt?2.18:1.42))
                    +.075*(stunt?Arc(t,ground,ground+.29,1):0);
                x=Home+(RunStart-Home)*S(t,startDrop,entry);
                double brace=P(t,1.44,1.94,startDrop+.14);
                spread=stunt?.2*brace+.94*P(t,startDrop-.03,3.28,3.94):.5*P(t,1.62,2.96,3.65);
                roll=stunt?(-9*brace+47*P(t,2.49,3.36,3.88)-19*P(t,3.79,3.97,4.27)):9*P(t,1.75,2.92,3.61);
                impact=P(t,ground-.04,ground+.105,entry-.04);
                lean=-16*brace+22*P(t,ground,ground+.16,entry);
                if(stunt&&t>startDrop+.05&&t<ground)face=SparkFace.Alarm;
                if(stunt&&t>=ground&&t<4.30){face=SparkFace.Dazed;look+=-42*P(t,3.93,4.16,4.48);}
                if(t>startDrop)beat=t<ground?(stunt?"Lost grip and fell":"Controlled descent"):"Landing and looking";
            }
            else
            {
                double ground=stunt?2.16:2.24;
                lift=stand*(1-S(t,1.72,ground)) + Arc(t,1.65,ground,.13);
                x=Home+(RunStart-Home)*S(t,1.67,entry)+.17*(stunt?P(t,ground,2.52,entry):0);
                slide=stunt?P(t,ground-.04,2.41,2.93):0;
                spread=.62*slide+.32*P(t,1.70,2.04,2.52);
                roll=-26*slide+11*P(t,2.54,2.75,entry);
                impact=P(t,ground-.04,ground+.12,entry-.05);
                lean=19*slide+11*impact;
                step=P(t,2.26,2.66,entry);
                if(slide>.35)face=SparkFace.Alarm;
                if(t>1.7)beat=stunt?"Lower hop and slip":"Lower hop and landing";
            }
            double initial=top?stand+.22:stand+2.47;
            double pixY=initial+(stand+1.27-initial)*S(t,.43,.96);
            if(!top)pixY+=.79*P(t,.56,.69,.99);
            if(top)pixY+=(lift-stand)*S(t,1.60,2.12);
            double target=top?(stunt?3.16:2.97):2.10;
            double approach=S(t,target,entry);
            double targetY=top?lift+PixelStartY:PixelStartY;
            pixY+=(targetY-pixY)*approach;
            // Keep the prop ahead throughout the fall, including the window resizing.
            double ingress=S(t,.01,.49);
            double pixX=(right?3.62-1.498*ingress:.082+2.04*ingress)+(RunStart+Offset[0].Value-2.122)*S(t,1.25,entry)+.29*P(t,.75,1.06,1.66);
            if(top)pixX+=.69*P(t,2.1,2.92,entry);
            var pixel=Prop(pixX,pixY);
            var p=Pose(x,lift,yaw,look,entryTilt,step,step*3,0,pixel,pixel,false,beat)
                with{Physical=true,Spread=spread,Compression=impact,Slide=slide,MotionDirection=right?-1:1};
            return new(p,t,S(t,.07,.28),lean,face,right?-roll:roll,impact);
        }

        double span=Math.Max(.02,Math.Min(10.4,b.W-RunStart-2.00));
        // Blend the final run into a turn, carry, and settle without a long hold.
        double run=Math.Min(k,Chase), c=Math.Max(0,k-Chase);
        var (u,speed,steps)=Track(run);
        double px=RunStart+span*u, carry=S(c,.34,3.84), xRun=px+(Home-px)*carry;
        double stride=S(Math.Abs(speed)*span,0,1.30), phase=steps*span*13;
        double turn=Value(Look,run)-99*S(c,.0,.53)+80*S(c,3.25,4.21);
        double walk=Math.Max(stride,P(c,.15,1.83,4.03));
        if(c>0)phase+=(px-xRun)*13;
        double direction=Math.Clamp(speed*span/.35,-1,1);
        if(c>0)direction=-S(c,0,.4);
        double hop=0, reach=0, squash=0;
        foreach(var (a,z,peak) in Leaps)
        {
            hop+=Arc(k,a,z,peak);
            reach=Math.Max(reach,P(k,a-.11,a+(z-a)*.57,z+.08));
            squash=Math.Max(squash,.58*P(k,a-.19,a-.025,a+.065)+.79*P(k,z-.057,z+.078,z+.27));
        }

        double offset=Value(Offset,k), py=Value(Height,k);
        if(k<CatchTime-.18)
        {
            // Allow close misses above the CRT, never through it. This continuous
            // ramp raises only flights crossing the character's projected shell.
            double protect=1-S(Math.Abs(offset),.62,.82);
            py+=(Math.Max(py,hop+1.91)-py)*protect;
        }
        var free=Prop(xRun+offset,py);
        double clamp=S(k,25.55,CatchTime);
        double handTurn=S(c,.08,.59);
        var facing=StartSparkRimRig.AroundY(turn* (right?-1:1));
        var carried=facing.Transform(new Vector3D(right?-.49:.49,0,.19));
        double sign=right?-1:1;
        var grip=new Point3D(xRun+.62+((carried.X*sign)-.62)*handTurn,.34+.025*P(c,.1,.45,.81),.315+(carried.Z-.315)*handTurn);
        var pixelNow=free+(grip-free)*clamp;
        reach=Math.Max(reach,clamp);
        double gaze=Math.Clamp(Math.IEEERemainder(Math.Atan2(pixelNow.X-xRun,.41)*180/Math.PI-turn,360),-35,35);
        double tilt=Math.Clamp((pixelNow.Y-(1.16+hop))*25,-18,29);
        double blend=S(k,0,.28);
        var pose=Pose(xRun,hop,turn,19+(gaze-19)*blend,tilt*blend,walk,phase,reach,pixelNow,grip,k>=CatchTime,
            c>0?"Carry and settle":k>=CatchTime?"Caught":reach>.45?"Trying to catch the rising pixel":"Chasing the pixel")
            with{Physical=true,HighReach=reach*(1-clamp),Compression=squash,GripReach=clamp,
                 MotionDirection=direction*sign,Spread=.19*reach*(1-clamp)};
        var expression=k>=CatchTime&&k<Chase+.66?SparkFace.Delight:k>21.09&&k<21.48?SparkFace.Question:SparkFace.Tracking;
        return new(pose,k,1,0,expression,0,squash);
    }

    internal static void Verify(string report)
    {
        int count=0;
        foreach(var (w,h) in new[]{(340,250),(720,272),(720,1050),(720,2080),(580,298),(320,630)})
        foreach(bool top in new[]{false,true}) foreach(bool right in new[]{false,true})
        foreach(var mode in new[]{SparkLanding.Clean,SparkLanding.Tumble})
        {
            var b=StartSparkRimBounds.Fit(w,h,false,34);
            double entry=Entry(top,mode),end=Duration(top,mode);
            void Check(bool yes,string message,double time=0)
            {if(!yes)throw new InvalidOperationException($"{message}: {w}x{h}, {time:F3}, top={top}, right={right}, mode={mode}");}
            var prev=At(b,0,right,top,mode);
            Check(end>32,"New scene was too short");
            Check(At(b,.65,right,top,mode) is {Face:SparkFace.Question,PixelReveal:>.85},"Pixel and question must share the seated shot");
            Check(At(b,1.21,right,top,mode).Face==SparkFace.Delight,"No delight before the jump");
            Check(!top||prev.Pose.Jump>=1.35,"Incorrect top origin");
            int hops=0, longestIdle=0, idle=0;
            bool airborne=false,stuntSeen=false, landed=false;
            double travel=0;
            for(int i=0;i<=(int)(end*120);i++)
            {
                double t=i/120d;var a=At(b,t,right,top,mode);var p=a.Pose;
                Check(p.X>=.65&&p.X<b.W-.65&&p.Jump>=0,"Actor outside viewport",t);
                Check(i==0||Math.Abs(p.X-prev.Pose.X)<.12,"Actor teleported laterally",t);
                Check((top&&t<entry)||p.Jump<=.44,"Actor climbed above the lower rim",t);
                Check(a.PixelReveal<=.001||!StartSparkRimStory.InHead(p.Pix,p.X,p.Jump),"Pixel clipped the head",t);
                Check(!p.Caught||(p.Pix-p.Grip).Length<1e-8,"Pixel broke its attachment",t);
                Check(i==0||a.PixelReveal<.98||prev.PixelReveal<.98||(p.Pix-prev.Pose.Pix).Length<(top&&t<entry?Math.Max(.24,b.H*.016):.24),"Visible pixel jumped",t);
                for(int limb=0;limb<2;limb++)StartSparkRimRig.Verify(p,StartSparkRimRig.Sample(p,a.ActingClock,right,limb));
                if(t<entry){stuntSeen|=p.Slide>.5||Math.Abs(a.Roll)>30;landed|=a.Impact>.82;}
                if(t>entry+.2&&t<entry+CatchTime)
                {
                    travel+=Math.Abs(p.X-prev.Pose.X);
                    if(!airborne&&p.Jump>.11&&p.HighReach>.20){airborne=true;hops++;}
                    if(p.Jump<.02)airborne=false;
                    idle=p.Walk<.20&&p.Reach<.2?idle+1:0;
                    longestIdle=Math.Max(idle,longestIdle);
                }
                prev=a; count++;
            }
            Check(stuntSeen==(mode==SparkLanding.Tumble)&&landed,"Landing variants are not distinct");
            Check(hops>=8&&longestIdle<112&&travel>=6,$"Chase didn't keep moving (hops={hops}, idleFrames={longestIdle}, travel={travel:F1})");
            var last=At(b,end,right,top,mode).Pose;
            Check(last.Caught&&Math.Abs(last.X-(right?b.W-Home:Home))<1e-6,"Missing catch or return");
        }
        File.WriteAllText(report,$"PASS {count} frames; both sides, four landings, reactions and continuous chase. {Duration(false):F2}/{Duration(true):F2}s.");
    }
}
