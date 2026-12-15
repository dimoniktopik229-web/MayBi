using System;
using System.IO;
using System.Windows.Media.Media3D;

namespace MayBi;

internal readonly record struct SparkRimMoment(StartSparkRimPose Pose,double ActingClock,double PixelReveal,double EntryLean);

internal static class SparkRimSequence
{
    internal const double Lead=2.5, Feint=2.2, Epilogue=7.85;
    internal static double Entry(bool fromTop)=>fromTop?4.6:2.85;
    internal static double Duration(bool fromTop)=>Entry(fromTop)+Lead+StartSparkRimStory.End+Feint+Epilogue;
    private static double S(double t,double a,double b)=>StartSparkRimStory.Ease((t-a)/(b-a));
    private static double Pulse(double t,double a,double m,double b)=>StartSparkRimRig.Pulse(t,a,m,b);

    internal static SparkRimMoment At(StartSparkRimBounds b,double t,bool right,bool top)
    {
        double sign=right?-1:1,entry=Entry(top),k=t-entry;
        if(k<0)
        {
            var ready=StartSparkRimStory.At(b,0,right);
            // The native surface is initially full-height for an upper ledge.
            // For either entry the horizontal start is aligned to the corner's seat.
            double stand=top?Math.Max(.23,b.H-1.88):.22;
            double lift;
            if(top)
                lift=stand*(1-.16*S(t,1.05,2.63)-.84*S(t,2.61,4.19));
            else
                lift=stand*(1-S(t,2.01,2.50))+.13*Pulse(t,1.88,2.15,2.61);
            double acclimate=Pulse(t,.08,.68,1.23)-.8*Pulse(t,1.02,1.53,2.12);
            double brace=top?Pulse(t,1.05,2.35,3.20):Pulse(t,1.63,1.97,2.47);
            double fall=top?Pulse(t,2.35,3.38,4.20):Pulse(t,1.98,2.28,2.61);
            double impact=top?Pulse(t,4.02,4.22,4.58):Pulse(t,2.28,2.51,2.84);
            var pose=ready with{
                Jump=Math.Max(0,lift),
                X=ready.X-sign*.13*(1-S(t,top?2.05:1.82,top?4.27:2.62)),
                Yaw=sign*(18*acclimate+25*brace),Gaze=sign*24*acclimate,
                Tilt=-14*brace+12*impact,Reach=.66*brace+.30*fall,
                Beat=top?(t<2.56?"Удерживается на верхнем уступе":"Отпускает край и спускается вниз"):
                    (t<1.88?"Осматривается на нижнем уступе":"Быстро спрыгивает на нижнюю рамку")};
            return new(pose,t,0,18*brace-13*fall+17*impact);
        }
        if(k<Lead)
        {
            var ready=StartSparkRimStory.At(b,0,right);
            double meander=Pulse(k,.10,.87,1.60)-.55*Pulse(k,1.50,1.88,Lead);
            var q=ready.Pix+new Vector3D(sign*.24*meander,.71*Pulse(k,.35,1.46,Lead),0);
            q.X=Math.Clamp(q.X,StartSparkRimStory.R,b.W-StartSparkRimStory.R);
            return new(ready with{Pix=q,Yaw=sign*24*meander,Gaze=sign*23*meander,
                Tilt=15*Pulse(k,.28,1.46,Lead),Beat="Пиксель дразнит Искру"},k*.65,S(k,.10,.49),0);
        }
        double c=k-Lead;
        const double standOff=3.83;
        if(c>=standOff&&c<standOff+Feint)
        {
            double q=c-standOff;
            var pose=StartSparkRimStory.At(b,standOff,right);
            var p=pose.Pix+new Vector3D(sign*.30*Pulse(q,0,.86,Feint),.45*Pulse(q,0,1.08,Feint),0);
            p.X=Math.Clamp(p.X,StartSparkRimStory.R,b.W-StartSparkRimStory.R);
            p.Y=Math.Min(b.H-StartSparkRimStory.R,p.Y);
            double assess=Pulse(q,0,.63,Feint);
            return new(pose with{Pix=p,Walk=0,Yaw=pose.Yaw+sign*19*assess,Gaze=pose.Gaze+sign*9*assess,
                Tilt=pose.Tilt+9*assess,Beat="После промаха замирает и выжидает"},standOff,1,4*assess);
        }
        double baseTime=c-(c>=standOff+Feint?Feint:0);
        if(baseTime<=StartSparkRimStory.End)
            return new(StartSparkRimStory.At(b,baseTime,right),baseTime,1,0);

        double end=baseTime-StartSparkRimStory.End;
        var caught=StartSparkRimStory.At(b,StartSparkRimStory.End,right);
        var home=StartSparkRimStory.At(b,0,right);
        double soFar=S(end,3.12,6.44);
        double x=caught.X+(home.X-caught.X)*soFar;
        double turn=-sign*111*S(end,2.24,3.22)+sign*111*S(end,6.14,7.12);
        double walk=S(end,3.12,3.45)*(1-S(end,6.09,6.44));
        double peep=Pulse(end,.15,1.2,2.41);
        // Fade from the catch to a carry socket local to the turning shoulder.
        // The pixel follows the palm while the body turns back toward the ledge.
        var plantedGrip=caught.Grip+new Vector3D(x-caught.X,-.024*peep,.04*peep);
        var turnMatrix=StartSparkRimRig.AroundY(caught.Yaw+turn);
        var carryGrip=new Point3D(x,.31,0)+turnMatrix.Transform(new Vector3D(sign*.463,0,.19));
        var grip=plantedGrip+(carryGrip-plantedGrip)*S(end,2.25,3.03);
        var held=caught with{X=x,Yaw=caught.Yaw+turn,Gaze=caught.Gaze+sign*9*peep,Tilt=caught.Tilt-7*peep,
            Walk=walk,Phase=Math.Abs(x-caught.X)*19,Grip=grip,Pix=grip,
            Beat=end<2.6?"Разглядывает пойманный пиксель":end<6.44?"Несёт пиксель обратно к углу":"Останавливается у края"};
        return new(held,7.8+end,1,4*peep);
    }

    internal static void Verify(string report)
    {
        int count=0;
        foreach(var (w,h) in new[]{(340,250),(720,272),(720,1050),(720,2080),(580,298),(320,630)})
        foreach(bool top in new[]{false,true}) foreach(bool right in new[]{false,true})
        {
            var b=StartSparkRimBounds.Fit(w,h);
            double end=Duration(top);
            if(end<20)throw new InvalidOperationException("Scene shorter than twenty seconds.");
            var prev=At(b,0,right,top);var start=prev.Pose;
            for (int i=0;i<=(int)(end*120);i++)
            {
                double t=i/120d;var a=At(b,t,right,top);var p=a.Pose;
                void Assert(bool yes,string message){if(!yes)throw new InvalidOperationException($"{message}: {w}x{h}, {t:F3}, top={top}, right={right}");}
                Assert(i==0||Math.Abs(p.X-prev.Pose.X)<.12,"Actor teleported laterally");
                Assert(top||p.Jump<=.41,"Lower departure left the rim");
                Assert(t<Entry(top)||p.Jump<=.41,"Actor climbed during the floor scene");
                Assert(t>=Entry(top)||a.PixelReveal==0,"Pixel appeared during the ledge descent");
                Assert(a.PixelReveal<=.001||!StartSparkRimStory.InHead(p.Pix,p.X,p.Jump),"Visible pixel clipped the head");
                Assert(!p.Caught||(p.Pix-p.Grip).Length<1e-8,"Pixel broke its attachment");
                Assert(i==0||a.PixelReveal<.98||prev.PixelReveal<.98||(p.Pix-prev.Pose.Pix).Length<.10,"Visible pixel jumped");
                prev=a; count++;
            }
            var last=At(b,end,right,top).Pose;
            if(!last.Caught||Math.Abs(last.X-StartSparkRimStory.At(b,0,right).X)>1e-6||(top&&start.Jump<1.35))
                throw new InvalidOperationException("Ledge origin or return is incorrect.");
        }
        File.WriteAllText(report,$"PASS {count} long-scene samples, both sides, upper and lower entries. Durations: {Duration(false):F2}/{Duration(true):F2}s.");
    }
}
