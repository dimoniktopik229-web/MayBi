using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

internal readonly record struct VolumeIndicatorPalette(Color Background, Color Accent)
{
    internal static VolumeIndicatorPalette For(Settings settings, Brush? currentFill = null)
    {
        var theme = MayFinderAppearance.For(settings);
        var fill = currentFill ?? (IslandPalette.CustomColors(settings)
            ? IslandPalette.Fill(settings, true)
            : theme.Style == "Glass" && !MonitoringPolicy.SimplifyEffects(settings)
                ? GlassTransparency.Apply(SurfaceMaterial.GlassIsland, settings, .35)
                : theme.Surface);
        var fallback = theme.Light ? Colors.White : Color.FromRgb(26, 28, 29);
        Color source = fill switch
        {
            SolidColorBrush solid => solid.Color,
            GradientBrush gradient when gradient.GradientStops.Count > 0 => gradient.GradientStops[^1].Color,
            _ => fallback
        };
        // Keep the same hue when the island samples a translucent material.
        var background = IslandPalette.CustomColors(settings)
            ? Color.FromRgb(source.R, source.G, source.B)
            : IslandPalette.Composite(source, fallback);
        return new(background, ThemePalette.LiveAccent(ThemeSurface.Capsules, settings));
    }

    internal static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)Math.Round(from.R + (to.R - from.R) * amount),
        (byte)Math.Round(from.G + (to.G - from.G) * amount),
        (byte)Math.Round(from.B + (to.B - from.B) * amount));
}

// One retained drawing is shared by the transient HUD and settings miniatures.
// The owner controls visibility, placement and animation; this visual never takes input.
internal sealed class VolumeIndicatorVisual : FrameworkElement
{
    internal static readonly IReadOnlyList<string> Styles = Array.AsReadOnly(new[]
        { "Seam", "Glass", "Ring", "Vertical", "Wave" });

    private static readonly Typeface LabelFace = new(new FontFamily("Segoe UI"),
        FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly double[] WaveHeights = { 4, 8, 12, 7, 16, 24, 15, 31, 21, 12, 18, 10, 5 };
    private static readonly Geometry SpeakerShape = CreateSpeaker();
    private static readonly Geometry LowSpeakerWaves = CreateSpeakerWaves(false), FullSpeakerWaves = CreateSpeakerWaves(true);
    private static readonly IReadOnlyDictionary<string, Geometry> ShellShapes = CreateShells();
    private static readonly RectangleGeometry[] WaveShapes = CreateWaveShapes();

    private string _style = "Seam";
    private string _dockEdge = "Top";
    private double _level;
    private bool _muted;
    private VolumeIndicatorPalette? _palette;
    private Brush _signal = Brushes.White, _ink = Brushes.White, _dim = Brushes.Gray, _edge = Brushes.Gray;
    private Brush _surface = Brushes.Black, _glassFill = Brushes.Gray, _reflection = Brushes.White;
    internal VolumeIndicatorPalette? Palette => _palette;

    internal VolumeIndicatorVisual(string style, double level, bool muted, VolumeIndicatorPalette? palette = null)
    {
        Focusable = false;
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Loaded += (_, _) => SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        Unloaded += (_, _) => SystemParameters.StaticPropertyChanged -= OnSystemParametersChanged;
        SetPalette(palette ?? new VolumeIndicatorPalette(Color.FromRgb(33, 34, 35), Colors.White));
        Update(style, level, muted);
    }

    internal void SetPalette(VolumeIndicatorPalette palette)
    {
        if (_palette == palette) return;
        _palette = palette;
        Color start = palette.Background;
        Color ink = ThemeInk.Contrast(Colors.White, start) >= ThemeInk.Contrast(Colors.Black, start)
            ? Colors.White : Colors.Black;
        Color accent = Color.FromRgb(palette.Accent.R, palette.Accent.G, palette.Accent.B);
        double adjustment = 0;
        while (ThemeInk.Contrast(accent, start) < 3 && adjustment < 1)
        {
            adjustment = Math.Min(1, adjustment + .15);
            accent = VolumeIndicatorPalette.Mix(palette.Accent, ink, adjustment);
        }
        _signal = Solid(accent);
        _ink = Solid(ink);
        _dim = Solid(VolumeIndicatorPalette.Mix(start, ink, .29));
        _edge = Solid(VolumeIndicatorPalette.Mix(start, accent, .46));
        _surface = Gradient(VolumeIndicatorPalette.Mix(start, ink, .08), start);
        _glassFill = Gradient(VolumeIndicatorPalette.Mix(start, accent, .46), VolumeIndicatorPalette.Mix(start, accent, .28));
        _reflection = Solid(VolumeIndicatorPalette.Mix(start, accent, .64));
        InvalidateVisual();
    }

    internal static string NormalizeStyle(string? style)
    {
        for (int index = 0; index < Styles.Count; index++)
        {
            string known = Styles[index];
            if (string.Equals(known, style, StringComparison.OrdinalIgnoreCase)) return known;
        }
        return "Seam";
    }

    internal static Size SizeFor(string style) => NormalizeStyle(style) switch
    {
        "Glass" => new Size(209, 36),
        "Ring" => new Size(74, 74),
        "Vertical" => new Size(69, 85),
        "Wave" => new Size(191, 43),
        _ => new Size(149, 30)
    };

    internal void Update(string style, double level, bool muted, string edge = "Top")
    {
        string normalized = NormalizeStyle(style);
        string attachedEdge = edge is "Bottom" or "Left" or "Right" ? edge : "Top";
        double clamped = double.IsFinite(level) ? Math.Clamp(level, 0, 1) : 0;
        bool changed = _style != normalized || _level != clamped || _muted != muted || _dockEdge != attachedEdge;
        _style = normalized;
        _dockEdge = attachedEdge;
        _level = clamped;
        _muted = muted;
        Size size = SizeFor(normalized);
        if (Width != size.Width) Width = size.Width;
        if (Height != size.Height) Height = size.Height;
        if (changed) InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) => SizeFor(_style);

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        bool highContrast = SystemParameters.HighContrast;
        Brush foreground = highContrast ? SystemColors.WindowTextBrush : _ink;
        Brush signal = highContrast ? SystemColors.HighlightBrush : _signal;
        Brush dim = highContrast ? SystemColors.GrayTextBrush : _dim;
        Brush edge = highContrast ? SystemColors.WindowTextBrush : _edge;
        Brush background = highContrast ? SystemColors.WindowBrush : _surface;
        double value = _muted ? 0 : _level;
        Size size = SizeFor(_style);
        Geometry shell = ShellFor(_style, _dockEdge);
        dc.DrawGeometry(background, null, shell);

        switch (_style)
        {
            case "Glass":
                if (value > 0)
                {
                    dc.PushClip(shell);
                    var fill = new Rect(0, 0, size.Width * value, size.Height);
                    dc.DrawRoundedRectangle(highContrast ? SystemColors.HighlightBrush : _glassFill,
                        null, fill, 8, 8);
                    if (!highContrast)
                        dc.DrawLine(new Pen(_reflection, 1), new Point(13, 1.5),
                            new Point(Math.Max(13, fill.Width - 7), 1.5));
                    dc.Pop();
                }
                DrawSpeaker(dc, new Point(12, 10), 16, foreground, value);
                DrawLabel(dc, value, new Point(197, 18), foreground, centered: false);
                if (highContrast && value > 0)
                {
                    dc.PushClip(new RectangleGeometry(new Rect(0, 0, size.Width * value, size.Height)));
                    DrawSpeaker(dc, new Point(12, 10), 16, SystemColors.HighlightTextBrush, value);
                    DrawLabel(dc, value, new Point(197, 18), SystemColors.HighlightTextBrush, centered: false);
                    dc.Pop();
                }
                break;
            case "Ring":
                dc.DrawEllipse(null, RoundPen(dim, 3), new Point(37, 37), 29.5, 29.5);
                DrawArc(dc, new Point(37, 37), 29.5, value, RoundPen(signal, 3));
                DrawSpeaker(dc, new Point(30.5, 22), 13, foreground, value);
                DrawLabel(dc, value, new Point(37, 46), foreground, centered: true);
                break;
            case "Vertical":
                DrawTrack(dc, new Rect(12, 10, 5, 65), value, signal, dim, vertical: true);
                DrawSpeaker(dc, new Point(37, 25), 13, foreground, value);
                DrawLabel(dc, value, new Point(43.5, 47), foreground, centered: true);
                break;
            case "Wave":
                DrawSpeaker(dc, new Point(10, 13.5), 16, foreground, value);
                DrawWave(dc, value, signal, dim);
                DrawLabel(dc, value, new Point(181, 21.5), foreground, centered: false);
                break;
            default:
                DrawSpeaker(dc, new Point(10, 5), 16, foreground, value);
                DrawLabel(dc, value, new Point(139, 13), foreground, centered: false);
                DrawTrack(dc, new Rect(12, 24, 125, 2), value, signal, dim, vertical: false);
                break;
        }

        // The outline is drawn last so full fills retain the same crisp outer contour.
        dc.DrawGeometry(null, new Pen(edge, 1), shell);
    }

    private void DrawSpeaker(DrawingContext dc, Point origin, double size, Brush brush, double value)
    {
        dc.PushTransform(new TranslateTransform(origin.X, origin.Y));
        dc.PushTransform(new ScaleTransform(size / 16, size / 16));
        dc.DrawGeometry(brush, null, SpeakerShape);
        var pen = RoundPen(brush, 1.25);
        if (_muted)
        {
            // A clear diagonal slash distinguishes mute from an unmuted zero level.
            dc.DrawLine(RoundPen(SystemParameters.HighContrast ? SystemColors.WindowBrush : _surface, 3.5),
                new Point(2, 14), new Point(14, 2));
            dc.DrawLine(RoundPen(brush, 1.6), new Point(2, 14), new Point(14, 2));
        }
        else if (value > 0)
        {
            dc.DrawGeometry(null, pen, value >= .5 ? FullSpeakerWaves : LowSpeakerWaves);
        }
        dc.Pop();
        dc.Pop();
    }

    private void DrawLabel(DrawingContext dc, double value, Point anchor, Brush brush, bool centered)
    {
        string label = ((int)Math.Round(value * 100, MidpointRounding.AwayFromZero))
            .ToString(CultureInfo.InvariantCulture) + "%";
        var text = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            LabelFace, 13, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        dc.DrawText(text, new Point(anchor.X - text.Width / (centered ? 2 : 1), anchor.Y - text.Height / 2));
    }

    private static void DrawTrack(DrawingContext dc, Rect rect, double value, Brush signal, Brush dim, bool vertical)
    {
        dc.DrawRoundedRectangle(dim, null, rect, rect.Width / 2, rect.Height / 2);
        if (value <= 0) return;
        Geometry clip = new RectangleGeometry(rect, Math.Min(rect.Width, rect.Height) / 2,
            Math.Min(rect.Width, rect.Height) / 2);
        dc.PushClip(clip);
        Rect fill = vertical
            ? new Rect(rect.X, rect.Bottom - rect.Height * value, rect.Width, rect.Height * value)
            : new Rect(rect.X, rect.Y, rect.Width * value, rect.Height);
        dc.DrawRectangle(signal, null, fill);
        dc.Pop();
    }

    private static void DrawWave(DrawingContext dc, double value, Brush signal, Brush dim)
    {
        for (int index = 0; index < WaveShapes.Length; index++)
        {
            var shape = WaveShapes[index];
            Rect tick = shape.Rect;
            dc.DrawGeometry(dim, null, shape);
            double fill = Math.Clamp(value * WaveShapes.Length - index, 0, 1);
            if (fill <= 0) continue;
            dc.PushClip(shape);
            dc.DrawRectangle(signal, null, new Rect(tick.X, tick.Y, tick.Width * fill, tick.Height));
            dc.Pop();
        }
    }

    private static Geometry CreateSpeaker()
    {
        var shape = new StreamGeometry();
        using (StreamGeometryContext g = shape.Open())
        {
            g.BeginFigure(new Point(1.5, 5.5), true, true);
            g.LineTo(new Point(4.5, 5.5), true, false);
            g.LineTo(new Point(8.5, 2.5), true, false);
            g.LineTo(new Point(8.5, 13.5), true, false);
            g.LineTo(new Point(4.5, 10.5), true, false);
            g.LineTo(new Point(1.5, 10.5), true, false);
        }
        shape.Freeze();
        return shape;
    }

    private static Geometry CreateSpeakerWaves(bool full)
    {
        var shape = new StreamGeometry();
        using (StreamGeometryContext g = shape.Open())
        {
            g.BeginFigure(new Point(10.5, 5), false, false);
            g.BezierTo(new Point(12.5, 6.5), new Point(12.5, 9.5), new Point(10.5, 11), true, false);
            if (full)
            {
                g.BeginFigure(new Point(12.5, 2.5), false, false);
                g.BezierTo(new Point(16.5, 5.5), new Point(16.5, 10.5), new Point(12.5, 13.5), true, false);
            }
        }
        shape.Freeze();
        return shape;
    }

    private static IReadOnlyDictionary<string, Geometry> CreateShells()
    {
        var shapes = new Dictionary<string, Geometry>(StringComparer.Ordinal);
        for (int index = 0; index < Styles.Count; index++)
        {
            string style = Styles[index];
            Size size = SizeFor(style);
            Geometry shape = Shell(new Rect(.5, .5, size.Width - 1, size.Height - 1), style);
            shape.Freeze();
            shapes.Add(style, shape);
        }
        Size seamSize = SizeFor("Seam");
        foreach (string edge in new[] { "Bottom", "Left", "Right" })
        {
            Geometry shape = Shell(new Rect(.5, .5, seamSize.Width - 1, seamSize.Height - 1), "Seam", edge);
            shape.Freeze();
            shapes.Add("Seam:" + edge, shape);
        }
        return shapes;
    }

    internal static Geometry ShellFor(string style, string edge)
    {
        string normalized = NormalizeStyle(style);
        return ShellShapes[normalized == "Seam" && (edge is "Bottom" or "Left" or "Right")
            ? "Seam:" + edge : normalized];
    }

    private static RectangleGeometry[] CreateWaveShapes()
    {
        const double left = 35, width = 108, gap = 2;
        double tickWidth = (width - gap * (WaveHeights.Length - 1)) / WaveHeights.Length;
        var shapes = new RectangleGeometry[WaveHeights.Length];
        for (int index = 0; index < shapes.Length; index++)
        {
            double height = WaveHeights[index];
            var tick = new Rect(left + index * (tickWidth + gap), (43 - height) / 2, tickWidth, height);
            shapes[index] = new RectangleGeometry(tick, 2, 2);
            shapes[index].Freeze();
        }
        return shapes;
    }

    private static void DrawArc(DrawingContext dc, Point center, double radius, double value, Pen pen)
    {
        if (value <= 0) return;
        if (value >= 1) { dc.DrawEllipse(null, pen, center, radius, radius); return; }
        double angle = value * Math.PI * 2;
        var arc = new StreamGeometry();
        using (StreamGeometryContext g = arc.Open())
        {
            g.BeginFigure(new Point(center.X, center.Y - radius), false, false);
            g.ArcTo(new Point(center.X + Math.Sin(angle) * radius, center.Y - Math.Cos(angle) * radius),
                new Size(radius, radius), 0, value > .5, SweepDirection.Clockwise, true, false);
        }
        dc.DrawGeometry(null, pen, arc);
    }

    private static Geometry Shell(Rect bounds, string style, string edge = "Top")
    {
        if (style == "Ring") return new EllipseGeometry(bounds);
        if (style != "Seam")
        {
            double radius = style switch { "Glass" => 18, "Wave" => 13, _ => 15 };
            return new RectangleGeometry(bounds, radius, radius);
        }
        // Keep the attaching edge flat without rotating the speaker or percentage.
        const double r = 12;
        double topLeft = edge is "Bottom" or "Right" ? r : 0;
        double topRight = edge is "Bottom" or "Left" ? r : 0;
        double bottomRight = edge is "Top" or "Left" ? r : 0;
        double bottomLeft = edge is "Top" or "Right" ? r : 0;
        var shape = new StreamGeometry();
        using (StreamGeometryContext g = shape.Open())
        {
            g.BeginFigure(new Point(bounds.Left + topLeft, bounds.Top), true, true);
            g.LineTo(new Point(bounds.Right - topRight, bounds.Top), true, false);
            Corner(new Point(bounds.Right, bounds.Top + topRight), topRight);
            g.LineTo(new Point(bounds.Right, bounds.Bottom - bottomRight), true, false);
            Corner(new Point(bounds.Right - bottomRight, bounds.Bottom), bottomRight);
            g.LineTo(new Point(bounds.Left + bottomLeft, bounds.Bottom), true, false);
            Corner(new Point(bounds.Left, bounds.Bottom - bottomLeft), bottomLeft);
            g.LineTo(new Point(bounds.Left, bounds.Top + topLeft), true, false);
            Corner(new Point(bounds.Left + topLeft, bounds.Top), topLeft);

            void Corner(Point end, double radius)
            {
                if (radius > 0)
                    g.ArcTo(end, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
        }
        return shape;
    }

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            if (Dispatcher.CheckAccess()) InvalidateVisual();
            else _ = Dispatcher.BeginInvoke(new Action(InvalidateVisual));
        }
    }

    private static Pen RoundPen(Brush brush, double thickness) => new(brush, thickness)
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

    private static Brush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush Gradient(Color top, Color bottom)
    {
        var brush = new LinearGradientBrush(top, bottom, new Point(0, 0), new Point(.6, 1));
        brush.Freeze();
        return brush;
    }
}
