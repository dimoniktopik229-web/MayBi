using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace MayBi;

internal sealed partial class CornerStartWindow
{
    private StartSideHandle? sideHandle;

    // The handle stands only while Start opens from the side and may be seen at all.
    private void ShowSideHandle(bool visible)
    {
        if (!visible || disposed || !StartDockLayout.AtSide(app.Settings) || StartDockLayout.IconHidden(app.Settings)) { sideHandle?.Hide(); return; }
        PlaceSideHandle(screen);
        sideHandle!.Show();
    }

    private void PlaceSideHandle(Forms.Screen on)
    {
        if (disposed) return;
        sideHandle ??= new StartSideHandle(app, () => { if (opened) Collapse(); else Open(); }, () => { Collapse(false); ApplySettings(); });
        sideHandle.Stand(on);
    }
}

// The handle of Start at the left or right edge of the screen: half a pill with the Start icon, moved along the edge by hand.
internal sealed class StartSideHandle : Window
{
    private const double Pill = 46, Tall = 80, DockRoom = 78, IconSize = 34;
    private readonly App app;
    private readonly Action press, moved;
    private readonly System.Windows.Shapes.Path pill = new();
    private readonly Grid face = new() { Width = IconSize, Height = IconSize, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
    private Forms.Screen screen = Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0];
    private Geometry contour = Geometry.Empty;
    private Point? pressed;
    private bool dragging;
    private double scale = 1;
    private string iconKey = "";

    internal StartDockAnchor? Anchor { get; private set; }
    internal FrameworkElement SetupFace => face;

    internal StartSideHandle(App app, Action press, Action moved)
    {
        this.app = app; this.press = press; this.moved = moved;
        Title = Localization.Text("MayBi Start"); WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true; Background = Brushes.Transparent;
        ShowInTaskbar = false; ShowActivated = false; Topmost = true; Width = Pill; Height = Tall; Cursor = Cursors.Hand;
        AutomationProperties.SetName(this, Localization.Text("Open MayBi Start"));
        var body = new Grid { Background = Brushes.Transparent, Children = { pill, face } }; Content = body;
        MayFinderGlass.Attach(this, 0, () => contour);
        SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, -20, Native.GetWindowLong(handle, -20) | 0x08000080);
            Seat();
        };
        MouseLeftButtonDown += (_, _) => { pressed = Pointer(); dragging = false; CaptureMouse(); };
        MouseMove += (_, _) => Drag();
        MouseLeftButtonUp += (_, _) => { bool drag = dragging, click = pressed != null && !drag; Release(); if (drag) Drop(); else if (click) this.press(); };
        LostMouseCapture += (_, _) => { bool drag = dragging; Release(); if (drag) Drop(); };
    }

    private static Point Pointer() => Native.GetCursorPos(out var at) ? new(at.X, at.Y) : default;
    private bool Left => app.Settings.StartSide == "Left";
    // A dock at the same edge keeps its place; the icon then stands beside it, without the pill.
    private bool BesideDock => app.Settings.MayDockEnabled && app.Settings.MayDockEdge == app.Settings.StartSide;

    internal void Stand(Forms.Screen on)
    {
        if (dragging) return;
        screen = on; scale = Native.Scale(on);
        bool left = Left, apart = BesideDock;
        var palette = MayFinderAppearance.Live;
        pill.Visibility = apart ? Visibility.Collapsed : Visibility.Visible;
        // The outer half of the pill lies beyond the edge of the screen.
        contour = apart ? new RectangleGeometry(new Rect(0, 0, Pill, Tall), 1, 1) : new RectangleGeometry(new Rect(left ? -Pill : 0, 0, Pill * 2, Tall), 24, 24);
        contour.Freeze(); pill.Data = contour; pill.Fill = palette.Capsule; pill.Stroke = palette.Line; pill.StrokeThickness = .7;
        face.Margin = new(left ? 24 - IconSize / 2 : Pill - 24 - IconSize / 2, 0, 0, 0);
        string key = app.Settings.StartMenuIconStyle + palette.Style;
        if (key != iconKey)
        {
            iconKey = key; face.Children.Clear();
            face.Children.Add(CornerStartIcon.Create(app.Settings, IconSize, palette.Ink));
        }
        MayFinderGlass.Opacity(this, apart ? 0 : 1);
        Seat(); MayFinderGlass.Shape(this);
    }

    private void Seat()
    {
        var area = screen.Bounds;
        int width = (int)Math.Ceiling(Pill * scale), height = (int)Math.Ceiling(Tall * scale), room = BesideDock ? (int)(DockRoom * scale) : 0;
        int x = Left ? area.Left + room : area.Right - width - room;
        // Clear of the strip at the top and of the taskbar at the bottom.
        int y = (int)Math.Clamp(area.Top + area.Height * app.Settings.StartSideAt - height / 2.0, area.Top + 60 * scale, Math.Max(area.Top + 60 * scale, area.Bottom - height - 60 * scale));
        Put(x, y, width, height);
        Anchor = new(new(x, y, width, height), new(x, y, width, height), Left ? "Left" : "Right", screen.DeviceName);
    }

    private void Put(int x, int y, int width, int height)
    {
        IntPtr handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero) Native.SetWindowPos(handle, new IntPtr(-1), x, y, width, height, 0x10);
    }

    private void Drag()
    {
        if (pressed is not {} from) return;
        var at = Pointer();
        if (!dragging && (at - from).Length < 6 * scale) return;
        dragging = true;
        int width = (int)Math.Ceiling(Pill * scale), height = (int)Math.Ceiling(Tall * scale);
        Put((int)at.X - width / 2, (int)at.Y - height / 2, width, height);
    }

    private void Release() { pressed = null; dragging = false; if (IsMouseCaptured) ReleaseMouseCapture(); }

    private void Drop()
    {
        var at = Pointer(); var area = screen.Bounds;
        app.Settings.StartSide = at.X < area.Left + area.Width / 2.0 ? "Left" : "Right";
        app.Settings.StartSideAt = Math.Clamp((at.Y - area.Top) / area.Height, .05, .95);
        app.SaveSettings(); moved();
    }
}
