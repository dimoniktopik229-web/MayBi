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

    // The cover chosen on this tab; the preview above takes its colours.
    private CoverPalette trackPreviewPalette = TrackSamples[0].Palette;

    // The draft as it would look while the chosen cover plays. Only the preview's copy is coloured.
    private Settings WithSongColors(Settings draft)
    {
        var copy = PreferenceReset.CloneOf(draft);
        var song = TrackColorPolicy.SongColor(draft, trackPreviewPalette);
        if (song is not { } colour) return copy;
        foreach (var part in draft.TrackColorParts)
            if (TrackSurface(part) is { } surface)
                ThemePalette.SetOwn(surface, copy, Hex(TrackColorPolicy.Blend(ThemePalette.Accent(surface, draft), colour, draft.TrackColorStrength)));
        return copy;
        static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }

    private static ThemeSurface? TrackSurface(string part) => part switch
    {
        "Island" => ThemeSurface.Island, "Capsules" => ThemeSurface.Capsules, "Start" => ThemeSurface.Start,
        "Dock" => ThemeSurface.Dock, "Menus" => ThemeSurface.Menus, _ => null
    };

    // Mockup mk64-5: the switch, covers to try, what takes the colour and which colour it is.
    private FrameworkElement TrackColorsCard(Settings s)
    {
        var samples = new List<TrackSample>();
        if (app.Media is { Available: true, Artwork: { } artwork })
            samples.Add(new("Now playing", app.AmbientAudio.CoverColors, artwork));
        samples.AddRange(TrackSamples);
        var sample = samples[0];
        trackPreviewPalette = sample.Palette;
        var body = new StackPanel();
        AutomationProperties.SetAutomationId(body, "track-colors");

        void Changed() { Save(); RequestAppearancePreview(); }
        void Paint()
        {
            body.Children.Clear();
            var power = GeneralSwitch(s.TrackColorsEnabled, value => { s.TrackColorsEnabled = value; Changed(); });
            UI.LocalizedName(power, "Colors from music");
            body.Children.Add(PageCard(null, CardRow("Colors from music", "While a song plays, MayBi takes on the colors of its cover and fades back to your own when the music stops.", power)));

            var covers = LayoutTiles(samples.Count, [.. samples.Select(option => (option.Name, (string?)null, (FrameworkElement)CoverPicture(option)))],
                at => samples[at] == sample, at => { sample = samples[at]; trackPreviewPalette = sample.Palette; Paint(); RequestAppearancePreview(); }, "track-cover");
            covers.Margin = new(0, 4, -8, 0);
            body.Children.Add(PageCard("Try an example¦card", covers, Note("The examples change the preview only.")));

            var parts = LayoutTiles(3, [.. TrackParts.Select(part => (part.Part == "Wallpaper" ? "Live wallpapers" : part.Title, (string?)null, (FrameworkElement)PartPicture(s, part.Part)))],
                at => s.TrackColorParts.Contains(TrackParts[at].Part, StringComparer.Ordinal), at =>
                {
                    string part = TrackParts[at].Part;
                    if (!s.TrackColorParts.Remove(part)) s.TrackColorParts.Add(part);
                    Changed(); Paint();
                }, "track-part");
            parts.Margin = new(0, 4, -8, 0);
            body.Children.Add(PageCard("What takes the colour¦card", parts, Note("Wallpaper accent works with web wallpapers that have a scheme color. The Settings window keeps your own accent.")));

            var styles = LayoutTiles(4, [.. TrackColorPolicy.Styles.Select(style => (style, (string?)null, (FrameworkElement)StylePicture(s, style)))],
                at => s.TrackColorStyle == TrackColorPolicy.Styles[at], at => { s.TrackColorStyle = TrackColorPolicy.Styles[at]; Changed(); Paint(); }, "track-style");
            styles.Margin = new(0, 4, -8, 8);
            ComboBox Pick(string name, string[] labels, int selected, Action<int> chosen)
            {
                var choice = StartChoice(name, labels, selected, at => { chosen(at); Changed(); Paint(); });
                ShowSegments(choice);
                return choice;
            }
            var source = Pick("Color from the cover", ["Main color", "Second color", "Blend"], Math.Max(0, Array.IndexOf(TrackColorPolicy.Sources, s.TrackColorSource)),
                at => s.TrackColorSource = TrackColorPolicy.Sources[at]);
            var strength = IllustratedSlider(Math.Round(s.TrackColorStrength * 100), 20, 100, "%", value => { s.TrackColorStrength = value / 100; Changed(); }, 5);
            UI.LocalizedName(SettingTree(strength).OfType<Slider>().Single(), "Color strength");
            var speed = Pick("Transition", ["Quick", "Smooth", "Slow"], Math.Max(0, Array.IndexOf(TrackColorPolicy.Speeds, s.TrackColorSpeed)),
                at => s.TrackColorSpeed = TrackColorPolicy.Speeds[at]);
            var paused = Pick("When music pauses", ["Return to my colors", "Keep song colors"], s.TrackColorKeepWhenPaused ? 1 : 0,
                at => s.TrackColorKeepWhenPaused = at == 1);
            body.Children.Add(PageCard("Which colour to take¦card", styles,
                CardRow("Color from the cover", "", source), CardRow("Color strength", "", strength),
                CardRow("Transition", "", speed), CardRow("When music pauses", "", paused)));
        }
        Paint();
        return body;
    }

    private static Border CoverPicture(TrackSample option) => new()
    {
        Height = 64, CornerRadius = new(12),
        Background = option.Cover is { } image ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            : new LinearGradientBrush(option.Palette.Primary, option.Palette.Secondary, 45)
    };

    // The part's own glass with a stripe of the colour it has while the chosen cover plays.
    private Border PartPicture(Settings s, string part)
    {
        var painted = WithSongColors(s);
        var look = MayFinderAppearance.For(painted);
        Brush accent = TrackSurface(part) is { } surface ? ThemePalette.AccentBrush(surface, painted)
            : new SolidColorBrush(TrackColorPolicy.SongColor(s, trackPreviewPalette) ?? Colors.Gray);
        var stripe = new Border { Width = 46, Height = 5, CornerRadius = new(2.5), Background = accent, HorizontalAlignment = HorizontalAlignment.Center };
        var (width, height, radius, vertical) = part switch
        {
            "Island" => (104.0, 22.0, 10.0, VerticalAlignment.Top), "Capsules" => (90.0, 26.0, 13.0, VerticalAlignment.Center),
            "Dock" => (110.0, 28.0, 11.0, VerticalAlignment.Bottom), "Wallpaper" => (130.0, 62.0, 12.0, VerticalAlignment.Center),
            _ => (80.0, 58.0, 12.0, VerticalAlignment.Center)
        };
        return SampleDesk(SampleGlass(look, stripe, width, height, radius, vertical));
    }

    private Border StylePicture(Settings s, string style)
    {
        var colour = TrackColorPolicy.Shape(TrackColorPolicy.Pick(trackPreviewPalette, s.TrackColorSource), style);
        return new Border
        {
            Height = 56, CornerRadius = new(12),
            Background = new LinearGradientBrush(colour, TrackColorPolicy.Mix(colour, Color.FromRgb(0x14, 0x16, 0x1B), .45), 90)
        };
    }
}
