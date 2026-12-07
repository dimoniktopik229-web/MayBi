using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed class DesktopSceneWallpaper : IVideoWallpaper
{
    private const int FramesPerSecond = 30;
    private readonly DesktopWallpaperLayer layer;
    private readonly HwndSource child;
    private readonly Image image;
    private readonly WriteableBitmap bitmap;
    private readonly CancellationTokenSource lifetime = new();
    private WorkshopSceneFrames? liveRenderer;
    private TaskCompletionSource? resume;
    private bool disposed, faulted;
    private long presentedFrames;
    internal int HelperProcessId => liveRenderer?.ProcessId ?? 0;
    public bool Alive => !disposed && !faulted && layer.Alive && !child.IsDisposed;
    public ImageSource? SharedImage => Alive && presentedFrames != 0 ? bitmap : null;
    public WallpaperVideoSnapshot Snapshot => layer.Snapshot(presentedFrames != 0, resume != null) with
    {
        PositionSeconds = presentedFrames / (double)FramesPerSecond,
        VideoWidth = bitmap.PixelWidth,
        VideoHeight = bitmap.PixelHeight
    };

    internal DesktopSceneWallpaper(string executable, string source, string assets, WallpaperMonitor monitor,
        string placement, Action<Exception> failed)
        : this(executable, source, assets, monitor, placement, failed, IntPtr.Zero) { }

    internal static DesktopSceneWallpaper CreateIsolated(string executable, string source, string assets,
        WallpaperMonitor monitor, IntPtr parent, Action<Exception> failed)
    {
        if (parent == IntPtr.Zero) throw new ArgumentException("An owned isolated window is required.", nameof(parent));
        return new(executable, source, assets, monitor, "Fit", failed, parent);
    }

    private DesktopSceneWallpaper(string executable, string source, string assets, WallpaperMonitor monitor,
        string placement, Action<Exception> failed, IntPtr parent)
    {
        var dimensions = monitor.Bounds;
        double scale = Math.Min(1, Math.Min(960d / dimensions.Width, 540d / dimensions.Height));
        int width = Math.Max(2, (int)(dimensions.Width * scale) / 2 * 2);
        int height = Math.Max(2, (int)(dimensions.Height * scale) / 2 * 2);
        bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        image = new Image { Source = bitmap, IsHitTestVisible = false };
        Configure(placement, 0);
        layer = new DesktopWallpaperLayer(monitor, parent);
        try
        {
            child = new HwndSource(new HwndSourceParameters("MayBi scene")
            {
                ParentWindow = layer.Handle, WindowStyle = 0x50000000, ExtendedWindowStyle = 0x08000020,
                Width = dimensions.Width, Height = dimensions.Height, HwndSourceHook = Message
            });
            child.CompositionTarget.BackgroundColor = Colors.Black;
            child.RootVisual = image;
        }
        catch
        {
            layer.Dispose();
            lifetime.Dispose();
            throw;
        }
        _ = PresentAsync(executable, source, assets, failed);
    }

    // Same as the video and web paths: never take activation or clicks from the desktop underneath.
    private static IntPtr Message(IntPtr hwnd, int message, IntPtr wparam, IntPtr lparam, ref bool handled)
    {
        if (message == 0x21) { handled = true; return new IntPtr(3); } // WM_MOUSEACTIVATE -> MA_NOACTIVATE
        if (message == 0x84) { handled = true; return new IntPtr(-1); } // WM_NCHITTEST -> HTTRANSPARENT
        return IntPtr.Zero;
    }

    private async Task PresentAsync(string executable, string source, string assets, Action<Exception> failed)
    {
        // Defer startup until the controller has published this surface. A fast
        // process creation failure must be reported against the correct monitor.
        await System.Windows.Threading.Dispatcher.Yield();
        try
        {
            if (disposed) return;
            int width = bitmap.PixelWidth, height = bitmap.PixelHeight, stride = width * 4;
            var frame = new byte[stride * height];
            using var renderer = new WorkshopSceneFrames(executable, source, assets, width, height, FramesPerSecond);
            liveRenderer = renderer;
            var rectangle = new Int32Rect(0, 0, width, height);
            while (!disposed)
            {
                bool first = presentedFrames == 0;
                if (!first && resume is { } gate) await gate.Task.WaitAsync(lifetime.Token);
                await renderer.ReadAsync(frame, first ? TimeSpan.FromSeconds(45) : TimeSpan.FromSeconds(10), lifetime.Token);
                if (disposed) return;
                if (!first && resume is { } pendingPause) await pendingPause.Task.WaitAsync(lifetime.Token);
                if (disposed) return;
                bitmap.WritePixels(rectangle, frame, stride, 0);
                presentedFrames++;
                if (first) layer.Show();
            }
        }
        catch (OperationCanceledException) when (disposed) { }
        catch (Exception error)
        {
            if (disposed) return;
            faulted = true;
            layer.Hide();
            failed(error);
        }
        finally { liveRenderer = null; lifetime.Dispose(); }
    }

    public void SetPaused(bool paused)
    {
        if (disposed || faulted) return;
        if (paused) resume ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        else if (resume is { } gate) { resume = null; gate.TrySetResult(); }
    }

    public void Configure(string placement, double volume) =>
        image.Stretch = placement switch { "Fit" => Stretch.Uniform, "Stretch" => Stretch.Fill,
            "Center" => Stretch.None, _ => Stretch.UniformToFill };

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (!faulted) lifetime.Cancel();
        liveRenderer?.Dispose();
        liveRenderer = null;
        child.Dispose();
        layer.Dispose();
    }
}
