using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private string captionSignature = "";

    private void TogglePlayback()
    {
        if (playing) { StopPlayback(); Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, new Action(ReleaseRetiredPreviews)); MaintainPreview(); return; }
        if (cropClipId != null) EndCrop(false);
        if (project.DurationSeconds <= 0) { SetStatus("Import local media to start. Drag files here or use Import media."); return; }
        if (playhead >= project.DurationSeconds - .01) playhead = 0;
        playing = true; playbackOrigin = playhead; playbackWatch.Restart(); playbackTimer.Start();
        SetTransportIcon(true);
        if (!WaitForProcessedPreview()) UpdatePreview(true);
    }

    private void StopPlayback()
    {
        playing = false; waitingForPreview = false; playbackWatch.Stop(); playbackTimer.Stop();
        video.Pause(); renderedPlayer.Pause(); foreach (var player in audioPlayers.Values) player.Pause();
        if (playButton != null) { SetTransportIcon(false); }
    }

    private void TickPlayback()
    {
        if (!playing || closed || waitingForPreview) return;
        bool processed = UsingRenderedPreview;
        double current = processed ? previewRangeStart + renderedPlayer.Position.TotalSeconds : playbackOrigin + playbackWatch.Elapsed.TotalSeconds;
        if (processed) current = Math.Max(playhead, current);
        playhead = Math.Min(project.DurationSeconds, current);
        if (playhead >= project.DurationSeconds) StopPlayback();
        UpdateClock();
        if (!processed) UpdatePreview(false);
        double x = playhead * pixelsPerSecond;
        if (x > timelineScroll.HorizontalOffset + timelineScroll.ViewportWidth - 20)
            timelineScroll.ScrollToHorizontalOffset(Math.Max(0, x - 40));
    }

    private void Seek(double seconds)
    {
        if (!double.IsFinite(seconds)) return;
        waitingForPreview = false;
        playhead = Math.Clamp(seconds, 0, project.DurationSeconds);
        if (playing) { playbackOrigin = playhead; playbackWatch.Restart(); }
        UpdateClock();
        if (!playing || !WaitForProcessedPreview()) UpdatePreview(true);
    }

    private void UpdateClock()
    {
        clock.Text = TimeText(playhead) + " / " + TimeText(project.DurationSeconds);
        positionUpdating = true; position.Value = Math.Clamp(playhead, position.Minimum, position.Maximum); positionUpdating = false;
        DrawPlayhead();
    }

    private MediaTimelineItem? PictureAtPlayhead()
    {
        var pictures = project.Items.Where(i => i.Kind == MediaTimelineKind.Video).ToArray();
        if (cropClipId is Guid cropId) return pictures.FirstOrDefault(item => item.Id == cropId);
        if (trackTrimGesture is { } trimGesture) return trimGesture.Item;
        return pictures.LastOrDefault(i => playhead >= i.OffsetSeconds && playhead < i.OffsetSeconds + Length(i))
            ?? (playhead >= project.DurationSeconds && pictures.LastOrDefault() is { } last && Math.Abs(last.OffsetSeconds + Length(last) - playhead) < .01 ? last : null);
    }

    private void UpdatePreview(bool force)
    {
        if (closed) return;
        var first = project.Items.FirstOrDefault(i => i.Kind == MediaTimelineKind.Video);
        if (first != null && sourceSizes.TryGetValue(first.Path, out var dimensions) && dimensions.Width > 0 && dimensions.Height > 0)
        {
            // Preserve the output aspect ratio even when successive source clips use other sizes.
            double scale = 1280 / dimensions.Width;
            programCanvas.Width = 1280; programCanvas.Height = Math.Clamp(dimensions.Height * scale, 160, 7680);
        }
        else { programCanvas.Width = 1280; programCanvas.Height = 720; }
        if (TryUseRenderedPreview(force)) return;
        var item = PictureAtPlayhead();
        UpdateNativeFraming(item);
        textOverlay.Visibility = cropClipId == null ? Visibility.Visible : Visibility.Collapsed;
        emptyPreview.Visibility = item == null ? Visibility.Visible : Visibility.Collapsed;
        emptyPreview.Text = Localization.Text(project.Items.Count == 0 ? "Your story starts here" : "No picture at this position");
        if (item == null)
        {
            if (previewId != null) { video.Stop(); video.Source = null; previewId = null; previewReady = false; }
            photo.Visibility = Visibility.Collapsed; photo.Source = null; imagePath = null; video.Visibility = Visibility.Collapsed;
        }
        else if (IsPhoto(item.Path))
        {
            video.Visibility = Visibility.Collapsed;
            if (previewId != item.Id) { video.Stop(); video.Source = null; previewReady = false; previewId = item.Id; }
            photo.Visibility = Visibility.Visible;
            photo.Opacity = PictureGain(item);
            if (!string.Equals(imagePath, item.Path, StringComparison.OrdinalIgnoreCase))
            {
                try { photo.Source = LoadPhoto(item.Path, 1920); imagePath = item.Path; }
                catch (Exception ex) when (ex is System.IO.IOException or ArgumentException or InvalidOperationException or NotSupportedException or FormatException)
                { photo.Source = null; SetStatus("Could not load this photo for preview.", true); }
            }
        }
        else
        {
            photo.Visibility = Visibility.Collapsed; photo.Source = null; imagePath = null; video.Visibility = Visibility.Visible;
            if (previewId != item.Id)
            {
                video.Stop(); video.Source = null; previewReady = false; previewId = item.Id;
                try
                {
                    video.Source = new Uri(item.Path, UriKind.Absolute);
                    video.Play(); if (!playing) video.Pause();
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                { SetStatus("Could not open this video for preview.", true); }
            }
            SyncVideo(force);
        }
        SyncAudio(force);
        var captions = project.Items.Where(i => i.Kind == MediaTimelineKind.Text && playhead >= i.OffsetSeconds && playhead < i.OffsetSeconds + Length(i)).ToArray();
        string signature = Number(programCanvas.Height) + "|" + string.Join("\u001f", captions.Select(i => i.Id + "\u001e" + i.Title));
        if (captionSignature != signature)
        {
            captionSignature = signature; textOverlay.Children.Clear();
            foreach (var caption in captions)
            {
                var text = new TextBlock
                {
                    Text = caption.Title, FontSize = Math.Max(18, programCanvas.Height * .055), FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(programCanvas.Width * .06, programCanvas.Height * .04, programCanvas.Width * .06, programCanvas.Height * .07),
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 1, Opacity = .9 }
                };
                textOverlay.Children.Add(text);
            }
            if (captions.Length > 1) SetStatus("Overlapping titles share the same position. Adjust their timeline offsets.");
        }
    }

    private void SyncVideo(bool force)
    {
        if (!previewReady || previewId == null) return;
        var item = project.Items.FirstOrDefault(i => i.Id == previewId);
        if (item == null || IsPhoto(item.Path)) return;
        double speed = item.Effects?.Speed ?? 1;
        double wanted = Math.Clamp(item.InSeconds + (playhead - item.OffsetSeconds) * speed, item.InSeconds, item.OutSeconds);
        double gain = PictureGain(item);
        video.Opacity = gain;
        video.Volume = item.Volume * gain;
        video.SpeedRatio = speed;
        if (force || Math.Abs(video.Position.TotalSeconds - wanted) > .35) video.Position = TimeSpan.FromSeconds(wanted);
        if (playing) video.Play(); else video.Pause();
    }

    private double PictureGain(MediaTimelineItem item)
    {
        if (cropClipId != null || item.Effects is not { } effect) return 1;
        var elapsed = Math.Clamp(playhead - item.OffsetSeconds, 0, Length(item));
        double fadeIn = Math.Min(effect.FadeIn, Length(item) / 2), fadeOut = Math.Min(effect.FadeOut, Length(item) / 2);
        return Math.Min(fadeIn > 0 ? Math.Min(1, elapsed / fadeIn) : 1,
            fadeOut > 0 ? Math.Min(1, (Length(item) - elapsed) / fadeOut) : 1);
    }

    private void SyncAudio(bool force)
    {
        var active = project.Items.Where(i => i.Kind == MediaTimelineKind.Audio && playhead >= i.OffsetSeconds && playhead < i.OffsetSeconds + Length(i)).ToArray();
        var activeIds = active.Select(i => i.Id).ToHashSet();
        foreach (var id in audioPlayers.Keys.Where(id => !activeIds.Contains(id)).ToArray())
        { audioPlayers[id].Close(); audioPlayers.Remove(id); }
        foreach (var item in active)
        {
            bool created = !audioPlayers.TryGetValue(item.Id, out var player);
            if (created)
            {
                player = new MediaPlayer(); var opened = player;
                audioPlayers[item.Id] = player;
                opened.MediaOpened += (_, _) =>
                {
                    if (closed || !audioPlayers.TryGetValue(item.Id, out var current) || !ReferenceEquals(current, opened)) return;
                    var updated = project.Items.FirstOrDefault(i => i.Id == item.Id);
                    if (updated == null) return;
                    opened.Position = TimeSpan.FromSeconds(Math.Clamp(updated.InSeconds + (playhead - updated.OffsetSeconds) * (updated.Effects?.Speed ?? 1), updated.InSeconds, updated.OutSeconds));
                    opened.Volume = updated.Volume * PictureGain(updated);
                    opened.SpeedRatio = updated.Effects?.Speed ?? 1;
                    if (playing) opened.Play(); else opened.Pause();
                };
                opened.MediaFailed += (_, _) =>
                {
                    if (!closed) { StopPlayback(); SetStatus("Windows could not play this audio track.", true); }
                };
                try { opened.Open(new Uri(item.Path, UriKind.Absolute)); }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
                { SetStatus("Could not open this audio track.", true); }
            }
            if (player == null) continue;
            double wanted = Math.Clamp(item.InSeconds + (playhead - item.OffsetSeconds) * (item.Effects?.Speed ?? 1), item.InSeconds, item.OutSeconds);
            player.Volume = item.Volume * PictureGain(item);
            player.SpeedRatio = item.Effects?.Speed ?? 1;
            if (force || created || Math.Abs(player.Position.TotalSeconds - wanted) > .35) player.Position = TimeSpan.FromSeconds(wanted);
            if (playing) player.Play(); else player.Pause();
        }
    }
}
