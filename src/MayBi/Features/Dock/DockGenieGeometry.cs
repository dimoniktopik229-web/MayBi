using System;
using System.Windows;

namespace MayBi;

internal static class DockGenieGeometry
{
    internal static bool CanAnimate(Rect source, Rect icon, Rect monitor, bool captioned = false)
    {
        if (source.IsEmpty || icon.IsEmpty || monitor.IsEmpty || source.Width < 96 || source.Height < 64 || icon.Width < 1 || icon.Height < 1)
            return false;

        var tolerance = monitor;
        tolerance.Inflate(2, 2);
        if (!tolerance.Contains(source) || !monitor.Contains(new Point(icon.X + icon.Width / 2, icon.Y + icon.Height / 2)))
            return false;

        var interior = monitor;
        interior.Inflate(-2, -2);
        return captioned || !source.Contains(interior);
    }

    internal static Rect Target(Rect icon)
    {
        double size = Math.Clamp(Math.Min(icon.Width, icon.Height) * .36, 4, 22);
        return new Rect(icon.X + (icon.Width - size) / 2, icon.Y + (icon.Height - size) / 2, size, size);
    }

    internal static bool Vertical(string edge) => edge is "Top" or "Bottom";
    internal static bool ReverseSlices(string edge) => edge is "Top" or "Left";

    internal static (Point Start, Point End) Slice(Rect source, Rect target, string edge, double progress,
        double fraction, bool modern = false)
    {
        double travel = Ease(progress);
        // The edge nearest the Dock pinches first while the far edge remains wide.
        // Depth uses one interpolation for every slice, keeping the image from folding.
        double pinch = Ease(Math.Clamp(travel + (fraction - .5) * 2.15 * travel * (1 - travel), 0, 1));
        if (modern && travel > 0 && travel < 1 && ModernSlice(source, target, edge, travel, fraction) is { } lamp)
            return lamp;
        if (Vertical(edge))
        {
            double t = ReverseSlices(edge) ? 1 - fraction : fraction;
            double y = Mix(source.Y + source.Height * t, target.Y + target.Height * t, travel);
            return (new Point(Mix(source.Left, target.Left, pinch), y),
                new Point(Mix(source.Right, target.Right, pinch), y));
        }

        double column = ReverseSlices(edge) ? 1 - fraction : fraction;
        double x = Mix(source.X + source.Width * column, target.X + target.Width * column, travel);
        return (new Point(x, Mix(source.Top, target.Top, pinch)),
            new Point(x, Mix(source.Bottom, target.Bottom, pinch)));
    }

    // CalculateLampVertexMacOS from MacOS Minimize Animation 3.2.2 (MIT).
    // Project the WPF strips into an axis that always points toward the Dock.
    private static (Point Start, Point End)? ModernSlice(Rect source, Rect target, string edge, double progress, double depth)
    {
        bool vertical = Vertical(edge);
        double direction = ReverseSlices(edge) ? -1 : 1;
        double sourceCross = vertical ? source.Left : source.Top;
        double targetCross = vertical ? target.Left : target.Top;
        double sourceWidth = vertical ? source.Width : source.Height;
        double targetWidth = vertical ? target.Width : target.Height;
        double sourceDepth = direction * (vertical ? direction > 0 ? source.Top : source.Bottom
                                                   : direction > 0 ? source.Left : source.Right);
        double targetDepth = direction * (vertical ? direction > 0 ? target.Top : target.Bottom
                                                   : direction > 0 ? target.Left : target.Right);
        if (targetDepth <= sourceDepth + 1) return null;
        double targetSize = vertical ? target.Height : target.Width;
        const double phase = .3;
        double k = Math.Min(progress / phase, 1);
        double j = Math.Max((progress - phase) / (1 - phase), 0);
        double sourceSize = vertical ? source.Height : source.Width;
        double expand = targetDepth - sourceDepth - sourceSize;
        double full = targetDepth - sourceDepth - expand * (1 - k);
        double height = full * (1 - j);
        double y = depth * height;
        double crossShift = (targetCross - sourceCross) * (y / (full + .1) * k + j);
        double baseWidth = targetWidth + (sourceWidth - targetWidth) * ((1 - j) * (1 - depth) + (1 - k) * depth);
        double wave = Math.Sin((height - y) / full * Math.Tau + Math.PI) * k / 7;
        double primary = direction * (targetDepth + y - height - expand * (1 - k) + j * depth * targetSize);
        double first = sourceCross + crossShift + wave * (sourceCross - targetCross);
        double last = sourceCross + crossShift + baseWidth + wave * (sourceCross + sourceWidth - targetCross - targetWidth);
        return vertical ? (new Point(first, primary), new Point(last, primary))
                        : (new Point(primary, first), new Point(primary, last));
    }

    internal static double Ease(double progress) => progress * progress * (3 - 2 * progress);

    private static double Mix(double start, double end, double progress) => start * (1 - progress) + end * progress;
}
