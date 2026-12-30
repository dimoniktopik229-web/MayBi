using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// The approved quick look: the file itself, its neighbours under it, and nothing that has to be read first.
internal sealed class QuickLookWindow : Window
{
    private const double PaneWidth = 672, Radius = 26, Inset = 13, FrameHeight = 336, FrameRadius = 16;
    private const int Shown = 5;
    private readonly MayFinderAppearance.Palette palette = MayFinderAppearance.Live;
    private readonly SolidColorBrush accent = StartCards.Accent();
    private readonly QuickLookItem[] items;
    private readonly bool live;
    private readonly TextBlock name, detail, unavailable, words;
    private readonly Button act, back, forward;
    private readonly Border picture;
    private readonly ImageBrush photo = new() { Stretch = Stretch.UniformToFill };
    private readonly Image whole = new() { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly };
    private readonly ScrollViewer page;
    private readonly StackPanel strip = new() { Orientation = Orientation.Horizontal };
    private readonly Dictionary<int, BitmapSource?> small = new();
    private int index, request;
    // The entry whose content is on the screen; the button and Enter act on nothing else.
    private int shown = -1;
    // A file that answers within this time replaces the one before in one go.
    private static readonly TimeSpan QuickAnswer = TimeSpan.FromMilliseconds(80);
    private bool closed;

    internal int Index => index;
    internal event Action? Ready;

    internal QuickLookWindow(IReadOnlyList<QuickLookItem> items, int index, bool live)
    {
        this.items = items.ToArray();
        this.live = live;
        this.index = Math.Clamp(index, 0, items.Count - 1);
        Title = Localization.Text("Quick look");
        AutomationProperties.SetAutomationId(this, "quick-look-window");
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = PaneWidth;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        FontFamily = StartCards.Font;
        Foreground = palette.Ink;
        ThemeInk.SetTone(this, Tone.Fixed);
        MayFinderGlass.Attach(this, Radius, scaleBackdropWithThemeOpacity: false);
        MayFinderGlass.Blur(this, .8);

        var body = new StackPanel();
        var pane = new Border
        {
            Child = body, CornerRadius = new(Radius), BorderThickness = new(1),
            Background = CornerStartVisual.Surface(palette), BorderBrush = CornerStartVisual.Line(palette)
        };
        MayFinderAppearance.Preserve(pane);
        Content = pane;

        var header = new DockPanel { Margin = new(20, 14, 16, 13), Background = Brushes.Transparent };
        header.MouseLeftButtonDown += (_, e) => { if (e.LeftButton == MouseButtonState.Pressed) DragMove(); };
        var close = Round("close", "Close", "quick-look-close", Close, 34);
        close.Margin = new(9, 0, 0, 0);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        act = UI.Button("Open", Act);
        act.Background = StartCards.Raised(palette);
        act.BorderThickness = new(Accessibility.HighContrast ? 1 : 0);
        act.Tag = new CornerRadius(17);
        act.MinWidth = 86;
        act.MinHeight = 34;
        act.Padding = new(16, 0, 16, 0);
        act.Margin = new(14, 0, 0, 0);
        act.VerticalAlignment = VerticalAlignment.Center;
        MayFinderAppearance.Preserve(act);
        AutomationProperties.SetAutomationId(act, "quick-look-open");
        DockPanel.SetDock(act, Dock.Right);
        header.Children.Add(act);
        name = StartCards.Text("", 15.5, palette.Ink, FontWeights.Bold);
        AutomationProperties.SetHeadingLevel(name, AutomationHeadingLevel.Level1);
        detail = StartCards.Text("", 12.5, StartCards.Muted(palette));
        detail.Margin = new(0, 1, 0, 0);
        AutomationProperties.SetLiveSetting(detail, AutomationLiveSetting.Polite);
        header.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name, detail } });
        body.Children.Add(header);

        var stage = new Grid { Height = FrameHeight, Margin = new(Inset - 1, 0, Inset - 1, 0) };
        stage.Children.Add(new Border { CornerRadius = new(FrameRadius), Background = StartCards.Fill(palette) });
        picture = new Border { CornerRadius = new(FrameRadius), Background = photo };
        RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        MayFinderAppearance.Preserve(picture);
        stage.Children.Add(picture);
        RenderOptions.SetBitmapScalingMode(whole, BitmapScalingMode.HighQuality);
        whole.HorizontalAlignment = HorizontalAlignment.Center;
        whole.VerticalAlignment = VerticalAlignment.Center;
        stage.Children.Add(whole);
        words = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 13 * Accessibility.TextScale, Foreground = palette.Ink, LineHeight = 20 * Accessibility.TextScale, Margin = new(58, 18, 44, 18) };
        page = new ScrollViewer { Content = words, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        stage.Children.Add(page);
        unavailable = StartCards.Text("", 14, StartCards.Muted(palette));
        unavailable.HorizontalAlignment = HorizontalAlignment.Center;
        unavailable.VerticalAlignment = VerticalAlignment.Center;
        stage.Children.Add(unavailable);
        back = Round("previous", "Previous file", "quick-look-previous", () => Step(-1), 38, "#8C141313");
        back.HorizontalAlignment = HorizontalAlignment.Left;
        back.Margin = new(11, 0, 0, 0);
        forward = Round("next", "Next file", "quick-look-next", () => Step(1), 38, "#8C141313");
        forward.HorizontalAlignment = HorizontalAlignment.Right;
        forward.Margin = new(0, 0, 11, 0);
        stage.Children.Add(back);
        stage.Children.Add(forward);
        body.Children.Add(stage);

        var footer = new DockPanel { Margin = new(17, 9, 18, 9), MinHeight = 49 };
        var keys = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        if (this.items.Length > 1)
        {
            keys.Children.Add(KeyCap("left"));
            var second = KeyCap("right");
            second.Margin = new(6, 0, 6, 0);
            keys.Children.Add(second);
            keys.Children.Add(Hint("leaf through"));
        }
        var space = KeyCap(null);
        space.Margin = new(16, 0, 6, 0);
        keys.Children.Add(space);
        keys.Children.Add(Hint("close"));
        DockPanel.SetDock(keys, Dock.Right);
        footer.Children.Add(keys);
        footer.Children.Add(strip);
        body.Children.Add(footer);

        PreviewKeyDown += Keyed;
        PreviewMouseWheel += (_, e) => { if (page.Visibility == Visibility.Visible) return; Step(e.Delta > 0 ? -1 : 1); e.Handled = true; };
        Deactivated += (_, _) => { if (live && !closed) Close(); };
        Closing += (_, _) => closed = true;
        Render();
    }

    private Button Round(string icon, string label, string id, Action action, double size, string? fill = null)
    {
        var button = UI.Button(label, action);
        var glyph = StartLineIcons.Fixed(icon, size * .42, fill == null ? palette.Ink : Brushes.White);
        button.Content = glyph;
        button.Width = button.Height = size;
        button.MinWidth = button.MinHeight = 0;
        button.Padding = new(0);
        button.Tag = new CornerRadius(size / 2);
        button.Background = fill == null || Accessibility.HighContrast ? StartCards.Raised(palette) : UI.Brush(fill);
        button.BorderThickness = new(Accessibility.HighContrast ? 1 : 0);
        button.VerticalAlignment = VerticalAlignment.Center;
        button.ToolTip = Localization.Text(label);
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetAutomationId(button, id);
        return button;
    }
    private Border KeyCap(string? icon)
    {
        FrameworkElement face = icon == null ? StartCards.Text(Localization.Text("Space"), 12, palette.Ink, FontWeights.Bold) : StartLineIcons.Fixed(icon, 11, palette.Ink);
        face.HorizontalAlignment = HorizontalAlignment.Center;
        face.VerticalAlignment = VerticalAlignment.Center;
        return new Border { Child = face, MinWidth = 26, Height = 22 * Accessibility.TextScale, Padding = new(7, 0, 7, 0), CornerRadius = new(7), Background = StartCards.Raised(palette), VerticalAlignment = VerticalAlignment.Center };
    }
    private TextBlock Hint(string text)
    {
        var hint = StartCards.Text(Localization.Text(text), 12.5, StartCards.Muted(palette));
        hint.VerticalAlignment = VerticalAlignment.Center;
        return hint;
    }

    internal static string Position(int index, int count, string detail) =>
        string.Join(", ", new[] { count > 1 ? Localization.Format("{0} of {1}", index + 1, count) : "", detail }.Where(part => part.Length > 0));
    // A picture close to the shape of the frame fills it; a tall one is shown whole.
    internal static bool Fills(double width, double height) => height > 0 && width / height is > 1.6 and < 2.3;
    // The current file stays in the middle of the row where the row allows it.
    internal static int First(int index, int count) => Math.Clamp(index - Shown / 2, 0, Math.Max(0, count - Shown));

    private async void Render()
    {
        int mine = ++request;
        var item = items[index];
        back.Visibility = index > 0 ? Visibility.Visible : Visibility.Collapsed;
        forward.Visibility = index < items.Length - 1 ? Visibility.Visible : Visibility.Collapsed;
        RenderStrip();
        async Task<QuickLookView> Read()
        {
            try { return await item.Read(); }
            catch (Exception ex) when (ex is not OutOfMemoryException) { return new(null, null, Localization.Text("This file cannot be shown.")); }
        }
        var reading = Read();
        if (shown >= 0 && !reading.IsCompleted) await Task.WhenAny(reading, Task.Delay(QuickAnswer));
        if (closed || mine != request) return;
        // A slow file must not stand under its name with the content of the one before.
        if (!reading.IsCompleted) { shown = -1; Put(new(null, null, ""), "Loading…"); }
        var view = await reading;
        if (closed || mine != request) return;
        Put(view, "No preview for this file");
        shown = index;
        Ready?.Invoke();
    }
    private void Put(QuickLookView view, string nothing)
    {
        var item = items[index];
        name.Text = item.Name;
        name.ToolTip = item.Path;
        act.Content = StartCards.Text(Localization.Text(item.ActName), 13.5, palette.Ink, FontWeights.Bold);
        UI.LocalizedName(act, item.ActName);
        detail.Text = Position(index, items.Length, view.Detail);
        bool fills = view.Image is { } image && Fills(image.PixelWidth, image.PixelHeight) && image.PixelWidth >= PaneWidth / 2;
        photo.ImageSource = fills ? view.Image : null;
        // An emptied brush can keep its last picture on the screen.
        picture.Visibility = fills ? Visibility.Visible : Visibility.Collapsed;
        whole.Source = fills ? null : view.Image;
        words.Text = view.Text ?? "";
        page.Visibility = view.Text != null ? Visibility.Visible : Visibility.Collapsed;
        page.ScrollToTop();
        unavailable.Text = view.Image == null && string.IsNullOrEmpty(view.Text) ? Localization.Text(nothing) : "";
    }

    private async void RenderStrip()
    {
        strip.Children.Clear();
        if (items.Length < 2) return;
        int first = First(index, items.Length), mine = request;
        for (int i = first; i < Math.Min(items.Length, first + Shown); i++)
        {
            int at = i;
            var face = new Border { Width = 69, Height = 45, CornerRadius = new(9), Background = StartCards.Raised(palette) };
            RenderOptions.SetBitmapScalingMode(face, BitmapScalingMode.HighQuality);
            var ring = new Border { Child = face, CornerRadius = new(11), Padding = new(0), BorderThickness = new(2.4), BorderBrush = at == index ? accent : Brushes.Transparent, Opacity = at == index ? 1 : .75 };
            var tile = StartCards.Plain(items[at].Name, () => Go(at), ring, 11);
            tile.Margin = new(0, 0, 4, 0);
            tile.ToolTip = items[at].Name;
            MayFinderAppearance.Preserve(tile);
            strip.Children.Add(tile);
            if (!small.TryGetValue(at, out var image))
            {
                image = await items[at].Small(160);
                if (closed) return;
                small[at] = image;
                if (mine != request) return;
            }
            if (image != null) face.Background = new ImageBrush(image) { Stretch = Math.Max(image.PixelWidth, image.PixelHeight) >= 100 ? Stretch.UniformToFill : Stretch.Uniform };
        }
    }

    private void Step(int step) => Go(index + step);
    private void Go(int to)
    {
        if (to < 0 || to >= items.Length || to == index) return;
        index = to;
        Render();
    }
    private void Act()
    {
        if (shown != index) return;
        var action = items[index].Act;
        Close();
        if (!live) return;
        try { action(); }
        catch (Exception ex) { (Application.Current as App)?.Notify(Localization.Text("Could not open file"), ex.Message); }
    }

    private void Keyed(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers != ModifierKeys.None) return;
        switch (e.Key)
        {
            case Key.Space when !e.IsRepeat: case Key.Escape: Close(); break;
            case Key.Space: break;
            case Key.Left: Step(-1); break;
            case Key.Right: Step(1); break;
            case Key.Home: Go(0); break;
            case Key.End: Go(items.Length - 1); break;
            case Key.Up or Key.Down when page.Visibility == Visibility.Visible: page.ScrollToVerticalOffset(page.VerticalOffset + (e.Key == Key.Down ? 40 : -40)); break;
            case Key.Enter when Keyboard.FocusedElement is not Button: Act(); break;
            default: return;
        }
        e.Handled = true;
    }

    internal void Present()
    {
        Show();
        if (!live) return;
        Activate();
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero && Native.GetForegroundWindow() != handle) RunKeyHook.BringForward(handle);
        Focus();
    }
}
