using System;
using System.Windows;

namespace MayBi;

internal static class TrayMenuTests
{
    internal static void Run(Action<string, Action> test)
    {
        Rect work = new(0, 0, 1920, 1032);
        Size menu = new(326, 490);
        void Place(Point cursor, Rect screen, Point expected)
        {
            var place = TrayMenuLook.Place(cursor, screen, menu, 12);
            if (place != expected) throw new InvalidOperationException($"The menu is at {place} instead of {expected}.");
        }
        test("The tray menu sits above the taskbar and keeps away from the corner", () =>
        {
            Place(new(1860, 1060), work, new(1582, 530));
            Place(new(1500, 1060), work, new(1337, 530));
        });
        test("The tray menu opens down from a bar at the top", () => Place(new(1500, 16), new(0, 30, 1920, 1050), new(1337, 42)));
        test("The tray menu stays on the second monitor", () => Place(new(-1900, 400), new(-1920, 0, 1920, 1000), new(-1908, 412)));
        test("The rows of the tray menu get lower on a low screen, so Quit stays in sight", () =>
        {
            foreach (var (screen, height) in new[] { (1080d, 36d), (864d, 36d), (768d, 34d), (720d, 31d), (600d, 28d) })
                if (TrayMenuLook.RowHeight(screen) != height) throw new InvalidOperationException($"{screen}: {TrayMenuLook.RowHeight(screen)} instead of {height}.");
        });
        test("A tray menu taller than the screen starts at its top", () => Place(new(700, 380), new(0, 0, 1000, 400), new(537, 12)));
    }
}
