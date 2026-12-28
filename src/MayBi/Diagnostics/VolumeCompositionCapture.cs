using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace MayBi;

internal static class VolumeCompositionCapture
{
    internal static bool IsAbove(IntPtr upper, IntPtr lower) => IsInFrontOf(lower, upper, 3);

    private static bool IsInFrontOf(IntPtr window, IntPtr target, uint direction)
    {
        for (var next = GetWindow(window, direction); next != IntPtr.Zero; next = GetWindow(next, direction))
            if (next == target) return true;
        return false;
    }

    internal static bool Save(IntPtr fixture, IntPtr indicator, string directory, string name)
    {
        var frame = WindowBounds(fixture);
        frame.Inflate(-8, -8);
        var hud = WindowBounds(indicator);
        if (!frame.Contains(hud))
            throw new InvalidOperationException("Volume capture extends outside the synthetic document.");

        VerifySyntheticCoverage(fixture, frame);
        DwmFlush();
        using var bitmap = new Bitmap(frame.Width, frame.Height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
            graphics.CopyFromScreen(frame.Location, Point.Empty, frame.Size, CopyPixelOperation.SourceCopy);
        VerifySyntheticCoverage(fixture, frame);

        // The editor has a solid background in the upper space behind the HUD.
        // A successful screen copy must contain different pixels within the HUD.
        var background = bitmap.GetPixel(hud.Left - frame.Left - 3, hud.Top - frame.Top + hud.Height / 2);
        int changed = 0;
        for (int y = hud.Top - frame.Top; y < hud.Bottom - frame.Top; y += 2)
        for (int x = hud.Left - frame.Left; x < hud.Right - frame.Left; x += 2)
        {
            var pixel = bitmap.GetPixel(x, y);
            if (Math.Abs(pixel.R - background.R) + Math.Abs(pixel.G - background.G) + Math.Abs(pixel.B - background.B) > 26)
                changed++;
        }
        if (changed <= 30 || !IsAbove(indicator, fixture)) return false;
        bitmap.Save(Path.Combine(directory, name.ToLowerInvariant() + ".png"), ImageFormat.Png);
        return true;
    }

    private static Rectangle WindowBounds(IntPtr window)
    {
        if (!Native.IsWindowVisible(window) || !Native.GetWindowRect(window, out var bounds))
            throw new InvalidOperationException("Synthetic capture window is not visible.");
        return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    private static void VerifySyntheticCoverage(IntPtr fixture, Rectangle capture)
    {
        if (Native.GetForegroundWindow() != fixture)
            throw new InvalidOperationException("Synthetic document lost foreground before capture.");
        for (var next = GetWindow(fixture, 3); next != IntPtr.Zero; next = GetWindow(next, 3))
        {
            if (!Native.IsWindowVisible(next) || !Native.GetWindowRect(next, out var bounds)) continue;
            if (!capture.IntersectsWith(Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom))) continue;
            DwmGetWindowAttribute(next, 14, out int cloaked, sizeof(int));
            if (cloaked != 0) continue;
            GetWindowThreadProcessId(next, out uint owner);
            if (owner != (uint)Environment.ProcessId)
                throw new InvalidOperationException("A foreign window overlaps the synthetic document.");
        }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [DllImport("dwmapi.dll")] private static extern int DwmFlush();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out int value, int length);
}
