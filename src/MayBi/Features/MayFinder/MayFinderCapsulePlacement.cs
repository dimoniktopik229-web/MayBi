using System;
using System.Windows;

namespace MayBi;

internal static class MayFinderCapsulePlacement
{
    internal static (Point Traffic,Point Tools) Place(Rect island,Rect work,Size traffic,Size tools)
    {
        // Reserve from geometry, including when no timer is running. Cancelling
        // or replacing a countdown can never move the controls under a pointer.
        double reserve=PowerDropPlacement.MayFinderOffset;
        var timer=PowerDropPlacement.Place(island,work,1)?.Bounds??Rect.Empty;
        var occupied=new System.Collections.Generic.List<Rect>{island};
        if(!timer.IsEmpty)occupied.Add(timer);
        System.Collections.Generic.List<double> Candidates(double desired,Size size,System.Collections.Generic.List<Rect> blocks)
        {
            bool Fits(double x)
            {
                if(x<work.Left||x+size.Width>work.Right)return false;
                foreach(var block in blocks)
                    if(x<block.Right+PowerDropPlacement.Gap&&x+size.Width>block.Left-PowerDropPlacement.Gap)return false;
                return true;
            }
            var candidates=new System.Collections.Generic.List<double>{desired,work.Left,work.Right-size.Width};
            foreach(var block in blocks){candidates.Add(block.Left-PowerDropPlacement.Gap-size.Width);candidates.Add(block.Right+PowerDropPlacement.Gap);}
            return candidates.FindAll(Fits);
        }
        double trafficDesired=island.Left-traffic.Width-reserve,toolsDesired=island.Right+reserve;
        var trafficAt=new Point(Math.Clamp(trafficDesired,work.Left,Math.Max(work.Left,work.Right-traffic.Width)),work.Top);
        var toolsAt=new Point(Math.Clamp(toolsDesired,work.Left,Math.Max(work.Left,work.Right-tools.Width)),work.Top);
        // Solve the pair together. A greedy first capsule can otherwise occupy
        // the only interval wide enough for the second one on a narrow monitor.
        double distance=double.MaxValue;
        foreach(double trafficX in Candidates(trafficDesired,traffic,occupied))
        {
            var blocks=new System.Collections.Generic.List<Rect>(occupied){new(new Point(trafficX,work.Top),traffic)};
            foreach(double toolsX in Candidates(toolsDesired,tools,blocks))
            {
                double cost=Math.Abs(trafficX-trafficDesired)+Math.Abs(toolsX-toolsDesired);
                if(cost>=distance)continue;distance=cost;trafficAt.X=trafficX;toolsAt.X=toolsX;
            }
        }
        if(distance==double.MaxValue)
        {
            // Custom sizes can exhaust the top row on a scaled or narrow display.
            // Keep the requested size and reserve the timer; use another free row
            // rather than overlap controls or put a capsule outside its monitor.
            System.Collections.Generic.List<Point> FreePositions(Point desired,Size size,System.Collections.Generic.List<Rect> blocks)
            {
                double maxX=Math.Max(work.Left,work.Right-size.Width),maxY=Math.Max(work.Top,work.Bottom-size.Height);
                var xs=new System.Collections.Generic.List<double>{Math.Clamp(desired.X,work.Left,maxX),work.Left,maxX};
                var ys=new System.Collections.Generic.List<double>{work.Top,maxY};
                foreach(var block in blocks){xs.Add(block.Left-PowerDropPlacement.Gap-size.Width);xs.Add(block.Right+PowerDropPlacement.Gap);ys.Add(block.Bottom+PowerDropPlacement.Gap);ys.Add(block.Top-PowerDropPlacement.Gap-size.Height);}
                var points=new System.Collections.Generic.List<Point>();
                foreach(double x in xs)foreach(double y in ys)
                {
                    var bounds=new Rect(new Point(x,y),size);if(!work.Contains(bounds))continue;
                    bool clear=true;foreach(var block in blocks){if(bounds.Left<block.Right+PowerDropPlacement.Gap&&bounds.Right>block.Left-PowerDropPlacement.Gap&&bounds.Top<block.Bottom+PowerDropPlacement.Gap&&bounds.Bottom>block.Top-PowerDropPlacement.Gap){clear=false;break;}}
                    if(clear)points.Add(new(x,y));
                }
                return points;
            }
            foreach(var left in FreePositions(new(trafficDesired,work.Top),traffic,occupied))
            {
                var blocks=new System.Collections.Generic.List<Rect>(occupied){new(left,traffic)};
                foreach(var right in FreePositions(new(toolsDesired,work.Top),tools,blocks))
                {
                    double cost=Math.Abs(left.X-trafficDesired)+Math.Abs(right.X-toolsDesired)+4*(left.Y+right.Y-2*work.Top);
                    if(cost>=distance)continue;distance=cost;trafficAt=left;toolsAt=right;
                }
            }
        }
        return (trafficAt,toolsAt);
    }
}
