using System;
using System.Collections.Generic;
using System.Windows;

namespace MayBi;

public sealed partial class Settings
{
    // Spark leaves the island now and then, hops onto the dock and the active
    // window's top edge, then hops home. Off until the person turns it on.
    public bool PetSparkWalks {get;set;}
}

internal enum SparkPerchKind {Window,Dock}

// One stop of an outing: hop onto the perch at From, rest, walk to To, rest again.
internal readonly record struct SparkVisit(SparkPerchKind Kind,double From,double To,double RestBefore,double RestAfter);

// Body pose of a hop at a moment. Travel runs 0..1 along the ground line,
// Lift 0..1 is the arc above it, Scale is the squash and stretch at the feet.
internal readonly record struct SparkHopPose(double Travel,double Lift,double ScaleX,double ScaleY,bool Landed);

// Pure geometry and timing for Spark's desktop outings, kept free of WPF windows
// so the self tests can check every number without a screen.
internal static class SparkDesktopWalk
{
    internal const double CrouchSeconds=.14,LandSeconds=.16;
    internal const double WalkSpeedDip=70,SparkHeightDip=60;
    internal static readonly TimeSpan FirstOuting=TimeSpan.FromMinutes(4);

    // About every quarter of an hour, never on a fixed beat.
    internal static TimeSpan NextOuting(Random random)=>TimeSpan.FromMinutes(15*(.7+.6*random.NextDouble()));

    internal static double FlightSeconds(Point from,Point to,double scale)
    {
        double distance=(to-from).Length/Math.Max(.5,scale);
        return Math.Clamp(.42+distance/1400,.42,1.05);
    }
    internal static double HopTotal(double flight)=>CrouchSeconds+flight+LandSeconds;

    // Arc height in pixels. An upward hop clears the higher end before dropping onto it.
    internal static double HopHeight(Point from,Point to,double scale)
    {
        scale=Math.Max(.5,scale);
        double dx=Math.Abs(to.X-from.X)/scale,up=Math.Max(0,from.Y-to.Y)/scale;
        return (36+dx*.12+up*.6)*scale;
    }

    internal static SparkHopPose Hop(double seconds,double flight)
    {
        if(seconds<CrouchSeconds)
        {
            double c=Smooth(seconds/CrouchSeconds);
            return new(0,0,1+.12*c,1-.18*c,false);
        }
        seconds-=CrouchSeconds;
        if(seconds<flight)
        {
            double f=seconds/flight,stretch=Math.Abs(Math.Cos(f*Math.PI));
            return new(f,4*f*(1-f),1-.06*stretch,1+.09*stretch,false);
        }
        seconds-=flight;
        double l=Math.Clamp(seconds/LandSeconds,0,1),k=(1-l)*(1-l);
        return new(1,0,1+.14*k,1-.2*k,l>=1);
    }

    internal static Point HopPoint(Point from,Point to,double height,SparkHopPose pose)=>
        new(from.X+(to.X-from.X)*pose.Travel,from.Y+(to.Y-from.Y)*pose.Travel-height*pose.Lift);

    // Spark emerges from the island head small and grows to full size in the air.
    internal static double EmergeScale(double travel)=>.55+.45*Smooth(travel);

    // Lean against the drag: the feet go with the window, the head lags behind.
    internal static double Lean(double lagX,double scale)=>Math.Clamp(lagX/Math.Max(.5,scale)*.5,-20,20);

    internal static IReadOnlyList<SparkVisit> Plan(bool window,bool dock,Random random)
    {
        var kinds=new List<SparkPerchKind>();
        if(window)kinds.Add(SparkPerchKind.Window);
        if(dock)kinds.Add(SparkPerchKind.Dock);
        var visits=new List<SparkVisit>();
        if(kinds.Count==0)return visits;
        int count=kinds.Count==1?1+random.Next(2):2+random.Next(2);
        SparkPerchKind? previous=null;
        for(int i=0;i<count;i++)
        {
            var choices=kinds.FindAll(kind=>kind!=previous);
            if(choices.Count==0)choices=kinds;
            var kind=choices[random.Next(choices.Count)];previous=kind;
            double from=.2+.6*random.NextDouble(),span=.2+.25*random.NextDouble();
            double to=from<.5?from+span:from-span;
            visits.Add(new(kind,from,Math.Clamp(to,.12,.88),4+5*random.NextDouble(),4+5*random.NextDouble()));
        }
        return visits;
    }

    // Where Spark may stand on a window's top edge, in physical pixels. She keeps
    // clear of the caption buttons and needs room above the edge for her body.
    internal static (double Left,double Right)? WindowSeat(Rect frame,Rect work,double scale)
    {
        scale=Math.Max(.5,scale);
        if(frame.IsEmpty||work.IsEmpty)return null;
        if(frame.Top<work.Top+(SparkHeightDip+10)*scale||frame.Top>work.Bottom-120*scale)return null;
        double left=Math.Max(frame.Left+40*scale,work.Left+24*scale),right=Math.Min(frame.Right-160*scale,work.Right-24*scale);
        return right-left>=120*scale?(left,right):null;
    }

    // The dock bar's top edge, for a dock along the bottom of Spark's display.
    internal static (double Left,double Right)? DockSeat(Rect bar,Rect screen,double scale)
    {
        scale=Math.Max(.5,scale);
        if(bar.IsEmpty||screen.IsEmpty||!screen.Contains(new Point(bar.X+bar.Width/2,bar.Y+bar.Height/2)))return null;
        if(bar.Top<screen.Top+screen.Height/2||bar.Width<bar.Height)return null;
        double left=bar.Left+24*scale,right=bar.Right-24*scale;
        return right-left>=100*scale?(left,right):null;
    }

    // A window without a caption that covers its whole display is a game or a video.
    internal static bool CoversDisplay(Rect window,Rect display,bool captioned)=>
        !captioned&&!window.IsEmpty&&!display.IsEmpty&&window.Left<=display.Left+2&&window.Top<=display.Top+2&&window.Right>=display.Right-2&&window.Bottom>=display.Bottom-2;

    internal static double WalkSeconds(double from,double to,double lineLength,double scale)=>
        Math.Abs(to-from)*lineLength/(WalkSpeedDip*Math.Max(.5,scale));

    private static double Smooth(double t){t=Math.Clamp(t,0,1);return t*t*(3-2*t);}
}

// A damped spring that lets Spark trail a dragged window and settle with a wobble.
internal struct SparkSpring
{
    internal double X,Y,VelocityX,VelocityY;
    internal void Snap(Point point){X=point.X;Y=point.Y;VelocityX=VelocityY=0;}
    internal void Step(Point target,double seconds,double stiffness=170,double damping=14)
    {
        seconds=Math.Clamp(seconds,0,1/30d);
        VelocityX+=(stiffness*(target.X-X)-damping*VelocityX)*seconds;
        VelocityY+=(stiffness*(target.Y-Y)-damping*VelocityY)*seconds;
        X+=VelocityX*seconds;Y+=VelocityY*seconds;
    }
    internal readonly Point Position=>new(X,Y);
}
