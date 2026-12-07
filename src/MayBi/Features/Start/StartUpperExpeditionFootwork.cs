using System;
using System.Windows;

namespace MayBi;

// Upper corners remain a hanging/drop story. Ground contact is expressed in
// world coordinates so the body can absorb weight without dragging a boot.
internal static class StartUpperExpeditionFootwork
{
    internal static StartExpeditionSample Apply(int scene,double p,Point home,Point floor,double scale,StartExpeditionSample pose)
    {
        if(scene>=StartExpeditionChoreography.LongCount || floor.Y<home.Y)return pose;
        double side=floor.X<home.X?-1:1;
        Point a=floor+new Vector(-9,40.8)*scale;
        Point b=floor+new Vector(9,40.8)*scale;
        if(p>=.175 && p<.214)
        {
            // The leading sole touches first; the second leg finishes absorbing
            // the fall while the first remains at exactly the same screen pixel.
            double airborne=1-Ease(Unit(p,.175,.185));
            double second=1-Ease(Unit(p,.185,.191));
            double load=Pulse(p,.185,.192,.205);
            double shift=Pulse(p,.195,.205,.214);
            Point center=p<.185?pose.Center:floor+new Vector(side*(2.5*shift-1.5*load),3*load)*scale;
            Point lead=side>0?b:a;
            Point trail=side>0?a:b;
            lead+=new Vector(0,pose.Center.Y-floor.Y)*airborne;
            trail+=new Vector(0,-5*scale*second+(pose.Center.Y-floor.Y)*airborne);
            return pose with {Center=center,Walk=0,Dangle=0,
                Squash=.85*load,Tilt=side*(-3*load+2*shift),
                LeftSole=side>0?trail:lead,RightSole=side>0?lead:trail,
                LeftSoleAngle=side>0?-side*7*second:side*5*airborne,
                RightSoleAngle=side>0?side*5*airborne:-side*7*second};
        }
        if(p<.85 || p>=1)return pose;
        Point brace=floor+new Vector(-side*4,3)*scale;
        Point hang=home+new Vector(side*12,30)*scale;
        if(p<.875)
        {
            double t=Unit(p,.85,.875),s=Ease(t);
            Point left=a,right=b;
            // A short gathering step precedes the push. The other sole is pinned.
            if(side>0)right+=new Vector(-side*7*s,-5*Math.Sin(t*Math.PI))*scale;
            else left+=new Vector(-side*7*s,-5*Math.Sin(t*Math.PI))*scale;
            return pose with {Center=Mix(floor,brace,s),Walk=0,Squash=.55*s,
                Tilt=-side*4*s,FirstHand=0,SecondHand=0,Grip=0,Dangle=0,
                LeftSole=left,RightSole=right,LeftSoleAngle=0,RightSoleAngle=0};
        }
        if(p<.935)
        {
            double t=Unit(p,.875,.935);
            Point center=Mix(brace,hang,t)+new Vector(0,-22*Math.Sin(t*Math.PI))*scale;
            double catchA=Ease(Unit(p,.917,.930)),catchB=Ease(Unit(p,.925,.935));
            double tuck=Math.Sin(t*Math.PI);
            return pose with {Center=center,Walk=0,Squash=-.35*Math.Sin(t*Math.PI),
                Tilt=-side*5*Math.Sin(t*Math.PI),Grip=Math.Max(catchA,catchB),
                FirstHand=catchA,SecondHand=catchB,Dangle=0,
                LeftSole=center+new Vector(-9-side*5*tuck+(side>0?4:-3)*(1-t),40.8-9*tuck-3*(1-t))*scale,
                RightSole=center+new Vector(9+side*4*tuck+(side>0?-3:-4)*(1-t),40.8-6*tuck-3*(1-t))*scale,
                LeftSoleAngle=side*12*tuck,RightSoleAngle=-side*9*tuck};
        }
        double climb=Ease(Unit(p,.935,1));
        Point lifted=Mix(hang,home,climb);
        double knee=Pulse(p,.935,.960,.985);
        double releaseA=1-Ease(Unit(p,.969,.991));
        double releaseB=1-Ease(Unit(p,.978,1));
        return pose with {Center=lifted,Walk=0,Grip=Math.Max(releaseA,releaseB),
            FirstHand=releaseA,SecondHand=releaseB,Dangle=0,
            Squash=-.25*knee,Tilt=side*3*knee,
            LeftSole=lifted+new Vector(-9-side*4*knee,40.8-12*knee)*scale,
            RightSole=lifted+new Vector(9+side*4*knee,40.8-7*knee)*scale,
            LeftSoleAngle=side*11*knee,RightSoleAngle=-side*8*knee};
    }

    private static Point Mix(Point a,Point b,double t)=>a+(b-a)*t;
    private static double Unit(double p,double a,double b)=>Math.Clamp((p-a)/(b-a),0,1);
    private static double Ease(double t)=>t*t*(3-2*t);
    private static double Pulse(double p,double a,double b,double c)=>p<b?Ease(Unit(p,a,b)):1-Ease(Unit(p,b,c));
}
