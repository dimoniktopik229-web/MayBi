using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

internal enum MayDockLibraryGuideKind { ObjectEdge, BoardCenter, EqualGap }

internal readonly record struct MayDockLibraryGuide(MayDockLibraryGuideKind Kind,double Line,double FirstStart=0,double FirstEnd=0,double SecondStart=0,double SecondEnd=0);

internal static class MayDockLibraryGuideLayout
{
    private readonly record struct AxisBox(double Start,double End,double CrossStart,double CrossEnd)
    {
        internal static AxisBox Of(Rect box,bool horizontal)=>horizontal
            ? new(box.Left,box.Right,box.Top,box.Bottom):new(box.Top,box.Bottom,box.Left,box.Right);
    }

    internal static (Rect Bounds,MayDockLibraryGuide? Horizontal,MayDockLibraryGuide? Vertical) Snap(Rect desired,IEnumerable<Rect> occupied,Rect work,double threshold=8)
    {
        if(desired.IsEmpty||work.IsEmpty||work.Width<desired.Width||work.Height<desired.Height)return(desired,null,null);
        var obstacles=occupied.Where(r=>!r.IsEmpty&&double.IsFinite(r.X)&&double.IsFinite(r.Y)).ToArray();
        var bounds=desired;
        bounds.X=Math.Clamp(bounds.X,work.Left,work.Right-bounds.Width);
        bounds.Y=Math.Clamp(bounds.Y,work.Top,work.Bottom-bounds.Height);
        var horizontal=AlignAxis(true);
        var vertical=AlignAxis(false);
        return (bounds,horizontal,vertical);

        MayDockLibraryGuide? AlignAxis(bool horizontal)
        {
            var target=AxisBox.Of(bounds,horizontal);
            var area=AxisBox.Of(work,horizontal);
            double length=target.End-target.Start;
            double best=threshold;
            Rect placement=bounds;
            MayDockLibraryGuide? guide=null;
            void Consider(double start,MayDockLibraryGuide line)
            {
                double distance=Math.Abs(start-target.Start);
                if(start<area.Start||start+length>area.End||distance>=threshold||distance>best)return;
                if(distance==best&&guide is {} current&&line.Kind<=current.Kind)return;
                var moved=bounds;
                if(horizontal)moved.X=start;else moved.Y=start;
                if(obstacles.Any(o=>Overlaps(o,moved)&&!Overlaps(o,bounds)))return;
                best=distance;placement=moved;guide=line;
            }
            double center=(area.Start+area.End)/2d;
            Consider(center-length/2,new(MayDockLibraryGuideKind.BoardCenter,center));
            var projected=obstacles.Select(r=>AxisBox.Of(r,horizontal)).ToArray();
            foreach(var other in projected)
            {
                ConsiderAnchor(other.Start);ConsiderAnchor((other.Start+other.End)/2);ConsiderAnchor(other.End);
            }
            void ConsiderAnchor(double anchor)
            {
                var line=new MayDockLibraryGuide(MayDockLibraryGuideKind.ObjectEdge,anchor);
                Consider(anchor,line);Consider(anchor-length/2,line);Consider(anchor-length,line);
            }

            // Use actual boundaries, not icon centres. Only neighbours in
            // the same row/column can define a meaningful visual gap.
            var near=projected.Where(o=>o.CrossStart<target.CrossEnd&&o.CrossEnd>target.CrossStart)
                .OrderBy(o=>o.Start).ThenBy(o=>o.End).ToArray();
            for(int i=1;i<near.Length;i++)
            {
                var first=near[i-1];var second=near[i];
                if(first.End>second.Start||Math.Min(first.CrossEnd,second.CrossEnd)<=Math.Max(first.CrossStart,second.CrossStart))continue;
                double gap=second.Start-first.End;
                if(gap<=0)continue;
                if(gap>length)
                {
                    double between=first.End+(gap-length)/2;
                    Consider(between,new(MayDockLibraryGuideKind.EqualGap,0,first.End,between,between+length,second.Start));
                }
                double after=second.End+gap;
                Consider(after,new(MayDockLibraryGuideKind.EqualGap,0,first.End,second.Start,second.End,after));
                double before=first.Start-gap-length;
                Consider(before,new(MayDockLibraryGuideKind.EqualGap,0,before+length,first.Start,first.End,second.Start));
            }
            bounds=placement;
            return guide;
        }
    }

    private static bool Overlaps(Rect a,Rect b)
        =>Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left)>.1&&Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)>.1;
}
