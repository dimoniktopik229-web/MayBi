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
    private const string ClipDragFormat = "MayBiTimelineClip";
    private void RenderTimeline()
    {
        if (closed) return;
        // A trim gesture owns these visuals until it is committed or cancelled.
        // Scroll/size notifications must not detach the captured handle.
        if (trackTrimGesture != null)
        {
            if (project.Items.SequenceEqual(trackTrimGesture.Items)) { ApplyTrackTrimGeometry(); return; }
            FinishTrackTrim(true, false);
        }
        BeginFilmstripRender();
        timeline.Children.Clear();
        trackClipVisuals.Clear(); trackTransitionVisuals.Clear(); trackTrimHandles.Clear();
        double extent = Math.Max(12, project.DurationSeconds + 2);
        timeline.Width = Math.Max(Math.Max(100, timelineScroll.ViewportWidth), extent * pixelsPerSecond);
        for (int lane = 0; lane < 3; lane++)
        {
            var band = new Rectangle { Width = timeline.Width, Height = 63, Fill = lane % 2 == 0 ? Surface : Panel, IsHitTestVisible = false };
            Canvas.SetTop(band, 28 + lane * 64); timeline.Children.Add(band);
            var separator = new Line { X1 = 0, X2 = timeline.Width, Y1 = 28 + (lane + 1) * 64, Y2 = 28 + (lane + 1) * 64, Stroke = Line, StrokeThickness = 1, IsHitTestVisible = false };
            timeline.Children.Add(separator);
        }
        double step = pixelsPerSecond >= 75 ? 1 : pixelsPerSecond >= 30 ? 2 : 5;
        // Visible labels follow the ruler; no fabricated waveforms are drawn for audio.
        double rulerStart = Math.Max(0, Math.Floor(timelineScroll.HorizontalOffset / pixelsPerSecond / step) * step);
        double rulerEnd = Math.Min(extent, (timelineScroll.HorizontalOffset + Math.Max(500, timelineScroll.ViewportWidth)) / pixelsPerSecond + step);
        for (double seconds = rulerStart; seconds <= rulerEnd; seconds += step)
        {
            double x = seconds * pixelsPerSecond;
            var rule = new Line { X1 = x, X2 = x, Y1 = 22, Y2 = 220, Stroke = Line, StrokeThickness = 1, Opacity = .65, IsHitTestVisible = false };
            timeline.Children.Add(rule);
            var label = UI.Text(TimeText(seconds), 10, Muted); label.IsHitTestVisible = false;
            Canvas.SetLeft(label, x + 4); Canvas.SetTop(label, 3); timeline.Children.Add(label);
        }
        foreach (var item in project.Items)
        {
            int lane = item.Kind == MediaTimelineKind.Video ? 0 : item.Kind == MediaTimelineKind.Audio ? 1 : 2;
            var selected = item.Id == selectedId;
            Brush fill = Accessibility.HighContrast ? (selected ? SystemColors.HighlightBrush : SystemColors.WindowBrush)
                : UI.Brush(item.Kind == MediaTimelineKind.Video ? "#3C5861" : item.Kind == MediaTimelineKind.Audio ? "#344D45" : "#554B62");
            Brush text = !Accessibility.HighContrast ? MediaPalette.OnPicture : selected ? SystemColors.HighlightTextBrush : Ink;
            double width = Math.Max(12, Length(item) * pixelsPerSecond);
            var body = new Grid { ClipToBounds = true };
            if (item.Kind == MediaTimelineKind.Video)
            {
                AddFilmstrip(body, item, width);
                if (!Accessibility.HighContrast)
                    body.Children.Add(new Border { Background = new LinearGradientBrush(Color.FromArgb(210, 10, 18, 22), Color.FromArgb(15, 10, 18, 22), 90), IsHitTestVisible = false });
            }
            var labels = new StackPanel { Margin = new Thickness(item.Kind == MediaTimelineKind.Video ? 14 : 9, 7, 14, 5), IsHitTestVisible = false };
            var title = UI.Text(ItemTitle(item), 11, text); title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis; title.FontWeight = FontWeights.SemiBold;
            labels.Children.Add(title);
            var duration = UI.Text(TimeText(Length(item)), 10, text); duration.Opacity = .85; labels.Children.Add(duration); body.Children.Add(labels);
            var clip = new Border
            {
                Child = body, Width = width, Height = 52, Background = fill, BorderBrush = selected ? AccentLine : Line,
                BorderThickness = new Thickness(selected ? 2 : 1), CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand,
                ToolTip = ItemTitle(item) + "\n" + TimeText(item.OffsetSeconds) + " — " + TimeText(item.OffsetSeconds + Length(item)), Tag = item.Id,
                Focusable = true
            };
            UI.LocalizedName(clip, "Timeline clip");
            System.Windows.Automation.AutomationProperties.SetName(clip, ItemTitle(item));
            System.Windows.Automation.AutomationProperties.SetAutomationId(clip, "TimelineClip_" + item.Id.ToString("N"));
            trackClipVisuals[item.Id] = (clip, duration);
            if (item.Kind == MediaTimelineKind.Video)
            {
                if (!IsPhoto(item.Path))
                {
                    body.Children.Add(CreateTrackTrimHandle(item, true));
                    body.Children.Add(CreateTrackTrimHandle(item, false));
                }
                if (item.Effects != null || item.Crop != null)
                {
                    var badge = ActionButton("Edit clip effects", () => { Select(item.Id); OpenEffects(); });
                    badge.Content = item.Crop != null ? (item.Effects != null ? "FX · " : "") + Localization.Text("Crop") : "FX";
                    badge.FontSize = 11; badge.MinHeight = 19; badge.Height = 19;
                    badge.Padding = new Thickness(4, 0, 4, 0); badge.Margin = new Thickness(12, 4, 12, 0);
                    badge.HorizontalAlignment = HorizontalAlignment.Right; badge.VerticalAlignment = VerticalAlignment.Top;
                    badge.ToolTip = Localization.Text("Effects and crop are saved with this clip.");
                    System.Windows.Automation.AutomationProperties.SetAutomationId(badge, "TimelineEffects_" + item.Id.ToString("N"));
                    body.Children.Add(badge);
                }
            }
            Point dragStart = default;
            bool bodyDragArmed = false;
            clip.PreviewMouseLeftButtonDown += (_, _) => bodyDragArmed = false;
            clip.PreviewMouseLeftButtonUp += (_, _) => bodyDragArmed = false;
            clip.MouseLeftButtonDown += (_, e) =>
            {
                // Rebuilding after selection would detach the mouse event source before dragging.
                if (cropClipId != null && cropClipId != item.Id) EndCrop(false);
                selectedId = item.Id; RenderInspector();
                if (e.ClickCount == 2 || (item.Kind == MediaTimelineKind.Video &&
                    (playhead < item.OffsetSeconds || playhead >= item.OffsetSeconds + Length(item)))) Seek(item.OffsetSeconds);
                foreach (var other in timeline.Children.OfType<Border>().Where(value => value.Tag is Guid))
                { bool active = Equals(other.Tag, item.Id); other.BorderBrush = active ? AccentLine : Line; other.BorderThickness = new Thickness(active ? 2 : 1); }
                dragStart = e.GetPosition(clip); bodyDragArmed = true; clip.Focus(); e.Handled = true;
            };
            clip.MouseMove += (_, e) =>
            {
                if (!bodyDragArmed || trackTrimGesture != null || e.LeftButton != MouseButtonState.Pressed || (e.GetPosition(clip) - dragStart).Length < 7) return;
                bodyDragArmed = false;
                DragDrop.DoDragDrop(clip, new DataObject(ClipDragFormat, item.Id.ToString()), DragDropEffects.Move);
                e.Handled = true;
            };
            Canvas.SetLeft(clip, item.OffsetSeconds * pixelsPerSecond); Canvas.SetTop(clip, 34 + lane * 64); timeline.Children.Add(clip);
        }
        RenderTrackTransitions();
        DrawPlayhead();
    }

    private Border? playheadVisual;
    private readonly TranslateTransform playheadShift = new();
    private void DrawPlayhead()
    {
        if (playheadVisual == null)
        {
            var marker = new Canvas { Width = 10, Height = 222 };
            marker.Children.Add(new Line { X1 = 5, X2 = 5, Y1 = 22, Y2 = 222, Stroke = AccentLine, StrokeThickness = 2 });
            marker.Children.Add(new Polygon { Points = new PointCollection { new(0, 16), new(10, 16), new(10, 22), new(5, 28), new(0, 22) }, Fill = AccentLine });
            playheadVisual = new Border { Child = marker, IsHitTestVisible = false, RenderTransform = playheadShift };
            System.Windows.Controls.Panel.SetZIndex(playheadVisual, 20);
        }
        if (playheadVisual.Parent == null) timeline.Children.Add(playheadVisual);
        playheadShift.X = playhead * pixelsPerSecond - 5;
    }

    private void TimelineDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData("MayBiTimelineAsset") is string assetPath)
        {
            var asset = assets.FirstOrDefault(a => a.Path.Equals(assetPath, StringComparison.OrdinalIgnoreCase));
            if (asset != null) { Seek(e.GetPosition(timeline).X / pixelsPerSecond); InsertAsset(asset); }
            e.Handled = true; return;
        }
        if (e.Data.GetData(ClipDragFormat) is not string raw || !Guid.TryParse(raw, out var id)) return;
        var item = project.Items.FirstOrDefault(i => i.Id == id);
        if (item == null) return;
        double seconds = Math.Max(0, e.GetPosition(timeline).X / pixelsPerSecond);
        if (item.Kind == MediaTimelineKind.Video)
        {
            var peers = project.Items.Where(i => i.Kind == MediaTimelineKind.Video).ToArray();
            int from = Array.FindIndex(peers, i => i.Id == id);
            var others = peers.Where(i => i.Id != id).ToArray();
            int to = others.Count(i => i.OffsetSeconds + Length(i) / 2 < seconds);
            if (from != to) RunEdit(() => project.Move(id, to - from), "Clip moved.");
        }
        else RunEdit(() => project.Change(id, Math.Round(seconds, 2), item.Volume, item.Title), "Clip moved.");
        e.Handled = true;
    }
}
