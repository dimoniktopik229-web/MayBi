using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MayBi;

internal static class VolumeIndicatorPlacement
{
    internal static Rect Place(Rect island, Rect display, Size size, string edge, double scale)
    {
        double width = Math.Min(display.Width, Math.Ceiling(size.Width * scale));
        double height = Math.Min(display.Height, Math.Ceiling(size.Height * scale));
        double seam = Math.Max(1, Math.Round(2 * scale));
        double left = island.Left + (island.Width - width) / 2;
        double top = island.Bottom - seam;
        if (edge == "Bottom")
            top = island.Top - height + seam;
        else if (edge is "Left" or "Right")
        {
            left = edge == "Left" ? island.Right - seam : island.Left - width + seam;
            top = island.Top + (island.Height - height) / 2;
        }
        return new Rect(Math.Round(Math.Clamp(left, display.Left, display.Right - width)),
            Math.Round(Math.Clamp(top, display.Top, display.Bottom - height)), width, height);
    }
}

internal sealed class VolumeIndicatorDisplays : IDisposable
{
    private readonly Dictionary<string, VolumeIndicatorWindow> windows = new(StringComparer.Ordinal);
    private readonly DispatcherTimer dismiss = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool disposed;
    internal int VisibleCount => windows.Values.Count(window => window.IsVisible);
    internal string Label { get; private set; } = "";
    internal string Style { get; private set; } = "Seam";
    internal IReadOnlyCollection<VolumeIndicatorWindow> Windows => windows.Values;

    internal VolumeIndicatorDisplays() => dismiss.Tick += (_, _) => Hide();

    internal void Show(Settings settings, double volume, bool muted, Rect? actualAnchor, VolumeIndicatorPalette palette, bool islandShows = false)
    {
        if (disposed) return;
        Style = VolumeIndicatorVisual.NormalizeStyle(settings.VolumeIndicatorStyle);
        Label = Localization.Format("{0:0}%", (muted ? 0 : Math.Clamp(volume, 0, 1)) * 100);
        var screens = Forms.Screen.AllScreens;
        string? actualDisplay = actualAnchor is Rect anchor
            ? Forms.Screen.FromPoint(new System.Drawing.Point((int)(anchor.Left + anchor.Width / 2),
                (int)(anchor.Top + anchor.Height / 2))).DeviceName
            : null;
        foreach (var name in windows.Keys.Except(screens.Select(screen => screen.DeviceName)).ToArray())
        {
            windows[name].Close();
            windows.Remove(name);
        }

        Size size = VolumeIndicatorVisual.SizeFor(Style);
        foreach (var screen in screens)
        {
            // The island on this display already shows the level itself.
            if (islandShows && screen.DeviceName == actualDisplay)
            {
                if (windows.TryGetValue(screen.DeviceName, out var covered)) covered.Hide();
                continue;
            }
            var bounds = settings.DockEdge == "Top" ? screen.Bounds : screen.WorkingArea;
            var display = new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height);
            double scale = Native.Scale(screen);
            var island = screen.DeviceName == actualDisplay && actualAnchor.HasValue
                ? actualAnchor.Value : ClosedIsland(settings, bounds, scale);
            Rect target = VolumeIndicatorPlacement.Place(island, display, size, settings.DockEdge, scale);
            if (!windows.TryGetValue(screen.DeviceName, out var window))
                windows.Add(screen.DeviceName, window = new VolumeIndicatorWindow());
            window.SetPalette(palette);
            window.Present(Style, volume, muted, target, settings.DockEdge, !settings.ReduceMotion);
        }
        dismiss.Stop();
        dismiss.Start();
    }

    private static Rect ClosedIsland(Settings settings, System.Drawing.Rectangle display, double scale)
    {
        int width = (int)Math.Ceiling(settings.Width * scale);
        int height = (int)Math.Ceiling(settings.Height * scale);
        var point = MonitorFollowPolicy.Place(settings, display, scale, width, height, false);
        return new Rect(point.X, point.Y, width, height);
    }

    internal void Hide()
    {
        dismiss.Stop();
        foreach (var window in windows.Values)
            window.Hide();
    }

    internal void SetPalette(VolumeIndicatorPalette palette)
    {
        foreach (var window in windows.Values)
            if (window.IsVisible) window.SetPalette(palette);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        dismiss.Stop();
        foreach (var window in windows.Values)
            window.Close();
        windows.Clear();
    }
}

internal sealed class VolumeIndicatorWindow : StableWindow
{
    private const int ExtendedStyles = -20;
    private const int ToolWindow = 0x80, NoActivate = 0x08000000, InputTransparent = 0x20;
    private const uint PositionWithoutActivation = 0x0010 | 0x0200;
    private readonly VolumeIndicatorVisual indicator = new("Seam", 0, false);
    private readonly TranslateTransform reveal = new();
    private HwndSource? source;
    private IntPtr handle;
    internal IntPtr Handle => handle;
    internal VolumeIndicatorPalette? Palette => indicator.Palette;
    internal void SetPalette(VolumeIndicatorPalette palette) => indicator.SetPalette(palette);

    internal VolumeIndicatorWindow()
    {
        Title = Localization.Text("Volume indicator");
        ShowActivated = false;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Focusable = false;
        indicator.RenderTransform = reveal;
        Content = indicator;
        SourceInitialized += (_, _) =>
        {
            handle = new WindowInteropHelper(this).Handle;
            Native.SetWindowLong(handle, ExtendedStyles,
                Native.GetWindowLong(handle, ExtendedStyles) | ToolWindow | NoActivate | InputTransparent);
            source = HwndSource.FromHwnd(handle);
            source?.AddHook(HandleMessage);
        };
    }

    protected override void OnClosed(EventArgs e)
    {
        if (source is { IsDisposed: false }) source.RemoveHook(HandleMessage);
        source = null;
        handle = IntPtr.Zero;
        base.OnClosed(e);
    }

    internal void Present(string style, double level, bool muted, Rect target, string edge, bool animate)
    {
        bool opening = !IsVisible;
        indicator.Update(style, level, muted, edge);
        if (Width != indicator.Width) Width = indicator.Width;
        if (Height != indicator.Height) Height = indicator.Height;
        if (opening)
        {
            new WindowInteropHelper(this).EnsureHandle();
            Place(target);
            if (animate && Motion.Enabled)
                RevealFrom(edge);
            Show();
        }
        Place(target);
    }

    private void Place(Rect target) =>
        Native.SetWindowPos(handle, new IntPtr(-1), (int)target.Left, (int)target.Top,
            (int)target.Width, (int)target.Height, PositionWithoutActivation);

    private void RevealFrom(string edge)
    {
        bool vertical = edge is "Top" or "Bottom";
        double start = edge is "Top" or "Left" ? -8 : 8;
        var easing = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        var duration = TimeSpan.FromMilliseconds(165);
        reveal.BeginAnimation(vertical ? TranslateTransform.YProperty : TranslateTransform.XProperty,
            new DoubleAnimation(start, 0, duration) { EasingFunction = easing, FillBehavior = FillBehavior.Stop });
        indicator.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, duration) { EasingFunction = easing, FillBehavior = FillBehavior.Stop });
    }

    private static IntPtr HandleMessage(IntPtr hwnd, int message, IntPtr wp, IntPtr lp, ref bool handled)
    {
        const int MouseActivate = 0x0021, HitTest = 0x0084;
        handled = message is MouseActivate or HitTest;
        return message switch
        {
            MouseActivate => new IntPtr(3), // MA_NOACTIVATE
            HitTest => new IntPtr(-1), // HTTRANSPARENT
            _ => IntPtr.Zero
        };
    }
}
