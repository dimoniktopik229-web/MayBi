using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace MayBi;

internal static class MediaTimelineExport
{
    internal static bool IsImage(string path) => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff";

    internal static async Task WriteAsync(IReadOnlyList<MediaTimelineItem> items, string destination,
        CancellationToken cancellation, IProgress<double>? progress = null)
    {
        var snapshot = items.ToArray();
        if (snapshot.Length == 0 || snapshot.Length > 1000 || snapshot.Any(i => !MediaTimelineProject.IsValid(i)))
            throw new ArgumentException("The timeline is empty or contains invalid clip boundaries.");
        if (snapshot.Any(i => i.Effects != null || i.Crop != null || i.Transition != null))
            throw new NotSupportedException(Localization.Text("Use the processed timeline renderer for clip effects, crop or transitions."));
        string output = Path.GetFullPath(destination);
        if (!string.Equals(Path.GetExtension(output), ".mp4", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Timeline export requires an MP4 destination.");
        if (File.Exists(output)) throw new IOException("Choose a new file name to save a copy.");
        cancellation.ThrowIfCancellationRequested();
        string directory = Path.GetDirectoryName(output)!;
        string staging = Path.Combine(directory, ".maybi-timeline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        string temporary = Path.Combine(staging, "render.mp4");
        var composition = new MediaComposition();
        uint width = 1280, height = 720;
        double videoDuration = 0;
        try
        {
            foreach (var item in snapshot.Where(i => i.Kind == MediaTimelineKind.Video))
            {
                cancellation.ThrowIfCancellationRequested();
                var source = await Source(item.Path, cancellation).ConfigureAwait(false);
                MediaClip clip;
                try
                {
                    clip = IsImage(item.Path)
                        ? await MediaClip.CreateFromImageFileAsync(source, TimeSpan.FromSeconds(item.SourceSeconds)).AsTask(cancellation).ConfigureAwait(false)
                        : await MediaClip.CreateFromFileAsync(source).AsTask(cancellation).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                { throw new NotSupportedException("Windows could not decode this video or image: " + Path.GetFileName(item.Path), ex); }
                var props = clip.GetVideoEncodingProperties();
                if (composition.Clips.Count == 0 && props.Width > 0 && props.Height > 0)
                { width = props.Width; height = props.Height; }
                ApplyTrim(clip, item);
                clip.Volume = item.Volume;
                composition.Clips.Add(clip);
                videoDuration += clip.TrimmedDuration.TotalSeconds;
            }
            double total = Math.Max(videoDuration, snapshot.Where(i => i.Kind != MediaTimelineKind.Video)
                .Select(i => i.OffsetSeconds + i.DurationSeconds).DefaultIfEmpty(0).Max());
            if (total < MediaTimelineProject.MinimumDuration) throw new ArgumentException("The timeline has no playable duration.");
            // A black canvas also makes audio-only and title-only projects explicit, playable MP4s.
            if (total - videoDuration > .001)
                composition.Clips.Add(MediaClip.CreateFromColor(Windows.UI.Color.FromArgb(255, 0, 0, 0), TimeSpan.FromSeconds(total - videoDuration)));

            foreach (var item in snapshot.Where(i => i.Kind == MediaTimelineKind.Audio))
            {
                cancellation.ThrowIfCancellationRequested();
                try
                {
                    var source = await Source(item.Path, cancellation).ConfigureAwait(false);
                    var audio = await BackgroundAudioTrack.CreateFromFileAsync(source).AsTask(cancellation).ConfigureAwait(false);
                    var trim = CheckedTrim(item, audio.OriginalDuration);
                    audio.TrimTimeFromStart = trim.Start; audio.TrimTimeFromEnd = trim.End;
                    audio.Delay = TimeSpan.FromSeconds(item.OffsetSeconds); audio.Volume = item.Volume;
                    composition.BackgroundAudioTracks.Add(audio);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                { throw new NotSupportedException("Windows could not add the audio track: " + Path.GetFileName(item.Path), ex); }
            }
            // PNG overlays preserve alpha, Unicode and the same caption typography as the native preview.
            // Each caption receives its own layer so overlapping titles remain visible.
            foreach (var item in snapshot.Where(i => i.Kind == MediaTimelineKind.Text))
            {
                cancellation.ThrowIfCancellationRequested();
                string png = Path.Combine(staging, item.Id.ToString("N") + ".png");
                try
                {
                    await CaptionPng(item.Title, png, checked((int)width), checked((int)height), cancellation).ConfigureAwait(false);
                    var source = await StorageFile.GetFileFromPathAsync(png).AsTask(cancellation).ConfigureAwait(false);
                    var clip = await MediaClip.CreateFromImageFileAsync(source, TimeSpan.FromSeconds(item.DurationSeconds)).AsTask(cancellation).ConfigureAwait(false);
                    var overlay = new MediaOverlay(clip, new Windows.Foundation.Rect(0, 0, width, height), 1)
                    { Delay = TimeSpan.FromSeconds(item.OffsetSeconds), AudioEnabled = false };
                    var layer = new MediaOverlayLayer(); layer.Overlays.Add(overlay); composition.OverlayLayers.Add(layer);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                { throw new NotSupportedException("Windows could not render a text overlay. The timeline was not exported: " + item.Title, ex); }
            }
            cancellation.ThrowIfCancellationRequested();
            var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
            // H.264 encoders require even dimensions.
            profile.Video.Width = Math.Max(2u, width + (width & 1)); profile.Video.Height = Math.Max(2u, height + (height & 1));
            using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write)) { }
            var target = await StorageFile.GetFileFromPathAsync(temporary).AsTask(cancellation).ConfigureAwait(false);
            var result = await composition.RenderToFileAsync(target, MediaTrimmingPreference.Precise, profile)
                .AsTask(cancellation, progress).ConfigureAwait(false);
            if (result != TranscodeFailureReason.None || new FileInfo(temporary).Length == 0)
                throw new NotSupportedException("Windows timeline encoding failed: " + result + ". Audio and text were not silently omitted.");
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, output);
        }
        finally
        {
            foreach (var layer in composition.OverlayLayers) layer.Overlays.Clear();
            composition.OverlayLayers.Clear(); composition.BackgroundAudioTracks.Clear(); composition.Clips.Clear();
            try { Directory.Delete(staging, true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static async Task<StorageFile> Source(string path, CancellationToken cancellation)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(path)) throw new FileNotFoundException("Choose an existing local media source.", path);
        return await StorageFile.GetFileFromPathAsync(Path.GetFullPath(path)).AsTask(cancellation).ConfigureAwait(false);
    }
    private static (TimeSpan Start, TimeSpan End) CheckedTrim(MediaTimelineItem item, TimeSpan duration)
    {
        if (item.InSeconds >= duration.TotalSeconds || item.OutSeconds > duration.TotalSeconds + .15)
            throw new ArgumentException("The saved clip boundaries exceed the decoded source: " + Path.GetFileName(item.Path));
        double end = Math.Min(item.OutSeconds, duration.TotalSeconds);
        if (end - item.InSeconds < .09) throw new ArgumentException("The decoded clip is too short.");
        return (TimeSpan.FromSeconds(item.InSeconds), duration - TimeSpan.FromSeconds(end));
    }
    private static void ApplyTrim(MediaClip clip, MediaTimelineItem item)
    {
        var trim = CheckedTrim(item, clip.OriginalDuration);
        clip.TrimTimeFromStart = trim.Start; clip.TrimTimeFromEnd = trim.End;
    }
    internal static Task CaptionPng(string title, string path, int width, int height, CancellationToken cancellation)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                cancellation.ThrowIfCancellationRequested();
                if (width < 1 || height < 1 || width > 8192 || height > 8192 || (long)width * height > 34_000_000)
                    throw new NotSupportedException("Caption canvas is too large for native export.");
                var canvas = new Grid { Width = width, Height = height, Background = Brushes.Transparent };
                var text = new TextBlock { Text = title, FontFamily = new FontFamily("Segoe UI"), FontSize = Math.Max(18, height * .055),
                    FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextAlignment = TextAlignment.Center,
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(width * .06, height * .04, width * .06, height * .07),
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 1, Opacity = .9 } };
                canvas.Children.Add(text); canvas.Measure(new Size(width, height)); canvas.Arrange(new Rect(0, 0, width, height)); canvas.UpdateLayout();
                var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32); bitmap.Render(canvas);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                cancellation.ThrowIfCancellationRequested();
                using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write)) encoder.Save(file);
                completion.TrySetResult();
            }
            catch (OperationCanceledException) { completion.TrySetCanceled(cancellation); }
            catch (Exception ex) { completion.TrySetException(ex); }
        }) { IsBackground = true, Name = "MayBi timeline caption" };
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task;
    }
}
