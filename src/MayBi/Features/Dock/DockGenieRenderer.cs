using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal sealed class DockGenieRenderer
{
    private const int MaximumBands = 56;
    private readonly BitmapSource image;
    private readonly string edge;
    private readonly bool vertical, modern;
    private readonly BitmapSource[] bands;
    private readonly double[] offsets;
    private readonly (Point Start, Point End)[] contours;

    internal DockGenieRenderer(BitmapSource image, string edge, bool modern)
    {
        this.image = image;
        this.edge = edge;
        this.modern = modern;
        vertical = DockGenieGeometry.Vertical(edge);
        bool reversed = DockGenieGeometry.ReverseSlices(edge);
        int pixels = vertical ? image.PixelHeight : image.PixelWidth;
        bands = new BitmapSource[Math.Min(pixels, MaximumBands)];
        offsets = new double[bands.Length + 1];
        contours = new (Point Start, Point End)[bands.Length + 1];
        for (int index = 0; index < bands.Length; index++)
        {
            int start = index * pixels / bands.Length;
            int end = (index + 1) * pixels / bands.Length;
            int origin = reversed ? pixels - end : start;
            var frame = vertical ? new Int32Rect(0, origin, image.PixelWidth, end - start)
                                 : new Int32Rect(origin, 0, end - start, image.PixelHeight);
            var band = new CroppedBitmap(image, frame);
            band.Freeze();
            bands[index] = band;
            offsets[index] = (double)start / pixels;
        }
        offsets[^1] = 1;
    }

    internal void Draw(DrawingContext context, Rect source, Rect target, double progress, double opacity = 1)
    {
        if (source.IsEmpty || opacity <= 0) return;
        context.PushOpacity(opacity);
        if (progress <= 0)
        {
            context.DrawImage(image, source);
            context.Pop();
            return;
        }

        for (int index = 0; index < contours.Length; index++)
            contours[index] = DockGenieGeometry.Slice(source, target, edge, progress, offsets[index], modern);

        // Clip the slightly overlapping strips to their shared outline so the
        // warp has smooth edges and no transparent lines between the strips.
        var outline = new StreamGeometry();
        using (var path = outline.Open())
        {
            path.BeginFigure(contours[0].Start, true, true);
            for (int index = 1; index < contours.Length; index++) path.LineTo(contours[index].Start, true, false);
            for (int index = contours.Length - 1; index >= 0; index--) path.LineTo(contours[index].End, true, false);
        }
        outline.Freeze();
        context.PushClip(outline);
        for (int index = 0; index < bands.Length; index++)
        {
            var first = contours[index];
            var next = contours[index + 1];
            Rect area = new(first.Start, first.End);
            area.Union(new Rect(next.Start, next.End));
            area.Inflate(vertical ? .25 : .55, vertical ? .55 : .25);
            context.DrawImage(bands[index], area);
        }
        context.Pop();
        context.Pop();
    }
}

// Uses only an authored drawing. Preview and overlay share the same geometry
// and texture renderer, with no desktop capture behind the preview.
internal sealed class DockGeniePreview : FrameworkElement
{
    private static readonly BitmapSource WindowImage = CreateWindowImage();
    private static readonly DockGenieRenderer Classic = new(WindowImage, "Bottom", modern: false);
    private static readonly DockGenieRenderer Modern = new(WindowImage, "Bottom", modern: true);
    private static readonly Brush Backdrop = UI.Brush("#151E31"), Rail = UI.Brush("#2A3855");
    private static readonly Brush[] Icons = [UI.Brush("#5597DB"), UI.Brush("#C58DF9"), UI.Brush("#42C4BD"), UI.Brush("#DD9B56")];
    private readonly Func<bool> motionAllowed;
    private readonly Func<DockGenieOptions> readOptions;
    private readonly DockGenieFrameClock clock = new();
    private DockGenieOptions options;
    private double elapsed;
    private bool rendering;

    private DockGeniePreview(Func<bool> motionAllowed, Func<DockGenieOptions> readOptions)
    {
        this.motionAllowed = motionAllowed;
        this.readOptions = readOptions;
        options = readOptions();
        Height = 152;
        ClipToBounds = true;
        IsHitTestVisible = false;
        Unloaded += (_, _) => Stop();
        IsVisibleChanged += (_, _) => { if (!IsVisible) Stop(); };
    }

    // Over a wallpaper the drawing keeps its own plate out of the way.
    internal bool OnWallpaper { get; set; }

    internal static DockGeniePreview Create(Func<bool> motionAllowed, Func<DockGenieOptions> readOptions) =>
        new(motionAllowed, readOptions);

    internal void Replay()
    {
        Stop();
        options = readOptions();
        clock.Reset();
        elapsed = 0;
        if (IsVisible && motionAllowed())
        {
            CompositionTarget.Rendering += RenderFrame;
            rendering = true;
        }
        InvalidateVisual();
    }

    private void RenderFrame(object? sender, EventArgs args)
    {
        if (!motionAllowed())
        {
            elapsed = 0;
            Stop();
            InvalidateVisual();
            return;
        }
        if (args is not RenderingEventArgs frame || !clock.TryElapsed(frame.RenderingTime, out double frameElapsed)) return;
        elapsed = frameElapsed;
        double end = options.AnimateRestore ? options.DurationMs * 2 + 210 : options.DurationMs;
        if (elapsed >= end) Stop();
        InvalidateVisual();
    }

    private void Stop()
    {
        if (!rendering) return;
        CompositionTarget.Rendering -= RenderFrame;
        rendering = false;
    }

    protected override void OnRender(DrawingContext context)
    {
        if (ActualWidth < 90 || ActualHeight < 90) return;
        if (!OnWallpaper) context.DrawRoundedRectangle(Backdrop, null, new Rect(RenderSize), 11, 11);
        double center = ActualWidth / 2;
        var rail = new Rect(center - 49, ActualHeight - 28, 98, 21);
        context.DrawRoundedRectangle(Rail, null, rail, 8, 8);
        Rect icon = Rect.Empty;
        for (int index = 0; index < Icons.Length; index++)
        {
            var tile = new Rect(rail.Left + 8 + index * 23, rail.Top + 4, 13, 13);
            context.DrawRoundedRectangle(Icons[index], null, tile, 3, 3);
            if (index == 2) icon = tile;
        }

        double width = Math.Min(ActualWidth - 36, 164);
        var source = new Rect(center - width / 2 - Math.Min(14, (ActualWidth - width) / 3), 14, width, 96);
        double duration = options.DurationMs;
        double progress = elapsed < duration ? elapsed / duration : 1;
        if (options.AnimateRestore && elapsed > duration + 210)
            progress = Math.Clamp((duration * 2 + 210 - elapsed) / duration, 0, 1);
        var renderer = options.Modern ? Modern : Classic;
        renderer.Draw(context, source, DockGenieGeometry.Target(icon), progress,
            1 - DockGenieGeometry.Ease(Math.Clamp((progress - .9) / .1, 0, 1)));
    }

    private static BitmapSource CreateWindowImage()
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.PushClip(new RectangleGeometry(new Rect(0, 0, 328, 192), 12, 12));
            context.DrawRectangle(UI.Brush("#E2E9F4"), null, new Rect(0, 0, 328, 192));
            context.DrawRectangle(UI.Brush("#344672"), null, new Rect(0, 0, 328, 31));
            for (int index = 0; index < 3; index++)
                context.DrawEllipse(UI.Brush("#B6C6EC"), null, new Point(15 + 13 * index, 16), 3, 3);
            context.DrawRoundedRectangle(UI.Brush("#72ACC7"), null, new Rect(14, 45, 131, 132), 10, 10);
            context.DrawEllipse(UI.Brush("#D4ECE7"), null, new Point(110, 79), 16, 16);
            var hills = new StreamGeometry();
            using (var path = hills.Open())
            {
                path.BeginFigure(new Point(14, 153), true, true);
                path.QuadraticBezierTo(new Point(53, 94), new Point(86, 146), true, false);
                path.QuadraticBezierTo(new Point(113, 119), new Point(145, 158), true, false);
                path.LineTo(new Point(145, 170), true, false);
                path.QuadraticBezierTo(new Point(145, 177), new Point(137, 177), true, false);
                path.LineTo(new Point(22, 177), true, false);
                path.QuadraticBezierTo(new Point(14, 177), new Point(14, 169), true, false);
            }
            context.DrawGeometry(UI.Brush("#488C98"), null, hills);
            for (int index = 0; index < 4; index++)
                context.DrawRoundedRectangle(UI.Brush(index == 0 ? "#566894" : "#A6B6D1"), null,
                    new Rect(160, 52 + index * 30, index % 2 == 0 ? 144 : 100, index == 0 ? 13 : 8), 4, 4);
            context.Pop();
        }
        var bitmap = new RenderTargetBitmap(328, 192, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
