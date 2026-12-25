using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private sealed record TrackTrimTarget(Guid Id, bool Start);
    private sealed class TrackTrimGesture(MediaTimelineItem item, MediaTimelineItem[] items, Button handle,
        bool start, bool keyboard, double pointerX, double scale, double savedPlayhead)
    {
        internal readonly MediaTimelineItem Item = item;
        internal readonly MediaTimelineItem[] Items = items;
        internal readonly Button Handle = handle;
        internal readonly bool Start = start, Keyboard = keyboard;
        internal readonly double PointerX = pointerX, Scale = scale, SavedPlayhead = savedPlayhead;
        internal double In = item.InSeconds, Out = item.OutSeconds;
    }
    private readonly Dictionary<Guid, (Border Clip, TextBlock Duration)> trackClipVisuals = [];
    private readonly Dictionary<(Guid Id, bool Start), Button> trackTrimHandles = [];
    private readonly List<(MediaTimelineItem First, MediaTimelineItem Next, Border Band, Button Button)> trackTransitionVisuals = [];
    private TrackTrimGesture? trackTrimGesture;
    private Border? trackTrimReadout;
    private bool trackTrimMediaHooked;

    private Button CreateTrackTrimHandle(MediaTimelineItem item, bool start)
    {
        if (!trackTrimMediaHooked)
        {
            trackTrimMediaHooked = true;
            video.MediaOpened += (_, _) => { if (trackTrimGesture != null && !closed) ApplyTrackTrimGeometry(); };
        }
        string caption = start ? "Trim clip start" : "Trim clip end";
        var handle = new Button
        {
            Content = TimelineToolIcon("trim", Accessibility.HighContrast ? Ink : MediaPalette.OnPicture), Width = 16, MinWidth = 0, Padding = new Thickness(0),
            HorizontalAlignment = start ? HorizontalAlignment.Left : HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Stretch, Cursor = Cursors.SizeWE,
            Background = Accessibility.HighContrast ? SystemColors.ControlBrush : UI.Brush("#EB22333E"),
            Foreground = Ink, BorderBrush = Line, BorderThickness = new Thickness(1),
            Tag = new TrackTrimTarget(item.Id, start), Focusable = true,
            ToolTip = Localization.Text(caption) + "\n" + Localization.Text("Drag to trim. Arrow keys adjust; Shift changes by one second. Enter applies; Escape cancels.")
        };
        UI.LocalizedName(handle, caption);
        AutomationProperties.SetAutomationId(handle, (start ? "TimelineTrimStart_" : "TimelineTrimEnd_") + item.Id.ToString("N"));
        AutomationProperties.SetHelpText(handle, Localization.Text("Drag to trim. Arrow keys adjust; Shift changes by one second. Enter applies; Escape cancels."));
        trackTrimHandles[(item.Id, start)] = handle;
        handle.PreviewMouseLeftButtonDown += (_, e) =>
        {
            BeginTrackTrim(item.Id, start, handle, false);
            handle.CaptureMouse(); e.Handled = true;
        };
        handle.PreviewMouseMove += (_, e) =>
        {
            if (trackTrimGesture is not { } gesture || !ReferenceEquals(gesture.Handle, handle) || gesture.Keyboard) return;
            if (e.LeftButton != MouseButtonState.Pressed) { FinishTrackTrim(true); return; }
            double pointer = e.GetPosition(timelineScroll).X;
            if (pointer < 28) timelineScroll.ScrollToHorizontalOffset(Math.Max(0, timelineScroll.HorizontalOffset - 14));
            else if (pointer > timelineScroll.ViewportWidth - 28) timelineScroll.ScrollToHorizontalOffset(timelineScroll.HorizontalOffset + 14);
            double speed = (gesture.Item.OutSeconds - gesture.Item.InSeconds) / Length(gesture.Item);
            double sourceDelta = (e.GetPosition(timeline).X - gesture.PointerX) / gesture.Scale * speed;
            ChangeTrackTrim(start ? gesture.Item.InSeconds + sourceDelta : gesture.Item.OutSeconds + sourceDelta);
            e.Handled = true;
        };
        handle.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (trackTrimGesture is { } gesture && ReferenceEquals(gesture.Handle, handle)) FinishTrackTrim(false);
            e.Handled = true;
        };
        handle.LostMouseCapture += (_, _) =>
        {
            if (trackTrimGesture is { Keyboard: false } gesture && ReferenceEquals(gesture.Handle, handle)) FinishTrackTrim(true);
        };
        handle.Click += (_, _) =>
        {
            if (trackTrimGesture is { } gesture && ReferenceEquals(gesture.Handle, handle)) FinishTrackTrim(false);
            else BeginTrackTrim(item.Id, start, handle, true);
        };
        handle.GotKeyboardFocus += (_, _) => { handle.BorderBrush = AccentLine; handle.BorderThickness = new Thickness(2); };
        handle.LostKeyboardFocus += (_, _) =>
        {
            handle.BorderBrush = Line; handle.BorderThickness = new Thickness(1);
            if (trackTrimGesture is { Keyboard: true } gesture && ReferenceEquals(gesture.Handle, handle)) FinishTrackTrim(false);
        };
        return handle;
    }

    private void BeginTrackTrim(Guid id, bool start, Button handle, bool keyboard)
    {
        if (trackTrimGesture != null) FinishTrackTrim(true, false);
        var item = project.Items.FirstOrDefault(i => i.Id == id);
        if (item is not { Kind: MediaTimelineKind.Video } || IsPhoto(item.Path)) return;
        double saved = playhead;
        StopPlayback(); selectedId = id; RenderInspector();
        foreach (var entry in trackClipVisuals)
        {
            entry.Value.Clip.BorderBrush = entry.Key == id ? AccentLine : Line;
            entry.Value.Clip.BorderThickness = new Thickness(entry.Key == id ? 2 : 1);
        }
        trackTrimGesture = new(item, project.Items.ToArray(), handle, start, keyboard,
            Mouse.GetPosition(timeline).X, pixelsPerSecond, saved);
        Seek(item.OffsetSeconds);
        handle.Focus();
        SetStatus("Trim preview. Enter applies; Escape cancels.");
        ApplyTrackTrimGeometry();
    }

    private void ChangeTrackTrim(double sourceSeconds)
    {
        if (trackTrimGesture is not { } gesture || !double.IsFinite(sourceSeconds)) return;
        if (gesture.Start) gesture.In = Math.Clamp(sourceSeconds, 0, gesture.Out - MediaTimelineProject.MinimumDuration);
        else gesture.Out = Math.Clamp(sourceSeconds, gesture.In + MediaTimelineProject.MinimumDuration, gesture.Item.SourceSeconds);
        ApplyTrackTrimGeometry();
    }

    // Window.PreviewKeyDown delegates here before editor playhead shortcuts.
    private bool HandleTrackTrimKey(KeyEventArgs e)
    {
        if (trackTrimGesture != null && e.Key == Key.Escape) { FinishTrackTrim(true); e.Handled = true; return true; }
        if (trackTrimGesture != null && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        { FinishTrackTrim(true); return false; }
        if (Keyboard.FocusedElement is not Button { Tag: TrackTrimTarget target } handle) return false;
        if (e.Key is Key.Enter or Key.Space)
        {
            if (trackTrimGesture == null) BeginTrackTrim(target.Id, target.Start, handle, true);
            else FinishTrackTrim(false);
            e.Handled = true; return true;
        }
        if (e.Key == Key.Tab && trackTrimGesture != null) { FinishTrackTrim(false); return false; }
        if (e.Key is not (Key.Left or Key.Right or Key.Home or Key.End)) return false;
        if (trackTrimGesture == null) BeginTrackTrim(target.Id, target.Start, handle, true);
        if (trackTrimGesture is not { } gesture) return false;
        double delta = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? 1 : 1d / 30;
        double value = gesture.Start ? gesture.In : gesture.Out;
        if (e.Key == Key.Left) value -= delta;
        else if (e.Key == Key.Right) value += delta;
        else if (e.Key == Key.Home) value = gesture.Start ? 0 : gesture.In + MediaTimelineProject.MinimumDuration;
        else value = gesture.Start ? gesture.Out - MediaTimelineProject.MinimumDuration : gesture.Item.SourceSeconds;
        ChangeTrackTrim(value); e.Handled = true; return true;
    }

    private void FinishTrackTrim(bool cancel, bool render = true)
    {
        if (trackTrimGesture is not { } gesture) return;
        trackTrimGesture = null;
        bool restoreFocus = gesture.Handle.IsKeyboardFocusWithin;
        if (gesture.Handle.IsMouseCaptured) gesture.Handle.ReleaseMouseCapture();
        if (trackTrimReadout != null) { timeline.Children.Remove(trackTrimReadout); trackTrimReadout = null; }
        positionUpdating = true; position.Maximum = Math.Max(.01, project.DurationSeconds); positionUpdating = false;
        if (cancel)
        {
            playhead = Math.Clamp(gesture.SavedPlayhead, 0, project.DurationSeconds);
            if (render && !closed)
            {
                RenderTimeline(); RenderInspector(); Seek(playhead); SetStatus("Trim canceled.");
                if (restoreFocus && trackTrimHandles.TryGetValue((gesture.Item.Id, gesture.Start), out var restored)) restored.Focus();
            }
            return;
        }
        bool changed = Math.Abs(gesture.In - gesture.Item.InSeconds) > 1e-9 || Math.Abs(gesture.Out - gesture.Item.OutSeconds) > 1e-9;
        if (changed) RunEdit(() => project.Trim(gesture.Item.Id, gesture.In, gesture.Out), "Clip trimmed.");
        else if (render && !closed) { RenderTimeline(); RenderInspector(); UpdateClock(); UpdatePreview(true); }
        if (!closed)
        {
            var item = project.Items.FirstOrDefault(i => i.Id == gesture.Item.Id);
            if (item != null) Seek(item.OffsetSeconds + (gesture.Start ? 0 : Math.Max(0, Length(item) - 1d / 30)));
            if (restoreFocus && trackTrimHandles.TryGetValue((gesture.Item.Id, gesture.Start), out var restored)) restored.Focus();
        }
    }

    private static double TrackOverlap(MediaTimelineItem first, MediaTimelineItem next)
        => first.Transition is { } transition && transition.NextId == next.Id
            ? Math.Min(transition.DurationSeconds, Math.Min(Length(first), Length(next)) / 2) : 0;

    private void RenderTrackTransitions()
    {
        var videos = project.Items.Where(i => i.Kind == MediaTimelineKind.Video).ToArray();
        for (int index = 0; index + 1 < videos.Length; index++)
        {
            var first = videos[index]; var next = videos[index + 1];
            var band = new Border
            {
                Height = 52, Background = Accessibility.HighContrast ? Brushes.Transparent : UI.Brush("#5534AFC6"),
                BorderBrush = AccentLine, BorderThickness = new Thickness(1, 0, 1, 0), IsHitTestVisible = false
            };
            var button = ActionButton("Edit track transition", () => { selectedId = first.Id; RenderInspector(); ShowTrackTransition(first.Id); });
            button.Content = "↔"; button.Width = 24; button.Height = 20; button.MinHeight = 20;
            button.Padding = new Thickness(2, 0, 2, 0); button.Margin = new Thickness(0);
            AutomationProperties.SetAutomationId(button, "TimelineTransition_" + first.Id.ToString("N"));
            Canvas.SetTop(band, 34); Canvas.SetTop(button, 69);
            System.Windows.Controls.Panel.SetZIndex(band, 4); System.Windows.Controls.Panel.SetZIndex(button, 5);
            timeline.Children.Add(band); timeline.Children.Add(button);
            trackTransitionVisuals.Add((first, next, band, button));
            PlaceTrackTransition(first, next, band, button);
        }
    }

    private void PlaceTrackTransition(MediaTimelineItem first, MediaTimelineItem next, Border band, Button button)
    {
        double overlap = TrackOverlap(first, next), start = next.OffsetSeconds;
        band.Width = Math.Max(0, overlap * pixelsPerSecond); band.Visibility = overlap > 0 ? Visibility.Visible : Visibility.Collapsed;
        Canvas.SetLeft(band, start * pixelsPerSecond);
        double center = (overlap > 0 ? start + overlap / 2 : first.OffsetSeconds + Length(first)) * pixelsPerSecond;
        Canvas.SetLeft(button, Math.Max(0, center - button.Width / 2));
        string summary = overlap > 0 ? string.Format(Localization.DisplayCulture,
            Localization.Text("Transition overlap: {0}"), TimeText(overlap)) : Localization.Text("Add transition between clips");
        button.ToolTip = summary; AutomationProperties.SetHelpText(button, summary);
    }

    private void ApplyTrackTrimGeometry()
    {
        if (trackTrimGesture is not { } gesture) return;
        var edited = gesture.Item with { InSeconds = gesture.In, OutSeconds = gesture.Out };
        var items = gesture.Items.Select(i => i.Id == edited.Id ? edited : i).ToArray();
        double cursor = 0;
        var videos = items.Where(i => i.Kind == MediaTimelineKind.Video).ToArray();
        for (int index = 0; index < videos.Length; index++)
        {
            videos[index] = videos[index] with { OffsetSeconds = cursor };
            cursor += Length(videos[index]);
            if (index + 1 < videos.Length) cursor -= TrackOverlap(videos[index], videos[index + 1]);
        }
        var display = videos.ToDictionary(i => i.Id);
        foreach (var item in videos)
        {
            if (!trackClipVisuals.TryGetValue(item.Id, out var visual)) continue;
            Canvas.SetLeft(visual.Clip, item.OffsetSeconds * pixelsPerSecond);
            visual.Clip.Width = Math.Max(12, Length(item) * pixelsPerSecond); visual.Duration.Text = TimeText(Length(item));
        }
        foreach (var transition in trackTransitionVisuals)
            PlaceTrackTransition(display[transition.First.Id], display[transition.Next.Id], transition.Band, transition.Button);
        var active = display[gesture.Item.Id];
        double duration = Math.Max(cursor, items.Where(i => i.Kind != MediaTimelineKind.Video).Select(i => i.OffsetSeconds + Length(i)).DefaultIfEmpty(0).Max());
        timeline.Width = Math.Max(Math.Max(100, timelineScroll.ViewportWidth), Math.Max(12, duration + 2) * pixelsPerSecond);
        playhead = active.OffsetSeconds + (gesture.Start ? 0 : Length(active));
        positionUpdating = true; position.Maximum = Math.Max(.01, duration); position.Value = Math.Clamp(playhead, 0, position.Maximum); positionUpdating = false;
        clock.Text = TimeText(playhead) + " / " + TimeText(duration); DrawPlayhead();
        // Keep the original source loaded while the model remains untouched.
        if (previewId == gesture.Item.Id)
        {
            double source = gesture.Start ? gesture.In : Math.Max(gesture.In, gesture.Out - 1d / 30);
            video.Position = TimeSpan.FromSeconds(source); video.Pause();
        }
        trimIn.Text = Number(gesture.In); trimOut.Text = Number(gesture.Out);
        if (trackTrimReadout == null)
        {
            trackTrimReadout = new Border { Background = Surface, BorderBrush = AccentLine, BorderThickness = new Thickness(1), Padding = new Thickness(7, 4, 7, 4), CornerRadius = new CornerRadius(4), IsHitTestVisible = false };
            System.Windows.Controls.Panel.SetZIndex(trackTrimReadout, 30); timeline.Children.Add(trackTrimReadout);
        }
        trackTrimReadout.Child = UI.Text(string.Format(Localization.DisplayCulture,
            Localization.Text("Source {0} — {1} · {2}"), TimeText(gesture.In), TimeText(gesture.Out), TimeText(Length(active))), 10, Ink);
        double readoutX = Math.Max(timelineScroll.HorizontalOffset + 4, playhead * pixelsPerSecond - 80);
        Canvas.SetLeft(trackTrimReadout, Math.Min(readoutX, Math.Max(timelineScroll.HorizontalOffset + 4, timelineScroll.HorizontalOffset + timelineScroll.ViewportWidth - 225)));
        Canvas.SetTop(trackTrimReadout, 7);
    }
}
