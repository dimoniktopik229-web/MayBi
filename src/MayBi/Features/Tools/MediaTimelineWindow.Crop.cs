using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private readonly Canvas cropLayer = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed, Focusable = true };
    private readonly System.Windows.Shapes.Path cropShade = new() { Fill = new SolidColorBrush(Color.FromArgb(154, 0, 0, 0)), IsHitTestVisible = false };
    private readonly Rectangle cropOutline = new() { Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false };
    private readonly StackPanel cropActions = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private readonly Rectangle[] cropHandles = new Rectangle[4];
    private Button cropButton = null!;
    private Guid? cropClipId;
    private MediaTimelineCrop cropDraft = new();
    private Point cropStart;
    private Rect cropStartBounds;
    private int cropHorizontal, cropVertical;
    private bool draggingCrop;
    private (Size Canvas, Rect Source, MediaTimelineCrop? Crop, string Aspect) lastFraming;

    private void BuildCropTools(DockPanel header)
    {
        cropActions.Children.Add(TimelineIconButton("Reset framing", "undo", () => { cropDraft = new(); DrawCrop(); }));
        cropActions.Children.Add(TimelineIconButton("Cancel framing", "close", () => EndCrop(false)));
        cropActions.Children.Add(TimelineIconButton("Apply framing", "check", () => EndCrop(true)));
        DockPanel.SetDock(cropActions, Dock.Right); header.Children.Add(cropActions);
        cropButton = TimelineIconButton("Crop preview", "crop", BeginCrop);
        cropLayer.ToolTip = Localization.Text("Drag the frame edges or use Shift and the arrow keys to resize.");
        DockPanel.SetDock(cropButton, Dock.Right); header.Children.Add(cropButton);
        UI.LocalizedName(cropLayer, "Crop frame");
        cropLayer.Children.Add(cropShade); cropLayer.Children.Add(cropOutline);
        for (int i = 0; i < cropHandles.Length; i++)
        {
            var handle = new Rectangle { Width = 26, Height = 26, RadiusX = 3, RadiusY = 3, Fill = Brushes.White, IsHitTestVisible = false };
            cropHandles[i] = handle; cropLayer.Children.Add(handle);
        }
        cropLayer.MouseLeftButtonDown += CropDown;
        cropLayer.MouseMove += CropMove;
        cropLayer.MouseLeftButtonUp += (_, args) =>
        {
            if (!draggingCrop) return;
            draggingCrop = false; cropLayer.ReleaseMouseCapture(); args.Handled = true;
        };
        cropLayer.LostMouseCapture += (_, _) => draggingCrop = false;
    }

    private void BeginCrop()
    {
        if (Selected is not { Kind: MediaTimelineKind.Video } item) return;
        StopPlayback(); WarmPreviewEncoder(); effectsEditorId = transitionEditorId = null;
        cropClipId = item.Id; cropDraft = item.Crop ?? new();
        cropActions.Visibility = cropLayer.Visibility = Visibility.Visible;
        cropButton.Visibility = Visibility.Collapsed;
        RenderTrackEffectControls(item);
        double before = playhead;
        var incoming = project.Items.FirstOrDefault(value => value.Transition?.NextId == item.Id)?.Transition?.DurationSeconds ?? 0;
        double firstFrame = item.OffsetSeconds + incoming;
        double lastFrame = Math.Max(firstFrame, item.OffsetSeconds + Length(item) - (item.Transition?.DurationSeconds ?? 0));
        if (before < firstFrame || before >= lastFrame) before = firstFrame + (lastFrame - firstFrame) / 2;
        Seek(Math.Min(before, Math.Max(firstFrame, item.OffsetSeconds + Length(item) - .01)));
        DrawCrop();
        cropLayer.Focus();
    }

    private void EndCrop(bool apply)
    {
        if (cropClipId is not Guid id) return;
        cropClipId = null; draggingCrop = false;
        if (cropLayer.IsMouseCaptured) cropLayer.ReleaseMouseCapture();
        cropActions.Visibility = cropLayer.Visibility = Visibility.Collapsed;
        cropButton.Visibility = Visibility.Visible;
        if (apply) RunEdit(() => project.SetCrop(id, cropDraft), "Framing applied.");
        UpdatePreview(true);
    }

    private Rect FitSource(MediaTimelineItem item)
    {
        double width = programCanvas.Width, height = programCanvas.Height;
        if (!sourceSizes.TryGetValue(item.Path, out Size size) || size.Width <= 0 || size.Height <= 0)
            return new Rect(0, 0, width, height);
        double scale = Math.Min(width / size.Width, height / size.Height);
        return new Rect((width - size.Width * scale) / 2, (height - size.Height * scale) / 2, size.Width * scale, size.Height * scale);
    }

    private static Rect CropBounds(Rect source, MediaTimelineCrop margins) =>
        new(source.X + source.Width * margins.Left, source.Y + source.Height * margins.Top,
            source.Width * (1 - margins.Left - margins.Right), source.Height * (1 - margins.Top - margins.Bottom));

    private void DrawCrop()
    {
        if (cropClipId == null || Selected is not { } item) return;
        Rect bounds = CropBounds(FitSource(item), cropDraft);
        cropShade.Data = new CombinedGeometry(GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, programCanvas.Width, programCanvas.Height)), new RectangleGeometry(bounds));
        Canvas.SetLeft(cropOutline, bounds.X); Canvas.SetTop(cropOutline, bounds.Y);
        cropOutline.Width = bounds.Width; cropOutline.Height = bounds.Height;
        for (int i = 0; i < cropHandles.Length; i++)
        {
            var handle = cropHandles[i];
            Canvas.SetLeft(handle, (i & 1) == 0 ? bounds.Left : bounds.Right - handle.Width);
            Canvas.SetTop(handle, (i & 2) == 0 ? bounds.Top : bounds.Bottom - handle.Height);
        }
    }

    private bool HandleCropKey(KeyEventArgs e)
    {
        if (cropClipId == null) return false;
        if (e.Key == Key.Escape) { EndCrop(false); e.Handled = true; return true; }
        if (!cropLayer.IsKeyboardFocused) return false;
        if (e.Key == Key.Enter) { EndCrop(true); e.Handled = true; return true; }
        if (e.Key is not (Key.Left or Key.Right or Key.Up or Key.Down)) return false;
        double x = e.Key == Key.Left ? -.025 : e.Key == Key.Right ? .025 : 0;
        double y = e.Key == Key.Up ? -.025 : e.Key == Key.Down ? .025 : 0;
        NudgeCrop(x, y, (Keyboard.Modifiers & ModifierKeys.Shift) != 0);
        e.Handled = true; return true;
    }

    private void NudgeCrop(double x, double y, bool resize)
    {
        if (resize)
            cropDraft = cropDraft with { Right = Math.Clamp(cropDraft.Right - x, 0, .88 - cropDraft.Left),
                Bottom = Math.Clamp(cropDraft.Bottom - y, 0, .88 - cropDraft.Top) };
        else
        {
            x = Math.Clamp(x, -cropDraft.Left, cropDraft.Right);
            y = Math.Clamp(y, -cropDraft.Top, cropDraft.Bottom);
            cropDraft = new(cropDraft.Left + x, cropDraft.Top + y, cropDraft.Right - x, cropDraft.Bottom - y);
        }
        DrawCrop();
    }

    private (int Horizontal, int Vertical) CropEdge(Point point, Rect box)
    {
        const double hit = 28;
        var target = box; target.Inflate(hit, hit);
        if (!target.Contains(point)) return (0, 0);
        int horizontal = Math.Abs(point.X - box.Left) < hit ? -1 : Math.Abs(point.X - box.Right) < hit ? 1 : 0;
        int vertical = Math.Abs(point.Y - box.Top) < hit ? -1 : Math.Abs(point.Y - box.Bottom) < hit ? 1 : 0;
        return (horizontal, vertical);
    }

    private void CropDown(object sender, MouseButtonEventArgs args)
    {
        if (Selected is not { } item) return;
        Point point = args.GetPosition(cropLayer);
        var bounds = CropBounds(FitSource(item), cropDraft);
        (cropHorizontal, cropVertical) = CropEdge(point, bounds);
        if (cropHorizontal == 0 && cropVertical == 0 && !bounds.Contains(point)) return;
        if (!cropLayer.CaptureMouse()) return;
        cropStart = point; cropStartBounds = bounds; draggingCrop = true; args.Handled = true;
    }

    private void CropMove(object sender, MouseEventArgs args)
    {
        if (Selected is not { } item) return;
        Point point = args.GetPosition(cropLayer);
        Rect source = FitSource(item);
        if (!draggingCrop)
        {
            Rect box = CropBounds(source, cropDraft);
            var edge = CropEdge(point, box);
            cropLayer.Cursor = edge switch
            {
                (-1, -1) or (1, 1) => Cursors.SizeNWSE,
                (-1, 1) or (1, -1) => Cursors.SizeNESW,
                (not 0, 0) => Cursors.SizeWE, (0, not 0) => Cursors.SizeNS,
                _ => box.Contains(point) ? Cursors.SizeAll : Cursors.Arrow
            };
            return;
        }
        Rect bounds = cropStartBounds;
        Vector delta = point - cropStart;
        double left = bounds.Left, top = bounds.Top, right = bounds.Right, bottom = bounds.Bottom;
        if (cropHorizontal == 0 && cropVertical == 0)
        {
            bounds.X = Math.Clamp(left + delta.X, source.Left, Math.Max(source.Left, source.Right - bounds.Width));
            bounds.Y = Math.Clamp(top + delta.Y, source.Top, Math.Max(source.Top, source.Bottom - bounds.Height));
            left = bounds.Left; top = bounds.Top; right = bounds.Right; bottom = bounds.Bottom;
        }
        else
        {
            double minimumWidth = source.Width * .12, minimumHeight = source.Height * .12;
            if (cropHorizontal < 0) left = Math.Clamp(left + delta.X, source.Left, Math.Max(source.Left, right - minimumWidth));
            if (cropHorizontal > 0) right = Math.Clamp(right + delta.X, Math.Min(source.Right, left + minimumWidth), source.Right);
            if (cropVertical < 0) top = Math.Clamp(top + delta.Y, source.Top, Math.Max(source.Top, bottom - minimumHeight));
            if (cropVertical > 0) bottom = Math.Clamp(bottom + delta.Y, Math.Min(source.Bottom, top + minimumHeight), source.Bottom);
        }
        cropDraft = new(Math.Clamp((left - source.Left) / source.Width, 0, 1), Math.Clamp((top - source.Top) / source.Height, 0, 1),
            Math.Clamp((source.Right - right) / source.Width, 0, 1), Math.Clamp((source.Bottom - bottom) / source.Height, 0, 1));
        DrawCrop(); args.Handled = true;
    }

    private void UpdateNativeFraming(MediaTimelineItem? item)
    {
        var canvasSize = new Size(programCanvas.Width, programCanvas.Height);
        Rect source = item == null ? new Rect(canvasSize) : FitSource(item);
        var margins = cropClipId == null ? item?.Crop : null;
        string aspectName = cropClipId == null ? item?.Effects?.Crop ?? "Original" : "Original";
        if (lastFraming == (canvasSize, source, margins, aspectName)) return;
        lastFraming = (canvasSize, source, margins, aspectName);
        Geometry? clipping = null;
        Transform transform = Transform.Identity;
        if (margins != null || aspectName != "Original")
        {
            Rect cropped = CropBounds(source, margins ?? new());
            double aspect = aspectName switch { "16:9" => 16d / 9, "9:16" => 9d / 16, "1:1" => 1, _ => 0 };
            if (aspect > 0)
            {
                double width = Math.Min(cropped.Width, cropped.Height * aspect), height = Math.Min(cropped.Height, cropped.Width / aspect);
                cropped = new Rect(cropped.X + (cropped.Width - width) / 2, cropped.Y + (cropped.Height - height) / 2, width, height);
            }
            clipping = new RectangleGeometry(cropped);
            double scale = Math.Min(canvasSize.Width / cropped.Width, canvasSize.Height / cropped.Height);
            transform = new MatrixTransform(scale, 0, 0, scale,
                canvasSize.Width / 2 - (cropped.X + cropped.Width / 2) * scale,
                canvasSize.Height / 2 - (cropped.Y + cropped.Height / 2) * scale);
        }
        video.Clip = photo.Clip = clipping; video.RenderTransform = photo.RenderTransform = transform;
        if (cropClipId != null) DrawCrop();
    }
}
