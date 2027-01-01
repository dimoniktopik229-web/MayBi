using System;
using System.Windows;

namespace MayBi;

internal readonly record struct StartExpeditionSample(
    Point Center, double Walk = 0, double Grip = 0, double Curiosity = 0,
    double Look = 0, double Squash = 0, int Prop = 0);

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

    // Blend the native window and the seated icon with the same clock as the preview.
    internal static double Reveal(int scene, double progress)
    {
        double milliseconds = DurationMilliseconds(scene);
        return Ease(Math.Clamp(Math.Min(progress * milliseconds / 190, (1 - progress) * milliseconds / 230), 0, 1));
    }

    internal static double LanternFade(double p) =>
        Ease(Unit(p, .27, .35)) * (1 - Ease(Unit(p, .70, .78)));

    internal static double LanternDirection(double inward, double look) => inward * .78 + look * .22;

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
        double side = floor.X < home.X ? -1 : 1;
        double edge = floor.Y < home.Y ? -1 : 1;
        if (scene >= LongCount)
        {
            double reveal = Pulse(p, .04, .32, .94);
            if (scene == 4)
                return new(home+new Vector(side*9*reveal,edge*15*reveal)*scale,
                    Grip:reveal, Curiosity:Pulse(p,.26,.51,.79), Look:side*reveal*(2*Ease(Unit(p,.30,.74))-1));

            double kick = Pulse(p,.36,.45,.54)-Pulse(p,.54,.63,.72);
            return new(home+new Vector(side*14*reveal,edge*9*reveal)*scale,
                Walk:kick, Grip:reveal*.52, Look:-side*.4*reveal, Squash:-.5*reveal);
        }

        // Hold the shell edge, load the leap, and briefly land on both feet.
        Point hang = home+new Vector(side*12,edge*30)*scale;
        if (p < .095)
            return new(Mix(home,hang,Ease(Unit(p,0,.095))), Grip:Pulse(p,0,.062,.105), Look:side*.36*Ease(Unit(p,0,.04)), Squash:.45*Pulse(p,.05,.082,.11));
        if (p < .185)
            return Jump(hang,floor,Unit(p,.095,.185),32*scale,side);
        if (p < .214)
            return new(floor, Look:side*.25*Pulse(p,.185,.195,.214), Squash:.8*Pulse(p,.185,.195,.214));
        if (p >= .85)
        {
            if (p < .945) return Jump(floor,hang,Unit(p,.85,.945),44*scale,-side);
            return new(Mix(hang,home,Ease(Unit(p,.945,1))), Grip:Pulse(p,.93,.964,1), Look:-side*.28*Pulse(p,.945,.965,1), Squash:-.35*Pulse(p,.93,.96,1));
        }

        return scene switch
        {
            0 => Scout(p,floor,visit,survey),
            1 => Signal(p,floor,side,edge,scale),
            2 => CatchPixel(p,floor,side,edge,scale),
            _ => Patrol(p,floor,side,edge,scale)
        };
    }

    private static StartExpeditionSample Scout(double p, Point floor, Point visit, Point survey)
    {
        if (p < .345) return Walk(floor,visit,Unit(p,.214,.345),4);
        if (p < .449) return Inspect(visit,Unit(p,.345,.449));
        if (p < .535) return Walk(visit,survey,Unit(p,.449,.535),3);
        if (p < .652) return Inspect(survey,Unit(p,.535,.652));
        return Walk(survey,floor,Unit(p,.652,.85),5);
    }

    private static StartExpeditionSample Signal(double p, Point floor, double side, double edge, double scale)
    {
        Point approach = floor+new Vector(side*56,edge*10)*scale;
        if (p < .30) return Walk(floor,approach,Unit(p,.214,.30),2);
        if (p > .71) return Walk(approach,floor,Unit(p,.71,.85),3);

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
        if (p < .293) return new(floor, Curiosity:Pulse(p,.214,.264,.293), Look:side*Pulse(p,.214,.264,.293), Prop:2);
        if (p < .465) return Walk(floor,chase,Unit(p,.293,.465),5) with { Prop = 2 };
        if (p < .552) return Jump(chase,catchPoint,Unit(p,.465,.552),24*scale,-side) with { Grip = .32*Pulse(p,.465,.521,.552), Prop = 2 };
        if (p < .705)
        {
            double hold = Pulse(p,.552,.59,.705);
            return new(catchPoint, Grip:hold, Curiosity:.7*hold, Look:-side*.65*hold, Squash:.6*hold, Prop:2);
        }
        return Walk(catchPoint,floor,Unit(p,.705,.85),4);
    }

    private static StartExpeditionSample Patrol(double p, Point floor, double side, double edge, double scale)
    {
        Point lookout = floor+new Vector(side*125,edge*16)*scale;
        Point recoil = lookout+new Vector(-side*25,0)*scale;
        if (p < .37) return Walk(floor,lookout,Unit(p,.214,.37),4) with { Prop = 3 };
        if (p < .54)
        {
            double q = Unit(p,.37,.54);
            double attention = Math.Sin(q * Math.PI);
            return new(lookout, Grip:.35*attention, Curiosity:attention, Look:side*attention*Math.Cos(q*Math.PI*2), Prop:3);
        }
        if (p < .602) return Jump(lookout,recoil,Unit(p,.54,.602),16*scale,-side) with { Grip = .7*Pulse(p,.54,.571,.602), Prop = 3 };
        if (p < .68)
        {
            double recovery = Pulse(p,.602,.622,.68);
            return new(recoil, Grip:.35*recovery, Curiosity:.46*recovery, Look:side*recovery, Squash:.5*recovery, Prop:3);
        }
        return Walk(recoil,floor,Unit(p,.68,.85),4) with { Prop = 3 };
    }

    private static StartExpeditionSample Walk(Point from, Point to, double t, int cycles) =>
        new(Mix(from,to,Ease(t)), Walk:Math.Sin(t*Math.PI*2*cycles)*Math.Min(1,Math.Min(t,1-t)*10),
            Look:Math.Sign(to.X-from.X)*.7*Math.Sin(t*Math.PI));

    private static StartExpeditionSample Jump(Point from, Point to, double t, double arc, double look)
    {
        // The arc and the body both leave and arrive at rest. Keep the arc in
        // screen-up even for a bottom corner; only the ledge-to-floor route flips.
        double travel = Ease(t);
        double air = Math.Sin(Math.PI * travel);
        return new(Mix(from, to, travel) + new Vector(0, -arc * air),
            Walk: .80 * air, Look: look * air, Squash: -.65 * air);
    }

    private static StartExpeditionSample Inspect(Point at, double t) =>
        new(at, Curiosity:Math.Sin(t*Math.PI), Look:Math.Sin(t*2*Math.PI), Squash:-.2*Math.Sin(t*Math.PI));

    private static Point Mix(Point a, Point b, double t) => a+(b-a)*t;
    private static double Unit(double value, double start, double end) => Math.Clamp((value-start)/(end-start),0,1);
    private static double Ease(double t) => t*t*(3-2*t);
    private static double Pulse(double p, double start, double peak, double end) =>
        p < peak ? Ease(Unit(p,start,peak)) : 1-Ease(Unit(p,peak,end));
}
