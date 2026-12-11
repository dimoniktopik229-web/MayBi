using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayDockGenieAnimationEnabled { get; set; }
    public string MayDockGenieAnimationStyle { get; set; } = "classic";
    public int MayDockGenieAnimationDurationMs { get; set; } = 450;
    public bool MayDockGenieAnimateRestore { get; set; } = true;

    internal void NormalizeDockGenie()
    {
        var options = DockGenieOptions.From(this);
        MayDockGenieAnimationStyle = options.Modern ? "modern" : "classic";
        MayDockGenieAnimationDurationMs = options.DurationMs;
    }
}

internal readonly record struct DockGenieOptions(bool Modern, int DurationMs, bool AnimateRestore)
{
    internal const int MinimumMs = 50, MaximumMs = 2000;

    internal static DockGenieOptions From(Settings settings) =>
        new(settings.MayDockGenieAnimationStyle == "modern",
            Math.Clamp(settings.MayDockGenieAnimationDurationMs, MinimumMs, MaximumMs),
            settings.MayDockGenieAnimateRestore);
}

internal readonly record struct DockGenieAnchor(Rect Icon, Rect Screen, string Monitor, string Edge);

internal readonly record struct DockGenieRestoreRequest(int Sequence, DockWindowIdentity Foreground,
    DockWindowIdentity BeforePress, uint OwnProcess)
{
    internal bool CanAnimate => Foreground.Handle != IntPtr.Zero;

    internal bool Current(int sequence, DockWindowIdentity live) => sequence == Sequence &&
        (live == Foreground || Foreground.Pid == OwnProcess && BeforePress.Handle != IntPtr.Zero && live == BeforePress);
}

internal sealed class DockGenieSnapshotCache
{
    private const int Capacity = 4, LifetimeMs = 120_000;
    private readonly List<(DockWindowIdentity Window, long ProcessCreated, long SavedAt, DockGenieSnapshot Snapshot)> entries = [];

    internal void Store(DockWindow window, DockGenieSnapshot snapshot, long now)
    {
        if (window.ProcessCreated == 0) return;
        Prune(now);
        Forget(window.Handle);
        if (entries.Count == Capacity) entries.RemoveAt(0);
        entries.Add((new DockWindowIdentity(window.Handle, window.Pid), window.ProcessCreated, now, snapshot));
    }

    internal DockGenieSnapshot? Take(DockWindow window, long now)
    {
        Prune(now);
        int index = entries.FindIndex(entry => entry.Window.Matches(window) && entry.ProcessCreated == window.ProcessCreated);
        if (index < 0) return null;
        var snapshot = entries[index].Snapshot;
        entries.RemoveAt(index);
        return snapshot;
    }

    internal void Forget(IntPtr window) => entries.RemoveAll(entry => entry.Window.Handle == window);
    internal void Prune(long now) => entries.RemoveAll(entry => now - entry.SavedAt >= LifetimeMs);
    internal void Clear() => entries.Clear();
}

internal sealed partial class MayDockCoordinator
{
    private DockGenieOverlay? dockGenieOverlay;
    private string? dockGenieMonitor;
    private readonly DockGenieSnapshotCache dockGenieSnapshots = new();

    private bool DockGenieAllowed(DockGenieAnchor anchor) => !disposed && Settings.MayDockGenieAnimationEnabled && Motion.Enabled &&
        !DockPlacement.GameBlocked(visibility.Current, anchor.Monitor);

    private bool DockGenieWindowCurrent(DockWindow window, DockGenieAnchor anchor, int sequence) =>
        sequence == windowActionSequence && DockGenieAllowed(anchor) && DockWindowCatalog.Valid(window) &&
        Native.IsIconic(window.Handle);

    private DockGenieOverlay? ShowDockGenie(DockWindow window, DockGenieSnapshot snapshot, DockGenieAnchor anchor,
        int sequence, DockGenieRestoreRequest? restore = null)
    {
        bool Continue() => DockGenieWindowCurrent(window, anchor, sequence) &&
            (!restore.HasValue || restore.Value.Current(windowActionSequence, DockWindowCatalog.Identity(Native.GetForegroundWindow())));
        if (!Continue() || !DockGenieGeometry.CanAnimate(snapshot.Frame, anchor.Icon, anchor.Screen, captioned: true))
            return null;

        StopDockGenie();
        dockGenieOverlay = DockGenieOverlay.TryShow(snapshot, anchor, DockGenieOptions.From(Settings), restore.HasValue,
            OnDockGenieEnded, Continue);
        if (dockGenieOverlay != null) dockGenieMonitor = anchor.Monitor;
        return dockGenieOverlay;
    }

    private void AnimateMinimizedDockWindow(DockWindow window, DockGenieSnapshot snapshot, DockGenieAnchor anchor, int sequence)
    {
        if (!DockGenieWindowCurrent(window, anchor, sequence)) return;
        if (Settings.MayDockGenieAnimateRestore)
            dockGenieSnapshots.Store(window, snapshot, Environment.TickCount64);
        ShowDockGenie(window, snapshot, anchor, sequence);
    }

    private void StopDockGenie() => dockGenieOverlay?.Dispose();

    private void OnDockGenieEnded(DockGenieOverlay overlay)
    {
        if (!ReferenceEquals(dockGenieOverlay, overlay)) return;
        dockGenieOverlay = null;
        dockGenieMonitor = null;
    }

    private async void MinimizeWithDockGenie(DockWindow window, DockGenieAnchor anchor, int sequence)
    {
        try
        {
            dockGenieSnapshots.Forget(window.Handle);
            var captured = await DockGenieSnapshot.TryCaptureAsync(window, anchor);
            if (disposed || sequence != windowActionSequence || !DockWindowCatalog.Minimize(window) || captured == null)
                return;

            foreach (int delay in new[] { 0, 35, 65, 100, 150 })
            {
                if (delay != 0) await Task.Delay(delay);
                if (sequence != windowActionSequence || !DockGenieAllowed(anchor) || !DockWindowCatalog.Valid(window)) return;
                if (!Native.IsIconic(window.Handle)) continue;
                AnimateMinimizedDockWindow(window, captured, anchor, sequence);
                return;
            }
        }
        catch (Exception ex) { if (!disposed) app.Store.Log(ex); }
        finally { if (!disposed) RefreshAfterAction(); }
    }
}

internal sealed record DockGenieSnapshot(BitmapSource Image, Rect Frame)
{
    private const int ExtendedFrameBounds = 9;
    private const int Cloaked = 14;
    private const int WindowStyle = -16, CaptionStyle = 0x00C00000;
    private const int MaxPixels = 16_000_000;
    private const int MaxCaptureWaitMs = 80;
    private static int captureInProgress;

    internal static bool IsCurrent(DockWindow window) =>
        DockWindowCatalog.Valid(window) && window.ProcessCreated != 0 &&
        DockProcessTermination.Capture(window.Pid) == window.ProcessCreated &&
        !(GetWindowDisplayAffinity(window.Handle, out uint affinity) && affinity != 0) &&
        !(DwmGetCloaked(window.Handle, Cloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0);

    internal static async Task<DockGenieSnapshot?> TryCaptureAsync(DockWindow window, DockGenieAnchor anchor)
    {
        // PrintWindow can block in another application. Never wait for it on
        // the dispatcher or queue another native capture behind a hung window.
        if (!TryFrame(window, anchor, out _, out _) || Interlocked.CompareExchange(ref captureInProgress, 1, 0) != 0)
            return null;

        var capture = Task.Run(() =>
        {
            try { return Capture(window, anchor); }
            catch (Exception) { return null; }
            finally { Interlocked.Exchange(ref captureInProgress, 0); }
        });
        return await Task.WhenAny(capture, Task.Delay(MaxCaptureWaitMs)) == capture ? await capture : null;
    }

    private static DockGenieSnapshot? Capture(DockWindow window, DockGenieAnchor anchor)
    {
        if (!TryFrame(window, anchor, out var bounds, out var frame)) return null;
        var image = ScreenshotImage.CaptureWindow(window.Handle);
        if (!TryFrame(window, anchor, out var finalBounds, out var finalFrame) || finalBounds != bounds || finalFrame != frame ||
            image.PixelWidth != (int)bounds.Width || image.PixelHeight != (int)bounds.Height)
            return null;

        var crop = new Int32Rect((int)(frame.X - bounds.X), (int)(frame.Y - bounds.Y), (int)frame.Width, (int)frame.Height);
        if (crop.X != 0 || crop.Y != 0 || crop.Width != image.PixelWidth || crop.Height != image.PixelHeight)
            image = new CroppedBitmap(image, crop);
        if (!HasImageContent(image)) return null;

        double scale = Math.Min(1, 1440d / Math.Max(image.PixelWidth, image.PixelHeight));
        if (scale < 1) image = new TransformedBitmap(image, new ScaleTransform(scale, scale));
        var pixels = new FormatConvertedBitmap(image, PixelFormats.Pbgra32, null, 0);
        int stride = pixels.PixelWidth * 4;
        var buffer = new byte[stride * pixels.PixelHeight];
        pixels.CopyPixels(buffer, stride, 0);
        // Own only the small image. CroppedBitmap can retain the uncropped source.
        var copy = BitmapSource.Create(pixels.PixelWidth, pixels.PixelHeight, 96, 96,
            PixelFormats.Pbgra32, null, buffer, stride);
        copy.Freeze();
        return new DockGenieSnapshot(copy, frame);
    }

    private static bool TryFrame(DockWindow window, DockGenieAnchor anchor, out Rect bounds, out Rect frame)
    {
        bounds = frame = Rect.Empty;
        if (!IsCurrent(window) || Native.IsIconic(window.Handle) ||
            !Native.GetWindowRect(window.Handle, out var raw) || raw.Right <= raw.Left || raw.Bottom <= raw.Top)
            return false;

        bounds = Pixels(raw);
        if (bounds.Width * bounds.Height > MaxPixels) return false;
        frame = DwmGetFrame(window.Handle, ExtendedFrameBounds, out var paint, Marshal.SizeOf<Native.Rect>()) == 0 &&
                paint.Right > paint.Left && paint.Bottom > paint.Top ? Rect.Intersect(bounds, Pixels(paint)) : bounds;
        bool captioned = (Native.GetWindowLong(window.Handle, WindowStyle) & CaptionStyle) != 0;
        return DockGenieGeometry.CanAnimate(frame, anchor.Icon, anchor.Screen, captioned);
    }

    private static Rect Pixels(Native.Rect rect) => new(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);

    private static bool HasImageContent(BitmapSource image)
    {
        // Capture can succeed while returning a black placeholder for a
        // compositor surface. Suppress the overlay instead of flashing it.
        const int samples = 12;
        var sample = new TransformedBitmap(image, new ScaleTransform((double)samples / image.PixelWidth, (double)samples / image.PixelHeight));
        var converted = new FormatConvertedBitmap(sample, PixelFormats.Bgr24, null, 0);
        int stride = converted.PixelWidth * 3;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        foreach (byte component in pixels) if (component > 12) return true;
        return false;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowDisplayAffinity(IntPtr window, out uint affinity);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int DwmGetFrame(IntPtr window, int attribute, out Native.Rect frame, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] private static extern int DwmGetCloaked(IntPtr window, int attribute, out int cloaked, int size);
}

internal sealed class DockGenieFrameClock
{
    private TimeSpan? started, previous;

    internal void Reset() => started = previous = null;

    internal bool TryElapsed(TimeSpan stamp, out double elapsed)
    {
        elapsed = 0;
        if (previous.HasValue && stamp <= previous.Value) return false;
        started ??= stamp;
        previous = stamp;
        elapsed = (stamp - started.Value).TotalMilliseconds;
        return true;
    }
}

internal sealed class DockGenieOverlay : IDisposable
{
    private const int PopupStyle = unchecked((int)0x80000000);
    private const int ExtendedStyle = 0x080000A8; // NOACTIVATE, TOOLWINDOW, TRANSPARENT, TOPMOST
    private const uint ShowWithoutActivation = 0x0050;
    private static readonly IntPtr Topmost = new(-1);
    private readonly HwndSource source;
    private readonly DispatcherTimer watchdog;
    private readonly DockGenieFrameClock clock = new();
    private readonly TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly DrawingVisual visual = new();
    private readonly DockGenieRenderer renderer;
    private readonly Rect window, target;
    private readonly int durationMs;
    private readonly bool restoring;
    private readonly Action<DockGenieOverlay> ended;
    private readonly Func<bool> keepVisible;
    private bool disposed, finalFrame;
    internal Task Finished => finished.Task;

    private DockGenieOverlay(HwndSource source, DockGenieSnapshot snapshot, DockGenieAnchor anchor, Rect viewport,
        DockGenieOptions options, bool restoring, Action<DockGenieOverlay> ended, Func<bool> keepVisible)
    {
        this.source = source;
        this.restoring = restoring;
        this.ended = ended;
        this.keepVisible = keepVisible;
        durationMs = options.DurationMs;
        renderer = new DockGenieRenderer(snapshot.Image, anchor.Edge, options.Modern);
        var transform = source.CompositionTarget!.TransformFromDevice;
        window = Local(snapshot.Frame, viewport, transform);
        target = Local(DockGenieGeometry.Target(anchor.Icon), viewport, transform);
        source.RootVisual = visual;
        watchdog = new DispatcherTimer(DispatcherPriority.Background, source.Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(durationMs + 250)
        };
        watchdog.Tick += WatchdogExpired;
        Paint(restoring ? 1 : 0);
    }

    internal static DockGenieOverlay? TryShow(DockGenieSnapshot snapshot, DockGenieAnchor anchor,
        DockGenieOptions options, bool restoring, Action<DockGenieOverlay> ended, Func<bool> keepVisible)
    {
        var viewport = Rect.Union(snapshot.Frame, anchor.Icon);
        viewport.Intersect(anchor.Screen);
        if (viewport.IsEmpty) return null;
        int left = (int)Math.Floor(viewport.Left), top = (int)Math.Floor(viewport.Top);
        int width = (int)Math.Ceiling(viewport.Right) - left, height = (int)Math.Ceiling(viewport.Bottom) - top;
        if (width <= 0 || height <= 0) return null;
        var parameters = new HwndSourceParameters("MayDock window animation", width, height)
        {
            PositionX = left, PositionY = top, WindowStyle = PopupStyle,
            ExtendedWindowStyle = ExtendedStyle, UsesPerPixelOpacity = true
        };
        HwndSource? source = null;
        DockGenieOverlay? overlay = null;
        try
        {
            source = new HwndSource(parameters);
            overlay = new DockGenieOverlay(source, snapshot, anchor, new Rect(left, top, width, height),
                options, restoring, ended, keepVisible);
            if (Native.SetWindowPos(source.Handle, Topmost, left, top, width, height, ShowWithoutActivation))
            {
                CompositionTarget.Rendering += overlay.OnFrame;
                overlay.watchdog.Start();
                return overlay;
            }
        }
        catch (Exception) { }
        if (overlay != null) overlay.Dispose();
        else source?.Dispose();
        return null;
    }

    private static Rect Local(Rect pixels, Rect viewport, Matrix fromDevice) => new(
        fromDevice.Transform(new Point(pixels.Left - viewport.Left, pixels.Top - viewport.Top)),
        fromDevice.Transform(new Point(pixels.Right - viewport.Left, pixels.Bottom - viewport.Top)));

    private void OnFrame(object? sender, EventArgs args)
    {
        if (!Motion.Enabled || !keepVisible())
        {
            Dispose();
            return;
        }

        if (args is not RenderingEventArgs frame || !clock.TryElapsed(frame.RenderingTime, out double elapsed))
            return;
        if (finalFrame)
        {
            Dispose();
            return;
        }

        double progress = Math.Clamp(elapsed / durationMs, 0, 1);
        Paint(restoring ? 1 - progress : progress);
        finalFrame = progress == 1;
    }

    private void WatchdogExpired(object? sender, EventArgs args) => Dispose();

    private void Paint(double progress)
    {
        using var context = visual.RenderOpen();
        double opacity = 1 - DockGenieGeometry.Ease(Math.Clamp((progress - .9) / .1, 0, 1));
        renderer.Draw(context, window, target, progress, opacity);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        CompositionTarget.Rendering -= OnFrame;
        watchdog.Stop();
        watchdog.Tick -= WatchdogExpired;
        try { source.Dispose(); }
        finally
        {
            ended(this);
            finished.TrySetResult();
        }
    }
}
