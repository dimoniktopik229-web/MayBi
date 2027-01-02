using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Drawing = System.Drawing;

namespace MayBi;

// The soft shade behind the question of the quick setup. It lies over the windows and the desk but under the panels of MayBi,
// so it is a window of its own. It belongs to the thread that made it and stays smooth while MayBi itself is busy.
internal sealed class SetupShade : IDisposable
{
    private readonly IntPtr window;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double value, speed, last;
    private byte shown;
    private IntPtr front;
    private bool visible;

    internal SetupShade(Drawing.Rectangle at)
    {
        // Layered, not in the list of windows, lets the mouse through, never the active one.
        window = CreateWindowEx(0x80000 | 0x80 | 0x20 | 0x8000000, "Static", null, 0x80000000, at.X, at.Y, at.Width, at.Height, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero) return;
        // The glass of the page looks at the screen without the shade, as in the approved page.
        SetWindowDisplayAffinity(window, 0x11);
        using var picture = new Drawing.Bitmap(at.Width, at.Height, Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using (var graphics = Drawing.Graphics.FromImage(picture))
        {
            // The same steps as in the approved page.
            using var brush = new Drawing.Drawing2D.LinearGradientBrush(new Drawing.Rectangle(0, 0, at.Width, at.Height), Drawing.Color.Black, Drawing.Color.Transparent, 90f)
            {
                InterpolationColors = new Drawing.Drawing2D.ColorBlend
                {
                    Positions = [0, .09f, .27f, .45f, .63f, .81f, .9f, 1],
                    Colors = Array.ConvertAll([0x42, 0x40, 0x34, 0x21, 0xe, 3, 0, 0], alpha => Drawing.Color.FromArgb(alpha, 0, 0, 0))
                }
            };
            graphics.CompositingMode = Drawing.Drawing2D.CompositingMode.SourceCopy; graphics.FillRectangle(brush, 0, 0, at.Width, at.Height);
        }
        IntPtr screen = GetDC(IntPtr.Zero), memory = CreateCompatibleDC(screen), bitmap = picture.GetHbitmap(Drawing.Color.FromArgb(0)), old = SelectObject(memory, bitmap);
        var place = new Native.Point { X = at.X, Y = at.Y }; var size = new Native.Point { X = at.Width, Y = at.Height }; var from = new Native.Point(); uint blend = 0x01000000;
        UpdateLayeredWindow(window, screen, ref place, ref size, memory, ref from, 0, ref blend, 2);
        SelectObject(memory, old); DeleteObject(bitmap); DeleteDC(memory); ReleaseDC(IntPtr.Zero, screen);
    }

    // One step of the same spring as on the page.
    internal void Step(bool wanted)
    {
        if (window == IntPtr.Zero) return;
        while (PeekMessage(out var message, IntPtr.Zero, 0, 0, 1)) DispatchMessage(ref message);
        double now = clock.Elapsed.TotalSeconds, step = Math.Min(.05, now - last); last = now;
        const double tension = 4;
        speed += (tension * tension * ((wanted ? 1 : 0) - value) - 2 * tension * speed) * step; value = Math.Clamp(value + speed * step, 0, 1);
        byte alpha = (byte)Math.Round(value * 255);
        if (alpha != shown)
        {
            shown = alpha; uint blend = 0x01000000u | (uint)alpha << 16;
            UpdateLayeredWindowBlend(window, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, 2);
        }
        if (alpha == 0) { if (visible) { visible = false; ShowWindow(window, 0); } return; }
        // Another window came to the front: the shade goes over it again, right under the topmost ones.
        IntPtr active = Native.GetForegroundWindow();
        if (visible && active == front) return;
        front = active; visible = true;
        IntPtr above = IntPtr.Zero;
        for (IntPtr next = GetTopWindow(IntPtr.Zero); next != IntPtr.Zero && (Native.GetWindowLong(next, -20) & 8) != 0; next = GetWindow(next, 2)) above = next;
        Native.SetWindowPos(window, above, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x40);
    }

    public void Dispose() { if (window != IntPtr.Zero) DestroyWindow(window); }

    [StructLayout(LayoutKind.Sequential)] private struct Message { public IntPtr Window; public uint Kind; public IntPtr First, Second; public uint Time; public int X, Y, Extra; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "CreateWindowExW")] private static extern IntPtr CreateWindowEx(uint extended, string kind, string? name, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr data);
    [DllImport("user32.dll")] private static extern bool SetWindowDisplayAffinity(IntPtr window, uint affinity);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint relation);
    [DllImport("user32.dll", EntryPoint = "PeekMessageW")] private static extern bool PeekMessage(out Message message, IntPtr window, uint first, uint last, uint remove);
    [DllImport("user32.dll", EntryPoint = "DispatchMessageW")] private static extern IntPtr DispatchMessage(ref Message message);
    [DllImport("user32.dll")] private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Native.Point at, ref Native.Point size, IntPtr source, ref Native.Point from, uint key, ref uint blend, uint flags);
    [DllImport("user32.dll", EntryPoint = "UpdateLayeredWindow")] private static extern bool UpdateLayeredWindowBlend(IntPtr window, IntPtr screen, IntPtr at, IntPtr size, IntPtr source, IntPtr from, uint key, ref uint blend, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr item);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
}
