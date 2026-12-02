using System;
using System.Windows;

namespace MayBi;

internal static class MayDockLibraryGuideLayoutTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        var work=new Rect(4,4,492,292);
        test("Library Free placement snaps a tile centre to the actual working field centre",()=>
        {
            var result=MayDockLibraryGuideLayout.Snap(new(222,131,60,40),[],work);
            Assert(result.Bounds==new Rect(220,130,60,40)&&result.Horizontal is {Kind:MayDockLibraryGuideKind.BoardCenter,Line:250}&&result.Vertical is {Kind:MayDockLibraryGuideKind.BoardCenter,Line:150},"Guides did not use true board centre along both axes.");
        });
        test("Library Free placement balances both gaps between neighbours with unequal sizes",()=>
        {
            Rect[] neighbours=[new(30,80,40,40),new(200,80,65,40)];
            var result=MayDockLibraryGuideLayout.Snap(new(103,82,50,35),neighbours,work);
            Assert(result.Bounds.X==110&&result.Horizontal is {Kind:MayDockLibraryGuideKind.EqualGap,FirstStart:70,FirstEnd:110,SecondStart:160,SecondEnd:200},"Visual gaps differ or reflect centres rather than edges.");
            Assert(neighbours[0].X==30&&neighbours[1].X==200,"Moving a third tile changed a neighbour.");
        });
        test("Library Free placement repeats a neighbour gap vertically without crossing the work area",()=>
        {
            Rect[] neighbours=[new(80,30,40,25),new(80,82,40,40)];
            var result=MayDockLibraryGuideLayout.Snap(new(80,155,40,30),neighbours,work);
            var bounded=MayDockLibraryGuideLayout.Snap(new(80,155,40,30),neighbours,new(4,4,492,174));
            Assert(result.Bounds.Y==149&&result.Vertical is {Kind:MayDockLibraryGuideKind.EqualGap,FirstStart:55,FirstEnd:82,SecondStart:122,SecondEnd:149},"Vertical extension did not copy the visible gap.");
            Assert(bounded.Bounds.Bottom<=178&&bounded.Vertical?.Kind!=MayDockLibraryGuideKind.EqualGap,"A guide went outside the working area.");
        });
        test("Library Free placement does not snap into an unrelated obstacle or match unrelated rows",()=>
        {
            Rect[] congested=[new(30,80,40,40),new(200,80,65,40),new(159,81,10,30)];
            var blocked=MayDockLibraryGuideLayout.Snap(new(103,82,50,35),congested,work);
            var separate=MayDockLibraryGuideLayout.Snap(new(103,82,50,35),[new(30,130,40,40),new(200,80,65,40)],work);
            Assert(blocked.Bounds.Right<=159&&blocked.Horizontal?.Kind!=MayDockLibraryGuideKind.EqualGap,"Equal-distance snap moved the tile into a third object.");
            Assert(separate.Horizontal?.Kind!=MayDockLibraryGuideKind.EqualGap,"Unrelated rows generated a guide.");
        });
    }
}
