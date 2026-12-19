using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MayBi;

// The "action needed" capsule beside the island. At first a mini capsule: one icon and a short title, as tall as
// the island. Pointing at it (or a click) unfolds it downward: what to do and how, one button, "later" and hide.
internal sealed class ActionHintWindow : StableWindow
{
    private const int ExtendedStyles = -20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint PositionWithoutActivation = 0x0010 | 0x0200;
    private const double OpenWidth = 340;
    // The same plate as the activity capsules: their material, rounding and typeface.
    private readonly Border root = MayFinderAppearance.Card(new Grid(), Radius, false);
    private const double Radius = 17, OpenRadius = 22;
    private double corner = Radius;
    private readonly TranslateTransform reveal = new();
    private readonly DispatcherTimer foldTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };
    private HwndSource? source;
    private IntPtr handle;
    private bool unfolded, busyNow;
    private string builtKey = "";
    private (IReadOnlyList<ActionHint> Hints, int Index, bool Busy, Rect Island, string Edge, Brush Fill, IReadOnlyList<Rect> Avoid)? last;
    internal event Action<string>? RunRequested, SnoozeRequested, HideRequested;
    internal event Action? NextRequested;
    internal event Action<bool>? PointerChanged;
    internal string? HintId { get; private set; }
    internal Rect Bounds { get; private set; }

    internal ActionHintWindow()
    {
        Title = Localization.Text("MayBi action needed");
        ShowActivated = false; ShowInTaskbar = false; Topmost = true;
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        AllowsTransparency = true; Background = Brushes.Transparent; Focusable = false;
        root.RenderTransform = reveal; root.Tag = "MayFinderPreserve";
        if (root is SurfaceBorder glass) glass.Liquid = "Capsules";
        FontFamily = MayFinderWidgets.NetworkFont;
        MayFinderGlass.Attach(this, Radius, () => new RectangleGeometry(new Rect(0, 0, Math.Max(0, ActualWidth), Math.Max(0, ActualHeight)), corner, corner));
        Content = root;
        MouseEnter += (_, _) => { foldTimer.Stop(); PointerChanged?.Invoke(true); SetUnfolded(true); };
        MouseLeave += (_, _) => { PointerChanged?.Invoke(false); foldTimer.Stop(); foldTimer.Start(); };
        MouseLeftButtonUp += (_, _) => SetUnfolded(true);
        foldTimer.Tick += (_, _) => { foldTimer.Stop(); if (!IsMouseOver && !busyNow) SetUnfolded(false); };
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, ExtendedStyles, Native.GetWindowLong(handle, ExtendedStyles) | ToolWindow | NoActivate);
            source = HwndSource.FromHwnd(handle);
            source?.AddHook(HandleMessage);
        };
    }

    protected override void OnClosed(EventArgs e)
    {
        foldTimer.Stop();
        if (source is { IsDisposed: false }) source.RemoveHook(HandleMessage);
        source = null; handle = IntPtr.Zero;
        base.OnClosed(e);
    }

    private void SetUnfolded(bool value)
    {
        if (unfolded == value) return;
        unfolded = value;
        if (last is { } a && IsVisible) Present(a.Hints, a.Index, a.Busy, a.Island, a.Edge, a.Fill, a.Avoid, false);
    }

    // island is the painted island in screen pixels. edge is the dock edge from Settings.DockEdge.
    internal void Present(IReadOnlyList<ActionHint> hints, int index, bool busy, Rect island, string edge, Brush fill, IReadOnlyList<Rect> avoid, bool animate)
    {
        if (hints.Count == 0) { Dismiss(); return; }
        index = Math.Clamp(index, 0, hints.Count - 1);
        var hint = hints[index];
        bool opening = !IsVisible;
        if (opening) unfolded = false;
        last = (hints, index, busy, island, edge, fill, avoid);
        HintId = hint.Id; busyNow = busy;
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(island.Left + island.Width / 2), (int)(island.Top + island.Height / 2)));
        double scale = Native.Scale(screen);
        double miniHeight = Math.Max(24, Math.Round(island.Height / scale));
        bool bottom = edge == "Bottom";
        corner = unfolded ? OpenRadius : Math.Min(Radius, miniHeight / 2);
        root.CornerRadius = new(corner);
        root.Background = MayFinderAppearance.Capsule;
        string key = hint.Id + "|" + hint.Title + "|" + hint.Detail + "|" + hint.Button + "|" + unfolded + "|" + hints.Count + "|" + index + "|" + busy + "|" + miniHeight;
        if (key != builtKey)
        {
            builtKey = key;
            root.Child = unfolded ? BuildOpen(hints, index, busy) : BuildMini(hints, hint, miniHeight);
        }
        root.Padding = unfolded ? new(14, 10, 12, 12) : new(7, 0, 14, 0);
        root.Width = unfolded ? OpenWidth : double.NaN;
        root.Height = unfolded ? double.NaN : miniHeight;
        root.Measure(new Size(unfolded ? OpenWidth : double.PositiveInfinity, double.PositiveInfinity));
        double width = Math.Ceiling(unfolded ? OpenWidth : root.DesiredSize.Width), height = Math.Ceiling(unfolded ? root.DesiredSize.Height : miniHeight);
        Width = width; Height = height;
        var display = screen.Bounds;
        var target = Place(island, new Rect(display.Left, display.Top, display.Width, display.Height),
            new Size(Math.Ceiling(width * scale), Math.Ceiling(height * scale)), edge, scale, avoid);
        Bounds = target;
        if (opening)
        {
            new WindowInteropHelper(this).EnsureHandle();
            Place(target);
            if (animate && Motion.Enabled) RevealFromIsland(target, island);
            Show();
        }
        Place(target);
        MayFinderGlass.QueueShape(this);
    }

    internal void Dismiss()
    {
        HintId = null; builtKey = ""; unfolded = false; last = null; foldTimer.Stop();
        if (IsVisible) Hide();
    }

    // The capsule sits on the right of the island, beyond the island's own right capsule (avoid). With no room
    // there it goes left of the left capsule; with no room on either side it hangs just under the island.
    internal static Rect Place(Rect island, Rect display, Size size, string edge, double scale, IReadOnlyList<Rect>? avoid = null)
    {
        double seam = Math.Max(1, Math.Round(2 * scale)), gap = Math.Max(2, Math.Round(4 * scale));
        double width = Math.Min(display.Width, size.Width), height = Math.Min(display.Height, size.Height);
        double top = edge == "Bottom" ? island.Bottom - height : island.Top;
        double rightEdge = island.Right - seam, leftEdge = island.Left + seam;
        if (avoid != null)
            foreach (var block in avoid)
            {
                if (block.IsEmpty || block.Bottom <= island.Top || block.Top >= island.Bottom) continue;
                if (block.Left >= island.Left + island.Width / 2) { rightEdge = Math.Max(rightEdge, block.Right + gap - seam); }
                else { leftEdge = Math.Min(leftEdge, block.Left - gap + seam); }
            }
        double left = rightEdge;
        if (left + width > display.Right)
        {
            left = leftEdge - width;
            if (left < display.Left)
            {
                // No room beside the island: hang just under it, never over a capsule.
                top = edge == "Bottom" ? island.Top - height - gap : island.Bottom + gap;
                left = island.Right - width;
            }
        }
        return new Rect(Math.Round(Math.Clamp(left, display.Left, Math.Max(display.Left, display.Right - width))),
            Math.Round(Math.Clamp(top, display.Top, Math.Max(display.Top, display.Bottom - height))), width, height);
    }

    // The slot beside the island that the activity capsule and the power countdown use (screen pixels).
    internal static Rect? CompanionSlot(Rect island)
    {
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(island.Left + island.Width / 2), (int)(island.Top + island.Height / 2)));
        var b = screen.Bounds;
        return CompanionSlot(island, new Rect(b.Left, b.Top, b.Width, b.Height), Native.Scale(screen));
    }

    internal static Rect? CompanionSlot(Rect island, Rect display, double scale) => PowerDropPlacement.Place(island, display, scale)?.Bounds;

    private static Brush Accent => Application.Current?.TryFindResource("Accent") as Brush ?? SystemColors.HighlightBrush;

    // A bold glyph on a round tint of the theme accent, like the readings in the capsules.
    private static FrameworkElement HintIcon(ActionHint hint)
    {
        var glyph = Icons.Create(hint.Icon, 14, Accent);
        if (glyph is Viewbox { Child: Canvas canvas })
            foreach (var child in canvas.Children)
                if (child is System.Windows.Shapes.Path stroke && stroke.StrokeThickness > 0) stroke.StrokeThickness *= 1.35;
        var tint = Accent.Clone(); tint.Opacity = .2;
        return new Border { Width = 24, Height = 24, CornerRadius = new(12), Background = tint, Child = glyph, VerticalAlignment = VerticalAlignment.Center };
    }

    // One line, always whole: icon, short title and a small count when there is more than one thing to do.
    private FrameworkElement BuildMini(IReadOnlyList<ActionHint> hints, ActionHint hint, double height)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Background = Brushes.Transparent };
        var icon = HintIcon(hint); icon.Margin = new(0, 0, 8, 0); row.Children.Add(icon);
        var title = UI.Text(hint.Title, 12.5, MayFinderAppearance.Ink); title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.NoWrap; title.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(title);
        if (hints.Count > 1)
        {
            var count = UI.Text("+" + (hints.Count - 1), 10.5, Accent); count.FontWeight = FontWeights.Bold; count.Margin = new(8, 0, 0, 0); count.TextWrapping = TextWrapping.NoWrap; count.VerticalAlignment = VerticalAlignment.Center; row.Children.Add(count);
        }
        row.ToolTip = hint.Detail;
        System.Windows.Automation.AutomationProperties.SetName(row, hint.Title + ". " + hint.Detail);
        return row;
    }

    // Unfolded: what to do and how, one button, "later" and hide.
    private FrameworkElement BuildOpen(IReadOnlyList<ActionHint> hints, int index, bool busy)
    {
        var hint = hints[index];
        string id = hint.Id;
        var column = new StackPanel();
        var top = new Grid();
        top.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new() { Width = GridLength.Auto }); top.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var icon = HintIcon(hint); icon.Margin = new(0, 0, 8, 0); top.Children.Add(icon);
        var title = UI.Text(hint.Title, 12.5, MayFinderAppearance.Ink); title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.NoWrap; title.VerticalAlignment = VerticalAlignment.Center; title.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(title, 1); top.Children.Add(title);
        if (hints.Count > 1)
        {
            var counter = UI.Text((index + 1) + "/" + hints.Count, 10.5, Accent); counter.FontWeight = FontWeights.Bold; counter.Margin = new(8, 0, 4, 0); counter.TextWrapping = TextWrapping.NoWrap;
            counter.Cursor = Cursors.Hand; counter.Background = Brushes.Transparent; counter.ToolTip = Localization.Format("{0} of {1} · click for the next", index + 1, hints.Count);
            counter.MouseLeftButtonUp += (_, e) => { e.Handled = true; NextRequested?.Invoke(); };
            Grid.SetColumn(counter, 2); top.Children.Add(counter);
        }
        var hide = Small("x", "Hide", () => HideRequested?.Invoke(id)); Grid.SetColumn(hide, 3); top.Children.Add(hide);
        column.Children.Add(top);
        var detail = UI.Text(hint.Detail, 11.5, MayFinderAppearance.Muted); detail.LineHeight = 17; detail.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; detail.Margin = new(32, 6, 0, 10);
        column.Children.Add(detail);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(32, 0, 0, 0) };
        var primary = UI.Button(busy ? Localization.Text("Working…") : hint.Button, () => RunRequested?.Invoke(id), true);
        primary.IsEnabled = !busy; IslandNoticeStyle.Pill(primary, true); primary.Margin = new(0, 0, 8, 0);
        actions.Children.Add(primary);
        var later = UI.CaptionButton("Later", () => SnoozeRequested?.Invoke(id));
        IslandNoticeStyle.Pill(later); later.BorderThickness = new(0);
        later.ToolTip = Localization.Text("Remind in 1 hour");
        actions.Children.Add(later);
        column.Children.Add(actions);
        System.Windows.Automation.AutomationProperties.SetName(column, hint.Title + ". " + hint.Detail);
        return column;
    }

    private static Button Small(string icon, string name, Action action)
    {
        var button = Icons.Button(icon, name, action, false, 24);
        button.Content = Icons.Create(icon, 12, MayFinderAppearance.Muted); button.Padding = new(0); button.Margin = new(0);
        button.Background = Brushes.Transparent; button.BorderThickness = new(0); button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    private void Place(Rect target) =>
        Native.SetWindowPos(handle, new IntPtr(-1), (int)target.Left, (int)target.Top, (int)target.Width, (int)target.Height, PositionWithoutActivation);

    // Slides out of the island: starts tucked back toward it and fades in.
    private void RevealFromIsland(Rect target, Rect island)
    {
        double start = target.Left >= island.Left ? -30 : 30;
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(200);
        reveal.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(start, 0, duration) { EasingFunction = easing, FillBehavior = FillBehavior.Stop });
        root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = easing, FillBehavior = FillBehavior.Stop });
    }

    private static IntPtr HandleMessage(IntPtr hwnd, int message, IntPtr wp, IntPtr lp, ref bool handled)
    {
        const int MouseActivate = 0x0021;
        if (message != MouseActivate) return IntPtr.Zero;
        handled = true;
        return new IntPtr(3); // MA_NOACTIVATE: clicking the capsule never steals focus.
    }
}
