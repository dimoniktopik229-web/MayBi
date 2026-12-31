using System;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// The closed island a strip meets: its painted width with the shoulders, its height and its corner. Without a notch
// (a floating island, or one at another edge) the strip simply runs under it.
internal readonly record struct StripIsland(double Width,double Height,double Radius,bool Notch)
{
    internal double Shoulder=>Notch?Math.Min(IslandMockupStyle.Shoulder,Height*.4):0;
    // Half of the island without its shoulders, where the items may begin.
    internal double Half=>Width/2-Shoulder;
}

// One side of the strip in its own window, which always spans from the monitor edge (0) to the middle of the island (Span).
// Only the drawn box moves inside, so a change of style or of the items never moves a window. The right side is the mirror.
internal readonly record struct StripBox(double X,double Y,double Width,double Height,double Radius,double Flare)
{
    internal bool Empty=>Width<1||Height<1;
    internal static StripBox Mix(StripBox a,StripBox b,double t)
    {
        double M(double from,double to)=>from+(to-from)*t;
        return new(M(a.X,b.X),M(a.Y,b.Y),M(a.Width,b.Width),M(a.Height,b.Height),M(a.Radius,b.Radius),M(a.Flare,b.Flare));
    }
}

internal static class MayFinderStripShape
{
    internal const double PlateTop=6,PlateEdge=12,WingRadius=17,PanelRadius=24;
    // Past the window on purpose: the outline there is never seen.
    private const double Beyond=12;

    // The room a side takes for its items, from the outer edge.
    internal static StripBox Box(string layout,double span,double height,StripIsland island,double items,bool joined)
    {
        if(layout==MayFinderLayout.Wings)
        {
            if(items<=0)return new(span,0,0,island.Height,WingRadius,0);
            double x=Math.Max(0,span-island.Half-items);
            return new(x,-Beyond,span-x+Beyond,island.Height+Beyond,Math.Min(WingRadius,island.Height/2),9);
        }
        if(layout==MayFinderLayout.Plates&&!joined)return items<=0?new(PlateEdge,PlateTop,0,height,height/2,0):new(PlateEdge,PlateTop,items,height,height/2,0);
        return new(-Beyond,-Beyond,span+2*Beyond,height+Beyond,0,0);
    }

    // Outline is what the edge light follows; Fill is the same without the island, which paints its own part.
    internal static (Geometry Fill,Geometry Outline) Create(StripBox box,double span,StripIsland island,bool left)
    {
        if(box.Empty)return(Geometry.Empty,Geometry.Empty);
        Geometry shape=Body(box);
        bool meets=box.X+box.Width>=span;
        if(meets&&island.Notch&&Fillet(box,span,island) is {} fillet)shape=Geometry.Combine(shape,fillet,GeometryCombineMode.Union,null,.02,ToleranceType.Absolute);
        if(!left){var mirrored=shape.Clone();mirrored.Transform=new ScaleTransform(-1,1,span/2,0);shape=Geometry.Combine(mirrored,Geometry.Empty,GeometryCombineMode.Union,null,.02,ToleranceType.Absolute);}
        shape.Freeze();
        if(!meets||!island.Notch)return(shape,shape);
        // Half a point under the island, so no light seam shows between the two.
        var cut=IslandGeometry.Create(Math.Max(1,island.Width-1),Math.Max(1,island.Height-.5),island.Radius,true,(left?span:0)-island.Width/2+.5);
        var fill=Geometry.Combine(shape,cut,GeometryCombineMode.Exclude,null,.02,ToleranceType.Absolute);fill.Freeze();
        return(fill,shape);
    }

    // Square at the inner end; the outer end is round below and bends into the screen edge above.
    private static Geometry Body(StripBox b)
    {
        double r=Math.Min(b.Radius,Math.Min(b.Width,b.Height)/2);
        if(b.Y>=0)return new RectangleGeometry(new(b.X,b.Y,b.Width,b.Height),r,r);
        double top=Math.Max(0,b.Y),bottom=b.Y+b.Height,right=b.X+b.Width,f=b.Flare,k=.448;
        var body=new StreamGeometry();
        using(var c=body.Open())
        {
            c.BeginFigure(new(b.X-f,b.Y),true,true);c.LineTo(new(right,b.Y),true,false);c.LineTo(new(right,bottom),true,false);
            c.LineTo(new(b.X+r,bottom),true,false);
            c.BezierTo(new(b.X+r*k,bottom),new(b.X,bottom-r*k),new(b.X,bottom-r),true,false);
            c.LineTo(new(b.X,top+f),true,false);
            c.BezierTo(new(b.X,top+f*k),new(b.X-f*(1-k),top),new(b.X-f,top),true,false);
        }
        return body;
    }

    // Where the island hangs lower than the strip, the strip runs down its side in a short wave instead of a corner.
    private static StreamGeometry? Fillet(StripBox box,double span,StripIsland island)
    {
        double low=box.Y+box.Height,step=island.Height-low;
        if(step<2)return null;
        double half=island.Half,r=Math.Min(island.Radius,Math.Min(island.Height-island.Shoulder,half)),edge=span-half,centre=island.Height-r;
        double y=low+Math.Min(step*.55,12),sin=Math.Clamp((y-centre)/Math.Max(1,r),0,.96),cos=Math.Sqrt(1-sin*sin);
        double x=edge+r*(1-cos),run=(y-low)/cos;
        var corner=new Point(x-run*sin,low);double reach=Math.Min(17,8+step);
        var wave=new StreamGeometry();
        using(var c=wave.Open())
        {
            c.BeginFigure(new(corner.X-reach,low-2),true,true);c.LineTo(new(corner.X-reach,low),true,false);
            c.BezierTo(new(corner.X-reach*.448,low),new(corner.X+.552*(x-corner.X),low+.552*(y-low)),new(x,y),true,false);
            c.LineTo(new(edge+r,y),true,false);c.LineTo(new(edge+r,low-2),true,false);
        }
        return wave;
    }
}
