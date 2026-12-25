using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using ShapePath = System.Windows.Shapes.Path;

namespace MayBi;

/// <summary>Asks before the Windows taskbars come back (approved mockup mk61-restore). Built like the card of the dock's bin.</summary>
internal sealed class RestoreTaskbarsCard : StableWindow
{
    internal const double CardWidth = 324, Radius = 20;
    private const double ButtonHeight = 35;
    private readonly Action accepted;
    private bool answered;

    private static bool Clear(MayFinderAppearance.Palette palette) => palette.Style == "Glass" && MayFinderGlass.NativeAllowed(palette.Style, true,
        Motion.SimplifyEffects, SettingsBackdrop.ReadConditions() with { HighContrast = Accessibility.HighContrast }, SettingsBackdrop.ReadConditions().Supported);

    /// <param name="clear">Diagnostics draw the see-through glass over a blurred picture of their own.</param>
    internal RestoreTaskbarsCard(Action accepted, bool? clear = null)
    {
        this.accepted = accepted;
        var palette = MayFinderAppearance.Live;
        bool contrast = Accessibility.HighContrast, light = palette.Light, glass = palette.Style == "Glass", see = clear ?? Clear(palette);
        Title = Localization.Text("Bring the taskbars back?");
        AutomationProperties.SetAutomationId(this, "restore-taskbars-card");
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = CardWidth;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        UseLayoutRounding = true;
        FontFamily = MayDockMenuLook.CardFont;
        Brush ink = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#1D1B1A" : "#F6F3EE");
        Brush second = contrast ? SystemColors.WindowTextBrush : UI.Brush(light ? "#5F5A56" : glass ? "#F1ECE6" : "#B9B6B2");
        Foreground = ink;
        ThemeInk.SetTone(this, Tone.Fixed);
        MayFinderGlass.Attach(this, Radius, scaleBackdropWithThemeOpacity: false);
        MayFinderGlass.Blur(this, .8);

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = Line(Title, 15.5, ink, FontWeights.Bold);
        AutomationProperties.SetHeadingLevel(title, AutomationHeadingLevel.Level1);
        words.Children.Add(title);
        var detail = Line(Localization.Text("MayBi will not hide them until a restart or until you hide them yourself"), 12.5, second, FontWeights.Medium);
        detail.LineHeight = 17 * Accessibility.TextScale;
        detail.Margin = new(0, 3, 0, 0);
        words.Children.Add(detail);
        AutomationProperties.SetHelpText(this, detail.Text);
        var top = new DockPanel();
        var icon = Icon();
        icon.Margin = new(0, 0, 12, 0);
        DockPanel.SetDock(icon, Dock.Left);
        top.Children.Add(icon);
        top.Children.Add(words);

        var accent = contrast ? SystemColors.HighlightBrush : ThemePalette.LiveAccentBrush(ThemeSurface.Menus);
        Brush quiet = contrast ? SystemColors.WindowBrush : UI.Brush(light ? "#0F000000" : glass ? "#2BFFFFFF" : "#1FFFFFFF");
        var cancel = Answer("Cancel", quiet, ink, Close);
        cancel.IsCancel = true;
        var restore = Answer("Bring back", accent, OnAccent(accent), () => { answered = true; Close(); });
        var buttons = new Grid { Margin = new(0, 15, 0, 0) };
        buttons.ColumnDefinitions.Add(new());
        buttons.ColumnDefinitions.Add(new() { Width = new(8) });
        buttons.ColumnDefinitions.Add(new());
        Grid.SetColumn(restore, 2);
        buttons.Children.Add(cancel);
        buttons.Children.Add(restore);

        var body = new StackPanel { Margin = new(15) };
        body.Children.Add(top);
        body.Children.Add(buttons);
        var pane = new Border
        {
            Child = body, CornerRadius = new(Radius), BorderThickness = new(1),
            Background = contrast ? SystemColors.WindowBrush : see ? GlassTransparency.Apply(ClearGlass) : glass ? CornerStartVisual.Surface(palette) : UI.Brush(light ? "#FBFAF9" : "#0B0B0C"),
            BorderBrush = contrast ? SystemColors.WindowTextBrush : light ? UI.Brush("#1A000000") : glass ? GlassRim : DarkRim
        };
        MayFinderAppearance.Preserve(pane);
        Content = pane;
        KeyboardNavigation.SetTabNavigation(pane, KeyboardNavigationMode.Cycle);
        Loaded += (_, _) => { Activate(); cancel.Focus(); };
        Closed += (_, _) => { if (answered) this.accepted(); };
    }

    // Opens the question, or brings the one that is already open to the front.
    internal static void Ask(Action accepted, Window? owner = null)
    {
        if (Application.Current?.Windows.OfType<RestoreTaskbarsCard>().FirstOrDefault() is { } open) { open.Activate(); return; }
        var card = new RestoreTaskbarsCard(accepted);
        if (owner is { IsVisible: true }) card.Owner = owner;
        card.Show();
    }

    private static TextBlock Line(string text, double size, Brush ink, FontWeight weight)
    {
        var line = UI.Text(text, size, ink);
        line.FontWeight = weight;
        line.TextWrapping = TextWrapping.Wrap;
        return line;
    }

    private static Button Answer(string english, Brush fill, Brush ink, Action press)
    {
        var button = UI.CaptionButton(english, press);
        var label = Line(Localization.Text(english), 12.5, ink, FontWeights.Bold);
        label.TextWrapping = TextWrapping.NoWrap;
        button.Content = label;
        button.Background = fill;
        button.BorderThickness = new(Accessibility.HighContrast ? 1 : 0);
        button.Tag = new CornerRadius(11);
        button.Height = Math.Max(ButtonHeight, ButtonHeight * Accessibility.TextScale);
        button.MinHeight = button.MinWidth = 0;
        button.Margin = new(0);
        button.Padding = new(8, 0, 8, 0);
        button.HorizontalContentAlignment = HorizontalAlignment.Center;
        return button;
    }

    // Letters on the accent: a deep shade of the accent itself on a pale one, white on a dark one.
    private static Brush OnAccent(SolidColorBrush accent)
    {
        if (Accessibility.HighContrast) return SystemColors.HighlightTextBrush;
        var color = accent.Color;
        if (!ThemeInk.IsLightSurface(color)) return Brushes.White;
        return Frozen(new SolidColorBrush(Color.FromRgb((byte)(color.R * .17), (byte)(color.G * .14), (byte)(color.B * .18))));
    }

    // A blue tile with a monitor and the taskbar at its foot.
    private static Border Icon()
    {
        var art = new Canvas { Width = 24, Height = 24 };
        var screen = new Rectangle { Width = 20.8, Height = 17.8, RadiusX = 3.9, RadiusY = 3.9, Stroke = Brushes.White, StrokeThickness = 1.8 };
        Canvas.SetLeft(screen, 1.6);
        Canvas.SetTop(screen, 3.1);
        art.Children.Add(screen);
        art.Children.Add(new ShapePath { Fill = Brushes.White, Data = Geometry.Parse("M3.4,15.2 H20.6 V17 A2.1,2.1 0 0 1 18.5,19.1 H5.5 A2.1,2.1 0 0 1 3.4,17 Z") });
        art.Children.Add(new ShapePath { Stroke = UI.Brush("#2F6FE0"), StrokeThickness = 1.5, Data = Geometry.Parse("M9.3,17.2 H10.9 M11.9,17.2 H13.5 M14.4,17.2 H15.2") });
        var tile = new Border
        {
            Width = 46, Height = 46, CornerRadius = new(12), VerticalAlignment = VerticalAlignment.Center, Background = Blue, BorderBrush = TileEdge, BorderThickness = new(0, 1, 0, 0),
            Child = new Viewbox { Width = 28.4, Height = 28.4, Child = art }, IsHitTestVisible = false
        };
        MayFinderAppearance.Preserve(tile);
        return tile;
    }

    private static readonly Brush Blue = Fall(("#5AA2FF", 0), ("#2F6FE0", 1)), TileEdge = UI.Brush("#59FFFFFF");
    // The mockup's glass: white at 18, 8 and 11 per cent over a picture darkened to 62 per cent.
    private static readonly Brush ClearGlass = Fall(("#7D5D5D5D", 0), ("#6E2F2F2F", .45), ("#723F3F3F", 1));
    private static readonly Brush GlassRim = Fall(("#66FFFFFF", 0), ("#1FFFFFFF", .12), ("#1FFFFFFF", 1)), DarkRim = Fall(("#26FFFFFF", 0), ("#1FFFFFFF", .12), ("#1FFFFFFF", 1));
    private static Brush Fall(params (string Color, double At)[] stops)
        => Frozen(new LinearGradientBrush(new GradientStopCollection(stops.Select(stop => new GradientStop((Color)ColorConverter.ConvertFromString(stop.Color), stop.At))), 90));
    private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }
}
