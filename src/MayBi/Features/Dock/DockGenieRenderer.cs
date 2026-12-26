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

    // The still picture in Settings asks for thinner strips than the running animation needs.
    internal DockGenieRenderer(BitmapSource image, string edge, bool modern, int maximumBands = MaximumBands)
    {
        this.image = image;
        this.edge = edge;
        this.modern = modern;
        vertical = DockGenieGeometry.Vertical(edge);
        bool reversed = DockGenieGeometry.ReverseSlices(edge);
        int pixels = vertical ? image.PixelHeight : image.PixelWidth;
        bands = new BitmapSource[Math.Min(pixels, maximumBands)];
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

    // A still picture may give its own outline instead of a moment of the motion.
    internal void Draw(DrawingContext context, Rect source, Rect target, double progress, double opacity = 1,
        Func<double, (Point Start, Point End)>? shape = null)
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
            contours[index] = shape?.Invoke(offsets[index]) ?? DockGenieGeometry.Slice(source, target, edge, progress, offsets[index], modern);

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
        if (OnWallpaper) { DrawScene(context); return; }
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

    // Mockup mk35-31-bit: the Notes window pours into its own icon among seven others. Still pictures catch it half way.
    private static readonly BitmapSource NotesImage = CreateNotesImage();
    private static readonly DockGenieRenderer NotesClassic = new(NotesImage, "Bottom", modern: false, 340);
    private static readonly DockGenieRenderer NotesModern = new(NotesImage, "Bottom", modern: true, 340);
    private static readonly (string Fill, Geometry Glyph)[] Programs =
    [
        ("#C09428", Geometry.Parse("F1 M2 5.5A2.5 2.5 0 0 1 4.5 3h2.48c.47 0 .91.18 1.24.51L9.5 4.8 7.44 6.85a.5.5 0 0 1-.35.15H2zM2 8v6.5A2.5 2.5 0 0 0 4.5 17h11a2.5 2.5 0 0 0 2.5-2.5v-7A2.5 2.5 0 0 0 15.5 5h-4.8L8.16 7.56A1.5 1.5 0 0 1 7.09 8z")),
        ("#2A76C8", Geometry.Parse("F1 M7.99 4.18q-.42 1-.67 2.32h5.36q-.26-1.32-.67-2.32-.46-1.1-1-1.66Q10.46 1.98 10 2q-.46-.02-1 .52-.55.56-1.01 1.66m-.1-1.9q-.47.65-.83 1.52-.49 1.19-.76 2.7H2.8c1-2.05 2.85-3.6 5.1-4.22m4.22 0q.47.65.83 1.52.48 1.19.76 2.7h3.5a8 8 0 0 0-5.09-4.22m5.5 5.22h-3.76a21 21 0 0 1 0 5h3.75a8 8 0 0 0 0-5m-.41 6h-3.5q-.27 1.52-.76 2.7-.36.88-.83 1.52a8 8 0 0 0 5.09-4.22M10 18q.46.02 1-.52.55-.56 1.01-1.66.42-1 .67-2.32H7.32q.26 1.32.67 2.32.46 1.1 1 1.66.54.54 1.01.52m-2.1-.28a8 8 0 0 1-5.1-4.22h3.5q.28 1.52.76 2.7.36.88.83 1.52M2.4 12.5h3.75a21 21 0 0 1 0-5H2.4a8 8 0 0 0 0 5M7 10q0-1.31.16-2.5h5.68a19 19 0 0 1 0 5H7.16Q7 11.31 7 10")),
        ("#4E5ACB", Geometry.Parse("F1 M10 2a8 8 0 1 1-3.61 15.14l-.12-.07-3.65.92a.5.5 0 0 1-.62-.45v-.08l.01-.08.92-3.64-.07-.12a8 8 0 0 1-.83-2.9l-.02-.37L2 10a8 8 0 0 1 8-8m.5 9H7.41a.5.5 0 0 0 0 1h3.18a.5.5 0 0 0 0-1zm2-3H7.41a.5.5 0 0 0 0 1h5.18a.5.5 0 0 0 0-1z")),
        ("#1F9452", Geometry.Parse("F1 M15.99 3.02a1 1 0 0 0-1.29-.8l-7 2.2a1 1 0 0 0-.7.95v8.13q-.64-.48-1.5-.5A2.5 2.5 0 1 0 8 15.5V8.37l7-2.19v5.32q-.64-.48-1.5-.5a2.5 2.5 0 1 0 2.5 2.5V3.18z")),
        ("#B98D26", Geometry.Parse("F1 M14 3a3 3 0 0 1 3 2.82V10h-4.18a3 3 0 0 0-2.81 2.82L10 13v4H6a3 3 0 0 1-3-2.82V6a3 3 0 0 1 2.82-3H14m2.9 8a2 2 0 0 1-.36.65l-.13.14-4.62 4.62a2 2 0 0 1-.79.5v-4.06a2 2 0 0 1 1.84-1.84L13 11z")),
        ("#666C7A", Geometry.Parse("F1 M1.91 7.38A8.5 8.5 0 0 1 3.7 4.3a.5.5 0 0 1 .54-.13l1.92.68a1 1 0 0 0 1.32-.76l.36-2a.5.5 0 0 1 .4-.4 9 9 0 0 1 3.55 0q.32.08.38.4l.37 2a1 1 0 0 0 1.32.76l1.92-.68a.5.5 0 0 1 .54.13 8.5 8.5 0 0 1 1.78 3.08q.08.31-.15.54l-1.56 1.32a1 1 0 0 0 0 1.52l1.56 1.32a.5.5 0 0 1 .15.54 8.5 8.5 0 0 1-1.78 3.08.5.5 0 0 1-.54.13l-1.92-.68a1 1 0 0 0-1.32.76l-.37 2a.5.5 0 0 1-.38.4 8.5 8.5 0 0 1-3.56 0 .5.5 0 0 1-.39-.4l-.36-2a1 1 0 0 0-1.32-.76l-1.92.68a.5.5 0 0 1-.54-.13 8.5 8.5 0 0 1-1.78-3.08.5.5 0 0 1 .15-.54l1.56-1.32a1 1 0 0 0 0-1.52L2.06 7.92a.5.5 0 0 1-.15-.54M8 10a2 2 0 1 0 4 0 2 2 0 0 0-4 0")),
        ("#CF5C74", Geometry.Parse("F1 M6 3a3 3 0 0 0-3 3v8q.01.99.56 1.74l5.39-5.3a1.5 1.5 0 0 1 2.1 0l5.4 5.3c.34-.49.55-1.1.55-1.74V6a3 3 0 0 0-3-3zm0 14q-.99-.01-1.73-.55l5.38-5.3c.2-.2.5-.2.7 0l5.38 5.3q-.75.54-1.73.55zm6.5-8.25a1.25 1.25 0 1 1 0-2.5 1.25 1.25 0 0 1 0 2.5")),
    ];

    private void DrawScene(DrawingContext context)
    {
        const double tile = 34, gap = 9;
        double center = ActualWidth / 2, wide = Programs.Length * (tile + gap) + gap + 6;
        var rail = new Rect(center - wide / 2, ActualHeight - tile - 34, wide, tile + 16);
        // The window starts down to the dock, so half way through its narrow end is already in the icon.
        var target = new Rect(rail.Left + 12 + 4 * (tile + gap), rail.Top + 8, tile, tile);
        var source = new Rect(center - 215, 14, 430, Math.Max(60, target.Bottom - 14));
        double duration = options.DurationMs;
        double progress = !rendering ? .33 : elapsed < duration ? elapsed / duration : 1;
        if (rendering && options.AnimateRestore && elapsed > duration + 210)
            progress = Math.Clamp((duration * 2 + 210 - elapsed) / duration, 0, 1);
        // The narrow end passes over the dock's plate and goes into its own icon.
        context.DrawRoundedRectangle(UI.Brush("#C71E1F24"), new Pen(UI.Brush("#2EFFFFFF"), 1), rail, 16, 16);
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        // Standing still, as the mockup shows it: the window is still large and readable, only its foot flows into the icon.
        Func<double, (Point Start, Point End)>? still = rendering ? null : fraction =>
        {
            double pinch = DockGenieGeometry.Ease(Math.Clamp((fraction - .42) / .58, 0, 1));
            double y = source.Top + (target.Top + 6 - source.Top) * fraction;
            return (new Point(source.Left + (target.Left + 4 - source.Left) * pinch, y),
                new Point(source.Right + (target.Right - 4 - source.Right) * pinch, y));
        };
        (options.Modern ? NotesModern : NotesClassic).Draw(context, source, DockGenieGeometry.Target(target), progress,
            1 - DockGenieGeometry.Ease(Math.Clamp((progress - .9) / .1, 0, 1)), still);
        for (int index = 0; index < Programs.Length; index++)
        {
            var place = new Rect(rail.Left + 12 + index * (tile + gap), rail.Top + 8, tile, tile);
            context.DrawRoundedRectangle(UI.Brush(Programs[index].Fill), null, place, 9, 9);
            context.PushTransform(new TranslateTransform(place.Left + 7, place.Top + 7));
            context.DrawGeometry(Brushes.White, null, Programs[index].Glyph);
            context.Pop();
        }
    }

    private static BitmapSource CreateNotesImage()
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            void Words(string text, double x, double y, double size, string fill, bool bold = false, bool struck = false)
            {
                var line = new FormattedText(Localization.Text(text), Localization.DisplayCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI Variable, Segoe UI"), FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal),
                    size, UI.Brush(fill), 2);
                if (struck) line.SetTextDecorations(TextDecorations.Strikethrough);
                context.DrawText(line, new Point(x, y));
            }
            context.PushClip(new RectangleGeometry(new Rect(0, 0, 860, 340), 18, 18));
            context.DrawRectangle(UI.Brush("#23252A"), null, new Rect(0, 0, 860, 340));
            context.DrawRectangle(UI.Brush("#1E2024"), null, new Rect(0, 48, 230, 292));
            context.DrawRectangle(UI.Brush("#2B2E34"), null, new Rect(0, 0, 860, 48));
            context.DrawRoundedRectangle(UI.Brush("#C99A2B"), null, new Rect(20, 11, 26, 26), 6, 6);
            Words("Notes¦sample", 58, 11, 19, "#E8E8EA");
            Words("–      □      ×", 730, 9, 20, "#BBBBBB");
            context.DrawRoundedRectangle(UI.Brush("#2F3238"), null, new Rect(14, 62, 204, 38), 9, 9);
            string[] notes = ["Shopping list¦sample", "Holiday ideas¦sample", "Pie recipe¦sample", "Books¦sample"];
            for (int index = 0; index < notes.Length; index++) Words(notes[index], 30, 68 + index * 44, 18, index == 0 ? "#FFFFFF" : "#B9BAC0");
            Words("Shopping list¦sample", 270, 66, 28, "#FFFFFF", bold: true);
            string[] things = ["Milk¦sample", "Bread¦sample", "Apples¦sample", "Cheese¦sample", "Coffee beans¦sample"];
            for (int index = 0; index < things.Length; index++)
            {
                double top = 120 + index * 42;
                context.DrawRoundedRectangle(index < 2 ? UI.Brush("#E2AC3F") : null, index < 2 ? null : new Pen(UI.Brush("#8A8B92"), 2), new Rect(272, top + 4, 22, 22), 5, 5);
                Words(things[index], 308, top, 21, index < 2 ? "#85868D" : "#E8E8EA", struck: index < 2);
            }
            context.Pop();
        }
        var bitmap = new RenderTargetBitmap(1720, 680, 192, 192, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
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
