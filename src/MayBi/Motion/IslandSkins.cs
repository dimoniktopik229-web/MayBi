using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

// "Island style": ready-made designs for the island surface. Classic keeps the
// original material, theme and custom colors exactly as before. Every other
// style is an opaque retained paint: no bitmap, blur or render loop, and the
// music glow and "Colors from music" accent still draw on top of it.
public sealed partial class Settings
{
    public string IslandStyle { get; set; } = IslandSkins.Classic;
    private void NormalizeIslandStyle() => IslandStyle = IslandSkins.Normalize(IslandStyle);
}

internal static class IslandSkins
{
    internal const string Classic = "Classic";
    internal static readonly string[] Ids = [Classic, "Obsidian", "Graphite", "Midnight", "Halo"];
    internal static readonly string[] Captions = ["Classic", "Black obsidian", "Graphite", "Midnight", "Halo"];
    internal static readonly string[] Descriptions =
    [
        "The original MayBi island with your theme and colors.",
        "Deep glossy black with a fine silver edge.",
        "Soft matte dark gray, calm and even.",
        "Night blue that glows with your accent color.",
        "Pure black with a glowing accent outline."
    ];

    internal static string Normalize(string? id) => id != null && Ids.Contains(id, StringComparer.Ordinal) ? id : Classic;
    internal static string Caption(string id) => Captions[Math.Max(0, Array.IndexOf(Ids, Normalize(id)))];
    internal static string Description(string id) => Descriptions[Math.Max(0, Array.IndexOf(Ids, Normalize(id)))];

    // High contrast always wins: the system colors stay readable on any style.
    internal static bool Active(Settings? settings) =>
        settings != null && !Accessibility.HighContrast && Normalize(settings.IslandStyle) != Classic;
    internal static string Of(Settings? settings) => Active(settings) ? Normalize(settings!.IslandStyle) : Classic;

    private static Brush Frozen(Brush brush) { brush.Freeze(); return brush; }
    private static Color Argb(byte a, byte r, byte g, byte b) => Color.FromArgb(a, r, g, b);
    private static LinearGradientBrush Vertical(params (Color Color, double Offset)[] stops) =>
        new(new GradientStopCollection(stops.Select(stop => new GradientStop(stop.Color, stop.Offset))), new Point(0, 0), new Point(0, 1));

    private static readonly Brush obsidian = Frozen(Vertical((Color.FromRgb(17, 17, 20), 0), (Color.FromRgb(6, 6, 7), .5), (Colors.Black, 1)));
    private static readonly Brush obsidianSheen = Frozen(Vertical((Argb(30, 255, 255, 255), 0), (Argb(9, 255, 255, 255), .55), (Colors.Transparent, 1)));
    private static readonly Brush obsidianFloor = Frozen(new RadialGradientBrush(Argb(16, 220, 226, 240), Colors.Transparent)
        { Center = new(.5, 1.08), GradientOrigin = new(.5, 1.08), RadiusX = .62, RadiusY = .7 });
    private static readonly Pen obsidianRim = FrozenPen(Vertical((Argb(84, 255, 255, 255), 0), (Argb(18, 255, 255, 255), .42), (Argb(12, 255, 255, 255), .7), (Argb(54, 214, 222, 236), 1)), 1.7);

    private static readonly Brush graphite = Frozen(new LinearGradientBrush(new GradientStopCollection
        { new(Color.FromRgb(40, 41, 46), 0), new(Color.FromRgb(29, 30, 34), .58), new(Color.FromRgb(22, 23, 26), 1) }, new Point(0, 0), new Point(.35, 1)));
    private static readonly Brush graphiteLine = Frozen(new LinearGradientBrush(new GradientStopCollection
        { new(Colors.Transparent, 0), new(Argb(40, 255, 255, 255), .5), new(Colors.Transparent, 1) }, new Point(0, 0), new Point(1, 0)));
    private static readonly Pen graphiteRim = FrozenPen(new SolidColorBrush(Argb(30, 255, 255, 255)), 1.5);

    private static readonly Brush midnight = Frozen(new LinearGradientBrush(new GradientStopCollection
        { new(Color.FromRgb(24, 34, 60), 0), new(Color.FromRgb(11, 17, 36), .48), new(Color.FromRgb(4, 6, 14), 1) }, new Point(0, 0), new Point(1, 1)));
    private static readonly Brush midnightGlowMask = Frozen(new RadialGradientBrush(Colors.White, Colors.Transparent)
        { Center = new(.5, 1.1), GradientOrigin = new(.5, 1.1), RadiusX = .78, RadiusY = 1 });
    private static readonly Pen midnightRim = FrozenPen(Vertical((Argb(46, 200, 215, 255), 0), (Argb(10, 200, 215, 255), .5), (Argb(36, 200, 215, 255), 1)), 1.6);

    private static readonly Brush halo = Frozen(new RadialGradientBrush(Color.FromRgb(12, 12, 14), Colors.Black)
        { Center = new(.5, .35), GradientOrigin = new(.5, .35), RadiusX = .75, RadiusY = 1.1 });
    private static readonly Brush haloRimMask = Frozen(Vertical((Argb(110, 255, 255, 255), 0), (Argb(170, 255, 255, 255), .5), (Colors.White, 1)));

    private static Pen FrozenPen(Brush brush, double width)
    {
        if (brush.CanFreeze) brush.Freeze();
        var pen = new Pen(brush, width); pen.Freeze(); return pen;
    }

    // The flat color other parts (hints, notices) borrow for the island.
    internal static Brush Base(string id) => Normalize(id) switch
    {
        "Obsidian" => obsidian, "Graphite" => graphite, "Midnight" => midnight, "Halo" => halo, _ => Brushes.Black
    };

    // A Pen is cheap, but an animated accent brush must not be frozen into it,
    // so pens are kept per accent brush and per width.
    [ThreadStatic] private static Brush? penAccent;
    [ThreadStatic] private static Pen?[]? accentPens;
    private static Pen AccentPen(Brush accent, int index, double width)
    {
        accentPens ??= new Pen?[4];
        if (!ReferenceEquals(penAccent, accent)) { penAccent = accent; Array.Clear(accentPens); }
        return accentPens[index] ??= new Pen(accent, width);
    }

    // Draws the whole surface for a non-Classic style. The caller clips its own
    // overlays (album tint, ambient glow) to the same contour afterwards.
    internal static void Paint(DrawingContext dc, string id, Geometry contour, Rect bounds, bool notch, double lift, Brush accent)
    {
        id = Normalize(id);
        if (id == Classic || bounds.Width <= 0 || bounds.Height <= 0) return;
        lift = double.IsFinite(lift) ? Math.Clamp(lift, 0, 1) : 0;
        dc.DrawGeometry(Base(id), null, contour);
        dc.PushClip(contour);
        switch (id)
        {
            case "Obsidian":
            {
                // A glossy lip: brighter on a floating capsule, softer under a notch
                // where the top edge meets the screen.
                dc.PushOpacity((notch ? .5 : .8) + .2 * lift);
                dc.DrawRectangle(obsidianSheen, null, new Rect(bounds.X, bounds.Y, bounds.Width, Math.Max(1, bounds.Height * .52)));
                dc.Pop();
                dc.DrawRectangle(obsidianFloor, null, bounds);
                // Clipped inside the contour, a 1.7 px pen leaves a 0.85 px hairline.
                dc.DrawGeometry(null, obsidianRim, contour);
                break;
            }
            case "Graphite":
                if (!notch) dc.DrawRectangle(graphiteLine, null, new Rect(bounds.X + bounds.Width * .12, bounds.Y + .6, bounds.Width * .76, .9));
                dc.DrawGeometry(null, graphiteRim, contour);
                break;
            case "Midnight":
                dc.PushOpacity(.2 + .12 * lift);
                dc.PushOpacityMask(midnightGlowMask);
                dc.DrawRectangle(accent, null, bounds);
                dc.Pop(); dc.Pop();
                dc.DrawGeometry(null, midnightRim, contour);
                break;
            case "Halo":
            {
                // Three widening inner strokes fade out into a soft neon glow; the
                // thin rim stays brightest at the bottom, away from the screen edge.
                double glow = .75 + .25 * lift;
                foreach (var (index, width, opacity) in new[] { (0, 16d, .05), (1, 9d, .09), (2, 4.5d, .16) })
                {
                    dc.PushOpacity(opacity * glow);
                    dc.DrawGeometry(null, AccentPen(accent, index, width), contour);
                    dc.Pop();
                }
                dc.PushOpacityMask(haloRimMask);
                dc.DrawGeometry(null, AccentPen(accent, 3, 2.4), contour);
                dc.Pop();
                break;
            }
        }
        dc.Pop();
    }
}
