using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

namespace MayBi;

internal static class LibraryWallpaperMotionDiagnostics
{
    internal static async Task Run(App app, OverlayWindow island, string directory, Action<string, bool> check)
    {
        if (!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Library wallpaper and motion fixtures require --isolated-diagnostics.");
        Directory.CreateDirectory(directory);
        void Check(string name, bool pass) => check("Library wallpaper/motion: " + name, pass);
        var evidence = new List<string>();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var settings = app.Settings;
        settings.MayDockEnabled = settings.MayDockLibraryEnabled = true;
        settings.MayStageEnabled = false;
        settings.MayDockVisibility = "Always"; settings.MayDockEdge = "Bottom";
        settings.MayDockLibraryInitialized = settings.MayDockLibraryPersonalInitialized = true;
        settings.MayDockLibraryMode = "All";
        settings.MayDockLibraryCatalog = Enumerable.Range(1, 125)
            .Select(i => new Shortcut { Name = $"Тестовое приложение {i:000}", Target = $@"C:\Fixture\LibraryMotion{i:000}.lnk" }).ToList();
        settings.MayDockLibraryApps = settings.MayDockLibraryCatalog.Take(65).ToList();
        settings.MayDockPins = settings.MayDockLibraryCatalog.Take(3).ToList();
        settings.ReduceMotion = false; settings.EcoMode = false; settings.Performance = "Balanced";
        settings.AnimationMs = 240;
        settings.HideMaximized = settings.HideFullscreen = settings.AlwaysTucked = false;
        app.ChangeSettings(); Motion.Configure(settings);
        var screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
        VisibilityCoordinator.For(app).DiagnosticPublish(new(1, Environment.TickCount64, IntPtr.Zero, IntPtr.Zero,
            IntPtr.Zero, Rect.Empty, Rect.Empty, screen.DeviceName, false, false));
        using var manager = new MayDockCoordinator(app, true);
        var marker = new Border { Background = Brushes.Magenta, Child = new TextBlock
        { Text = "СИНТЕТИЧЕСКОЕ ОКНО — не должно попадать в фон библиотеки", FontSize = 25, Foreground = Brushes.Lime, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(20) } };
        var mock = new Window
        {
            Title = "MayBi · синтетическое фоновое приложение", Width = 620, Height = 360,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            ShowInTaskbar = false, ShowActivated = false, Content = marker
        };
        MayDockLibraryWindow? library = null;
        try
        {
            mock.Show(); bool mockActivated = mock.Activate();
            var mockHandle = new WindowInteropHelper(mock).Handle;
            manager.SetFixture([new DockWindow(mockHandle, (uint)Environment.ProcessId, @"C:\Fixture\LibraryBackdrop.exe",
                "Synthetic backdrop marker", mock.Title, screen.DeviceName, false, SourceWidth: 620, SourceHeight: 360)]);
            if (island.UserHidden) island.ToggleVisibility();
            island.Show(); island.Collapse();
            await Task.Delay(180);
            manager.OpenLibrary();
            library = manager.Library ?? throw new InvalidOperationException("Synthetic library did not open.");
            IntPtr libraryHandle = new WindowInteropHelper(library).Handle;
            IntPtr initialForeground = Native.GetForegroundWindow();
            bool libraryAcquiredFocus = initialForeground == libraryHandle;
            evidence.Add($"Synthetic app Activate returned {mockActivated}; library acquired foreground={libraryAcquiredFocus}; foreground={initialForeground}; library={libraryHandle}.");
            evidence.Add("Foreground checks preserve the initialized foreground. A background diagnostic launch is not required to steal foreground permission.");
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            T Field<T>(string name) => (T)typeof(MayDockLibraryWindow).GetField(name, flags)!.GetValue(library)!;
            void Turn(int page) => typeof(MayDockLibraryWindow).GetMethod("TurnTo", flags)!.Invoke(library, new object[] { page, true });
            bool Settled() => Math.Abs(Field<TranslateTransform>("libraryPageShift").X) < .001 &&
                Math.Abs(Field<Grid>("libraryPageSurface").Opacity - 1) < .001 &&
                typeof(MayDockLibraryWindow).GetField("libraryOutgoingPage", flags)!.GetValue(library) == null;
            bool ForegroundStable()
            {
                IntPtr current = Native.GetForegroundWindow();
                evidence.Add($"t={clock.ElapsedMilliseconds}ms; foreground={current}; initialized={initialForeground}; library={libraryHandle}; acquiredLibrary={libraryAcquiredFocus}.");
                return current == initialForeground;
            }
            bool MockIntact() => mock.IsVisible && Native.IsWindowVisible(mockHandle) && !Native.IsIconic(mockHandle) && mock.WindowState != WindowState.Minimized;
            bool animated = Motion.Enabled && !Motion.SimplifyEffects && !Accessibility.HighContrast;
            Check("opening uses an opaque wallpaper shell without native desktop backdrop", library.DiagnosticBackdropState is { Origin: "Fixture", Opaque: true, NativeBackdrop: false, Video: false });
            Check("fresh opening obeys motion policy", animated ? Field<Grid>("root").Opacity >= 0 && Field<Grid>("root").Opacity <= 1 : Field<Grid>("root").Opacity == 1);
            await Task.Delay(330);
            Check("opening settles without changing the initialized foreground", Field<Grid>("root").Opacity == 1 && ForegroundStable());
            Check("synthetic application stays visible and unminimized behind the library", MockIntact());
            Check("synthetic catalogue has multiple real pages", library.PageCount > 1);
            bool hasBounds = Native.GetWindowRect(libraryHandle, out var libraryBounds);
            var monitorBounds = screen.Bounds; var workArea = screen.WorkingArea;
            evidence.Add($"Physical monitor={screen.DeviceName}; scale={Native.Scale(screen)}; monitor bounds={monitorBounds}; Windows work area={workArea}; native library bounds={libraryBounds.Left},{libraryBounds.Top},{libraryBounds.Right},{libraryBounds.Bottom}; WPF size={library.ActualWidth}x{library.ActualHeight} DIP.");
            Check("native library covers the physical monitor and contains its Windows work area", hasBounds &&
                libraryBounds.Left == monitorBounds.Left && libraryBounds.Top == monitorBounds.Top &&
                libraryBounds.Right == monitorBounds.Right && libraryBounds.Bottom == monitorBounds.Bottom &&
                libraryBounds.Left <= workArea.Left && libraryBounds.Top <= workArea.Top &&
                libraryBounds.Right >= workArea.Right && libraryBounds.Bottom >= workArea.Bottom);
            var wallpaper = Diagnostics.Descendants(library).OfType<Border>().Single(element => AutomationProperties.GetAutomationId(element) == "LibraryWallpaperOnly");
            byte[] before = Pixels(wallpaper);
            marker.Background = Brushes.Lime; ((TextBlock)marker.Child).Foreground = Brushes.Magenta;
            mock.UpdateLayout(); await Task.Delay(60);
            byte[] after = Pixels(wallpaper);
            Check("changing synthetic window contents cannot enter wallpaper pixels", before.Length > 0 && before.SequenceEqual(after) && !ContainsMarker(after));
            StartVisualDiagnostics.Save(library, Path.Combine(directory, "library-wallpaper-open.png"));
            foreach (int percent in new[] { 125, 150 })
            {
                double renderScale = percent / 100d;
                string path = Path.Combine(directory, $"library-wallpaper-render-scale-{percent}.png");
                StartVisualDiagnostics.Save(library, path, renderScale);
                var frame = BitmapFrame.Create(new Uri(path), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                Check($"WPF render-scale {percent}% preserves the full window raster", frame.PixelWidth == (int)Math.Ceiling(library.ActualWidth * renderScale) &&
                    frame.PixelHeight == (int)Math.Ceiling(library.ActualHeight * renderScale) &&
                    Math.Abs(frame.DpiX - 96 * renderScale) < .1 && Math.Abs(frame.DpiY - 96 * renderScale) < .1);
            }

            manager.RaiseLibraryDock();
            var dock = manager.LibraryDock ?? throw new InvalidOperationException("Synthetic library dock missing.");
            IntPtr dockHandle = new WindowInteropHelper(dock).Handle, islandHandle = new WindowInteropHelper(island).Handle;
            Native.GetWindowRect(dockHandle, out var dockBefore); Native.GetWindowRect(islandHandle, out var islandBefore);
            Check("actual dock is above the library shell without taking foreground", dock.IsVisible && Above(dockHandle, libraryHandle) && ForegroundStable());
            bool sameMonitor = Forms.Screen.FromHandle(islandHandle).DeviceName == dock.Monitor;
            if (sameMonitor && island.IsVisible)
                Check("same-monitor main island is above the library shell", Above(islandHandle, libraryHandle));
            else evidence.Add("Main island z-order check skipped: the island is not visible on the library monitor.");

            var pageSnapshot = Field<IReadOnlyList<List<Shortcut>>>("shown");
            var categoryButtons = Field<StackPanel>("categories").Children.Cast<UIElement>().ToArray();
            Turn(1);
            Check("page navigation retains the catalogue pages and category controls",
                ReferenceEquals(pageSnapshot, Field<IReadOnlyList<List<Shortcut>>>("shown")) &&
                categoryButtons.SequenceEqual(Field<StackPanel>("categories").Children.Cast<UIElement>()));
            await Task.Delay(45);
            Check("forward turn updates the page and moves in the correct direction", library.CurrentPage == 1 && (!animated || Field<TranslateTransform>("libraryPageShift").X > 0));
            Check("page turn preserves the initialized foreground", ForegroundStable());
            StartVisualDiagnostics.Save(library, Path.Combine(directory, "library-wallpaper-forward.png"));
            await Task.Delay(290);
            Check("forward turn releases its outgoing image and settles", Settled());
            Turn(0); await Task.Delay(45);
            Check("backward turn reverses direction", library.CurrentPage == 0 && (!animated || Field<TranslateTransform>("libraryPageShift").X < 0));
            await Task.Delay(290);
            Turn(1); await Task.Delay(35); Turn(0); await Task.Delay(35); Turn(1); await Task.Delay(320);
            Check("rapid page reversals settle on the final requested page", library.CurrentPage == 1 && Settled() && ForegroundStable());
            Native.GetWindowRect(dockHandle, out var dockAfter); Native.GetWindowRect(islandHandle, out var islandAfter);
            Check("page motion keeps dock and island native bounds stable", Equal(dockBefore, dockAfter) && Equal(islandBefore, islandAfter));
            Check("page transitions never minimize or hide the underlying application", MockIntact());
            library.DiagnosticSearch("125"); await Task.Delay(40);
            Check("search remains immediately usable after rapid transitions", library.VisibleAppCount == 1 && Settled() && ForegroundStable());
            Check("a new query replaces the catalogue page snapshot", !ReferenceEquals(pageSnapshot, Field<IReadOnlyList<List<Shortcut>>>("shown")));
            library.DiagnosticSearch(""); library.DiagnosticMode(false); await Task.Delay(290);
            Check("Mine mode uses the same settled transition surface", library.VisibleAppCount > 0 && Settled() && ForegroundStable());
            library.DiagnosticMode(true); await Task.Delay(290);
            Check("All mode returns without retaining an outgoing page", library.PageCount > 1 && Settled() && ForegroundStable());

            settings.ReduceMotion = true; app.ChangeSettings(); Motion.Configure(settings);
            Turn(1);
            Check("reduced motion changes pages immediately with no transition snapshot", library.CurrentPage == 1 && Settled() && Field<Grid>("root").Opacity == 1);
            Check("reduced motion keeps the wallpaper shell opaque", library.DiagnosticBackdropState.Opaque && !library.DiagnosticBackdropState.NativeBackdrop);
            library.Close();
            Check("closing releases the library visibility lease and preserves the synthetic app", !app.DesktopLibraryVisible && MockIntact());
            manager.OpenLibrary(); library = manager.Library ?? throw new InvalidOperationException("Reduced-motion library did not reopen.");
            Check("fresh reduced-motion opening is immediately fully visible", Field<Grid>("root").Opacity == 1 && library.DiagnosticBackdropState.Opaque);
            typeof(MayDockLibraryWindow).GetMethod("CloseWithLibraryMotion", flags)!.Invoke(library, null);
            await Task.Delay(180);
            Check("reduced-motion close is immediate and leaves the underlying app intact", !library.IsVisible && !app.DesktopLibraryVisible && MockIntact());
        }
        finally
        {
            if (library?.IsVisible == true) library.Close();
            mock.Close();
            File.WriteAllLines(Path.Combine(directory, "library-wallpaper-motion-evidence.txt"), evidence.Concat(new[]
            {
                "Only owned synthetic windows and catalogue entries are used. No desktop/application screenshot is used as wallpaper.",
                "PNGs are WPF renders of the library window; native HWND z-order, foreground and visibility are checked separately.",
                "The 125% and 150% PNGs are WPF render-scale checks, not physical monitor DPI transitions. Bounds and scale above describe the one actual monitor used.",
                "Foreground acceptance is strict equality with the initialized foreground; a transfer away from an acquired Library HWND fails. A separate visible native-input fixture requires the Library HWND to receive real keyboard messages.",
                "Fixture backdrop is a deterministic neutral wallpaper. Actual Windows image/video wallpaper loading is outside this synthetic suite."
            }));
        }
    }

    private static byte[] Pixels(FrameworkElement element)
    {
        element.UpdateLayout();
        int width = Math.Max(1, (int)Math.Ceiling(element.ActualWidth)), height = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
        var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(element);
        var bytes = new byte[width * height * 4]; bitmap.CopyPixels(bytes, width * 4, 0); return bytes;
    }
    private static bool ContainsMarker(byte[] pixels)
    {
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            if ((pixels[i] > 220 && pixels[i + 1] < 25 && pixels[i + 2] > 220) ||
                (pixels[i] < 25 && pixels[i + 1] > 220 && pixels[i + 2] < 25)) return true;
        return false;
    }
    private static bool Equal(Native.Rect first, Native.Rect second) => first.Left == second.Left && first.Top == second.Top && first.Right == second.Right && first.Bottom == second.Bottom;
    private static bool Above(IntPtr target, IntPtr lower)
    {
        var seen = new HashSet<IntPtr>();
        for (IntPtr next = GetWindow(lower, 3); next != IntPtr.Zero && seen.Add(next) && seen.Count < 4096; next = GetWindow(next, 3))
            if (next == target) return true;
        return false;
    }
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
}
