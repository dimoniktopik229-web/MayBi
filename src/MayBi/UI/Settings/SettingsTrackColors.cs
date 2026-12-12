using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MayBi;

// "Colors from music" on the Colors page: one switch, a live scene that shows
// the island, dock, capsule, Start and a menu taking on a cover's colors, and
// the few choices that shape it. The scene animates exactly as MayBi will.
public sealed partial class SettingsWindow
{
    private sealed record TrackSample(string Name, CoverPalette Palette, ImageSource? Cover = null);

    private static readonly TrackSample[] TrackSamples =
    [
        new("Sunset", new(Color.FromRgb(0xFF, 0x7A, 0x59), Color.FromRgb(0x8E, 0x4D, 0xFF))),
        new("Ocean", new(Color.FromRgb(0x2B, 0xB3, 0xFF), Color.FromRgb(0x1D, 0xE9, 0xB6))),
        new("Forest", new(Color.FromRgb(0x7B, 0xD6, 0x6B), Color.FromRgb(0xF2, 0xC9, 0x4C))),
        new("Neon", new(Color.FromRgb(0xFF, 0x3C, 0xAC), Color.FromRgb(0x2B, 0x86, 0xC5)))
    ];

    private static readonly (string Part, string Title, string Icon)[] TrackParts =
    [
        ("Island", "Island", "music"), ("Capsules", "Capsules and timers", "timer"), ("Start", "MayBi Start", "tiles"),
        ("Dock", "MayDock", "dock-rail"), ("Menus", "Menus", "rows"), ("Wallpaper", "Wallpaper accent", "wallpaper")
    ];

    private Border TrackColorsCard(Settings s)
    {
        var samples = new List<TrackSample>();
        if (app.Media is { Available: true, Artwork: { } artwork })
            samples.Add(new("Now playing", app.AmbientAudio.CoverColors, artwork));
        samples.AddRange(TrackSamples);
        var sample = samples[0];
        Action refresh = () => { };

        // One brush per part, animated between colors the way the real parts are.
        var live = TrackParts.ToDictionary(p => p.Part, _ => new SolidColorBrush(Colors.White), StringComparer.Ordinal);
        var glow = new SolidColorBrush(Colors.Transparent);
        var wash = new SolidColorBrush(Color.FromRgb(0x14, 0x16, 0x1B));

        var body = new StackPanel();
        AutomationProperties.SetAutomationId(body, "track-colors");

        // Header: what it is, and the one switch that turns it on.
        var title = UI.Caption("Colors from music", 15, SettingsTheme.Bone);
        title.FontWeight = FontWeights.SemiBold;
        var subtitle = UI.Caption("While a song plays, MayBi takes on the colors of its cover and fades back to your own when the music stops.", 11.5, SettingsTheme.Quiet);
        subtitle.TextWrapping = TextWrapping.Wrap;
        subtitle.Margin = new(0, 4, 0, 0);
        var badge = new Border
        {
            Width = 38, Height = 38, CornerRadius = new(12), Margin = new(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top,
            Background = new LinearGradientBrush(Color.FromRgb(0xFF, 0x7A, 0x59), Color.FromRgb(0x8E, 0x4D, 0xFF), 45),
            Child = Icons.Create("music", 18, Brushes.White)
        };
        MayFinderAppearance.Preserve(badge);
        ((FrameworkElement)badge.Child).HorizontalAlignment = HorizontalAlignment.Center;
        ((FrameworkElement)badge.Child).VerticalAlignment = VerticalAlignment.Center;
        var details = new StackPanel();
        var power = GeneralSwitch(s.TrackColorsEnabled, value => { s.TrackColorsEnabled = value; refresh(); });
        UI.LocalizedName(power, "Colors from music");
        power.VerticalAlignment = VerticalAlignment.Top;
        var header = new DockPanel { LastChildFill = true, Margin = new(0, 0, 0, 14) };
        DockPanel.SetDock(badge, Dock.Left); header.Children.Add(badge);
        DockPanel.SetDock(power, Dock.Right); header.Children.Add(power);
        header.Children.Add(new StackPanel { Children = { title, subtitle } });
        body.Children.Add(header);

        // The scene: a tiny desktop in the colors of the chosen cover.
        var scene = new Canvas { Width = 960, Height = 230, ClipToBounds = true };
        UI.LocalizedName(scene, "Colors from music preview");
        var sceneFrame = new Border { Width = 960, Height = 230, CornerRadius = new(18), ClipToBounds = true, Child = scene, Background = wash };
        sceneFrame.Loaded += (_, _) => sceneFrame.Clip = new RectangleGeometry(new Rect(0, 0, 960, 230), 18, 18);
        MayFinderAppearance.Preserve(sceneFrame);
        var offNote = new Border
        {
            CornerRadius = new(10), Padding = new(10, 4, 10, 5), Background = new SolidColorBrush(Color.FromArgb(0xB0, 0, 0, 0)),
            Child = UI.Caption("Turned off. This is only a preview.", 11.5, Brushes.White)
        };
        MayFinderAppearance.Preserve(offNote);
        BuildTrackScene(scene, live, glow, sample, out var coverHost, out var coverName);
        Canvas.SetRight(offNote, 18); Canvas.SetTop(offNote, 16); scene.Children.Add(offNote);
        body.Children.Add(new Viewbox { Child = sceneFrame, Stretch = Stretch.Uniform, Margin = new(0, 0, 0, 10) });

        // Covers to try: the song that plays now, and a few sample palettes.
        var covers = new WrapPanel { Margin = new(0, 0, 0, 16) };
        UI.LocalizedName(covers, "Try a cover");
        body.Children.Add(covers);

        var settingsRow = new Grid();
        settingsRow.ColumnDefinitions.Add(new()); settingsRow.ColumnDefinitions.Add(new());
        var left = new StackPanel { Margin = new(0, 0, 14, 0) };
        var right = new StackPanel();
        Grid.SetColumn(right, 1);
        settingsRow.Children.Add(left); settingsRow.Children.Add(right);
        settingsRow.SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            bool wide = settingsRow.ActualWidth >= 640 * Accessibility.TextScale;
            settingsRow.ColumnDefinitions[1].Width = wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            if (settingsRow.RowDefinitions.Count == 0) { settingsRow.RowDefinitions.Add(new() { Height = GridLength.Auto }); settingsRow.RowDefinitions.Add(new() { Height = GridLength.Auto }); }
            Grid.SetColumn(right, wide ? 1 : 0); Grid.SetRow(right, wide ? 0 : 1);
            left.Margin = wide ? new(0, 0, 14, 0) : new(0);
        };
        body.Children.Add(settingsRow);

        // What changes color.
        left.Children.Add(Heading("What changes color"));
        var parts = new WrapPanel { Margin = new(0, 0, 0, 12) };
        left.Children.Add(parts);

        // Strength.
        left.Children.Add(Heading("Color strength"));
        var strengthValue = UI.Caption("", 12, SettingsTheme.Quiet);
        strengthValue.Margin = new(10, 0, 0, 0);
        var strength = new Slider { Minimum = 20, Maximum = 100, Value = Math.Round(s.TrackColorStrength * 100), SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, TickFrequency = 5, VerticalAlignment = VerticalAlignment.Center };
        UI.LocalizedName(strength, "Color strength");
        var strengthRow = new DockPanel { LastChildFill = true, Margin = new(0, 0, 0, 14) };
        DockPanel.SetDock(strengthValue, Dock.Right); strengthRow.Children.Add(strengthValue); strengthRow.Children.Add(strength);
        left.Children.Add(strengthRow);
        void ShowStrength() => strengthValue.Text = strength.Value.ToString("0", Localization.DisplayCulture) + " %";
        ShowStrength();
        strength.ValueChanged += (_, e) => { s.TrackColorStrength = e.NewValue / 100; ShowStrength(); refresh(); };

        // Which cover color.
        left.Children.Add(Heading("Color from the cover"));
        string[] sources = ["Main color", "Second color", "Blend"];
        var source = Segmented("Color from the cover", sources.Select(Localization.Text).ToArray(), Math.Max(0, Array.IndexOf(TrackColorPolicy.Sources, s.TrackColorSource)),
            at => { s.TrackColorSource = TrackColorPolicy.Sources[at]; refresh(); });
        source.Host.HorizontalAlignment = HorizontalAlignment.Left; source.Host.Margin = new(0, 0, 0, 14);
        left.Children.Add(source.Host);

        // Style tiles, each painted with the current cover.
        right.Children.Add(Heading("Color style"));
        var styles = new UniformGrid { Columns = 4, Margin = new(0, 0, 0, 14) };
        right.Children.Add(styles);

        right.Children.Add(Heading("Transition"));
        string[] speeds = ["Quick", "Smooth", "Slow"];
        var speed = Segmented("Transition", speeds.Select(Localization.Text).ToArray(), Math.Max(0, Array.IndexOf(TrackColorPolicy.Speeds, s.TrackColorSpeed)),
            at => { s.TrackColorSpeed = TrackColorPolicy.Speeds[at]; refresh(); });
        speed.Host.HorizontalAlignment = HorizontalAlignment.Left; speed.Host.Margin = new(0, 0, 0, 14);
        right.Children.Add(speed.Host);

        right.Children.Add(Heading("When music pauses"));
        var paused = Segmented("When music pauses", [Localization.Text("Return to my colors"), Localization.Text("Keep song colors")], s.TrackColorKeepWhenPaused ? 1 : 0,
            at => { s.TrackColorKeepWhenPaused = at == 1; refresh(); });
        paused.Host.HorizontalAlignment = HorizontalAlignment.Left;
        right.Children.Add(paused.Host);

        body.Children.Add(Note("Wallpaper accent works with web wallpapers that have a scheme color. The Settings window keeps your own accent."));

        bool first = true;
        void Paint()
        {
            int duration = first || !Motion.Enabled ? 0 : TrackColorPolicy.DurationMs(s.TrackColorSpeed);
            first = false;
            var song = TrackColorPolicy.SongColor(s, sample.Palette) ?? Color.FromRgb(0x99, 0x99, 0x99);
            foreach (var (part, _, _) in TrackParts)
            {
                var surface = part switch
                {
                    "Island" => ThemeSurface.Island, "Capsules" => ThemeSurface.Capsules, "Start" => ThemeSurface.Start,
                    "Dock" => ThemeSurface.Dock, "Menus" => ThemeSurface.Menus, _ => ThemeSurface.Island
                };
                bool follows = s.TrackColorParts.Contains(part, StringComparer.Ordinal);
                var accent = part == "Wallpaper" ? Color.FromRgb(0x9A, 0xA3, 0xB2) : ThemePalette.Accent(surface, s);
                AnimateTrackBrush(live[part], follows ? TrackColorPolicy.Blend(accent, song, s.TrackColorStrength) : accent, duration);
            }
            bool wallpaper = s.TrackColorParts.Contains("Wallpaper", StringComparer.Ordinal);
            AnimateTrackBrush(glow, wallpaper ? Color.FromArgb(0x88, song.R, song.G, song.B) : Color.FromArgb(0, song.R, song.G, song.B), duration);
            AnimateTrackBrush(wash, TrackColorPolicy.Mix(Color.FromRgb(0x14, 0x16, 0x1B), song, wallpaper ? .16 : .08), duration);
            coverHost.Background = sample.Cover is { } image
                ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
                : new LinearGradientBrush(sample.Palette.Primary, sample.Palette.Secondary, 45);
            coverName.Text = Localization.Text(sample.Name);
            offNote.Visibility = s.TrackColorsEnabled ? Visibility.Collapsed : Visibility.Visible;

            covers.Children.Clear();
            foreach (var option in samples)
                covers.Children.Add(TrackCoverChip(option, ReferenceEquals(option, sample), () => { sample = option; Paint(); }));

            parts.Children.Clear();
            foreach (var (part, caption, icon) in TrackParts)
            {
                bool on = s.TrackColorParts.Contains(part, StringComparer.Ordinal);
                parts.Children.Add(TrackPartChip(caption, icon, on, live[part], () =>
                {
                    if (on) s.TrackColorParts.Remove(part); else s.TrackColorParts.Add(part);
                    refresh();
                }));
            }

            styles.Children.Clear();
            foreach (var style in TrackColorPolicy.Styles)
            {
                var shaped = TrackColorPolicy.Shape(TrackColorPolicy.Pick(sample.Palette, s.TrackColorSource), style);
                styles.Children.Add(TrackStyleTile(style, shaped, s.TrackColorStyle == style, () => { s.TrackColorStyle = style; refresh(); }));
            }
        }
        refresh = () => { Save(); Paint(); };
        Paint();
        return ColorCard(body);
    }

    private static void AnimateTrackBrush(SolidColorBrush brush, Color target, int duration)
    {
        if (duration <= 0) { brush.BeginAnimation(SolidColorBrush.ColorProperty, null); brush.Color = target; return; }
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(target, TimeSpan.FromMilliseconds(duration))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        }, HandoffBehavior.SnapshotAndReplace);
    }

    // A small desktop: cover, island with a playing song, a timer capsule, Start, a menu and the dock.
    private static void BuildTrackScene(Canvas scene, Dictionary<string, SolidColorBrush> live, SolidColorBrush glow, TrackSample sample, out Border cover, out TextBlock name)
    {
        var halo = new Border { Width = 620, Height = 620, CornerRadius = new(310) };
        var haloBrush = new RadialGradientBrush();
        haloBrush.GradientStops.Add(new GradientStop(Colors.White, 0));
        haloBrush.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        halo.Background = glow;
        halo.OpacityMask = haloBrush;
        Canvas.SetLeft(halo, 560); Canvas.SetTop(halo, -250);
        scene.Children.Add(halo);

        Brush ink = UI.Brush("#F2F3F5"), muted = UI.Brush("#9AA0AA"), glass = UI.Brush("#E6101215"), tile = UI.Brush("#2A2E35");
        T Place<T>(T element, double x, double y) where T : UIElement { Canvas.SetLeft(element, x); Canvas.SetTop(element, y); scene.Children.Add(element); return element; }
        TextBlock Words(string text, double size, Brush brush, bool strong = false)
        {
            var label = UI.Caption(text, size, brush);
            label.TextWrapping = TextWrapping.NoWrap;
            if (strong) label.FontWeight = FontWeights.SemiBold;
            MayFinderAppearance.Preserve(label);
            return label;
        }

        cover = Place(new Border { Width = 150, Height = 150, CornerRadius = new(20), Background = new LinearGradientBrush(sample.Palette.Primary, sample.Palette.Secondary, 45) }, 34, 26);
        cover.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Opacity = .45 };
        name = Place(Words(sample.Name, 12.5, ink, true), 36, 190);

        // Island with the song.
        var island = Place(new Border { Width = 380, Height = 50, CornerRadius = new(25), Background = UI.Brush("#0B0C0E") }, 230, 26);
        var islandRow = new DockPanel { Margin = new(10, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        var art = new Border { Width = 32, Height = 32, CornerRadius = new(9), Background = live["Island"], Margin = new(0, 0, 10, 0) };
        DockPanel.SetDock(art, Dock.Left); islandRow.Children.Add(art);
        var play = Icons.Create("play", 16, live["Island"]);
        DockPanel.SetDock(play, Dock.Right); islandRow.Children.Add(play);
        var wave = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 14, 0) };
        foreach (double height in new[] { 8d, 16, 11, 20, 9, 14 })
            wave.Children.Add(new Border { Width = 3, Height = height, CornerRadius = new(1.5), Margin = new(1.5, 0, 1.5, 0), Background = live["Island"], VerticalAlignment = VerticalAlignment.Center });
        DockPanel.SetDock(wave, Dock.Right); islandRow.Children.Add(wave);
        islandRow.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Words("Song title", 12.5, ink, true), Words("Artist name", 10.5, muted) } });
        island.Child = islandRow;
        var progress = Place(new Border { Width = 380, Height = 3, CornerRadius = new(1.5), Background = tile }, 230, 84);
        progress.Child = new Border { Width = 150, CornerRadius = new(1.5), Background = live["Island"], HorizontalAlignment = HorizontalAlignment.Left };

        // Timer capsule.
        var capsule = Place(new Border { Width = 112, Height = 36, CornerRadius = new(18), Background = glass }, 630, 33);
        var timer = Icons.Create("timer", 15, live["Capsules"]);
        var clock = UI.Text("24:59", 12.5, ink); MayFinderAppearance.Preserve(clock); clock.Margin = new(7, 0, 0, 0);
        capsule.Child = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Children = { timer, clock } };

        // Start.
        var start = Place(new Border { Width = 168, Height = 36, CornerRadius = new(18), Background = glass, BorderBrush = live["Start"], BorderThickness = new(1.4) }, 760, 33);
        var startLabel = Words("MayBi Start", 12, live["Start"], true);
        startLabel.HorizontalAlignment = HorizontalAlignment.Center; startLabel.VerticalAlignment = VerticalAlignment.Center;
        start.Child = startLabel;

        // Menu.
        var menu = Place(new Border { Width = 170, CornerRadius = new(14), Background = glass, Padding = new(8) }, 758, 88);
        var chosen = new Border { CornerRadius = new(8), Background = tile, Padding = new(9, 4, 9, 5), Child = Words("Pin", 11.5, live["Menus"], true) };
        var open = Words("Open", 11.5, ink); open.Margin = new(9, 2, 9, 5);
        var properties = Words("Properties", 11.5, ink); properties.Margin = new(9, 5, 9, 2);
        menu.Child = new StackPanel { Children = { open, chosen, properties } };

        // Dock with running indicators.
        var dock = Place(new Border { Width = 440, Height = 64, CornerRadius = new(20), Background = glass }, 230, 128);
        var icons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < 7; i++)
        {
            var slot = new StackPanel { Margin = new(6, 0, 6, 0) };
            slot.Children.Add(new Border { Width = 40, Height = 40, CornerRadius = new(11), Background = i == 1 ? live["Dock"] : tile, Opacity = i == 1 ? .9 : 1 });
            slot.Children.Add(new Border { Width = 6, Height = 6, CornerRadius = new(3), Margin = new(0, 5, 0, 0), Background = i is 0 or 1 or 4 ? live["Dock"] : Brushes.Transparent });
            icons.Children.Add(slot);
        }
        dock.Child = icons;
        foreach (var element in new UIElement[] { island, capsule, start, menu, dock }) MayFinderAppearance.Preserve((FrameworkElement)element);
    }

    private static Button TrackCoverChip(TrackSample option, bool selected, Action choose)
    {
        var art = new Border
        {
            Width = 26, Height = 26, CornerRadius = new(7), Margin = new(0, 0, 8, 0),
            Background = option.Cover is { } image ? new ImageBrush(image) { Stretch = Stretch.UniformToFill } : new LinearGradientBrush(option.Palette.Primary, option.Palette.Secondary, 45)
        };
        var label = UI.Caption(option.Name, 12, SettingsTheme.Bone);
        label.VerticalAlignment = VerticalAlignment.Center;
        var button = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { art, label } },
            Padding = new(6, 5, 12, 5), Margin = new(0, 0, 8, 8), Cursor = Cursors.Hand, Background = SettingsTheme.Card,
            BorderBrush = selected ? SettingsTheme.Bone : SettingsTheme.Line, BorderThickness = new(selected ? 2 : 1), Tag = new CornerRadius(12)
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button, Localization.Text(option.Name));
        AutomationProperties.SetItemStatus(button, selected ? Localization.Text("Selected") : "");
        button.Click += (_, _) => choose();
        return button;
    }

    private static Button TrackPartChip(string caption, string icon, bool on, Brush color, Action toggle)
    {
        var dot = new Border { Width = 10, Height = 10, CornerRadius = new(5), Margin = new(0, 0, 8, 0), Background = on ? color : Brushes.Transparent, BorderBrush = SettingsTheme.Line, BorderThickness = new(on ? 0 : 1), VerticalAlignment = VerticalAlignment.Center };
        var glyph = Icons.Create(icon, 14, on ? SettingsTheme.Bone : SettingsTheme.Quiet);
        glyph.Margin = new(0, 0, 7, 0);
        var label = UI.Caption(caption, 12, on ? SettingsTheme.Bone : SettingsTheme.Quiet);
        label.VerticalAlignment = VerticalAlignment.Center;
        var button = new Button
        {
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, glyph, label } },
            Padding = new(10, 6, 12, 6), Margin = new(0, 0, 8, 8), Cursor = Cursors.Hand,
            Background = on ? SettingsTheme.SelectionSurface : Brushes.Transparent,
            BorderBrush = on ? SettingsTheme.Bone : SettingsTheme.Line, BorderThickness = new(on ? 1.5 : 1), Tag = new CornerRadius(16)
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button, Localization.Text(caption));
        AutomationProperties.SetItemStatus(button, Localization.Text(on ? "On" : "Off"));
        button.Click += (_, _) => toggle();
        return button;
    }

    private static Button TrackStyleTile(string style, Color color, bool selected, Action choose)
    {
        var swatch = new Border
        {
            Height = 38, CornerRadius = new(10),
            Background = new LinearGradientBrush(color, TrackColorPolicy.Mix(color, Color.FromRgb(0x14, 0x16, 0x1B), .45), 90)
        };
        var label = UI.Caption(style, 11.5, SettingsTheme.Bone);
        label.HorizontalAlignment = HorizontalAlignment.Center; label.Margin = new(0, 6, 0, 0);
        label.TextTrimming = TextTrimming.CharacterEllipsis; label.TextWrapping = TextWrapping.NoWrap;
        var button = new Button
        {
            Content = new StackPanel { Children = { swatch, label } }, Padding = new(6), Margin = new(0, 0, 8, 0), Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = SettingsTheme.Card,
            BorderBrush = selected ? SettingsTheme.Bone : SettingsTheme.Line, BorderThickness = new(selected ? 2 : 1), Tag = new CornerRadius(13)
        };
        MayFinderAppearance.Preserve(button);
        AutomationProperties.SetName(button, Localization.Text(style));
        AutomationProperties.SetItemStatus(button, selected ? Localization.Text("Selected") : "");
        button.Click += (_, _) => choose();
        return button;
    }
}
