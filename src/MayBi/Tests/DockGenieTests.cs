using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class DockGenieTests
{
    internal static void Run(Action<string, Action> test)
    {
        test("Genie clock advances from composition timestamps once per frame", () =>
        {
            var clock = new DockGenieFrameClock();
            Check(clock.TryElapsed(TimeSpan.FromMilliseconds(100), out double initial) && initial == 0);
            Check(!clock.TryElapsed(TimeSpan.FromMilliseconds(100), out _));
            Check(!clock.TryElapsed(TimeSpan.FromMilliseconds(90), out _));
            Check(clock.TryElapsed(TimeSpan.FromMilliseconds(107), out double elapsed) && elapsed == 7);
        });
        test("Genie restore is superseded by another action or a different foreground HWND", () =>
        {
            var dock = new DockWindowIdentity(new IntPtr(41), 98);
            var beforePress = new DockWindowIdentity(new IntPtr(44), 10);
            var differentWindow = new DockWindowIdentity(new IntPtr(45), 10);
            var request = new DockGenieRestoreRequest(7, dock, beforePress, 98);
            Check(request.Current(7, dock));
            Check(request.Current(7, beforePress));
            Check(!request.Current(7, differentWindow));
            Check(!request.Current(7, new DockWindowIdentity(dock.Handle, 7)));
            Check(!request.Current(8, dock));
            Check(!request.Current(7, default));

            var initiallyFocusedDock = request with { BeforePress = default };
            Check(initiallyFocusedDock.CanAnimate && initiallyFocusedDock.Current(7, dock));
            Check(!initiallyFocusedDock.Current(7, beforePress));
        });
        test("Genie restore uses a recent single-use snapshot for the exact window identity", () =>
        {
            var cache = new DockGenieSnapshotCache();
            var window = new DockWindow(new IntPtr(4), 7, "", "Synthetic", "Synthetic", "Display", false, ProcessCreated: 19);
            var image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Pbgra32, null, new byte[4], 4);
            image.Freeze();
            var snapshot = new DockGenieSnapshot(image, new Rect(10, 10, 200, 160));
            cache.Store(window, snapshot, 1);
            Check(cache.Take(window with { Pid = 8 }, 2) == null);
            Check(cache.Take(window with { ProcessCreated = 20 }, 2) == null);
            Check(cache.Take(window, 2) == snapshot);
            Check(cache.Take(window, 2) == null);
            cache.Store(window, snapshot, 2);
            Check(cache.Take(window, 120_003) == null);
        });
        test("Genie defaults and duration bounds match the author controls", () =>
        {
            var profile = new Settings();
            Check(DockGenieOptions.From(profile) == new DockGenieOptions(false, 450, true));
            profile.MayDockGenieAnimationStyle = "modern";
            profile.MayDockGenieAnimationDurationMs = 5000;
            profile.MayDockGenieAnimateRestore = false;
            Check(DockGenieOptions.From(profile) == new DockGenieOptions(true, 2000, false));
            profile.MayDockGenieAnimationDurationMs = -1;
            Check(DockGenieOptions.From(profile).DurationMs == 50);
        });
        test("Genie Classic and Modern share endpoints while bending differently", () =>
        {
            var window = new Rect(100, 100, 720, 500);
            foreach (string edge in new[] { "Bottom", "Top", "Left", "Right" })
            {
                var icon = edge switch
                {
                    "Top" => new Rect(840, 24, 14, 14),
                    "Left" => new Rect(24, 680, 14, 14),
                    _ => new Rect(840, 680, 14, 14)
                };
                foreach (double fraction in new[] { 0, .32, .81, 1 })
                {
                    Check(DockGenieGeometry.Slice(window, icon, edge, 0, fraction) ==
                          DockGenieGeometry.Slice(window, icon, edge, 0, fraction, modern: true));
                    Check(DockGenieGeometry.Slice(window, icon, edge, 1, fraction) ==
                          DockGenieGeometry.Slice(window, icon, edge, 1, fraction, modern: true));
                    Check(DockGenieGeometry.Slice(window, icon, edge, .45, fraction) !=
                          DockGenieGeometry.Slice(window, icon, edge, .45, fraction, modern: true));
                }
            }
        });
    }

    private static void Check(bool condition)
    {
        if (!condition) throw new InvalidOperationException("Genie operation differed from the expected result.");
    }
}
