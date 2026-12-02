using System;
using System.Windows;

namespace MayBi;

internal enum MonitoringPinHideMode {Fade,Left,Right,Top,Bottom}
internal readonly record struct MonitoringPinHidePlan(MonitoringPinHideMode Mode,Vector Offset);

internal static class MayFinderMonitoringHide
{
    internal const double EdgeDistance=64;
    internal static MonitoringPinHidePlan Plan(Rect displayPixels,Rect pinPixels,double scale,Size size)
    {
        if(displayPixels.IsEmpty||pinPixels.IsEmpty||!double.IsFinite(scale)||scale<=0)return new(MonitoringPinHideMode.Fade,new());
        double left=Math.Max(0,pinPixels.Left-displayPixels.Left)/scale,right=Math.Max(0,displayPixels.Right-pinPixels.Right)/scale;
        double top=Math.Max(0,pinPixels.Top-displayPixels.Top)/scale,bottom=Math.Max(0,displayPixels.Bottom-pinPixels.Bottom)/scale;
        double nearest=Math.Min(Math.Min(left,right),Math.Min(top,bottom));
        if(nearest>EdgeDistance)return new(MonitoringPinHideMode.Fade,new());
        double x=Math.Max(0,size.Width-MayFinderHidePolicy.Edge),y=Math.Max(0,size.Height-MayFinderHidePolicy.Edge);
        // Equal corner distances choose a horizontal edge consistently.
        return nearest==left?new(MonitoringPinHideMode.Left,new(-left-x,0)):
            nearest==right?new(MonitoringPinHideMode.Right,new(right+x,0)):
            nearest==top?new(MonitoringPinHideMode.Top,new(0,-top-y)):new(MonitoringPinHideMode.Bottom,new(0,bottom+y));
    }
    internal static Rect Presentation(Rect rest,Rect display,double scale,MonitoringPinHidePlan plan)
    {
        if(plan.Mode==MonitoringPinHideMode.Fade)return rest;
        var hidden=rest;hidden.Offset(plan.Offset.X*scale,plan.Offset.Y*scale);
        var union=Rect.Union(rest,hidden);union.Intersect(display);return union;
    }
}
