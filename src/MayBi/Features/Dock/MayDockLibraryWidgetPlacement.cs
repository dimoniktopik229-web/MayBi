using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

internal enum MayDockWidgetDestination { Unavailable, CurrentPage, NewPage, WidgetLimit, PageLimit }

internal readonly record struct MayDockLibraryWidgetPlacement(MayDockWidgetDestination Destination,Point Position,Size DisplaySize)
{
    internal const int MaximumPerPage=12;
    internal bool CanAdd=>Destination is MayDockWidgetDestination.CurrentPage or MayDockWidgetDestination.NewPage;

    internal static MayDockLibraryWidgetPlacement Plan(Size board,Size requested,IEnumerable<Rect> occupied,int widgets,int pages,int pageLimit)
    {
        const double margin=4,gap=8;
        if(!double.IsFinite(board.Width)||!double.IsFinite(board.Height)||board.Width<=2*margin||board.Height<=2*margin)
            return new(MayDockWidgetDestination.Unavailable,new(),new());
        var size=new Size(Math.Min(requested.Width,board.Width-2*margin),Math.Min(requested.Height,board.Height-2*margin));
        if(widgets>=MaximumPerPage)return new(MayDockWidgetDestination.WidgetLimit,new(),size);
        var bounds=occupied.Where(r=>!r.IsEmpty&&double.IsFinite(r.X)&&double.IsFinite(r.Y)).ToArray();
        // A legal rectangle can slide left and up until it touches either an
        // obstacle plus its gap or the board inset. Test only those exact edges.
        double lastX=board.Width-margin-size.Width,lastY=board.Height-margin-size.Height;
        double[] xs=bounds.Select(r=>r.Right+gap).Append(margin).Where(x=>x>=margin&&x<=lastX).Distinct().Order().ToArray();
        double[] ys=bounds.Select(r=>r.Bottom+gap).Append(margin).Where(y=>y>=margin&&y<=lastY).Distinct().Order().ToArray();
        foreach(double y in ys)
        foreach(double x in xs)
        {
            if(bounds.Any(r=>x<r.Right+gap&&x+size.Width+gap>r.Left&&y<r.Bottom+gap&&y+size.Height+gap>r.Top))continue;
            return new(MayDockWidgetDestination.CurrentPage,new(x,y),size);
        }
        return new(pages<pageLimit?MayDockWidgetDestination.NewPage:MayDockWidgetDestination.PageLimit,new(margin,margin),size);
    }
}
