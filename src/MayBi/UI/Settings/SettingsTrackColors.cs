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
        Sample("Sunset", 0xFF9A5A, 0x8A2D5E, 0xFFD27A),
        Sample("Ocean", 0x3FA9F5, 0x123E7A, 0x8FE3FF),
        Sample("Forest", 0x4FA36B, 0x173F2C, 0xC9E58A),
        Sample("Neon", 0xC23BFF, 0x2A1060, 0x2FE6FF)
    ];

    private static TrackSample Sample(string name, int top, int bottom, int light)
    {
        static Color Rgb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return new(name, new(Rgb(top), Rgb(bottom)), CoverArt(name, Rgb(top), Rgb(bottom), Rgb(light)));
    }

    private static readonly (string Part, string Title, string Icon)[] TrackParts =
    [
        ("Island", "Island", "music"), ("Capsules", "Capsules and timers", "timer"), ("Start", "MayBi Start", "tiles"),
        ("Dock", "MayDock", "dock-rail"), ("Menus", "Menus", "rows"), ("Wallpaper", "Wallpaper accent", "wallpaper")
    ];

    // The cover chosen on this tab; the preview above takes its colours.
    private CoverPalette trackPreviewPalette = TrackSamples[0].Palette;
    private TrackSample trackSample = TrackSamples[0];
    // The player-background row stands inside "What takes the colour".
    private readonly ContentControl trackAlbumHost = new() { Focusable = false, HorizontalContentAlignment = HorizontalAlignment.Stretch };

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
        // What plays now comes first; with nothing playing it keeps its place with a drawn cover.
        var now = app.Media is { Available: true, Artwork: { } artwork }
            ? new TrackSample("Now playing", app.AmbientAudio.CoverColors, artwork)
            : Sample("Now playing", 0x2F8A8F, 0x0D3A48, 0xF2C06B);
        var samples = new List<TrackSample> { now };
        samples.AddRange(TrackSamples);
        var sample = samples[1];
        trackSample = sample;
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

            var covers = LayoutTiles(5, [.. samples.Select(option => (option.Name, (string?)null, (FrameworkElement)CoverPicture(option)))],
                at => samples[at] == sample, at => { sample = samples[at]; trackSample = sample; trackPreviewPalette = sample.Palette; Paint(); RequestAppearancePreview(); }, "track-cover");
            covers.Margin = new(0, 4, -8, 0);
            body.Children.Add(PageCard("Try an example¦card", covers, Note("The examples change the preview only.")));

            var parts = LayoutTiles(3, [.. TrackParts.Select(part => (part.Part == "Wallpaper" ? "Live wallpapers" : part.Title, (string?)null, (FrameworkElement)PartPicture(s, sample, part.Part, s.TrackColorParts.Contains(part.Part, StringComparer.Ordinal))))],
                at => s.TrackColorParts.Contains(TrackParts[at].Part, StringComparer.Ordinal), at =>
                {
                    string part = TrackParts[at].Part;
                    if (!s.TrackColorParts.Remove(part)) s.TrackColorParts.Add(part);
                    Changed(); Paint();
                }, "track-part");
            parts.Margin = new(0, 4, -8, 0);
            // Mockup mk64-5: a chosen part is marked by its tick alone, with no outline around the tile.
            foreach (var tile in parts.Children.OfType<Button>()) { tile.BorderThickness = new(1); tile.BorderBrush = SettingsTheme.LineSoft; }
            if (trackAlbumHost.Parent is Panel old) old.Children.Remove(trackAlbumHost);
            body.Children.Add(PageCard("What takes the colour¦card", parts, Note("Live wallpapers change color only if they can do that themselves. Ordinary pictures and videos stay as they are."), trackAlbumHost));

            var styles = LayoutTiles(4, [.. TrackColorPolicy.Styles.Select(style => (style, (string?)null, (FrameworkElement)StylePicture(s, style)))],
                at => s.TrackColorStyle == TrackColorPolicy.Styles[at], at => { s.TrackColorStyle = TrackColorPolicy.Styles[at]; Changed(); Paint(); }, "track-style");
            styles.Margin = new(0, 4, -8, 8);
            ComboBox Pick(string name, string[] labels, int selected, Action<int> chosen)
            {
                var choice = StartChoice(name, labels, selected, at => { chosen(at); Changed(); Paint(); });
                ShowSegments(choice);
                return choice;
            }
            var source = Pick("Color from the cover", ["Main¦cover color", "Second¦cover color", "Blend"], Math.Max(0, Array.IndexOf(TrackColorPolicy.Sources, s.TrackColorSource)),
                at => s.TrackColorSource = TrackColorPolicy.Sources[at]);
            var strength = IllustratedSlider(Math.Round(s.TrackColorStrength * 100), 20, 100, "%", value => { s.TrackColorStrength = value / 100; Changed(); }, 5);
            UI.LocalizedName(SettingTree(strength).OfType<Slider>().Single(), "Color strength");
            var speed = Pick("Transition between songs¦colors", ["Quick", "Smooth", "Slow"], Math.Max(0, Array.IndexOf(TrackColorPolicy.Speeds, s.TrackColorSpeed)),
                at => s.TrackColorSpeed = TrackColorPolicy.Speeds[at]);
            var paused = Pick("When music pauses", ["Return to my colors", "Keep song colors"], s.TrackColorKeepWhenPaused ? 1 : 0,
                at => s.TrackColorKeepWhenPaused = at == 1);
            body.Children.Add(PageCard("Which colour to take¦card", styles,
                CardRow("Color from the cover", "", source), CardRow("Color strength", "", strength),
                CardRow("Transition between songs¦colors", "", speed), CardRow("When music pauses", "", paused)));
        }
        Paint();
        return body;
    }
}
