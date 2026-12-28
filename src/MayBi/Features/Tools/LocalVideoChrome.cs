using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace MayBi;

internal sealed class LocalVideoChrome
{
    private static Brush Ink => LocalMediaDisclosure.PanelText;
    private static Brush Accent => Accessibility.HighContrast ? SystemColors.HighlightBrush : UI.Brush("#A5E2D7");
    private static Brush Rule => Accessibility.HighContrast ? SystemColors.WindowTextBrush : UI.Brush("#667F8B98");
    private readonly Border header;
    private readonly Border footer;
    private readonly Grid commandRow;
    private readonly FrameworkElement name;
    private readonly FrameworkElement transport;
    private readonly FrameworkElement actions;
    private readonly FrameworkElement compactActions;
    private readonly FrameworkElement captions;
    private readonly GlassPanel headerGlass;
    private readonly GlassPanel footerGlass;
    private FrameworkElement? backdrop;
    private bool refreshQueued;

    internal bool IsInteracting(bool keyboard) => footer.IsMouseOver || header.IsMouseOver ||
        keyboard && (footer.IsKeyboardFocusWithin || header.IsKeyboardFocusWithin);

    internal LocalVideoChrome(Window owner, Grid stage, TextBlock title, FrameworkElement timeline, FrameworkElement transport,
        FrameworkElement actions, FrameworkElement compactActions, FrameworkElement captions, Action onLibrary, string transportId="MayBiVideoTransport")
    {
        this.transport = transport;
        this.actions = actions;
        this.compactActions = compactActions;
        this.captions = captions;
        var top = new DockPanel { Background = Brushes.Transparent };
        top.MouseLeftButtonDown += (_, e) =>
        {
            if (owner.ResizeMode == ResizeMode.NoResize) return;
            if (e.ClickCount == 2)
                owner.WindowState = owner.WindowState == WindowState.Normal ? WindowState.Maximized : WindowState.Normal;
            else if (owner.WindowState == WindowState.Normal && Mouse.LeftButton == MouseButtonState.Pressed)
                owner.DragMove();
            e.Handled = true;
        };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        var minimize = Button("Minimize", "M 6 12 H 18", () => SystemCommands.MinimizeWindow(owner));
        var maximize = Button("Maximize", "M 6 6 H 18 V 18 H 6 Z", () =>
        {
            if (owner.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(owner);
            else SystemCommands.MaximizeWindow(owner);
        });
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(Button("Close window", "M 7 7 L 17 17 M 17 7 L 7 17", owner.Close));
        owner.StateChanged += (_, _) =>
        {
            string action = owner.WindowState == WindowState.Maximized ? "Restore window" : "Maximize";
            UI.LocalizedName(maximize, action);
            maximize.ToolTip = Localization.Text(action);
            maximize.Content = Glyph(owner.WindowState == WindowState.Maximized
                ? "M 10 5 H 19 V 14 M 5 10 H 14 V 19 H 5 Z" : "M 6 6 H 18 V 18 H 6 Z");
        };
        DockPanel.SetDock(buttons, Dock.Right);
        top.Children.Add(buttons);
        var library = Button("Open media library", "M 5 5 V 19 M 10 5 V 19 M 15 5 L 20 18 M 5 16 H 10", onLibrary);
        DockPanel.SetDock(library, Dock.Left);
        top.Children.Add(library);
        var app = UI.Text("MayBi", 12, Ink);
        app.Margin = new(4, 0, 0, 0);
        app.FontWeight = FontWeights.SemiBold;
        app.VerticalAlignment = VerticalAlignment.Center;
        app.IsHitTestVisible = false;
        top.Children.Add(app);
        header = new Border
        {
            VerticalAlignment = VerticalAlignment.Top, Margin = new(10, 7, 10, 0),
            Height = 30, BorderBrush = GlassRim(), BorderThickness = new(1), CornerRadius = new(9)
        };
        top.Margin = new(2, 0, 2, 0);
        headerGlass = new GlassPanel(header, top, 8);
        AutomationProperties.SetAutomationId(header, "LocalMediaWindowCommands");

        title.FontWeight = FontWeights.SemiBold;
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.VerticalAlignment = VerticalAlignment.Center;
        name = title;
        commandRow = new Grid { Margin = new(0, 1, 0, 0) };
        commandRow.Children.Add(name);
        commandRow.Children.Add(transport);
        commandRow.Children.Add(actions);
        commandRow.Children.Add(compactActions);
        var toolbar = new StackPanel { Margin = new(9, 1, 9, 3) };
        toolbar.Children.Add(timeline);
        toolbar.Children.Add(commandRow);
        footer = new Border
        {
            VerticalAlignment = VerticalAlignment.Bottom, Margin = new(10, 0, 10, 8),
            CornerRadius = new(11), BorderBrush = GlassRim(), BorderThickness = new(1)
        };
        footerGlass = new GlassPanel(footer, toolbar, 10);
        AutomationProperties.SetAutomationId(footer, transportId);
        header.SizeChanged += (_, _) => QueueBackdropRefresh();
        footer.SizeChanged += (_, _) => { SetCaptionInset(); QueueBackdropRefresh(); };
        stage.Children.Add(header);
        stage.Children.Add(footer);
        stage.SizeChanged += (_, e) => { Layout(e.NewSize.Width); QueueBackdropRefresh(); };
        Layout(owner.Width);
    }

    internal void Show(bool visible, bool fullscreen)
    {
        var headerVisibility = visible && !fullscreen ? Visibility.Visible : Visibility.Collapsed;
        var footerVisibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (header.Visibility == headerVisibility && footer.Visibility == footerVisibility) return;
        header.Visibility = headerVisibility;
        footer.Visibility = footerVisibility;
        SetCaptionInset();
        QueueBackdropRefresh();
    }

    private void SetCaptionInset() => captions.Margin = new(30, 0, 30,
        footer.Visibility == Visibility.Visible ? footer.ActualHeight + footer.Margin.Bottom + 8 : 15);

    internal void SetBackdrop(FrameworkElement source)
    {
        if (backdrop != null) backdrop.SizeChanged -= OnSourceSizeChanged;
        backdrop = source;
        backdrop.SizeChanged += OnSourceSizeChanged;
        QueueBackdropRefresh();
    }

    private void OnSourceSizeChanged(object? sender, SizeChangedEventArgs e) => QueueBackdropRefresh();

    private void QueueBackdropRefresh()
    {
        if (refreshQueued) return;
        refreshQueued = true;
        header.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
        {
            refreshQueued = false;
            headerGlass.Refresh(backdrop);
            footerGlass.Refresh(backdrop);
        }));
    }

    private void Layout(double width)
    {
        bool compact = width < 740;
        if (commandRow.ColumnDefinitions.Count == (compact ? 2 : 3)) return;
        commandRow.ColumnDefinitions.Clear();
        commandRow.RowDefinitions.Clear();
        commandRow.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        commandRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        if (!compact) commandRow.ColumnDefinitions.Add(new() { Width = new(1, GridUnitType.Star) });
        commandRow.RowDefinitions.Add(new() { Height = GridLength.Auto });
        if (compact) commandRow.RowDefinitions.Add(new() { Height = GridLength.Auto });
        name.Margin = compact ? new(0, 0, 10, 0) : new(0, 0, 16, 0);
        Grid.SetColumn(transport, compact ? 0 : 1);
        Grid.SetColumnSpan(transport, compact ? 2 : 1);
        Grid.SetRow(transport, compact ? 1 : 0);
        Grid.SetColumn(actions, compact ? 1 : 2);
        Grid.SetColumn(compactActions, 1);
        transport.HorizontalAlignment = HorizontalAlignment.Center;
        actions.HorizontalAlignment = compactActions.HorizontalAlignment = HorizontalAlignment.Right;
        actions.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        compactActions.Visibility = compact ? Visibility.Visible : Visibility.Collapsed;
    }

    internal static Button Button(string label, string geometry, Action action)
    {
        var button = UI.CaptionButton(label, action);
        button.Content = Glyph(geometry);
        button.ToolTip = Localization.Text(label);
        button.Background = Brushes.Transparent;
        button.BorderThickness = new(0);
        button.Width = 30;
        button.Height = button.MinHeight = 28;
        button.Padding = button.Margin = new(0);
        button.Tag = new CornerRadius(7);
        return button;
    }

    internal static void StyleTransport(Button button, FrameworkElement icon)
    {
        button.Padding = new(0);
        button.Width = button.Height = button.MinHeight = 34;
        button.Tag = new CornerRadius(12);
        button.Background = Accent;
        button.BorderBrush = Rule;
        button.BorderThickness = new(1);
        button.Content = icon;
    }

    internal static Brush TransportInk => Accessibility.HighContrast ? SystemColors.HighlightTextBrush : UI.Brush("#102423");

    internal static void StyleSeek(Slider slider)
    {
        slider.Height = 19;
        slider.Resources["Accent"] = Accent;
        slider.Resources["TrackFill"] = Accessibility.HighContrast ? SystemColors.GrayTextBrush : UI.Brush("#8596A4B4");
    }


    internal static FrameworkElement Glyph(string geometry, double size = 16)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(new Path
        {
            Data = Geometry.Parse(geometry), Stroke = Ink, StrokeThickness = 1.9,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
        });
        return new Viewbox { Width = size, Height = size, Child = canvas, IsHitTestVisible = false };
    }

    internal static Brush GlassRim() => Accessibility.HighContrast ? SystemColors.WindowTextBrush : new LinearGradientBrush(
        Color.FromArgb(142, 224, 238, 247), Color.FromArgb(55, 160, 188, 205), 90);

    internal sealed class GlassPanel
    {
        private const int Bleed = 12;
        private readonly Border panel;
        private readonly Border? frost;
        private readonly VisualBrush? sourceBrush;

        internal GlassPanel(Border panel, FrameworkElement content, double radius)
        {
            this.panel = panel;
            var rim = new CornerRadius(radius);
            var glass = new Grid { IsHitTestVisible = false };
            // A WPF VisualBrush samples just the decoder's video visual. The blur
            // surface is limited to the strip, and never touches the text or controls.
            if (!Accessibility.HighContrast && !Motion.SimplifyEffects && (RenderCapability.Tier >> 16) > 0)
            {
                sourceBrush = new VisualBrush { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill, AutoLayoutContent = false };
                var blur = new BlurEffect { Radius = Bleed, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Performance };
                blur.Freeze();
                frost = new Border { Background = sourceBrush, Margin = new(-Bleed), Effect = blur, Visibility = Visibility.Collapsed };
                glass.Children.Add(frost);
            }
            Brush tint = Accessibility.HighContrast ? SystemColors.WindowBrush : new LinearGradientBrush(
                Color.FromArgb(173, 23, 33, 44), Color.FromArgb(206, 10, 16, 23), 90);
            glass.Children.Add(new Border { Background = tint, CornerRadius = rim });
            glass.SizeChanged += (_, e) => glass.Clip = new RectangleGeometry(new Rect(e.NewSize), radius, radius);
            var layers = new Grid();
            layers.Children.Add(glass);
            layers.Children.Add(content);
            panel.Child = layers;
        }

        internal void Refresh(FrameworkElement? source)
        {
            if (frost == null || sourceBrush == null) return;
            if (source is not { IsLoaded: true } || !panel.IsLoaded || !panel.IsVisible || panel.ActualWidth <= 0 || panel.ActualHeight <= 0)
            {
                sourceBrush.Visual = null;
                frost.Visibility = Visibility.Collapsed;
                return;
            }
            Point origin = panel.TranslatePoint(new Point(1 - Bleed, 1 - Bleed), source);
            var sample = new Rect(origin, new Size(panel.ActualWidth - 2 + Bleed * 2, panel.ActualHeight - 2 + Bleed * 2));
            if (sourceBrush.Visual != source) sourceBrush.Visual = source;
            if (sourceBrush.Viewbox != sample) sourceBrush.Viewbox = sample;
            frost.Visibility = Visibility.Visible;
        }
    }
}
