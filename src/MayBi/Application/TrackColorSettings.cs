using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace MayBi;

// "Colors from music": while a song plays, chosen parts of MayBi blend toward
// the album cover. Off by default; nothing here is saved while it runs.
public sealed partial class Settings
{
    public bool TrackColorsEnabled { get; set; }
    public List<string> TrackColorParts { get; set; } = [.. TrackColorPolicy.DefaultParts];
    public double TrackColorStrength { get; set; } = .7;
    public string TrackColorSource { get; set; } = "Main";
    public string TrackColorStyle { get; set; } = "Vivid";
    public string TrackColorSpeed { get; set; } = "Smooth";
    public bool TrackColorKeepWhenPaused { get; set; }

    private void NormalizeTrackColors()
    {
        TrackColorParts = (TrackColorParts ?? [.. TrackColorPolicy.DefaultParts])
            .Where(part => TrackColorPolicy.Parts.Contains(part, StringComparer.Ordinal))
            .Distinct(StringComparer.Ordinal).ToList();
        TrackColorStrength = double.IsFinite(TrackColorStrength) ? Math.Clamp(TrackColorStrength, .2, 1) : .7;
        if (!TrackColorPolicy.Sources.Contains(TrackColorSource, StringComparer.Ordinal)) TrackColorSource = "Main";
        if (!TrackColorPolicy.Styles.Contains(TrackColorStyle, StringComparer.Ordinal)) TrackColorStyle = "Vivid";
        if (!TrackColorPolicy.Speeds.Contains(TrackColorSpeed, StringComparer.Ordinal)) TrackColorSpeed = "Smooth";
    }
}

internal static class TrackColorPolicy
{
    internal static readonly string[] Parts = ["Island", "Capsules", "Start", "Dock", "Menus", "Wallpaper"];
    internal static readonly string[] DefaultParts = ["Island", "Capsules", "Dock", "Menus"];
    internal static readonly string[] Sources = ["Main", "Second", "Blend"];
    internal static readonly string[] Styles = ["Vivid", "Soft", "Pastel", "Deep"];
    internal static readonly string[] Speeds = ["Quick", "Smooth", "Slow"];
    internal static readonly string[] Keys =
    [
        nameof(Settings.TrackColorsEnabled), nameof(Settings.TrackColorParts), nameof(Settings.TrackColorStrength),
        nameof(Settings.TrackColorSource), nameof(Settings.TrackColorStyle), nameof(Settings.TrackColorSpeed),
        nameof(Settings.TrackColorKeepWhenPaused)
    ];

    internal static string? Part(ThemeSurface surface) => surface switch
    {
        ThemeSurface.Island => "Island", ThemeSurface.Capsules => "Capsules", ThemeSurface.Start => "Start",
        ThemeSurface.Dock => "Dock", ThemeSurface.Menus => "Menus", _ => null
    };

    internal static bool Includes(Settings? settings, string part) =>
        settings is { TrackColorsEnabled: true } && settings.TrackColorParts.Contains(part, StringComparer.Ordinal);

    internal static int DurationMs(string speed) => speed switch { "Quick" => 380, "Slow" => 1700, _ => 900 };

    // The color a song brings, before it is mixed with the person's accent.
    internal static Color? SongColor(Settings settings, CoverPalette palette)
    {
        if (palette.Primary.A == 0) return null;
        return Shape(Pick(palette, settings.TrackColorSource), settings.TrackColorStyle);
    }

    // The cover color the person chose: the main one, the second one, or the two mixed.
    internal static Color Pick(CoverPalette palette, string source) => source switch
    {
        "Second" when palette.Secondary.A > 0 => palette.Secondary,
        "Blend" when palette.Secondary.A > 0 => Mix(palette.Primary, palette.Secondary, .5),
        _ => palette.Primary
    };

    // The final color of one part: the accent pulled toward the song by the chosen strength.
    internal static Color Blend(Color accent, Color song, double strength) => Mix(accent, song, Math.Clamp(strength, 0, 1));

    internal static Color Shape(Color color, string style)
    {
        var (hue, saturation, value) = Hsv(color);
        (saturation, value) = style switch
        {
            "Soft" => (saturation * .62, Math.Clamp(value, .72, .92)),
            "Pastel" => (Math.Min(saturation, .38), Math.Clamp(value * 1.08, .86, .98)),
            "Deep" => (Math.Clamp(saturation * 1.1, .55, .95), Math.Clamp(value * .72, .42, .68)),
            _ => (Math.Clamp(saturation * 1.08, .5, .95), Math.Clamp(value, .82, .98))
        };
        return FromHsv(hue, Math.Clamp(saturation, 0, 1), Math.Clamp(value, 0, 1));
    }

    internal static Color Mix(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        byte Channel(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
        return Color.FromRgb(Channel(a.R, b.R), Channel(a.G, b.G), Channel(a.B, b.B));
    }

    internal static string Hex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    // Wallpaper Engine web wallpapers read their accent as "r g b" from 0 to 1.
    internal static string SchemeColor(Color color) => string.Create(System.Globalization.CultureInfo.InvariantCulture,
        $"{color.R / 255d:0.###} {color.G / 255d:0.###} {color.B / 255d:0.###}");

    private static (double Hue, double Saturation, double Value) Hsv(Color color)
    {
        double r = color.R / 255d, g = color.G / 255d, b = color.B / 255d;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), delta = max - min;
        double hue = delta <= 0 ? 0 : max == r ? (g - b) / delta % 6 : max == g ? (b - r) / delta + 2 : (r - g) / delta + 4;
        hue = (hue * 60 + 360) % 360;
        return (hue, max <= 0 ? 0 : delta / max, max);
    }

    private static Color FromHsv(double hue, double saturation, double value)
    {
        double c = value * saturation, x = c * (1 - Math.Abs(hue / 60 % 2 - 1)), m = value - c;
        var (r, g, b) = (hue % 360) switch
        {
            < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x),
            < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x)
        };
        byte Channel(double v) => (byte)Math.Clamp(Math.Round((v + m) * 255), 0, 255);
        return Color.FromRgb(Channel(r), Channel(g), Channel(b));
    }
}
