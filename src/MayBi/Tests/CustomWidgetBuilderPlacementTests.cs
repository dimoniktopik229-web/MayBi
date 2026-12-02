using System;
using System.Windows;

namespace MayBi;

internal static class CustomWidgetBuilderPlacementTests
{
    internal static void Run(Action<string, bool> test)
    {
        var work = new Rect(-2560, -1440, 1600, 900);
        var placed = new Rect(-2360, -1260, 150, 45);
        var blocker = new Rect(-2400, -1280, 250, 100);
        var exact = CustomWidgetBuilderPlacement.FindFreeSpace(placed, work, 1.25, false, 16, [blocker]);
        test("Custom widget placement finds the nearest non-overlapping position on an offset display",
            exact == new Rect(-2360, -1325, 150, 45));

        var snapped = CustomWidgetBuilderPlacement.FindFreeSpace(placed, work, 1.25, true, 16, [blocker]);
        test("Custom widget placement searches the selected monitor grid at mixed DPI",
            snapped == new Rect(-2360, -1340, 150, 45));

        var narrowWork = new Rect(0, 0, 101, 20);
        var right = CustomWidgetBuilderPlacement.FindFreeSpace(new Rect(0, 0, 40, 20), narrowWork, 1, true, 16,
            [new Rect(0, 0, 61, 20)]);
        test("Custom widget placement can reach a free right edge between grid lines",
            right == new Rect(61, 0, 40, 20));

        var blocked = CustomWidgetBuilderPlacement.FindFreeSpace(placed, work, 1.25, true, 16, [work]);
        test("Custom widget placement leaves an occupied display unchanged when the widget cannot fit", blocked == null);

        var available = CustomWidgetBuilderPlacement.FindFreeSpace(placed, work, 1.25, true, 16, []);
        test("Custom widget placement keeps already available custom coordinates", available == placed);
    }
}
