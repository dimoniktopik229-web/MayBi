using System;
using System.Windows;

namespace MayBi;

internal static class MayDockLibraryWidgetPlacementTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool ok,string reason){if(!ok)throw new InvalidOperationException(reason);}
        test("Library picker reserves the chosen widget size without changing occupied app cells",()=>
        {
            Rect[] occupied=[new(4,4,143,268)];
            var mini=MayDockLibraryWidgetPlacement.Plan(new(330,280),new(160,112),occupied,1,2,100);
            var standard=MayDockLibraryWidgetPlacement.Plan(new(330,280),new(260,180),occupied,1,2,100);
            Assert(mini.Destination==MayDockWidgetDestination.CurrentPage&&mini.Position.X>=155,"Mini should fit next to an existing app at its real dimensions.");
            Assert(standard.Destination==MayDockWidgetDestination.NewPage,"The standard widget needs a new page, not movement of the existing app.");
        });
        test("Library picker detects the exact free edge of the board and clamps tiny layouts like the page renderer",()=>
        {
            Rect[] occupied=[new(4,4,77,112)];
            var exact=MayDockLibraryWidgetPlacement.Plan(new(253,120),new(160,112),occupied,0,1,100);
            Assert(exact.Destination==MayDockWidgetDestination.CurrentPage&&exact.Position==new Point(89,4),"A valid non-lattice edge was skipped or the margin was ignored.");
            var narrow=MayDockLibraryWidgetPlacement.Plan(new(210,130),new(420,160),[],0,1,100);
            Assert(narrow.Destination==MayDockWidgetDestination.CurrentPage&&narrow.DisplaySize==new Size(202,122),"The page clamps the widget's display bounds; that same size must drive collision testing.");
        });
        test("Library picker respects both caps and only creates blank space when available",()=>
        {
            Assert(MayDockLibraryWidgetPlacement.Plan(new(330,280),new(160,112),[],12,2,100).Destination==MayDockWidgetDestination.WidgetLimit,"A page with 12 widgets may not add another automatically.");
            Assert(MayDockLibraryWidgetPlacement.Plan(new(330,280),new(160,112),[new(4,4,322,272)],2,100,100).Destination==MayDockWidgetDestination.PageLimit,"A full last page must not gain an overlapping widget or exceed its cap.");
            Assert(MayDockLibraryWidgetPlacement.Plan(new(0,0),new(160,112),[],0,1,100).Destination==MayDockWidgetDestination.Unavailable,"A board that has not been arranged should not alter the user's pages.");
        });
    }
}
