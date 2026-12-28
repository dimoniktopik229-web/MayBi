using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Drawing=System.Drawing;
using Microsoft.Win32;

namespace MayBi;

internal readonly record struct ScreenshotRedaction(Int32Rect Bounds, Color Fill);

internal static class ScreenshotImage
{
    internal static void Validate(int width,int height)
    {
        if(width<1||height<1||width>16384||height>16384||(long)width*height>64_000_000)
            throw new ArgumentException("Unsupported screenshot dimensions. Maximum 64 megapixels.");
    }
    private static BitmapSource Detach(Drawing.Bitmap bitmap)
    {
        IntPtr handle=bitmap.GetHbitmap();
        try{var image=System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());image.Freeze();return image;}
        finally{DeleteObject(handle);}
    }
    internal static BitmapSource Capture(Drawing.Rectangle area)
    {
        Validate(area.Width,area.Height);
        using var bitmap=new Drawing.Bitmap(area.Width,area.Height,Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(var graphics=Drawing.Graphics.FromImage(bitmap))graphics.CopyFromScreen(area.Location,Drawing.Point.Empty,area.Size,Drawing.CopyPixelOperation.SourceCopy);
        return Detach(bitmap);
    }
    internal static BitmapSource CaptureWindow(IntPtr hwnd)
    {
        using var bitmap=PrintWindowBitmap(hwnd);
        return Detach(bitmap);
    }
    // A small picture of a part of a bitmap. Nothing of the full size is left behind.
    internal static BitmapSource? Shrink(Drawing.Bitmap source,Drawing.Rectangle area,double size)
    {
        area.Intersect(new(0,0,source.Width,source.Height));
        if(area.Width<1||area.Height<1)return null;
        double scale=Math.Min(1,size/Math.Max(area.Width,area.Height));
        using var small=new Drawing.Bitmap(Math.Max(1,(int)Math.Round(area.Width*scale)),Math.Max(1,(int)Math.Round(area.Height*scale)),Drawing.Imaging.PixelFormat.Format32bppRgb);
        using(var graphics=Drawing.Graphics.FromImage(small))
        using(var edges=new Drawing.Imaging.ImageAttributes())
        {
            graphics.InterpolationMode=Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            // Without mirrored edges the filter darkens the border of the picture.
            edges.SetWrapMode(Drawing.Drawing2D.WrapMode.TileFlipXY);
            // A view of the area over the same memory: the filter then cannot reach the pixels around it.
            var shared=source.LockBits(area,Drawing.Imaging.ImageLockMode.ReadOnly,source.PixelFormat);
            try
            {
                using var view=new Drawing.Bitmap(area.Width,area.Height,shared.Stride,source.PixelFormat,shared.Scan0);
                graphics.DrawImage(view,new Drawing.Rectangle(0,0,small.Width,small.Height),0,0,view.Width,view.Height,Drawing.GraphicsUnit.Pixel,edges);
            }
            finally{source.UnlockBits(shared);}
        }
        var data=small.LockBits(new(0,0,small.Width,small.Height),Drawing.Imaging.ImageLockMode.ReadOnly,small.PixelFormat);
        try{var image=BitmapSource.Create(small.Width,small.Height,96,96,PixelFormats.Bgr32,null,data.Scan0,data.Stride*small.Height,data.Stride);image.Freeze();return image;}
        finally{small.UnlockBits(data);}
    }
    internal static Drawing.Bitmap PrintWindowBitmap(IntPtr hwnd)
    {
        if(hwnd==IntPtr.Zero||!IsWindow(hwnd)||IsIconic(hwnd)||!GetWindowRect(hwnd,out var rect))
            throw new InvalidOperationException("Window unavailable. Restore it and try again.");
        int width=rect.Right-rect.Left,height=rect.Bottom-rect.Top;Validate(width,height);
        var bitmap=new Drawing.Bitmap(width,height,Drawing.Imaging.PixelFormat.Format32bppRgb);
        try
        {
            using var graphics=Drawing.Graphics.FromImage(bitmap);
            IntPtr dc=graphics.GetHdc();
            bool ok;try{ok=PrintWindow(hwnd,dc,2);}finally{graphics.ReleaseHdc(dc);}
            if(!ok)throw new InvalidOperationException("This window does not support direct capture. Try a display.");
            return bitmap;
        }
        catch{bitmap.Dispose();throw;}
    }
    internal static Int32Rect CropBounds(Point start,Point end,int width,int height)
    {
        int left=(int)Math.Clamp(Math.Floor(Math.Min(start.X,end.X)),0,width-1);
        int top=(int)Math.Clamp(Math.Floor(Math.Min(start.Y,end.Y)),0,height-1);
        int right=(int)Math.Clamp(Math.Ceiling(Math.Max(start.X,end.X)),left+1,width);
        int bottom=(int)Math.Clamp(Math.Ceiling(Math.Max(start.Y,end.Y)),top+1,height);
        return new(left,top,right-left,bottom-top);
    }
    internal static BitmapSource Render(BitmapSource image,Int32Rect crop,int width,int height,IEnumerable<Point[]> strokes,
        IReadOnlyList<ScreenshotRedaction>? redactions = null)
    {
        Validate(width,height);
        var masks = redactions?.Select(redaction => new ScreenshotRedaction(Intersection(crop, redaction.Bounds), redaction.Fill))
            .Where(redaction => redaction.Bounds.Width > 0 && redaction.Bounds.Height > 0).ToArray() ?? [];
        var sanitized = masks.Length > 0 ? ReplaceSourcePixels(image, crop, masks) : null;
        double scaleX = (double)width / crop.Width, scaleY = (double)height / crop.Height;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0,0,width,height)));
            dc.PushTransform(new ScaleTransform(scaleX, scaleY));
            dc.PushTransform(new TranslateTransform(-crop.X,-crop.Y));
            if (sanitized != null) dc.DrawImage(sanitized, new Rect(crop.X, crop.Y, crop.Width, crop.Height));
            else dc.DrawImage(image,new Rect(0,0,image.PixelWidth,image.PixelHeight));
            var pen=new Pen(Brushes.OrangeRed,Math.Max(2,Math.Min(image.PixelWidth,image.PixelHeight)/300d)){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
            foreach(var stroke in strokes)for(int i=1;i<stroke.Length;i++)dc.DrawLine(pen,stroke[i-1],stroke[i]);
            dc.Pop();dc.Pop();
            // The source is already sanitized before scaling. Snap the final visible fill to pixels so a scaled edge stays opaque.
            foreach (var mask in masks)
            {
                var area = mask.Bounds;
                var topLeft = new Point(Math.Floor((area.X - crop.X) * scaleX), Math.Floor((area.Y - crop.Y) * scaleY));
                var bottomRight = new Point(Math.Ceiling((area.X + area.Width - crop.X) * scaleX), Math.Ceiling((area.Y + area.Height - crop.Y) * scaleY));
                dc.DrawRectangle(new SolidColorBrush(Opaque(mask.Fill)), null, new Rect(topLeft, bottomRight));
            }
            dc.Pop();
        }
        var output=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);output.Render(visual);output.Freeze();return output;
    }

    private static Int32Rect Intersection(Int32Rect a, Int32Rect b)
    {
        int left = Math.Max(a.X, b.X), top = Math.Max(a.Y, b.Y);
        int right = Math.Min(a.X + a.Width, b.X + b.Width), bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);
        return right > left && bottom > top ? new(left, top, right - left, bottom - top) : Int32Rect.Empty;
    }

    private static Color Opaque(Color color) => Color.FromRgb(color.R, color.G, color.B);

    private static BitmapSource ReplaceSourcePixels(BitmapSource image, Int32Rect crop, IEnumerable<ScreenshotRedaction> masks)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        int stride = checked(crop.Width * 4);
        var bytes = new byte[checked(stride * crop.Height)];
        converted.CopyPixels(crop, bytes, stride, 0);
        foreach (var mask in masks)
        {
            int startX = mask.Bounds.X - crop.X, startY = mask.Bounds.Y - crop.Y;
            for (int y = startY; y < startY + mask.Bounds.Height; y++)
            {
                int index = y * stride + startX * 4;
                for (int x = 0; x < mask.Bounds.Width; x++, index += 4)
                {
                    bytes[index] = mask.Fill.B;
                    bytes[index + 1] = mask.Fill.G;
                    bytes[index + 2] = mask.Fill.R;
                    bytes[index + 3] = 255;
                }
            }
        }
        var sanitized = BitmapSource.Create(crop.Width, crop.Height, 96, 96, PixelFormats.Bgra32, null, bytes, stride);
        sanitized.Freeze();
        return sanitized;
    }

    internal static BitmapSource Open(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnDemand).Frames[0];
        Validate(frame.PixelWidth, frame.PixelHeight);
        var detached = new WriteableBitmap(frame);
        detached.Freeze();
        return detached;
    }

    internal static void Save(BitmapSource image,string path,bool overwrite = true)
    {
        BitmapEncoder encoder=System.IO.Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png"=>new PngBitmapEncoder(),".jpg" or ".jpeg"=>new JpegBitmapEncoder{QualityLevel=95},
            ".bmp"=>new BmpBitmapEncoder(),".tif" or ".tiff"=>new TiffBitmapEncoder{Compression=TiffCompressOption.Lzw},
            ".gif"=>new GifBitmapEncoder(),_=>throw new ArgumentException("Choose a supported image format.")
        };
        encoder.Frames.Add(BitmapFrame.Create(image));
        string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var stream=File.Create(temporary))encoder.Save(stream);File.Move(temporary,path,overwrite);}
        finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    [StructLayout(LayoutKind.Sequential)]private struct RectNative{public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr hwnd,out RectNative rect);
    [DllImport("user32.dll")]private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")]private static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
    [DllImport("gdi32.dll")]private static extern bool DeleteObject(IntPtr handle);
}

internal sealed class ScreenshotEditorWindow : StableWindow
{
    private enum EditMode { Crop, Draw, Redact }

    internal ScreenshotEditorWindow(BitmapSource screenshot, bool importedImage = false)
    {
        Title = Localization.Text("Screenshot editor");
        Width = 970;
        Height = 690;
        MinWidth = 420;
        MinHeight = 350;
        Background = UI.Brush("#171719");
        var root = new DockPanel { Margin = new(14) };
        var controls = new StackPanel();
        DockPanel.SetDock(controls, Dock.Top);
        root.Children.Add(controls);
        var editing = new WrapPanel();
        var outputActions = new WrapPanel { Margin = new(0, 4, 0, 0) };
        var status = UI.Caption("Drag to select the part to keep.", 11, UI.Muted);
        status.TextWrapping = TextWrapping.Wrap;
        status.Margin = new(0, 3, 0, 7);
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        controls.Children.Add(editing);
        controls.Children.Add(outputActions);
        controls.Children.Add(status);

        var width = UI.Input("Image width", screenshot.PixelWidth.ToString());
        var height = UI.Input("Image height", screenshot.PixelHeight.ToString());
        width.Width = height.Width = 76;
        var fullImage = new Int32Rect(0, 0, screenshot.PixelWidth, screenshot.PixelHeight);
        var crop = fullImage;
        var strokes = new List<Point[]>();
        var strokePoints = new List<Point>();
        var drawings = new List<Polyline>();
        var redactions = new List<ScreenshotRedaction>();
        var masks = new List<Rectangle>();
        var mode = EditMode.Crop;
        Point start = default;
        Polyline? currentStroke = null;
        Int32Rect? keyboardRegion = null;
        bool pressed = false, closed = false;

        var canvas = new Canvas { Width = screenshot.PixelWidth, Height = screenshot.PixelHeight, ClipToBounds = true, Background = Brushes.Black, Focusable = true };
        UI.LocalizedName(canvas, "Screenshot canvas");
        AutomationProperties.SetHelpText(canvas, Localization.Text("Use arrow keys to move the privacy rectangle, Shift with arrows to resize, and Enter to apply."));
        var image = new Image { Source = screenshot, Width = canvas.Width, Height = canvas.Height, Stretch = Stretch.Fill, IsHitTestVisible = false };
        canvas.Children.Add(image);
        var cropBox = Outline(130);
        var draft = Outline(140);
        var view = new Viewbox { Stretch = Stretch.Uniform, Child = canvas };
        var preview = new Image { Stretch = Stretch.Uniform, Visibility = Visibility.Collapsed };
        UI.LocalizedName(preview, "Export preview image");
        var frame = new Grid { Background = UI.Brush("#111113"), ClipToBounds = true, Margin = new(0, 0, 0, 2) };
        frame.Children.Add(view);
        frame.Children.Add(preview);
        root.Children.Add(frame);

        var colors = new ComboBox
        {
            ItemsSource = new[] { "Graphite fill", "Light fill" }.Select(Localization.Text).ToArray(), SelectedIndex = 0,
            MinWidth = 125, Margin = new(3, 2, 3, 2), VerticalAlignment = VerticalAlignment.Center
        };
        UI.LocalizedName(colors, "Privacy fill color");

        Rectangle Outline(int zIndex)
        {
            var outline = new Rectangle { Stroke = Brushes.White, StrokeThickness = Math.Max(2, canvas.Width / 500), StrokeDashArray = new DoubleCollection { 4, 2 }, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            Panel.SetZIndex(outline, zIndex);
            canvas.Children.Add(outline);
            return outline;
        }
        static void Position(Rectangle shape, Int32Rect bounds)
        {
            Canvas.SetLeft(shape, bounds.X);
            Canvas.SetTop(shape, bounds.Y);
            shape.Width = bounds.Width;
            shape.Height = bounds.Height;
            shape.Visibility = Visibility.Visible;
        }
        Int32Rect Bounds(Point a, Point b) => ScreenshotImage.CropBounds(a, b, screenshot.PixelWidth, screenshot.PixelHeight);
        Color Fill() => colors.SelectedIndex == 1 ? Color.FromRgb(245, 247, 250) : Color.FromRgb(24, 30, 38);
        void DescribeRedaction() => status.Text = Localization.Text(redactions.Count == 0
            ? "Drag over private details, or use the arrow keys and Enter."
            : "Private areas will be flattened in the copy. Check the export preview.");
        void ShowDraft(Int32Rect region)
        {
            draft.Fill = new SolidColorBrush(Fill());
            Position(draft, region);
        }
        void CommitRedaction(Int32Rect region)
        {
            var mask = new ScreenshotRedaction(region, Fill());
            redactions.Add(mask);
            var rectangle = new Rectangle { Fill = new SolidColorBrush(mask.Fill), IsHitTestVisible = false };
            Panel.SetZIndex(rectangle, 100);
            Position(rectangle, region);
            masks.Add(rectangle);
            canvas.Children.Add(rectangle);
            draft.Visibility = Visibility.Collapsed;
            keyboardRegion = null;
            DescribeRedaction();
        }
        void SetCrop(Int32Rect region)
        {
            crop = region;
            if (crop == fullImage) cropBox.Visibility = Visibility.Collapsed;
            else Position(cropBox, crop);
            width.Text = crop.Width.ToString();
            height.Text = crop.Height.ToString();
        }
        void ChangeMode(EditMode next)
        {
            mode = next;
            keyboardRegion = null;
            draft.Visibility = Visibility.Collapsed;
            canvas.Cursor = Cursors.Cross;
            if (next == EditMode.Redact) DescribeRedaction();
            else status.Text = Localization.Text(next == EditMode.Draw ? "Draw on the screenshot." : "Drag to select the part to keep.");
            canvas.Focus();
        }
        editing.Children.Add(UI.CaptionButton("Select crop", () => ChangeMode(EditMode.Crop)));
        editing.Children.Add(UI.CaptionButton("Draw", () => ChangeMode(EditMode.Draw)));
        editing.Children.Add(UI.CaptionButton("Hide private area", () => ChangeMode(EditMode.Redact)));
        editing.Children.Add(colors);
        editing.Children.Add(UI.CaptionButton("Undo privacy fill", () =>
        {
            if (redactions.Count == 0) return;
            redactions.RemoveAt(redactions.Count - 1);
            canvas.Children.Remove(masks[^1]);
            masks.RemoveAt(masks.Count - 1);
            DescribeRedaction();
        }));
        editing.Children.Add(UI.CaptionButton("Reset crop", () => SetCrop(fullImage)));
        editing.Children.Add(UI.CaptionButton("Undo drawing", () =>
        {
            if (strokes.Count == 0) return;
            strokes.RemoveAt(strokes.Count - 1);
            canvas.Children.Remove(drawings[^1]);
            drawings.RemoveAt(drawings.Count - 1);
        }));
        foreach (var field in new[] { (Label: "Width", Input: width), (Label: "Height", Input: height) })
        {
            var label = UI.Caption(field.Label, 11);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Margin = new(8, 0, 5, 0);
            editing.Children.Add(UI.Row(label,field.Input));
        }
        (BitmapSource Image, int W, int H, Int32Rect Crop, Point[][] Strokes, ScreenshotRedaction[] Masks)? composed = null;
        BitmapSource Output()
        {
            if (!int.TryParse(width.Text, out int w) || !int.TryParse(height.Text, out int h))
                throw new ArgumentException("Unsupported screenshot dimensions. Maximum 64 megapixels.");
            // Reuse the composed bitmap until the size, crop, strokes or redactions change.
            if (composed is { } hit && hit.W == w && hit.H == h && hit.Crop.Equals(crop) && Enumerable.SequenceEqual(hit.Strokes, strokes) && Enumerable.SequenceEqual(hit.Masks, redactions))
                return hit.Image;
            var image = ScreenshotImage.Render(screenshot, crop, w, h, strokes, redactions);
            composed = (image, w, h, crop, strokes.ToArray(), redactions.ToArray());
            return image;
        }
        void Fail(Exception ex) => status.Text = Localization.Text(ex.Message);
        var back = UI.CaptionButton("Back to screenshot editing", () =>
        {
            preview.Source = null;
            preview.Visibility = Visibility.Collapsed;
            view.Visibility = Visibility.Visible;
            editing.IsEnabled = true;
            ChangeMode(mode);
        });
        back.Visibility = Visibility.Collapsed;
        var showPreview = UI.CaptionButton("Preview export", () =>
        {
            try
            {
                preview.Source = Output();
                view.Visibility = Visibility.Collapsed;
                preview.Visibility = Visibility.Visible;
                editing.IsEnabled = false;
                back.Visibility = Visibility.Visible;
                status.Text = Localization.Text("This is the image that will be copied or saved.");
                back.Focus();
            }
            catch (Exception ex) { Fail(ex); }
        });
        back.Click += (_, _) => back.Visibility = Visibility.Collapsed;
        outputActions.Children.Add(showPreview);
        outputActions.Children.Add(back);
        outputActions.Children.Add(UI.CaptionButton("Copy snapshot", () =>
        {
            if (App.Current?.DiagnosticMode == true) return;
            try { Clipboard.SetImage(preview.Source as BitmapSource ?? Output()); status.Text = Localization.Text("Snapshot copied."); }
            catch (Exception ex) { Fail(ex); }
        }));
        outputActions.Children.Add(UI.CaptionButton("Save image…", () =>
        {
            if (App.Current?.DiagnosticMode == true) return;
            try
            {
                bool hasPrivacyFill = redactions.Count > 0;
                bool copyOnly = hasPrivacyFill || importedImage;
                var bitmap = preview.Source as BitmapSource ?? Output();
                var picker = new SaveFileDialog
                {
                    Title = Localization.Text(copyOnly ? "Save image copy…" : "Save image…"),
                    Filter = hasPrivacyFill ? "PNG|*.png" : "PNG|*.png|JPEG|*.jpg|BMP|*.bmp|TIFF|*.tiff|GIF|*.gif",
                    DefaultExt = ".png", AddExtension = true,
                    FileName = "MayBi-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + (hasPrivacyFill ? "-private.png" : ".png"),
                    OverwritePrompt = !copyOnly
                };
                if (picker.ShowDialog(this) != true) return;
                if (hasPrivacyFill && !string.Equals(System.IO.Path.GetExtension(picker.FileName), ".png", StringComparison.OrdinalIgnoreCase))
                {
                    status.Text = Localization.Text("Save private screenshot copies as PNG.");
                    return;
                }
                if (copyOnly && File.Exists(picker.FileName)) { status.Text = Localization.Text("Choose a new file name for this copy."); return; }
                ScreenshotImage.Save(bitmap, picker.FileName, overwrite: !copyOnly);
                status.Text = Localization.Text("Image saved.");
            }
            catch (Exception ex) { Fail(ex); }
        }));
        CaptureQrResultWindow? qrResult = null;
        Button? readQr = null;
        readQr = UI.CaptionButton("Read QR from screenshot", async () =>
        {
            readQr!.IsEnabled = false;
            status.Text = Localization.Text("Reading QR code…");
            try
            {
                double scale = Math.Min(1, (double)CaptureQr.MaximumScanSide / Math.Max(crop.Width, crop.Height));
                var bitmap = ScreenshotImage.Render(screenshot, crop, Math.Max(1, (int)(crop.Width * scale)), Math.Max(1, (int)(crop.Height * scale)), [], redactions);
                string? value = await Task.Run(() => CaptureQr.Read(bitmap));
                if (closed) return;
                if (value == null) { status.Text = Localization.Text("No QR code was found. Select a closer crop and try again."); return; }
                qrResult?.Close();
                var result = new CaptureQrResultWindow(value) { Owner = this };
                qrResult = result;
                result.Closed += (_, _) => { if (ReferenceEquals(qrResult, result)) qrResult = null; };
                result.Show();
                status.Text = Localization.Text("QR content is ready to review.");
            }
            catch (Exception ex) { if (!closed) Fail(ex); }
            finally { if (!closed) readQr.IsEnabled = true; }
        });
        outputActions.Children.Add(readQr);

        canvas.MouseLeftButtonDown += (_, e) =>
        {
            start = e.GetPosition(canvas);
            if (!(pressed = canvas.CaptureMouse())) return;
            keyboardRegion = null;
            if (mode == EditMode.Draw)
            {
                strokePoints.Clear();
                strokePoints.Add(start);
                currentStroke = new Polyline { Stroke = Brushes.OrangeRed, StrokeThickness = Math.Max(2, Math.Min(canvas.Width, canvas.Height) / 300), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false };
                currentStroke.Points.Add(start);
                canvas.Children.Add(currentStroke);
            }
            else if (mode == EditMode.Redact) ShowDraft(Bounds(start, start));
            else Position(cropBox, Bounds(start, start));
            e.Handled = true;
        };
        canvas.MouseMove += (_, e) =>
        {
            if (!pressed) return;
            var point = e.GetPosition(canvas);
            if (currentStroke != null)
            {
                if (strokePoints.Count < 20000) { strokePoints.Add(point); currentStroke.Points.Add(point); }
            }
            else if (mode == EditMode.Redact) ShowDraft(Bounds(start, point));
            else Position(cropBox, Bounds(start, point));
        };
        canvas.MouseLeftButtonUp += (_, e) =>
        {
            if (!pressed) return;
            pressed = false;
            var end = e.GetPosition(canvas);
            canvas.ReleaseMouseCapture();
            if (currentStroke != null)
            {
                if (strokePoints.Count == 1) { strokePoints.Add(end); currentStroke.Points.Add(end); }
                strokes.Add(strokePoints.ToArray());
                drawings.Add(currentStroke);
                currentStroke = null;
            }
            else if (mode == EditMode.Redact) CommitRedaction(Bounds(start, end));
            else SetCrop(Bounds(start, end));
            e.Handled = true;
        };
        canvas.LostMouseCapture += (_, _) =>
        {
            if (!pressed) return;
            pressed = false;
            if (currentStroke != null) { canvas.Children.Remove(currentStroke); currentStroke = null; }
            draft.Visibility = Visibility.Collapsed;
            if (mode == EditMode.Crop && crop != fullImage) Position(cropBox, crop);
            else if (mode == EditMode.Crop) cropBox.Visibility = Visibility.Collapsed;
        };
        canvas.KeyDown += (_, e) =>
        {
            if (mode != EditMode.Redact) return;
            if (e.Key == Key.Enter && keyboardRegion is { } selected) { CommitRedaction(selected); e.Handled = true; return; }
            if (e.Key == Key.Escape && keyboardRegion.HasValue) { keyboardRegion = null; draft.Visibility = Visibility.Collapsed; e.Handled = true; return; }
            int step = Math.Max(1, Math.Min(fullImage.Width, fullImage.Height) / 80);
            (int dx, int dy) = e.Key switch { Key.Left => (-step, 0), Key.Right => (step, 0), Key.Up => (0, -step), Key.Down => (0, step), _ => (0, 0) };
            if (dx == 0 && dy == 0) return;
            var region = keyboardRegion ?? new Int32Rect(fullImage.Width / 3, fullImage.Height / 3,
                Math.Max(1, fullImage.Width / 5), Math.Max(1, fullImage.Height / 10));
            if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0)
            {
                region.Width = Math.Clamp(region.Width + dx, 1, fullImage.Width - region.X);
                region.Height = Math.Clamp(region.Height + dy, 1, fullImage.Height - region.Y);
            }
            else
            {
                region.X = Math.Clamp(region.X + dx, 0, fullImage.Width - region.Width);
                region.Y = Math.Clamp(region.Y + dy, 0, fullImage.Height - region.Height);
            }
            keyboardRegion = region;
            ShowDraft(region);
            e.Handled = true;
        };
        Content = root;
        ThemeInk.Follow(this, root);
        Closed += (_, _) => { closed = true; image.Source = preview.Source = null; Content = null; };
    }
}
