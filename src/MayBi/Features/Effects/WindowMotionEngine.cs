using System;
using System.Collections.Generic;
using System.Windows;

namespace MayBi;

internal sealed record WindowMotionChoice(string Id,string Title,string Description);

internal static class WindowMotionStyles
{
    internal static readonly WindowMotionChoice[] All=
    [
        new("Spring","Spring","The window sways past the spot where you let go and springs back."),
        new("Jelly","Jelly","A quick soft wobble, like jelly settling on a plate."),
        new("Landing","Landing","The window lands with a small soft bounce, wherever you drop it."),
        new("Throw","Throw","Fling a window and it glides on and slows down, bouncing off the screen edges."),
        new("Magnet","Magnet","Drop a window near a screen edge or another window and it slides into place.")
    ];
    internal static WindowMotionChoice Find(string id)=>Array.Find(All,style=>style.Id==id)??All[0];
}

// Everything the engine needs to know about one drop, in screen pixels.
// Frame is the visible window frame where it was let go, Velocity the speed it had then,
// Travel how far the drag moved it in total, Work the free area of its display,
// Neighbours the visible frames of other windows on that display (for Magnet) and
// Scale the display's DPI scale, so distances feel the same on every display.
internal readonly record struct WindowMotionDrop(Rect Frame,Vector Velocity,Vector Travel,Rect Work,IReadOnlyList<Rect>? Neighbours,double Scale);

internal readonly record struct WindowMotionTuning(string Style,double Strength,double Bounce,bool EdgeBounce)
{
    internal static WindowMotionTuning From(Settings settings)=>
        new(WindowMotionStyles.Find(settings.WindowMotionStyle).Id,Math.Clamp(settings.WindowMotionStrength,25,200)/100.0,Math.Clamp(settings.WindowMotionBounce,0,100)/100.0,settings.WindowMotionEdgeBounce);
}

// The physics behind soft windows. It only works out an offset from the spot where the window was
// let go; the controller (or the Settings preview) moves the real window by that offset.
// Spring styles pull the offset back to a resting point with a damped spring; Throw glides with
// friction. The window never leaves its display: it may not go further past an edge than it was.
internal sealed class WindowMotionEngine
{
    internal const double MaxSeconds=2.6;
    private const double Substep=1/480.0;
    private Vector position,velocity,rest;
    private readonly double omegaX,omegaY,damping,restitution,friction,stopSpeed;
    private readonly double minX,maxX,minY,maxY;
    private readonly bool glide,edgeBounce;
    private double elapsed;

    private WindowMotionEngine(string style,Vector velocity,Vector rest,double frequencyX,double frequencyY,double damping,
        double restitution,bool glide,double friction,bool edgeBounce,(double MinX,double MaxX,double MinY,double MaxY) range,double scale)
    {
        Style=style;this.velocity=velocity;this.rest=rest;
        omegaX=2*Math.PI*frequencyX;omegaY=2*Math.PI*frequencyY;this.damping=damping;
        this.restitution=restitution;this.glide=glide;this.friction=friction;this.edgeBounce=edgeBounce;
        (minX,maxX,minY,maxY)=range;
        stopSpeed=12*Math.Max(.35,scale);
    }

    internal string Style {get;}
    internal Vector Offset=>position;
    internal Vector Speed=>velocity;
    // Where the window comes to rest, relative to the drop (zero for the spring styles).
    internal Vector Rest=>rest;
    internal bool Done {get;private set;}
    internal double Elapsed=>elapsed;
    internal double MinX=>minX;internal double MaxX=>maxX;internal double MinY=>minY;internal double MaxY=>maxY;

    // How far the window may move from the drop and still stay on its display.
    internal static (double MinX,double MaxX,double MinY,double MaxY) Range(Rect frame,Rect work)
    {
        if(frame.IsEmpty||work.IsEmpty)return (0,0,0,0);
        return (Math.Min(0,work.Left-frame.Left),Math.Max(0,work.Right-frame.Right),Math.Min(0,work.Top-frame.Top),Math.Max(0,work.Bottom-frame.Bottom));
    }

    private static double Lerp(double from,double to,double amount)=>from+(to-from)*Math.Clamp(amount,0,1);
    private static Vector Limit(Vector value,double length)=>value.Length>length&&value.Length>0?value*(length/value.Length):value;
    private static Vector Rotate(Vector value,double degrees)
    {
        double radians=degrees*Math.PI/180,cos=Math.Cos(radians),sin=Math.Sin(radians);
        return new(value.X*cos-value.Y*sin,value.X*sin+value.Y*cos);
    }

    // A small push in the direction the window was dragged, so even a slow drop feels soft.
    private static Vector Nudge(WindowMotionDrop drop,double amount)
    {
        double scale=Math.Max(.35,drop.Scale);
        return drop.Travel.Length>24*scale?drop.Travel*(amount*scale/drop.Travel.Length):new Vector();
    }

    // Starts the motion for one drop, or returns null when there is nothing worth moving.
    internal static WindowMotionEngine? Start(WindowMotionTuning tuning,WindowMotionDrop drop)
    {
        double scale=Math.Max(.35,drop.Scale),strength=Math.Clamp(tuning.Strength,.25,2),bounce=Math.Clamp(tuning.Bounce,0,1);
        var range=Range(drop.Frame,drop.Work);
        if(range.MinX==0&&range.MaxX==0&&range.MinY==0&&range.MaxY==0)return null;
        var thrown=Limit(drop.Velocity,4200*scale);
        switch(tuning.Style)
        {
            case "Throw":
                if(thrown.Length>=780*scale)
                {
                    // The glide distance is roughly speed × time constant: about a third of a second at 100 %.
                    double timeConstant=.15+.13*strength;
                    var start=Limit(thrown*(.75+.25*strength),5200*scale);
                    return new("Throw",start,new Vector(),0,0,0,Lerp(.12,.58,bounce),true,timeConstant,tuning.EdgeBounce,range,scale);
                }
                return Swing("Throw",thrown*.18*strength+Nudge(drop,120*strength),2.8,2.8,Lerp(.8,.32,bounce),28*scale*strength,range,scale);
            case "Jelly":
                // Slightly different X and Y frequencies turn a straight sway into a soft wobble.
                return Swing("Jelly",Rotate(thrown*.2*strength+Nudge(drop,170*strength),24),4.6,5.3,Lerp(.5,.11,bounce),24*scale*strength,range,scale);
            case "Landing":
            {
                double frequency=2.5,omega=2*Math.PI*frequency,dip=12*scale*strength;
                // A window flush with the taskbar hops up instead of sinking into it.
                double down=range.MaxY>=dip*.5?1:range.MinY<=-dip*.5?-1:1;
                var start=thrown*.12*strength+Nudge(drop,70*strength)+new Vector(0,down*dip*omega*.92);
                return Swing("Landing",start,frequency,frequency,Lerp(.62,.24,bounce),Math.Max(dip*1.6,20*scale*strength),range,scale,force:true);
            }
            case "Magnet":
            {
                var pull=Snap(drop.Frame,drop.Work,drop.Neighbours,(18+14*strength)*scale);
                if(pull.Length<.5)return Swing("Magnet",thrown*.16*strength+Nudge(drop,110*strength),2.8,2.8,Lerp(.8,.34,bounce),24*scale*strength,range,scale);
                pull=new(Math.Clamp(pull.X,range.MinX,range.MaxX),Math.Clamp(pull.Y,range.MinY,range.MaxY));
                if(pull.Length<.5)return null;
                return new("Magnet",thrown*.06*strength,pull,3.4,3.4,Lerp(.85,.42,bounce),.3,false,0,false,range,scale);
            }
            default:
                return Swing("Spring",thrown*.3*strength+Nudge(drop,190*strength),2.8,2.8,Lerp(.78,.2,bounce),46*scale*strength,range,scale);
        }
    }

    // A damped spring around the drop. The start speed is capped so the first swing stays within reach.
    private static WindowMotionEngine? Swing(string style,Vector start,double frequencyX,double frequencyY,double damping,double reach,
        (double MinX,double MaxX,double MinY,double MaxY) range,double scale,bool force=false)
    {
        double omega=2*Math.PI*Math.Min(frequencyX,frequencyY);
        start=Limit(start,reach*omega);
        if(!force&&start.Length<34*scale)return null;
        return new(style,start,new Vector(),frequencyX,frequencyY,damping,.3,false,0,false,range,scale);
    }

    // How far to slide so an edge of the frame meets the nearest screen edge or neighbouring window edge.
    internal static Vector Snap(Rect frame,Rect work,IReadOnlyList<Rect>? neighbours,double reach)
    {
        double bestX=double.MaxValue,bestY=double.MaxValue;
        void TryX(double from,double to){double delta=to-from;if(Math.Abs(delta)<=reach&&Math.Abs(delta)<Math.Abs(bestX))bestX=delta;}
        void TryY(double from,double to){double delta=to-from;if(Math.Abs(delta)<=reach&&Math.Abs(delta)<Math.Abs(bestY))bestY=delta;}
        if(!work.IsEmpty)
        {
            TryX(frame.Left,work.Left);TryX(frame.Right,work.Right);
            TryY(frame.Top,work.Top);TryY(frame.Bottom,work.Bottom);
        }
        if(neighbours!=null)
        {
            foreach(var other in neighbours)
            {
                if(other.IsEmpty||other.Width<40||other.Height<40)continue;
                // Side by side: only when the two windows share some height (and the same for stacking).
                bool sideBySide=frame.Top<other.Bottom-8&&frame.Bottom>other.Top+8;
                bool stacked=frame.Left<other.Right-8&&frame.Right>other.Left+8;
                if(sideBySide)
                {
                    TryX(frame.Left,other.Right);TryX(frame.Right,other.Left);
                    if(stacked){TryX(frame.Left,other.Left);TryX(frame.Right,other.Right);}
                }
                if(stacked)
                {
                    TryY(frame.Top,other.Bottom);TryY(frame.Bottom,other.Top);
                    if(sideBySide){TryY(frame.Top,other.Top);TryY(frame.Bottom,other.Bottom);}
                }
                // Lined up edges also catch windows that sit just above or beside each other.
                if(Math.Abs(frame.Bottom-other.Top)<=reach||Math.Abs(frame.Top-other.Bottom)<=reach){TryX(frame.Left,other.Left);TryX(frame.Right,other.Right);}
                if(Math.Abs(frame.Right-other.Left)<=reach||Math.Abs(frame.Left-other.Right)<=reach){TryY(frame.Top,other.Top);TryY(frame.Bottom,other.Bottom);}
            }
        }
        return new(bestX==double.MaxValue?0:bestX,bestY==double.MaxValue?0:bestY);
    }

    internal void Step(double seconds)
    {
        if(Done||!(seconds>0))return;
        seconds=Math.Min(seconds,.1);
        elapsed+=seconds;
        int steps=Math.Max(1,(int)Math.Ceiling(seconds/Substep));
        double h=seconds/steps;
        for(int i=0;i<steps;i++)
        {
            if(glide)
            {
                velocity*=Math.Exp(-h/friction);
                position+=velocity*h;
            }
            else
            {
                double ax=-omegaX*omegaX*(position.X-rest.X)-2*damping*omegaX*velocity.X;
                double ay=-omegaY*omegaY*(position.Y-rest.Y)-2*damping*omegaY*velocity.Y;
                velocity+=new Vector(ax,ay)*h;
                position+=velocity*h;
            }
            Contain();
        }
        bool settled=glide?velocity.Length<stopSpeed:(position-rest).Length<.4&&velocity.Length<stopSpeed;
        if(settled||elapsed>=MaxSeconds)Finish();
    }

    // A wall at the edge of the display: a glide bounces off it (or stops), a spring softly turns back.
    private void Contain()
    {
        double bounceBack=glide?(edgeBounce?restitution:0):restitution;
        if(position.X<minX){position.X=minX;if(velocity.X<0)velocity.X=-velocity.X*bounceBack;}
        else if(position.X>maxX){position.X=maxX;if(velocity.X>0)velocity.X=-velocity.X*bounceBack;}
        if(position.Y<minY){position.Y=minY;if(velocity.Y<0)velocity.Y=-velocity.Y*bounceBack;}
        else if(position.Y>maxY){position.Y=maxY;if(velocity.Y>0)velocity.Y=-velocity.Y*bounceBack;}
    }

    // Ends where the motion rests: back at the drop for springs, where the glide stopped for Throw.
    internal void Finish()
    {
        if(glide)rest=position;
        else{position=rest;Contain();rest=position;}
        velocity=new Vector();
        Done=true;
    }
}
