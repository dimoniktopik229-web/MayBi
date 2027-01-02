using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;

namespace MayBi;

// The real panels under the page of the quick setup: where they stand, how they look right now, and which of them keep out of sight
// for the half second in which the page draws their movement. All places go to the page as parts of the screen.
internal sealed class SetupLive : IDisposable
{
    private readonly App app;
    private readonly SetupScene scene;
    private readonly HashSet<string> held = [];
    private readonly HashSet<IntPtr> cloaked = [];
    private readonly SetupWindows windows;
    private object[] buttons = [];
    private bool disposed;

    internal SetupLive(App app, SetupScene scene)
    {
        this.app = app; this.scene = scene; windows = new(scene.Bounds);
        FullscreenSurfaceVisibility.Opened += Cover;
        InputManager.Current.PreProcessInput += Pull;
    }

    private static string Kind(Window window) => window switch
    {
        MayDockWindow => "dock", MayStageWindow => "stage", OverlayWindow => "isl", CornerStartWindow or StartSideHandle => "start", FloatingNoteWindow => "note",
        _ => window.Title is "MayFinder traffic" or "MayFinder controls" ? "fin" : ""
    };

    private IEnumerable<Window> Windows(string kind) => app.Windows.Cast<Window>().Where(window => Kind(window) == kind);

    // ---- out of sight and back ----
    internal void Hold(IEnumerable<string> kinds)
    {
        held.UnionWith(kinds);
        foreach (Window window in app.Windows.Cast<Window>().ToArray()) Cover(window);
    }

    internal void Release(IEnumerable<string> kinds)
    {
        held.ExceptWith(kinds);
        if (lifted != null && !pulled && kinds.Contains("start")) { lifted.Opacity = 1; lifted = null; }
        foreach (Window window in app.Windows.Cast<Window>().ToArray()) Cover(window);
        cloaked.RemoveWhere(window => !IsWindow(window));
    }

    // A panel that opens while it is held never shows even for one frame.
    private void Cover(Window window)
    {
        if (disposed || Kind(window) is not { Length: > 0 } kind) return;
        IntPtr handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;
        bool away = held.Contains(kind);
        foreach (IntPtr part in new[] { handle, FullscreenSurfaceVisibility.BackdropOf(handle) })
            if (part != IntPtr.Zero && cloaked.Contains(part) != away && Cloak(part, away)) { if (away) cloaked.Add(part); else cloaked.Remove(part); }
    }

    private static bool Cloak(IntPtr window, bool value) { int on = value ? 1 : 0; return DwmSetWindowAttribute(window, 13, ref on, sizeof(int)) == 0; }

    // ---- open windows and the cards of MayStage ----
    private List<SetupWindows.Flight> Cards()
    {
        if (app.DesktopDock?.Stage is not { IsVisible: true } stage || !Native.GetWindowRect(new WindowInteropHelper(stage).Handle, out var origin)) return [];
        return stage.SetupCards().Select(card => new SetupWindows.Flight(card.Window, SetupWindows.Frame(card.Window),
            new((float)(origin.Left + card.At.X), (float)(origin.Top + card.At.Y), (float)card.At.Width, (float)card.At.Height))).Where(flight => flight.From.Width > 1).ToList();
    }

    // The windows leave at once, towards the side of the stage; where its cards are they learn on the way. The stage waits out of sight until they are there.
    internal void Gather(double rate)
    {
        Hold(["stage"]);
        windows.Gather(rate, app.Settings.MayStageEdge != "Left", () => app.Dispatcher.BeginInvoke(() => { if (!disposed) Release(["stage"]); }));
    }

    internal async Task Aim()
    {
        var clock = Stopwatch.StartNew(); var cards = Cards(); string last = "";
        for (string now; (now = string.Join('|', cards)) != last || cards.Count == 0 && clock.ElapsedMilliseconds < 900; cards = Cards()) { last = now; await Task.Delay(30); }
        windows.Aim(cards);
    }

    internal void Scatter(double rate) { var cards = Cards(); if (cards.Count > 0) windows.Fly(cards.Select(card => card with { From = card.To, To = card.From }).ToArray(), rate); }
    internal void OpenAgain(double rate) => windows.Again(rate);

    // ---- the dock and the icon of Start, dragged by hand ----
    // A click stays a click of the real panel. Once the pointer has moved with the button down, the panel lets go of it and the page draws the rest.
    internal string Step = "";
    private (string Kind, Window Panel, Native.Point At)? press;
    private bool pulled;
    private FrameworkElement? lifted;

    private void Pull(object sender, PreProcessInputEventArgs input)
    {
        if (input.StagingItem.Input is not MouseEventArgs mouse || mouse.RoutedEvent != Mouse.PreviewMouseMoveEvent && mouse.RoutedEvent != Mouse.PreviewMouseDownEvent && mouse.RoutedEvent != Mouse.PreviewMouseUpEvent) return;
        if (mouse.RoutedEvent == Mouse.PreviewMouseDownEvent)
        {
            press = null; pulled = false;
            if (mouse is MouseButtonEventArgs { ChangedButton: MouseButton.Left } && Mouse.DirectlyOver is DependencyObject under && Window.GetWindow(under) is { } panel && Handle(under, panel) is { } kind && Native.GetCursorPos(out var from)) press = (kind, panel, from);
            return;
        }
        if (press is not { } begun) return;
        if (mouse.RoutedEvent == Mouse.PreviewMouseUpEvent || mouse.LeftButton != MouseButtonState.Pressed)
        {
            press = null; if (!pulled) return;
            pulled = false; begun.Panel.ReleaseMouseCapture(); input.Cancel(); return;
        }
        if (!pulled)
        {
            if (!Native.GetCursorPos(out var at) || Math.Max(Math.Abs(at.X - begun.At.X), Math.Abs(at.Y - begun.At.Y)) < 4) return;
            pulled = true; Mouse.Capture(null); Mouse.Capture(begun.Panel); scene.Drag(begun.Kind);
            // The icon in the dock or on the strip is in the hand now.
            if (begun.Kind == "start" && StartIcon(begun.Panel) is { } icon) { lifted = icon; icon.Opacity = .001; }
        }
        input.Cancel();
    }

    private FrameworkElement? StartIcon(Window panel) => panel is MayDockWindow dock ? dock.SetupIcons().FirstOrDefault(item => Plain(item.Key) == "start").Icon : Kind(panel) == "fin" ? app.MayFinder?.SetupStart : null;

    private string? Handle(DependencyObject under, Window panel)
    {
        if (Step == "desk") return panel is MayDockWindow ? "dock" : null;
        if (Step != "start") return null;
        if (Kind(panel) == "start") return panel is CornerStartWindow { IsOpen: true } ? null : "start";
        return StartIcon(panel) is { } icon && (under == icon || under is Visual seen && seen.IsDescendantOf(icon)) ? "start" : null;
    }

    // ---- where everything stands ----
    private double[] Part(Rect at) =>
        [(at.X - scene.Bounds.Left) / scene.Bounds.Width, (at.Y - scene.Bounds.Top) / scene.Bounds.Height, at.Width / scene.Bounds.Width, at.Height / scene.Bounds.Height];

    private bool Here(Rect at) => !at.IsEmpty && at.Width > 1 && at.Height > 1 && at.IntersectsWith(new Rect(scene.Bounds.X, scene.Bounds.Y, scene.Bounds.Width, scene.Bounds.Height));

    private double[]? Place(Window? window)
    {
        if (window is not { IsVisible: true }) return null;
        var at = FullscreenSurfaceVisibility.Painted(window);
        return Here(at) ? Part(at) : null;
    }

    // Start in a corner is its icon alone; its window is larger and reaches the edge.
    private double[]? Corner(Window? start)
    {
        if (start is not CornerStartWindow { SetupFace: { ActualWidth: > 2 } face } || PresentationSource.FromVisual(face) == null) return null;
        var at = new Rect(face.PointToScreen(new Point()), face.PointToScreen(new Point(face.ActualWidth, face.ActualHeight)));
        at.Inflate((54 * at.Width / face.ActualWidth - at.Width) / 2, (54 * at.Width / face.ActualWidth - at.Height) / 2);
        return Here(at) ? Part(at) : null;
    }

    private static Rect? Bar()
    {
        IntPtr bar = FindWindow("Shell_TrayWnd", null);
        return bar != IntPtr.Zero && IsWindowVisible(bar) && Native.GetWindowRect(bar, out var at) ? new Rect(at.Left, at.Top, at.Right - at.Left, at.Bottom - at.Top) : null;
    }

    // The pictures are made only where the page is about to need them: what the finder and the note say, and every icon.
    internal async Task<object> Describe(bool pictures)
    {
        var drawn = new List<(string Name, BitmapSource Picture)>();
        object told = Describe(pictures ? picture => { string name = scene.Name(".png"); drawn.Add((name, picture)); return name; } : null);
        // Packed away from the interface, which has to go on moving meanwhile.
        if (drawn.Count > 0) { var packed = await Task.Run(() => drawn.AsParallel().AsOrdered().Select(item => SetupPc.Png(item.Picture)).ToArray()); for (int i = 0; i < packed.Length; i++) scene.Keep(drawn[i].Name, packed[i]); }
        return told;
    }

    private object Describe(Func<BitmapSource, string>? keep)
    {
        var finder = app.MayFinder;
        // A taskbar that hides itself leaves two pixels on the screen; there is nothing to melt then.
        bool bar = Bar() is { } at && Here(at) && Rect.Intersect(at, new Rect(scene.Bounds.X, scene.Bounds.Y, scene.Bounds.Width, scene.Bounds.Height)) is { Width: > 20, Height: > 20 };
        string? Face(Window? window)
        {
            if (keep == null || window is not { IsVisible: true, Content: FrameworkElement content } || content.ActualWidth < 2 || PresentationSource.FromVisual(content) == null) return null;
            var at = FullscreenSurfaceVisibility.Painted(window); if (!Here(at)) return null;
            var part = new Rect(content.PointFromScreen(at.TopLeft), content.PointFromScreen(at.BottomRight));
            return part.Width < 2 || part.Height < 2 ? null : keep(Draw(content, part, at.Width / part.Width));
        }
        var start = Windows("start").FirstOrDefault(window => window.IsVisible && (window is not CornerStartWindow corner || corner.SetupFace != null && !corner.IsOpen));
        return new
        {
            bar = bar ? Part(Bar()!.Value) : null, buttons, dock = Place(app.DesktopDock?.Dock), stage = Place(app.DesktopDock?.Stage), isl = Place(app.Island),
            finL = Place(finder?.TrafficWindow), finR = Place(finder?.ToolsWindow), start = Corner(start) ?? Place(start), note = Place(Windows("note").FirstOrDefault(window => window.IsVisible)), icons = Icons(start, keep),
            faces = new { finL = Face(finder?.TrafficWindow), finR = Face(finder?.ToolsWindow), note = Face(Windows("note").FirstOrDefault()) }
        };
    }

    private string Plain(string key) => key == DockLayoutPolicy.Start && StartDockLayout.InDock(app.Settings) ? "start" : key;

    private object[] Icons(Window? start, Func<BitmapSource, string>? keep)
    {
        var icons = new List<object>(); var named = new Dictionary<string, int>();
        foreach (var (key, name, element) in app.DesktopDock?.Dock is { IsVisible: true } dock ? dock.SetupIcons() : [])
        {
            // A program has no key of its own; the same name can stand there twice.
            if (key.Length > 0) Add(Plain(key), name, element); else { int nth = named[name] = named.GetValueOrDefault(name) + 1; Add("item:" + name + ":" + nth, name, element); }
        }
        if ((start as CornerStartWindow)?.SetupFace is { } face) Add("start", "", face); else if (start is StartSideHandle side) Add("start", "", side.SetupFace); else if (app.MayFinder?.SetupStart is { IsVisible: true } chip) Add("start", "", chip);
        return icons.ToArray();

        void Add(string key, string name, FrameworkElement element)
        {
            if (element.ActualWidth < 2 || element.ActualHeight < 2 || PresentationSource.FromVisual(element) == null) return;
            try
            {
                var at = new Rect(element.PointToScreen(new Point()), element.PointToScreen(new Point(element.ActualWidth, element.ActualHeight)));
                if (Here(at)) icons.Add(new { k = key, n = name, at = Part(at), pic = keep != null && Draw(element, new Rect(0, 0, element.ActualWidth, element.ActualHeight), at.Width / element.ActualWidth) is var picture && !Empty(picture) ? keep(picture) : null });
            }
            catch (InvalidOperationException) { /* It left the window meanwhile. */ }
        }
    }

    // The dock loads its icons in the background; one that is not there yet must not replace the picture the page already has.
    private static bool Empty(BitmapSource picture)
    {
        var pixels = new byte[picture.PixelWidth * picture.PixelHeight * 4]; picture.CopyPixels(pixels, picture.PixelWidth * 4, 0);
        int seen = 0; for (int i = 3; i < pixels.Length; i += 4) if (pixels[i] > 20) seen++;
        return seen * 20 < picture.PixelWidth * picture.PixelHeight;
    }

    private static BitmapSource Draw(FrameworkElement element, Rect part, double scale)
    {
        // A visual brush sees the element where its parent has put it, not from its own corner.
        var from = VisualTreeHelper.GetParent(element) is Visual parent ? element.TransformToAncestor(parent).TransformBounds(part) : part;
        var drawing = new DrawingVisual(); var size = new Rect(from.Size); scale *= part.Width / from.Width;
        using (var context = drawing.RenderOpen()) context.DrawRectangle(new VisualBrush(element) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = from }, null, size);
        var picture = new RenderTargetBitmap(Math.Max(1, (int)Math.Round(size.Width * scale)), Math.Max(1, (int)Math.Round(size.Height * scale)), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(drawing); picture.Freeze(); return picture;
    }

    // ---- how everything looks ----
    // One still for each panel, taken from the screen itself, so that it covers the panel without a seam.
    internal async Task<object[]> Shots(IReadOnlyCollection<string> kinds)
    {
        var parts = new List<(string Name, Drawing.Rectangle At)>();
        foreach (string kind in kinds.Where(kind => !held.Contains(kind)))
        {
            if (kind == "bar") { if (Bar() is { } bar && Here(bar)) Take("bar", bar, 0); continue; }
            foreach (var window in Windows(kind).Where(window => window.IsVisible))
            {
                var at = FullscreenSurfaceVisibility.Painted(window);
                if (Here(at)) Take(kind == "fin" ? window.Title == "MayFinder traffic" ? "finL" : "finR" : kind, at, 14);
            }
        }
        if (parts.Count == 0) return [];
        var taken = await Task.Run(() => { scene.Unseen(true); try { return parts.Select(part => scene.Shot(part.At)).ToArray(); } finally { scene.Unseen(false); } });
        return parts.Zip(taken).Where(shot => shot.Second != null).Select(shot =>
        {
            var at = shot.First.At; string name = scene.Name(".bmp"); scene.Keep(name, shot.Second!);
            return (object)new { g = shot.First.Name, at = Part(new Rect(at.X, at.Y, at.Width, at.Height)), pic = name };
        }).ToArray();

        void Take(string name, Rect at, double around)
        {
            at.Inflate(around, around);
            var part = Drawing.Rectangle.FromLTRB((int)Math.Floor(at.Left), (int)Math.Floor(at.Top), (int)Math.Ceiling(at.Right), (int)Math.Ceiling(at.Bottom)); part.Intersect(scene.Bounds);
            parts.Add((name, part));
        }
    }

    // The buttons of the Windows taskbar. Windows answers this slowly, so it is asked once, away from the interface.
    internal async Task ReadButtons()
    {
        IntPtr bar = FindWindow("Shell_TrayWnd", null);
        if (bar == IntPtr.Zero) return;
        var found = Task.Run(() =>
        {
            try
            {
                var all = AutomationElement.FromHandle(bar).FindAll(TreeScope.Descendants, new OrCondition(
                    new PropertyCondition(AutomationElement.ClassNameProperty, "Taskbar.TaskListButtonAutomationPeer"), new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton")));
                return all.Cast<AutomationElement>().Select(button => (button.Current.AutomationId == "StartButton" ? "start" : button.Current.Name, At: button.Current.BoundingRectangle))
                    .Where(button => Here(button.At)).Select(button => (object)new { n = button.Item1, at = Part(button.At) }).ToArray();
            }
            catch (Exception error) when (error is ElementNotAvailableException or COMException or InvalidOperationException or TimeoutException) { return []; }
        });
        if (await Task.WhenAny(found, Task.Delay(3000)) == found) buttons = await found;
    }

    // ---- after a change ----
    // Waits until the held panels have taken their new places. They do it unseen, so without their own slide.
    internal async Task Settle()
    {
        var clock = Stopwatch.StartNew(); string last = "";
        for (int same = 0; clock.ElapsedMilliseconds < 1200;)
        {
            if (held.Contains("dock") && app.DesktopDock?.Dock is { } dock) dock.SetVisible(true, true);
            await app.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
            string now = string.Join('|', app.Windows.Cast<Window>().Where(window => window.IsVisible && held.Contains(Kind(window))).Select(window => FullscreenSurfaceVisibility.Painted(window).ToString()));
            same = now == last ? same + 1 : 0; last = now;
            if (same >= 2 && !(held.Contains("dock") && app.DesktopDock?.SetupReading == true)) return;
            await Task.Delay(16);
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; windows.Stop(); FullscreenSurfaceVisibility.Opened -= Cover; InputManager.Current.PreProcessInput -= Pull;
        foreach (IntPtr window in cloaked) Cloak(window, false);
        cloaked.Clear(); held.Clear();
    }

    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] private static extern IntPtr FindWindow(string kind, string? name);
}
