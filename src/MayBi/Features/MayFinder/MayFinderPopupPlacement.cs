using System;
using System.Windows;

namespace MayBi;

// All inputs share one coordinate space, so negative monitor origins and DPI scales
// do not change the placement rules. The caller converts the result to screen pixels.
internal static class MayFinderPopupPlacement
{
    internal static Rect Place(Rect source,Rect owner,Rect work,Size desired,bool beside)
    {
        const double gap=8;
        double width=Math.Min(desired.Width,work.Width),height=Math.Min(desired.Height,work.Height);
        double x=source.X+source.Width/2-width/2,y=source.Bottom+gap;
        if(beside)
        {
            double right=work.Right-owner.Right-gap,left=owner.Left-work.Left-gap;
            x=right>=width || right>=left?owner.Right+gap:owner.Left-gap-width;
            y=source.Y;
        }
        else if(y+height>work.Bottom && source.Top-gap-height>=work.Top)y=source.Top-gap-height;
        return new Rect(Math.Clamp(x,work.Left,work.Right-width),Math.Clamp(y,work.Top,work.Bottom-height),width,height);
    }

    internal static Point Origin(Rect source,Rect popup)=>new(
        Math.Clamp((source.X+source.Width/2-popup.X)/Math.Max(1,popup.Width),0,1),
        Math.Clamp((source.Y+source.Height/2-popup.Y)/Math.Max(1,popup.Height),0,1));
}
