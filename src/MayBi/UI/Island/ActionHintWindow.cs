using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Forms = System.Windows.Forms;

namespace MayBi;

// The "action needed" capsule: grows out of the island's right side, says what to do and offers one button.
// Several hints form a queue (dots; click them for the next one). The moon snoozes, the cross hides.
internal sealed class ActionHintWindow : StableWindow
{
    private const int ExtendedStyles = -20, ToolWindow = 0x80, NoActivate = 0x08000000;
    private const uint PositionWithoutActivation = 0x0010 | 0x0200;
    private const double CapsuleWidth = 468, Radius = 26;
    private readonly Border root = new() { Width = CapsuleWidth, BorderThickness = new(1, 0, 1, 1), Padding = new(16, 8, 10, 10) };
    private readonly TranslateTransform reveal = new();
    private HwndSource? source;
    private IntPtr handle;
    internal event Action<string>? RunRequested, SnoozeRequested, HideRequested;
    internal event Action? NextRequested, ChoiceHintsRequested, ChoiceChatRequested;
    private const string ChoiceId = "\u0001choice";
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
        Width = CapsuleWidth;
        root.RenderTransform = reveal;
        Content = root;
        MouseEnter += (_, _) => PointerChanged?.Invoke(true);
        MouseLeave += (_, _) => PointerChanged?.Invoke(false);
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
        if (source is { IsDisposed: false }) source.RemoveHook(HandleMessage);
        source = null; handle = IntPtr.Zero;
        base.OnClosed(e);
    }

    // island is the painted island in screen pixels. edge is the dock edge from Settings.DockEdge.
    internal void Present(IReadOnlyList<ActionHint> hints, int index, bool busy, Rect island, string edge, Brush fill, bool animate)
    {
        if (hints.Count == 0) { Dismiss(); return; }
        index = Math.Clamp(index, 0, hints.Count - 1);
        var hint = hints[index];
        bool opening = !IsVisible, changed = HintId != hint.Id;
        HintId = hint.Id;
        bool bottom = edge == "Bottom";
        root.CornerRadius = bottom ? new(Radius, Radius, 0, 0) : new(0, 0, Radius, Radius);
        root.Background = fill; root.BorderBrush = UI.Brush("#18FFFFFF");
        if (changed || opening) root.Child = Build(hints, index, busy);
        else if (root.Child is Grid grid && grid.Tag is Button primary) { primary.IsEnabled = !busy; primary.Content = busy ? Localization.Text("Working…") : hint.Button; }
        Layout(island, edge, opening, animate);
    }

    // The two-way choice after a click on Spark: see what Spark wants, or open May Ai.
    internal void PresentChoice(int count, Rect island, string edge, Brush fill, bool animate)
    {
        bool opening = !IsVisible, changed = HintId != ChoiceId;
        HintId = ChoiceId;
        root.CornerRadius = edge == "Bottom" ? new(Radius, Radius, 0, 0) : new(0, 0, Radius, Radius);
        root.Background = fill; root.BorderBrush = UI.Brush("#18FFFFFF");
        if (changed || opening) root.Child = BuildChoice(count);
        Layout(island, edge, opening, animate);
    }

    private void Layout(Rect island, string edge, bool opening, bool animate)
    {
        var screen = Forms.Screen.FromPoint(new System.Drawing.Point((int)(island.Left + island.Width / 2), (int)(island.Top + island.Height / 2)));
        double scale = Native.Scale(screen);
        root.Measure(new Size(CapsuleWidth, double.PositiveInfinity));
        double height = Math.Ceiling(root.DesiredSize.Height);
        Height = height;
        var display = screen.Bounds;
        var target = Place(island, new Rect(display.Left, display.Top, display.Width, display.Height),
            new Size(Math.Ceiling(CapsuleWidth * scale), Math.Ceiling(height * scale)), edge, scale);
        Bounds = target;
        if (opening)
        {
            new WindowInteropHelper(this).EnsureHandle();
            Place(target);
            if (animate && Motion.Enabled) RevealFromIsland(target, island);
            Show();
        }
        Place(target);
    }

    internal void Dismiss()
    {
        HintId = null;
        if (IsVisible) Hide();
    }

    // The capsule sits on the right of the island; with no room there it moves to the left.
    internal static Rect Place(Rect island, Rect display, Size size, string edge, double scale)
    {
        double seam = Math.Max(1, Math.Round(2 * scale));
        double width = Math.Min(display.Width, size.Width), height = Math.Min(display.Height, size.Height);
        double left = island.Right - seam;
        if (left + width > display.Right) left = island.Left - width + seam;
        double top = edge == "Bottom" ? island.Bottom - height : island.Top;
        if (edge is "Left" or "Right") top = island.Top;
        return new Rect(Math.Round(Math.Clamp(left, display.Left, Math.Max(display.Left, display.Right - width))),
            Math.Round(Math.Clamp(top, display.Top, Math.Max(display.Top, display.Bottom - height))), width, height);
    }

    private FrameworkElement Build(IReadOnlyList<ActionHint> hints, int index, bool busy)
    {
        var hint = hints[index];
        var grid = new Grid();
        for (int i = 0; i < 6; i++) grid.ColumnDefinitions.Add(new() { Width = i == 1 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        var accent = Color.FromRgb(0xFF, 0xB4, 0x54);
        var badge = new Border { Width = 30, Height = 30, CornerRadius = new(15), Background = new SolidColorBrush(Color.FromArgb(0x24, accent.R, accent.G, accent.B)), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 12, 0), Child = Icons.Create(hint.Icon, 16, new SolidColorBrush(accent)) };
        ((FrameworkElement)badge.Child).HorizontalAlignment = HorizontalAlignment.Center; ((FrameworkElement)badge.Child).VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(badge);
        // Long text never leaves the capsule: the title is one trimmed line, the detail at most two lines.
        var title = UI.Text(hint.Title, 13); title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis;
        var detail = UI.Text(hint.Detail, 11, UI.Muted); detail.LineHeight = 15; detail.LineStackingStrategy = LineStackingStrategy.BlockLineHeight; detail.MaxHeight = 30; detail.TextTrimming = TextTrimming.CharacterEllipsis; detail.VerticalAlignment = VerticalAlignment.Top;
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MinWidth = 0, Margin = new(0, 0, 10, 0) };
        words.Children.Add(title); words.Children.Add(detail);
        Grid.SetColumn(words, 1); grid.Children.Add(words);
        if (hints.Count > 1)
        {
            var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 10, 0), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            for (int i = 0; i < Math.Min(hints.Count, 6); i++)
                dots.Children.Add(new System.Windows.Shapes.Ellipse { Width = 5, Height = 5, Margin = new(2, 0, 2, 0), Fill = i == index ? Brushes.White : UI.Brush("#40FFFFFF") });
            var counter = UI.Text((index + 1) + "/" + hints.Count, 10.5, UI.Muted); counter.Margin = new(6, 0, 0, 0); counter.VerticalAlignment = VerticalAlignment.Center; counter.TextWrapping = TextWrapping.NoWrap;
            dots.Children.Add(counter);
            dots.ToolTip = Localization.Format("{0} of {1} · click for the next", index + 1, hints.Count);
            dots.MouseLeftButtonUp += (_, e) => { e.Handled = true; NextRequested?.Invoke(); };
            Grid.SetColumn(dots, 2); grid.Children.Add(dots);
        }
        string id = hint.Id;
        var primary = UI.Button(busy ? Localization.Text("Working…") : hint.Button, () => RunRequested?.Invoke(id), true);
        primary.IsEnabled = !busy; primary.MinHeight = 30; primary.Padding = new(14, 4, 14, 4); primary.Tag = new CornerRadius(15); primary.VerticalAlignment = VerticalAlignment.Center; primary.Margin = new(0, 0, 6, 0);
        Grid.SetColumn(primary, 3); grid.Children.Add(primary); grid.Tag = primary;
        var snooze = Small("sleep", "Remind in 1 hour", () => SnoozeRequested?.Invoke(id)); Grid.SetColumn(snooze, 4); grid.Children.Add(snooze);
        var hide = Small("x", "Hide", () => HideRequested?.Invoke(id)); Grid.SetColumn(hide, 5); grid.Children.Add(hide);
        System.Windows.Automation.AutomationProperties.SetName(grid, hint.Title + ". " + hint.Detail);
        return grid;
    }

    private FrameworkElement BuildChoice(int count)
    {
        var grid = new Grid();
        for (int i = 0; i < 3; i++) grid.ColumnDefinitions.Add(new() { Width = i == 0 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        var accent = Color.FromRgb(0xFF, 0xB4, 0x54);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 10, 0) };
        var title = UI.Text(Localization.Text("Spark"), 13); title.FontWeight = FontWeights.SemiBold; title.TextWrapping = TextWrapping.NoWrap;
        var detail = UI.Text(Localization.Format("{0} to do · what do you want to open?", count), 11, UI.Muted); detail.TextWrapping = TextWrapping.NoWrap; detail.TextTrimming = TextTrimming.CharacterEllipsis;
        words.Children.Add(title); words.Children.Add(detail);
        grid.Children.Add(words);
        var wants = UI.Button(Localization.Format("What Spark wants · {0}", count), () => ChoiceHintsRequested?.Invoke(), true);
        wants.MinHeight = 30; wants.Padding = new(14, 4, 14, 4); wants.Tag = new CornerRadius(15); wants.VerticalAlignment = VerticalAlignment.Center; wants.Margin = new(0, 0, 6, 0);
        Grid.SetColumn(wants, 1); grid.Children.Add(wants);
        var chat = UI.Button(Localization.Text("May Ai"), () => ChoiceChatRequested?.Invoke());
        chat.MinHeight = 30; chat.Padding = new(14, 4, 14, 4); chat.Tag = new CornerRadius(15); chat.VerticalAlignment = VerticalAlignment.Center;
        chat.Background = UI.Brush("#18FFFFFF"); chat.BorderThickness = new(0);
        Grid.SetColumn(chat, 2); grid.Children.Add(chat);
        System.Windows.Automation.AutomationProperties.SetName(grid, Localization.Text("Spark"));
        return grid;
    }

    private static Button Small(string icon, string name, Action action)
    {
        var button = Icons.Button(icon, name, action, false, 28);
        button.Content = Icons.Create(icon, 14, UI.Muted); button.Padding = new(0); button.Margin = new(0, 0, 2, 0);
        button.Background = Brushes.Transparent; button.BorderThickness = new(0); button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    private void Place(Rect target) =>
        Native.SetWindowPos(handle, new IntPtr(-1), (int)target.Left, (int)target.Top, (int)target.Width, (int)target.Height, PositionWithoutActivation);

    // Slides out of the island: starts tucked back toward it and fades in.
    private void RevealFromIsland(Rect target, Rect island)
    {
        double start = target.Left >= island.Left ? -36 : 36;
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(220);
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
