using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

internal sealed class DesktopSceneWallpaper : ISceneWallpaperSurface
{
    private readonly int framesPerSecond;
    private readonly IReadOnlyDictionary<string,JsonElement>? properties;
    private readonly Border root = new() { Background=Brushes.Black,IsHitTestVisible=false,ClipToBounds=true };
    private readonly DesktopWallpaperLayer layer;
    private readonly HwndSource child;
    private readonly Image image;
    private readonly WriteableBitmap bitmap;
    private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Action<Exception> failed;
    private readonly object frameSync = new();
    private readonly Int32Rect frameRectangle;
    private readonly int stride;
    private readonly SceneInput input;
    private volatile Stretch stretch;
    private WorkshopSceneFrames? liveRenderer;
    private TaskCompletionSource? resume;
    private byte[] queuedFrame = [], displayFrame = [];
    private bool presentationScheduled, disposed, faulted;
    private long queuedFrameNumber, displayedFrameNumber;
    // Optional second consumer of each finished frame (BGRA, top-down): MayBi's lock screen mod.
    internal Action<byte[], int, int>? FrameTap { get; set; }
    internal int HelperProcessId => liveRenderer?.ProcessId ?? 0;
    internal (int Width,int Height) PaintSize => DesktopWallpaperLayer.ClientSize(child.Handle);
    public bool Alive => !disposed && !faulted && layer.Alive && !child.IsDisposed;
    public Exception? Failure {get;private set;}
    public bool IsOpened => displayedFrameNumber != 0;
    public ImageSource? SharedImage => Alive && displayedFrameNumber != 0 ? bitmap : null;
    public WallpaperVideoSnapshot Snapshot => layer.Snapshot(displayedFrameNumber != 0, resume != null) with
    {
        PositionSeconds = displayedFrameNumber / (double)framesPerSecond,
        VideoWidth = bitmap.PixelWidth,
        VideoHeight = bitmap.PixelHeight
    };

    internal DesktopSceneWallpaper(string executable, string source, string assets, WallpaperMonitor monitor,
        string placement, Action<Exception> failed, WallpaperRenderOptions? options=null, IReadOnlyDictionary<string,JsonElement>? properties=null)
        : this(executable, source, assets, monitor, placement, failed, IntPtr.Zero, options, properties) { }

    internal static DesktopSceneWallpaper CreateIsolated(string executable, string source, string assets,
        WallpaperMonitor monitor, IntPtr parent, Action<Exception> failed, WallpaperRenderOptions? options=null,
        IReadOnlyDictionary<string,JsonElement>? properties=null,string placement="Fit")
    {
        if (parent == IntPtr.Zero) throw new ArgumentException("An owned isolated window is required.", nameof(parent));
        return new(executable, source, assets, monitor, placement, failed, parent, options, properties);
    }

    private DesktopSceneWallpaper(string executable, string source, string assets, WallpaperMonitor monitor,
        string placement, Action<Exception> failed, IntPtr parent, WallpaperRenderOptions? options=null, IReadOnlyDictionary<string,JsonElement>? properties=null)
    {
        var dimensions = monitor.Bounds;
        options ??= WallpaperRenderOptions.Create("Balanced",30,dimensions.Width,dimensions.Height,"Display");
        int width=options.Width,height=options.Height;
        if(!WallpaperRenderOptions.IsSupportedFrame(width,height))
            throw new ArgumentOutOfRangeException(nameof(options));
        framesPerSecond=options.Fps;
        this.properties=properties?.ToDictionary(pair=>pair.Key,pair=>pair.Value.Clone());
        this.failed = failed;
        frameRectangle = new Int32Rect(0, 0, width, height);
        stride = width * 4;
        bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        image = new Image { Source = bitmap, IsHitTestVisible = false, SnapsToDevicePixels=true };
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
        Configure(placement, 0);
        root.Child=image;
        layer = new DesktopWallpaperLayer(monitor, parent);
        try
        {
            child = new HwndSource(new HwndSourceParameters("MayBi scene")
            {
                ParentWindow = layer.Handle, WindowStyle = 0x50000000, ExtendedWindowStyle = 0x08000020,
                Width = dimensions.Width, Height = dimensions.Height
            });
            child.CompositionTarget.BackgroundColor = Colors.Black;
            child.RootVisual = root;
            double scale = child.CompositionTarget.TransformToDevice.M11;
            input = new(() => ScenePointer.Read(monitor.Bounds, stretch, new(width, height), scale), ScenePointer.OnEmptyDesktop, SceneSound.Listen);
        }
        catch
        {
            layer.Dispose();
            lifetime.Dispose();
            throw;
        }
        _ = PresentAsync(executable, source, assets);
    }

    private async Task PresentAsync(string executable, string source, string assets)
    {
        // Defer startup until the controller has published this surface. A fast
        // process creation failure must be reported against the correct monitor.
        await Dispatcher.Yield();
        try
        {
            if (disposed) return;
            using var renderer = new WorkshopSceneFrames(executable, source, assets,
                frameRectangle.Width, frameRectangle.Height, framesPerSecond, properties, liveProperties: true);
            liveRenderer = renderer;
            var cancellation = lifetime.Token;
            await Task.Run(async () =>
            {
                try { await ReadFramesAsync(renderer, cancellation).ConfigureAwait(false); }
                finally { input.Dispose(); }
            }, cancellation);
        }
        catch (OperationCanceledException) when (disposed || faulted) { }
        catch (Exception error) { ReportFailure(error); }
        finally { liveRenderer = null; lifetime.Dispose(); }
    }

    private async Task ReadFramesAsync(WorkshopSceneFrames renderer, CancellationToken cancellation)
    {
        int frameSize = stride * frameRectangle.Height;
        var incoming = GC.AllocateUninitializedArray<byte>(frameSize);
        queuedFrame = GC.AllocateUninitializedArray<byte>(frameSize);
        displayFrame = GC.AllocateUninitializedArray<byte>(frameSize);
        for (long number = 1; ; number++)
        {
            var timeout = TimeSpan.FromSeconds(number == 1 ? 45 : 10);
            if (number != 1)
            {
                Task? resumeTask;
                lock (frameSync) resumeTask = resume?.Task;
                if (resumeTask != null)
                {
                    input.Hold();
                    await resumeTask.WaitAsync(cancellation).ConfigureAwait(false);
                }
                input.Pump(renderer.Live);
            }
            await renderer.ReadAsync(incoming, timeout, cancellation).ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            FrameTap?.Invoke(incoming, frameRectangle.Width, frameRectangle.Height);
            lock (frameSync)
            {
                // If WPF is busy, replace the queued frame so it can resume
                // from the latest complete frame as soon as it is available.
                (incoming, queuedFrame) = (queuedFrame, incoming);
                queuedFrameNumber = number;
                if (presentationScheduled) continue;
                presentationScheduled = true;
            }
            _ = dispatcher.InvokeAsync(PresentLatestFrame, DispatcherPriority.Background, cancellation);
        }
    }

    private void PresentLatestFrame()
    {
        if (disposed || faulted) return;
        bool first = displayedFrameNumber == 0;
        bool locked = false;
        try
        {
            // WritePixels normally waits for the render thread. After the first frame, a busy
            // buffer is retried a few milliseconds later with whatever frame is newest then,
            // instead of dropping this frame and waiting for the next one (visible judder at
            // 15-30 FPS). The frame is only taken from the queue once the buffer is ours.
            if (!first)
            {
                if (!bitmap.TryLock(new Duration(TimeSpan.Zero))) { _ = RetryPresentationAsync(); return; }
                locked = true;
            }
            long frameNumber;
            lock (frameSync)
            {
                presentationScheduled = false;
                if (!first && resume != null) return;
                (queuedFrame, displayFrame) = (displayFrame, queuedFrame);
                frameNumber = queuedFrameNumber;
            }
            bitmap.WritePixels(frameRectangle, displayFrame, stride, 0);
            displayedFrameNumber = frameNumber;
            if (first) layer.Show();
        }
        catch (Exception error) { ReportFailure(error); }
        finally { if (locked) bitmap.Unlock(); }
    }

    private async Task RetryPresentationAsync()
    {
        try { await Task.Delay(4, lifetime.Token).ConfigureAwait(true); }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException) { return; }
        if (disposed || faulted) return;
        _ = dispatcher.InvokeAsync(PresentLatestFrame, DispatcherPriority.Background);
    }

    private void ReportFailure(Exception error)
    {
        if (disposed || faulted) return;
        Failure = error;
        faulted = true;
        lifetime.Cancel();
        layer.Hide();
        failed(error);
    }

    public bool TryUpdateProperties(IReadOnlyDictionary<string,JsonElement> changed, Action reload) =>
        !disposed && !faulted && displayedFrameNumber != 0 && liveRenderer is { } renderer &&
        renderer.TryUpdateProperties(changed, () => dispatcher.BeginInvoke(() => { if (!disposed && !faulted) reload(); }));

    public void React(SceneReactions reactions) => input.React(reactions);
    public void SetSong(SceneSong? song) => input.SetSong(song);

    public void SetPaused(bool paused)
    {
        if (disposed || faulted) return;
        lock (frameSync)
        {
            if (paused) resume ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            else if (resume is { } gate) { resume = null; gate.TrySetResult(); }
        }
    }

    public void Configure(string placement, double volume) =>
        image.Stretch = stretch = placement switch { "Fit" => Stretch.Uniform, "Stretch" => Stretch.Fill,
            "Center" => Stretch.None, _ => Stretch.UniformToFill };

    public void ConfigureAppearance(double brightness,double blur,double speed=1)=>WallpaperAppearance.Configure(image,brightness,blur);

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

// A temporary desktop child leaves the Windows wallpaper and global placement untouched.
internal sealed class DesktopSceneCover : IDisposable
{
    private readonly DesktopWallpaperLayer layer;
    private readonly HwndSource child;

    internal DesktopSceneCover(string path,WallpaperMonitor monitor,string placement)
    {
        using var input=System.IO.File.OpenRead(path);
        if(input.Length>WallpaperPreviewFrames.MaximumBytes)throw new System.IO.InvalidDataException();
        var bytes=new byte[(int)input.Length];input.ReadExactly(bytes);
        var frame=WallpaperPreviewFrames.Decode(bytes,animate:false).Frames[0];
        layer=new DesktopWallpaperLayer(monitor);
        try
        {
            child=new HwndSource(new HwndSourceParameters("MayBi scene cover")
            {
                ParentWindow=layer.Handle,WindowStyle=0x50000000,ExtendedWindowStyle=0x08000020,
                Width=monitor.Bounds.Width,Height=monitor.Bounds.Height
            });
            child.CompositionTarget.BackgroundColor=Colors.Black;
            child.RootVisual=new Image{Source=frame,IsHitTestVisible=false,Stretch=placement switch
                {"Fit"=>Stretch.Uniform,"Stretch"=>Stretch.Fill,"Center"=>Stretch.None,_=>Stretch.UniformToFill}};
            layer.Show();
        }
        catch{child?.Dispose();layer.Dispose();throw;}
    }
    public void Dispose(){child.Dispose();layer.Dispose();}
}
