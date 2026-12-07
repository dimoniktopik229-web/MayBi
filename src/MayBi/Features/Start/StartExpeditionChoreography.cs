using System;
using System.Windows;

namespace MayBi;

internal readonly record struct StartExpeditionSample(
    Point Center, double Walk = 0, double Grip = 0, double Curiosity = 0,
    double Look = 0, double Squash = 0, int Prop = 0,
    double FirstHand = -1, double SecondHand = -1, double Dangle = 0, double Tilt = 0, double LookDown = 0, bool LowerPose = false, double LeftBootGrip = 0, double RightBootGrip = 0,
    double LeftLift = 0, double RightLift = 0, double Wave = 0, double Seat = 0,
    Point? LeftSole = null, Point? RightSole = null, double LeftSoleAngle = 0, double RightSoleAngle = 0);

internal static class StartExpeditionChoreography
{
    internal const int LongCount = 4, ShortCount = 2;

    internal static int DurationMilliseconds(int scene) => scene switch
    {
        0 => 22800, // Two stops along the windows.
        1 => 18900, // Signal to the person on the other side of the glass.
        2 => 20400, // Catch the loose pixel before it rolls away.
        3 => 23600, // Make the rounds with a little light.
        4 => 2800,  // Peek down from the edge.
        _ => 3200   // Stretch and kick the toes out.
    };

    internal static (Point Left,Point Right) LedgeGrip(string corner)
    {
        bool left=CornerStartLayout.Left(corner),top=CornerStartLayout.Top(corner);
        var ledge=CornerStartLayout.Contour(new Rect(0,0,60,60),0,corner);
        return (At(left?19:17),At(left?43:41));

        Point At(double x)
        {
            double inside=top?1:59,outside=top?61:-1;
            for(int i=0;i<12;i++)
            {
                double mid=(inside+outside)/2;
                if(ledge.FillContains(new Point(x,mid)))inside=mid;
                else outside=mid;
            }
            return new(x,inside);
        }
    }

    internal static StartExpeditionSample Sample(int scene, double progress, Point home, Point floor, Point visit, Point survey, double scale)
    {
        double p = Math.Clamp(progress, 0, 1);
        var pose=SamplePose(scene,p,home,floor,visit,survey,scale);
        return StartUpperExpeditionFootwork.Apply(scene,p,home,floor,scale,pose);
    }

    private static StartExpeditionSample SamplePose(int scene,double p,Point home,Point floor,Point visit,Point survey,double scale)
    {
        double side = floor.X < home.X ? -1 : 1;
        double edge = floor.Y < home.Y ? -1 : 1;
        if(edge<0 && (scene>=LongCount || p<.214 || p>=.85))
            return Lower(scene,p,home,floor,side,scale);
        if (scene >= LongCount)
        {
            double reveal = Pulse(p, .04, .32, .94);
            if (scene == 4)
                return new(home+new Vector(side*9*reveal,edge*15*reveal)*scale,
                    Grip:reveal, Curiosity:Pulse(p,.26,.51,.79), Look:side*(2*Ease(Unit(p,.30,.74))-1));

            double kick = Pulse(p,.36,.45,.54)-Pulse(p,.54,.63,.72);
            return new(home+new Vector(side*14*reveal,edge*9*reveal)*scale,
                Walk:kick, Grip:reveal*.52, Look:-side*.4, Squash:-.5*reveal);
        }

        // Each hand finds the real contour before the body settles beneath it.
        // Lower corners climb inward onto the desktop instead of leaving the monitor.
        Point hang = home+new Vector(side*12,edge>0?56:-54)*scale;
        if (p < .15)
        {
            double lower = Ease(Unit(p,.045,.085));
            Point center = Mix(home,hang,lower);
            if(edge<0) center += new Vector(0,-14*Ease(Unit(p,0,.023))*(1-lower))*scale;
            double anticipation = Pulse(p,0,.023,.045);
            center += new Vector(-side*3*anticipation,-3*anticipation)*scale;
            double first = Ease(Unit(p,.022,.047))*(1-Ease(Unit(p,.115,.135)));
            double second = Ease(Unit(p,.040,.065))*(1-Ease(Unit(p,.135,.15)));
            double hangBeat = Pulse(p,.065,.095,.15);
            double downLook = Ease(Unit(p,.065,.095))*(1-Ease(Unit(p,.135,.175)));
            return new(center, Grip:Math.Max(first,second), Look:side*.3,
                Squash:.45*anticipation-.35*lower, FirstHand:first, SecondHand:second,
                Dangle:hangBeat*Math.Sin(Unit(p,.065,.15)*Math.PI*2),
                Tilt:side*(-3*anticipation+5*Pulse(p,.115,.134,.15)), LookDown:downLook);
        }
        if (p < .185)
        {
            double t = Unit(p,.15,.185);
            Point falling = Mix(hang,floor,t*t);
            if(edge<0) falling += new Vector(0,-4*t*(1-t)*40*scale);
            return new(falling, Walk:.22*Math.Sin(t*Math.PI), Look:side*.3,
                Squash:-.35*(1-t)-.25*Math.Sin(t*Math.PI), FirstHand:0, SecondHand:0,
                Dangle:.35*Math.Sin(t*Math.PI), Tilt:side*4*Math.Sin(t*Math.PI),
                LookDown:1-Ease(Unit(p,.135,.175)));
        }
        if (p < .214)
        {
            double compression = Pulse(p,.185,.191,.199);
            double rebound = Pulse(p,.198,.204,.214);
            return new(floor+new Vector(side*2*rebound,-5*rebound)*scale,
                Look:side*.25, Squash:.95*compression-.25*rebound,
                Dangle:.2*rebound, Tilt:-side*4*rebound);
        }
        if (p >= .85)
        {
            Point returnHang = home+new Vector(side*12,edge*30)*scale;
            if (p < .945) return Jump(floor,returnHang,Unit(p,.85,.945),44*scale,-side);
            return new(Mix(returnHang,home,Ease(Unit(p,.945,1))), Grip:Pulse(p,.93,.964,1), Look:-side*.28, Squash:-.35*Pulse(p,.93,.96,1));
        }

        return scene switch
        {
            0 => Scout(p,floor,visit,survey,scale),
            1 => Signal(p,floor,side,edge,scale),
            2 => CatchPixel(p,floor,side,edge,scale),
            _ => Patrol(p,floor,side,edge,scale)
        };
    }

    // The lower shell is a platform, not an inverted hanging bar. Feet load its
    // visible inner contour independently; the inside hand braces below the face.
    private static StartExpeditionSample Lower(int scene,double p,Point home,Point floor,double side,double scale)
    {
        string corner=side>0?"BottomLeft":"BottomRight";
        var lips=LedgeGrip(corner);
        double lipY=(side>0?lips.Right.Y:lips.Left.Y)-30;
        Point upright=home+new Vector(side*8,lipY-36)*scale;
        Point seated=upright+new Vector(0,13)*scale;
        Point peek=home+new Vector(side*22,-20)*scale;
        double first=0,second=0,hand=0,wave=0,seat=0,liftA=0,liftB=0;
        Point center;
        if(scene>=LongCount)
        {
            double reveal=Pulse(p,0,.20,1);
            center=Mix(home,scene==4?peek:seated,reveal);
            hand=Pulse(p,.10,.23,.91);
            if(scene==4) wave=Pulse(p,.30,.44,.74);
            else {seat=reveal;first=reveal;second=reveal;liftA=8*Pulse(p,.30,.40,.51);liftB=8*Pulse(p,.53,.64,.76);}
        }
        else if(p<.214) return LowerDeparture(p,home,floor,side,scale,lips);
        else if(p<.925) return LowerArrival(p,home,floor,side,scale,lips);
        else
        {
            center=p<.962?Mix(upright,seated,Ease(Unit(p,.925,.962))):Mix(seated,home,Ease(Unit(p,.962,1)));
            seat=Pulse(p,.925,.962,1);hand=1-Ease(Unit(p,.966,1));
            first=1-Ease(Unit(p,.965,.988));second=1-Ease(Unit(p,.949,.976));
        }
        return new(center,Look:side*.45,Curiosity:scene==4?Pulse(p,.2,.4,.8)*.35:0,
            FirstHand:side>0?hand:0,SecondHand:side<0?hand:0,LowerPose:true,
            LeftBootGrip:side>0?first:second,RightBootGrip:side>0?second:first,
            LeftLift:side>0?liftA:liftB,RightLift:side>0?liftB:liftA,Wave:wave,Seat:seat);
    }

    // Soles are authored in screen coordinates: moving the torso never drags a support foot.
    private static StartExpeditionSample LowerDeparture(double p,Point home,Point floor,double side,double scale,(Point Left,Point Right) lips)
    {
        Point World(Point v)=>home+new Vector(v.X-30,v.Y-30)*scale;
        Point outer=World(side>0?lips.Left:lips.Right),inner=World(side>0?lips.Right:lips.Left);
        double y=(side>0?lips.Right.Y:lips.Left.Y)-30;
        Point ready=home+new Vector(side*8,y-36)*scale;
        Point loaded=ready+new Vector(-side*5,3)*scale;
        Point stepCenter=home+new Vector(side*22,y-43)*scale;
        Point firstFloor=floor+new Vector(-side*9,40.8)*scale;
        Point secondFloor=floor+new Vector(side*9,40.8)*scale;
        Point restA=home+new Vector(-side*9,40.8)*scale;
        Point restB=home+new Vector(side*9,40.8)*scale;
        Point a,b,center;double tilt=0,squash=0;
        if(p<.074)
        {
            double t=Ease(Unit(p,.030,.074));
            center=Mix(home,ready,Ease(Unit(p,.018,.074)));
            center+=new Vector(-side*3,-2)*scale*Pulse(p,0,.023,.045);
            a=FootArc(restA,outer,t,12*scale);b=FootArc(restB,inner,Ease(Unit(p,.055,.105)),9*scale);
        }
        else if(p<.115)
        {
            double t=Ease(Unit(p,.082,.115));center=Mix(ready,loaded,t);
            a=outer;b=FootArc(restB,inner,Ease(Unit(p,.055,.105)),9*scale);
            tilt=-side*5*t;squash=.65*t;
        }
        else if(p<.166)
        {
            double t=Ease(Unit(p,.115,.166));center=Mix(loaded,stepCenter,t);
            a=outer;b=FootArc(inner,inner+new Vector(side*35,-13)*scale,t,13*scale);
            tilt=side*6*t;squash=.65*(1-t);
            // The old support pushes off only after the new support has landed.
        }
        else if(p<.195)
        {
            double t=Ease(Unit(p,.176,.195));
            Point weightCenter=stepCenter+new Vector(side*3,1)*scale;
            center=p<.176?Mix(stepCenter,weightCenter,Ease(Unit(p,.166,.176))):
                Mix(weightCenter,floor+new Vector(-side*18,1)*scale,t);
            b=inner+new Vector(side*35,-13)*scale;
            a=FootArc(outer,firstFloor,t,14*scale);
            tilt=side*(p<.176?6-2*Ease(Unit(p,.166,.176)):4*(1-t));
        }
        else
        {
            double t=Ease(Unit(p,.199,.214));center=Mix(floor+new Vector(-side*18,1)*scale,floor,Ease(Unit(p,.195,.214)));
            a=firstFloor;b=FootArc(inner+new Vector(side*35,-13)*scale,secondFloor,t,10*scale);
        }
        double hand=Pulse(p,.025,.060,.15);
        return new(center,Look:side*.45,Squash:squash,Tilt:tilt,LowerPose:true,
            FirstHand:side>0?hand:0,SecondHand:side<0?hand:0,
            LeftBootGrip:side>0?(p>=.074&&p<.176?1:0):(p>=.105&&p<.115?1:0),
            RightBootGrip:side>0?(p>=.105&&p<.115?1:0):(p>=.074&&p<.176?1:0),
            LeftLift:side>0?14*Pulse(p,.176,.185,.195):0,
            LeftSole:side>0?a:b,RightSole:side>0?b:a);
    }

    private static StartExpeditionSample LowerArrival(double p,Point home,Point floor,double side,double scale,(Point Left,Point Right) lips)
    {
        // Reverse the actual contacts, including double support, instead of sliding both feet up.
        double q=.214-(.214-.105)*Ease(Unit(p,.85,.913));
        var pose=LowerDeparture(q,home,floor,side,scale,lips);
        if(p>.913)
        {
            double y=(side>0?lips.Right.Y:lips.Left.Y)-30;
            Point upright=home+new Vector(side*8,y-36)*scale;
            // Both contacts have arrived. Only the torso settles over them.
            pose=pose with {Center=Mix(pose.Center,upright,Ease(Unit(p,.913,.925)))};
        }
        return pose;
    }

    private static Point FootArc(Point from,Point to,double t,double height)=>Mix(from,to,t)+new Vector(0,-height*Math.Sin(Math.PI*t));

    private static StartExpeditionSample Scout(double p, Point floor, Point visit, Point survey,double scale)
    {
        if (p < .345) return Walk(floor,visit,Unit(p,.214,.345),4,scale);
        if (p < .449) return Inspect(visit,Unit(p,.345,.449));
        if (p < .535) return Walk(visit,survey,Unit(p,.449,.535),3,scale);
        if (p < .652) return Inspect(survey,Unit(p,.535,.652));
        return Walk(survey,floor,Unit(p,.652,.85),5,scale);
    }

    private static StartExpeditionSample Signal(double p, Point floor, double side, double edge, double scale)
    {
        Point approach = floor+new Vector(side*56,edge*10)*scale;
        if (p < .30) return Walk(floor,approach,Unit(p,.214,.30),2,scale);
        if (p > .71) return Walk(approach,floor,Unit(p,.71,.85),3,scale);

        double taps = Pulse(p,.376,.405,.441)+Pulse(p,.471,.503,.54);
        double wave = Pulse(p,.565,.619,.685);
        double lean = Pulse(p,.30,.472,.71);
        return new(approach+new Vector(0,-5*lean*scale), Grip:Math.Max(taps,.77*wave),
            Curiosity:lean, Look:0, Squash:.65*taps-.18*wave, Prop:1);
    }

    private static StartExpeditionSample CatchPixel(double p, Point floor, double side, double edge, double scale)
    {
        Point chase = floor+new Vector(side*112,edge*14)*scale;
        Point catchPoint = chase+new Vector(-side*35,edge*11)*scale;
        if (p < .293) return new(floor, Curiosity:Pulse(p,.214,.264,.293), Look:side, Prop:2);
        if (p < .465) return Walk(floor,chase,Unit(p,.293,.465),5,scale) with { Prop = 2 };
        if (p < .552) return Jump(chase,catchPoint,Unit(p,.465,.552),24*scale,-side) with { Grip = .32, Prop = 2 };
        if (p < .705)
        {
            double hold = Pulse(p,.552,.59,.705);
            return new(catchPoint, Grip:hold, Curiosity:.7*hold, Look:-side*.65, Squash:.6*hold, Prop:2);
        }
        return Walk(catchPoint,floor,Unit(p,.705,.85),4,scale);
    }

    private static StartExpeditionSample Patrol(double p, Point floor, double side, double edge, double scale)
    {
        Point lookout = floor+new Vector(side*125,edge*16)*scale;
        Point recoil = lookout+new Vector(-side*25,0)*scale;
        if (p < .37) return Walk(floor,lookout,Unit(p,.214,.37),4,scale) with { Prop = 3 };
        if (p < .54)
        {
            double q = Unit(p,.37,.54);
            return new(lookout, Grip:.35, Curiosity:Math.Sin(q*Math.PI), Look:side*Math.Cos(q*Math.PI*2), Prop:3);
        }
        if (p < .602) return Jump(lookout,recoil,Unit(p,.54,.602),16*scale,-side) with { Grip = .7, Prop = 3 };
        if (p < .68) return new(recoil, Grip:.35, Curiosity:.46, Look:side, Squash:.5*Pulse(p,.602,.622,.68), Prop:3);
        return Walk(recoil,floor,Unit(p,.68,.85),4,scale) with { Prop = 3 };
    }

    private static StartExpeditionSample Walk(Point from, Point to, double t, int cycles,double scale)
    {
        cycles=Math.Max(cycles,(int)Math.Ceiling((to-from).Length/(22*scale)));
        bool leftLeads=to.X<from.X;
        var pose=new StartExpeditionSample(Mix(from,to,Ease(t)), Walk:Math.Sin(t*Math.PI*2*cycles)*Math.Min(1,Math.Min(t,1-t)*10),
            Look:Math.Sign(to.X-from.X)*.7*Math.Sin(t*Math.PI));
        // Alternate swing and stance. During stance each sole is a world-space
        // anchor even while the torso advances; the next swing clears the floor.
        double stride=Math.Min(t*cycles,cycles-.0000001),n=Math.Floor(stride),q=stride-n;
        Point Foot(double offset,bool first)
        {
            Point a=Mix(from,to,Ease(n/cycles))+new Vector(offset,40.8)*scale;
            Point b=Mix(from,to,Ease((n+1)/cycles))+new Vector(offset,40.8)*scale;
            double swing=Ease(Unit(q,first?0:.5,first?.5:1));
            return FootArc(a,b,swing,7*scale);
        }
        return pose with {LeftSole=Foot(-9,leftLeads),RightSole=Foot(9,!leftLeads)};
    }

    private static StartExpeditionSample Jump(Point from, Point to, double t, double arc, double look) =>
        new(Mix(from,to,t)+new Vector(0,-4*t*(1-t)*arc), Walk:.8*Math.Sin(t*Math.PI), Look:look,
            Squash:-.65*Math.Sin(t*Math.PI));

    private static StartExpeditionSample Inspect(Point at, double t) =>
        new(at, Curiosity:Math.Sin(t*Math.PI), Look:Math.Sin(t*2*Math.PI), Squash:-.2*Math.Sin(t*Math.PI));

    private static Point Mix(Point a, Point b, double t) => a+(b-a)*t;
    private static double Unit(double value, double start, double end) => Math.Clamp((value-start)/(end-start),0,1);
    private static double Ease(double t) => t*t*(3-2*t);
    private static double Pulse(double p, double start, double peak, double end) =>
        p < peak ? Ease(Unit(p,start,peak)) : 1-Ease(Unit(p,peak,end));
}
