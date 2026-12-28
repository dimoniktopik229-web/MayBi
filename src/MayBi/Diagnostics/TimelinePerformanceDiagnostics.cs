using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class TimelinePerformanceDiagnostics
{
    internal static async Task Run(string source, string directory, Action<string, bool> check)
    {
        Directory.CreateDirectory(directory);
        source = Path.GetFullPath(source);
        if (!LocalMiniPlayerWindow.IsLocalFile(source)) { check("Timeline performance accepts an explicit local source", false); return; }
        var editor = new MediaTimelineWindow(source) { Width = 1360, Height = 880 };
        try
        {
            Field<MediaElement>(editor, "video").IsMuted = true;
            editor.Show();
            var project = Field<MediaTimelineProject>(editor, "project");
            bool imported = await Until(() => project.Items.Count == 1, 20000);
            check("Timeline performance imports the selected recording", imported && project.DurationSeconds >= 16);
            if (!imported || project.DurationSeconds < 16) return;
            Guid first = project.Items[0].Id;
            Slider cursor = Control<Slider>(editor, "Timeline playhead");
            cursor.Value = Math.Min(15, project.DurationSeconds / 2);
            Click(Control<Button>(editor, "Split at playhead"));
            var transition = Diagnostics.Descendants(editor).OfType<Button>().Single(button =>
                AutomationProperties.GetAutomationId(button) == "TimelineTransition_" + first.ToString("N"));
            Click(transition);
            Control<TextBox>(editor, "Transition seconds").Text = .7.ToString(Localization.DisplayCulture);
            Click(Control<Button>(editor, "Apply transition"));
            double boundary = project.Items[1].OffsetSeconds;
            double requestedPlayhead = boundary + .35;
            cursor.Value = requestedPlayhead;
            Click(Control<Button>(editor, "Video effects…"));
            ComboBox color = Control<ComboBox>(editor, "Color filter");
            color.SelectedItem = color.Items.OfType<ComboBoxItem>().Single(option => Equals(option.Tag, "Cool"));
            var buildTime = Stopwatch.StartNew();
            Click(Control<Button>(editor, "Apply effects to clip"));

            bool ready = await Until(() =>
            {
                var player = Field<MediaElement>(editor, "renderedPlayer");
                return player.IsVisible && player.NaturalDuration.HasTimeSpan &&
                    Field<bool>(editor, "previewOutputOpened") && RangeCovers(editor, requestedPlayhead, requestedPlayhead);
            }, 110000);
            buildTime.Stop();
            check("Timeline performance decodes an edited preview after the effect and dissolve", ready);
            if (!ready) return;
            check("The first edited preview around the playhead is usable within eight seconds", buildTime.Elapsed.TotalSeconds <= 8);
            var rendered = Field<MediaElement>(editor, "renderedPlayer");
            double firstEncoderSeconds = Field<double>(editor, "focusEncoderSeconds");
            double firstRenderSeconds = Field<double>(editor, "focusRenderSeconds");
            double firstRangeStart = Field<double>(editor, "previewRangeStart");
            double firstRangeEnd = Field<double>(editor, "previewRangeEnd");
            string firstPreview = Path.Combine(directory, "first-preview.mp4");
            File.Copy(Field<string>(editor, "previewFile"), firstPreview);
            bool firstCoversTransition = RangeCovers(editor, boundary, boundary + .7);
            check("The first usable edited range contains the current playhead and the entire dissolve", firstCoversTransition);
            bool firstWasBounded = firstRangeEnd - firstRangeStart < project.DurationSeconds - .1;
            check("The first usable edited preview is bounded around the playhead", firstWasBounded);

            cursor.Value = Math.Max(firstRangeStart + .1, boundary - 1.25);
            await Task.Delay(650);
            Click(Control<Button>(editor, "Play timeline"));
            var clock = Stopwatch.StartNew();
            var samples = new List<(double Wall, double Video, double Cursor)>();
            var ranges = new List<(double Wall, double Start, double End, string? File)>();
            string? sampledFile = null;
            while (clock.Elapsed.TotalSeconds < 8)
            {
                rendered = Field<MediaElement>(editor, "renderedPlayer");
                double start = Field<double>(editor, "previewRangeStart");
                string? file = Field<string?>(editor, "previewFile");
                if (sampledFile != file)
                {
                    ranges.Add((clock.Elapsed.TotalSeconds, start, Field<double>(editor, "previewRangeEnd"), file));
                    sampledFile = file;
                }
                samples.Add((clock.Elapsed.TotalSeconds, start + rendered.Position.TotalSeconds, cursor.Value));
                await Task.Delay(35);
            }
            rendered = Field<MediaElement>(editor, "renderedPlayer");
            samples.Add((clock.Elapsed.TotalSeconds, Field<double>(editor, "previewRangeStart") + rendered.Position.TotalSeconds, cursor.Value));
            Click(Control<Button>(editor, "Pause timeline"));
            // Ignore decoder wake-up immediately after pressing Play. Measure the
            // settled media clock across the actual dissolve and continuing clip.
            // A short focused range may start only a fraction of a second
            // before the dissolve. Keep the measurement on both sides of it.
            double warmup = Math.Clamp((boundary - samples[0].Video) / 2, .07, .55);
            var playback = samples.Where(point => point.Wall > warmup).ToArray();
            double largestGap = 0, largestStall = 0, maxClockDrift = 0, advancedAt = playback[0].Wall;
            int backwardJumps = 0, forwardJumps = 0;
            for (int i = 1; i < playback.Length; i++)
            {
                var previous = playback[i - 1]; var next = playback[i];
                double elapsed = next.Wall - previous.Wall, moved = next.Video - previous.Video;
                largestGap = Math.Max(largestGap, elapsed);
                if (moved > .005) { largestStall = Math.Max(largestStall, next.Wall - advancedAt); advancedAt = next.Wall; }
                if (moved < -.04) backwardJumps++;
                if (moved - elapsed > .25) forwardJumps++;
                maxClockDrift = Math.Max(maxClockDrift, Math.Abs(next.Video - next.Cursor));
            }
            largestStall = Math.Max(largestStall, playback[^1].Wall - advancedAt);
            bool crossed = playback[0].Video < boundary && playback[^1].Video > boundary + .7;
            double slope = (playback[^1].Video - playback[0].Video) / (playback[^1].Wall - playback[0].Wall);
            check("Rendered playback crosses the full transition at real-time speed", crossed && slope is >= .94 and <= 1.06);
            check("Continuous playback advances across a bounded-preview handoff", ranges.Count > 1 &&
                playback[^1].Wall - playback[0].Wall > 7 && playback[^1].Video > firstRangeEnd + 1);
            check("Rendered playback shows no clock discontinuity or detectable stall over 200 ms",
                largestStall < .20 && backwardJumps == 0 && forwardJumps == 0);
            check("The playhead stays synchronized with the rendered video", maxClockDrift < .17);

            var firstMetadata = await ReadPreviewMetadata(firstPreview);
            check("The first edited proxy preserves the recording's 60 FPS cadence", Math.Abs(firstMetadata.FramesPerSecond - 60) < .1);
            check("The decoded first proxy covers the requested timeline position", firstMetadata.Duration >= requestedPlayhead - firstRangeStart - .05);
            await SavePreviewFrame(firstPreview, requestedPlayhead - firstRangeStart, Path.Combine(directory, "first-preview-playhead.png"));

            var fullTime = Stopwatch.StartNew();
            bool fullReady = await Until(() => Field<bool>(editor, "previewOutputOpened") &&
                RangeCovers(editor, 0, project.DurationSeconds), 110000);
            fullTime.Stop();
            check("The bounded edited preview hands off to a decoded full timeline after pausing", fullReady);
            double? fullFramesPerSecond = null;
            if (fullReady)
            {
                string fullPreview = Path.Combine(directory, "edited-preview.mp4");
                File.Copy(Field<string>(editor, "previewFile"), fullPreview);
                var fullMetadata = await ReadPreviewMetadata(fullPreview);
                fullFramesPerSecond = fullMetadata.FramesPerSecond;
                check("The full edited preview preserves 60 FPS and the complete timeline", Math.Abs(fullMetadata.FramesPerSecond - 60) < .1 &&
                    Math.Abs(fullMetadata.Duration - project.DurationSeconds) < .2);
                await SavePreviewFrame(fullPreview, requestedPlayhead, Path.Combine(directory, "full-preview-playhead.png"));
            }

            string output = Path.Combine(directory, "edited-export.mp4");
            var exportTime = Stopwatch.StartNew();
            await editor.ExportTimelineFileAsync(output);
            exportTime.Stop();
            check("Timeline performance exports the selected recording with the same edits", File.Exists(output) && new FileInfo(output).Length > 1024);

            string? previousPreview = Field<string?>(editor, "previewFile");
            cursor.Value = requestedPlayhead;
            color.SelectedItem = color.Items.OfType<ComboBoxItem>().Single(option => Equals(option.Tag, "Warm"));
            var warmChangeTime = Stopwatch.StartNew();
            Click(Control<Button>(editor, "Apply effects to clip"));
            bool warmChangeReady = await Until(() => Field<bool>(editor, "previewOutputOpened") &&
                Field<string?>(editor, "previewFile") is { } current && current != previousPreview &&
                RangeCovers(editor, requestedPlayhead, requestedPlayhead), 15000);
            warmChangeTime.Stop();
            check("A second effect change displays a new processed preview within four seconds", warmChangeReady && warmChangeTime.Elapsed.TotalSeconds <= 4);

            File.WriteAllText(Path.Combine(directory, "playback-metrics.json"), JsonSerializer.Serialize(new
            {
                ProxyPreparationSeconds = buildTime.Elapsed.TotalSeconds,
                FirstUsablePreviewSeconds = buildTime.Elapsed.TotalSeconds, FirstEncoderPreparationSeconds = firstEncoderSeconds,
                FirstRangeRenderSeconds = firstRenderSeconds, RequestedPlayhead = requestedPlayhead,
                FirstRangeStart = firstRangeStart, FirstRangeEnd = firstRangeEnd, FirstRangeCoversEntireTransition = firstCoversTransition,
                FirstPreviewWasBounded = firstWasBounded, SecondEffectReady = warmChangeReady,
                SecondEffectReadySeconds = warmChangeTime.Elapsed.TotalSeconds,
                SecondEncoderPreparationSeconds = Field<double>(editor, "focusEncoderSeconds"),
                SecondRangeRenderSeconds = Field<double>(editor, "focusRenderSeconds"),
                FirstPreviewDuration = firstMetadata.Duration, FirstPreviewFramesPerSecond = firstMetadata.FramesPerSecond,
                FullPreviewReady = fullReady, FullPreviewAdditionalWaitSeconds = fullTime.Elapsed.TotalSeconds,
                FullPreviewFramesPerSecond = fullFramesPerSecond,
                PlaybackRanges = ranges.Select(range => new { range.Wall, range.Start, range.End, range.File }),
                PlaybackMeasuredSeconds = playback[^1].Wall - playback[0].Wall, TimelineSeconds = project.DurationSeconds,
                TransitionStart = boundary, TransitionLength = .7, Samples = playback.Length,
                MaxUiSampleGapMs = largestGap * 1000, MaxPlaybackClockGapMs = largestStall * 1000, ClockSlope = slope,
                MaxPlayheadDriftMs = maxClockDrift * 1000, BackwardJumps = backwardJumps, ForwardJumps = forwardJumps,
                ExportSeconds = exportTime.Elapsed.TotalSeconds
            }, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(directory, "timeline-performance-error.txt"), error.ToString());
            check("Timeline performance diagnostic completed (" + error.GetType().Name + ")", false);
        }
        finally { editor.Close(); }
    }

    private static bool RangeCovers(MediaTimelineWindow editor, double start, double end) =>
        Field<double>(editor, "previewRangeStart") <= start + .01 && Field<double>(editor, "previewRangeEnd") >= end - .01;

    private static async Task<(double Duration, double FramesPerSecond)> ReadPreviewMetadata(string path)
    {
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
        var properties = clip.GetVideoEncodingProperties();
        return (clip.OriginalDuration.TotalSeconds, properties.FrameRate.Denominator == 0 ? 0 :
            properties.FrameRate.Numerator / (double)properties.FrameRate.Denominator);
    }

    private static async Task SavePreviewFrame(string path, double seconds, string destination)
    {
        var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        var clip = await Windows.Media.Editing.MediaClip.CreateFromFileAsync(file);
        var composition = new Windows.Media.Editing.MediaComposition();
        composition.Clips.Add(clip);
        using var frame = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(Math.Max(0, seconds)), 640, 360,
            Windows.Media.Editing.VideoFramePrecision.NearestFrame);
        using var input = frame.AsStreamForRead();
        var bitmap = new System.Windows.Media.Imaging.BitmapImage();
        bitmap.BeginInit(); bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
        bitmap.StreamSource = input; bitmap.EndInit();
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var output = File.Create(destination); png.Save(output);
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static T Field<T>(object owner, string name) =>
        (T)owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
    private static T Control<T>(DependencyObject root, string identity) where T : FrameworkElement =>
        Diagnostics.Descendants(root).OfType<T>().First(element => UI.Identity(element) == identity);
    private static async Task<bool> Until(Func<bool> ready, int milliseconds)
    {
        var watch = Stopwatch.StartNew();
        while (watch.ElapsedMilliseconds < milliseconds)
        {
            if (ready()) return true;
            await Task.Delay(100);
        }
        return ready();
    }
}
