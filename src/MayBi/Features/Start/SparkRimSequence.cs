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
private const double CatchMark=.24;
    private static readonly (double Time,double Value)[] Path =
    [
        (0,0),(1.64,.075),(3.13,.075),(4.45,.24),(5.31,.34),(7.07,.50),(7.91,.50),
        (9.37,.69),(10.60,.76),(11.16,.78),(12.85,.965),(13.74,1),
        (15.46,.81),(16.24,.69),(17.10,.69),(18.88,.45),(19.85,.34),
        (21.40,.16),(22.85,.088),(23.80,.088),(25.25,CatchMark),(Chase,CatchMark)
    ];
    // Pixel trajectory is in monitor space. It doesn't read Spark's position,
    // speed, jumps or ledge animation. The two tracks meet at the catch mark.
    private static readonly (double Time,double Share,double Margin,double Height)[] Flight =
    [
        (0,0,1.12,PixelStartY),(.72,.15,.44,3.49),(1.69,.09,.60,3.08),
        (2.10,.075,.83,2.43),(2.56,.075,1.05,4.80),(3.18,.19,.18,5.59),
        (4.57,.25,.77,2.60),(5.14,.42,.69,3.90),(6.44,.66,.03,5.62),
        (7.48,.50,-.89,2.46),(8.41,.72,.10,5.70),(9.66,.89,.14,4.20),
        (10.93,.77,.82,2.48),(11.43,.88,.72,3.74),(12.20,1,.59,5.85),
        (13.36,.996,-.93,2.45),(14.29,.875,-.83,4.46),(15.67,.52,.51,6.38),
        (16.65,.69,-.83,2.49),(17.34,.48,-.27,5.02),(18.51,.25,-.10,5.66),
        (19.94,.322,-.79,2.56),(20.89,.10,-.19,5.37),(21.63,.036,-.18,4.18),
        (23.44,.088,.83,2.46),(24.39,.318,.30,4.78),(24.91,.284,.68,3.22),
        (25.34,CatchMark,.92,2.38),(25.61,CatchMark,.92,.34),(CatchTime,CatchMark,.62,.34)
    ];
    private static readonly (double Time,double Value)[] TurnBias =
    [
        (0,1),(.60,1),(1.51,.30),(3.13,.27),(3.57,1),(4.48,.39),(5.51,1),
        (7.07,.33),(7.99,.34),(8.29,1),(10.56,.35),(11.33,1),(12.97,.33),
        (13.71,.35),(14.26,1),(16.21,.31),(17.10,.34),(17.51,1),
        (19.47,.36),(20.35,.54),(21.14,1),(22.85,.26),(23.89,.35),(24.7,1),
        (25.31,.32),(Chase,.25)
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


    private static double Span(StartSparkRimBounds b)=>Math.Max(.02,b.W-RunStart-1.10);
    private static Point3D Fly(StartSparkRimBounds b,double t)
    {
        // Interpolate every coordinate against the same scene clock. Deliberate
        // loops/retreats on this track continue even when Spark stops under it.
        var a=Flight[0];
        for(int i=1;i<Flight.Length;i++)
        {
            var z=Flight[i];
            if(t<=z.Time)
            {
                double q=S(t,a.Time,z.Time);
                double x=RunStart+Span(b)*(a.Share+(z.Share-a.Share)*q)+a.Margin+(z.Margin-a.Margin)*q;
                double y=a.Height+(z.Height-a.Height)*q;
                // Tiny autonomous flutter; smoothly gone before the catch.
                y+=.115*Math.Sin(t*13.7)*S(t,0,.45)*(1-S(t,24.63,25.3));
                return new(Math.Clamp(x,.081,b.W-.081),Math.Clamp(y,.15,b.H-.081),.39-.075*S(t,25.61,CatchTime));
            }
            a=z;
        }
        return new(RunStart+Span(b)*CatchMark+.62,.34,.315);
    }

    private static (double X,double Speed,double Steps) Track(double t)
    {
        double progress=0;
        static double Rate(int i)=>(Path[i+1].Value-Path[i].Value)/(Path[i+1].Time-Path[i].Time);
        static double Tangent(int i)
        {
            if(i==0||i==Path.Length-1)return 0;
            double a=Rate(i-1),b=Rate(i);
            return a*b>0?2*a*b/(a+b):0;
        }
        for(int i=1;i<Path.Length;i++)
        {
            var a=Path[i-1];var b=Path[i];
            double dt=b.Time-a.Time,d=b.Value-a.Value;
            if(t<=b.Time)
            {
                double q=Math.Clamp((t-a.Time)/dt,0,1),q2=q*q,q3=q2*q;
                double m0=Tangent(i-1),m1=Tangent(i);
                double x=a.Value+d*(3*q2-2*q3)+dt*((q3-2*q2+q)*m0+(q3-q2)*m1);
                double speed=(6*q-6*q2)*d/dt+(3*q2-4*q+1)*m0+(3*q2-2*q)*m1;
                return (x,speed,progress+Math.Abs(x-a.Value));
            }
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
            // The pixel takes its own dive, before the robot has finished descending.
            pixY+=(PixelStartY-pixY)*(top?S(t,1.55,3.85):S(t,2.10,entry));
            // Keep the prop ahead throughout the fall, including the window resizing.
            double ingress=S(t,.01,.49);
            double pixX=(right?3.62-1.498*ingress:.082+2.04*ingress)+(RunStart+Flight[0].Margin-2.122)*S(t,1.25,entry)+.29*P(t,.75,1.06,1.66);
            if(top)pixX+=.69*P(t,2.1,2.92,entry);
            var pixel=Prop(pixX,pixY);
            var p=Pose(x,lift,yaw,look,entryTilt,step,step*3,0,pixel,pixel,false,beat)
                with{Physical=true,Spread=spread,Compression=impact,Slide=slide,MotionDirection=right?-1:1};
            return new(p,t,S(t,.07,.28),lean,face,right?-roll:roll,impact);
        }

        double span=Span(b);
        // Blend the final run into a turn, carry, and settle without a long hold.
        double run=Math.Min(k,Chase), c=Math.Max(0,k-Chase);
        var (u,speed,steps)=Track(run);
        double px=RunStart+span*u, carry=S(c,.34,3.84), xRun=px+(Home-px)*carry;
        double cadence=Math.Min(span*13,82),stride=S(Math.Abs(speed)*span,0,1.30),phase=steps*cadence;
        double facing=38-116*S(k,13.54,14.26)+156*S(k,23.50,24.22);
        double turn=facing*Value(TurnBias,run)+27*P(k,0,1,3.3)
            +15*S(k,25.05,CatchTime)-96*S(c,0,.55)+70*S(c,3.25,4.21);
        double walk=Math.Max(stride,P(c,.15,1.83,4.03));
        if(c>0)phase+=(px-xRun)*Math.Min(13,82/span);
        double direction=Math.Clamp(speed*span/.35,-1,1);
        if(c>0)direction=-S(c,0,.4);
        double hop=0, reach=0, squash=0;
        foreach(var (a,z,peak) in Leaps)
        {
            hop+=Arc(k,a,z,peak);
            reach=Math.Max(reach,P(k,a-.11,a+(z-a)*.57,z+.08));
            squash=Math.Max(squash,.58*P(k,a-.19,a-.025,a+.065)+.79*P(k,z-.057,z+.078,z+.27));
        }

        double clamp=S(k,25.55,CatchTime);
        double handTurn=S(c,.08,.59);
        var orientation=StartSparkRimRig.AroundY(turn*(right?-1:1));
        var carried=orientation.Transform(new Vector3D(right?-.49:.49,0,.19));
        double sign=right?-1:1;
        var grip=new Point3D(xRun+.62+((carried.X*sign)-.62)*handTurn,.34+.025*P(c,.1,.45,.81),.315+(carried.Z-.315)*handTurn);
        var pixelNow=k<CatchTime?Fly(b,k):grip;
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

    private static void VerifyTraversal()
    {
        foreach(int width in new[]{1280,1920,2560,3440,5120})
        {
            var stage=StartSparkRimBounds.Fit(width,272,false,34);
            double entry=Entry(false), actorMax=0, pixelMax=0, split=0, movedWhileStanding=0;
            var prev=At(stage,entry,false,false).Pose;
            for(int frame=1;frame<=(int)(25.4*120);frame++)
            {
                var p=At(stage,entry+frame/120d,false,false).Pose;
                actorMax=Math.Max(actorMax,p.X);pixelMax=Math.Max(pixelMax,p.Pix.X);
                split=Math.Max(split,Math.Abs(p.X-p.Pix.X));
                if(Math.Abs(p.X-prev.X)<1e-7)movedWhileStanding+=(p.Pix-prev.Pix).Length;
                prev=p;
            }
            if(actorMax<stage.W*.92||pixelMax<stage.W*.92||split<stage.W*.13||movedWhileStanding<.80)
                throw new InvalidOperationException($"Viewport coverage or independent flight failed at {width}: actor {actorMax:F2}, pixel {pixelMax:F2}, separation {split:F2}, standstill-flight {movedWhileStanding:F2}");
        }
    }

    internal static void Verify(string report)
    {
        int count=0;
        VerifyTraversal();
        foreach(var (w,h) in new[]{(340,250),(720,272),(720,1050),(720,2080),(580,298),(320,630),(1280,272),(2560,272),(5120,272)})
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
                Check(i==0||Math.Abs(p.X-prev.Pose.X)<Math.Max(.12,b.W*.008),"Actor teleported laterally",t);
                Check((top&&t<entry)||p.Jump<=.44,"Actor climbed above the lower rim",t);
                Check(a.PixelReveal<=.001||!StartSparkRimStory.InHead(p.Pix,p.X,p.Jump),"Pixel clipped the head",t);
                Check(!p.Caught||(p.Pix-p.Grip).Length<1e-8,"Pixel broke its attachment",t);
                Check(i==0||a.PixelReveal<.98||prev.PixelReveal<.98||(p.Pix-prev.Pose.Pix).Length<(top&&t<entry?Math.Max(.24,b.H*.016):Math.Max(.24,b.W*.009)),"Visible pixel jumped",t);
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
            Check(hops>=8&&longestIdle<126&&travel>=Math.Min(6,b.W*.52),$"Chase didn't keep moving (hops={hops}, idleFrames={longestIdle}, travel={travel:F1})");
            var last=At(b,end,right,top,mode).Pose;
            Check(last.Caught&&Math.Abs(last.X-(right?b.W-Home:Home))<1e-6,"Missing catch or return");
        }
        File.WriteAllText(report,$"PASS {count} frames; both sides, four landings, reactions, full-width chase and independent pixel flight. {Duration(false):F2}/{Duration(true):F2}s.");
    }
}
