using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

internal sealed partial class MediaTimelineWindow
{
    private readonly System.Threading.SemaphoreSlim filmstripSlot = new(1);
    private readonly Dictionary<(string Path, long Stamp, long Sample), BitmapSource> filmstripFrames = [];
    private CancellationTokenSource? filmstripRequest;
    private int filmstripRevision;

    private void BeginFilmstripRender()
    {
        filmstripRequest?.Cancel();
        filmstripRequest?.Dispose();
        filmstripRequest = null;
        filmstripRevision++;
    }

    private void AddFilmstrip(Grid body, MediaTimelineItem item, double width)
    {
        if (IsPhoto(item.Path))
        {
            if (thumbnails.TryGetValue(item.Path, out var thumbnail) && thumbnail != null)
                body.Children.Add(new Image { Source = thumbnail, Stretch = Stretch.UniformToFill, IsHitTestVisible = false });
            return;
        }
        // Sample only the visible part of the source, at the centers of fixed-width tiles.
        // A long recording must not create thousands of images or decode its entire duration.
        const double tileWidth = 82;
        double viewport = Math.Max(500, timelineScroll.ViewportWidth);
        double clipLeft = item.OffsetSeconds * pixelsPerSecond;
        if (clipLeft > timelineScroll.HorizontalOffset + viewport || clipLeft + width < timelineScroll.HorizontalOffset) return;
        double left = Math.Max(0, timelineScroll.HorizontalOffset - item.OffsetSeconds * pixelsPerSecond);
        double right = Math.Min(width, left + Math.Max(500, timelineScroll.ViewportWidth) + tileWidth);
        int first = Math.Max(0, (int)Math.Floor(left / tileWidth));
        int last = Math.Max(first, (int)Math.Ceiling(right / tileWidth));
        var strip = new Canvas { ClipToBounds = true, IsHitTestVisible = false };
        body.Children.Add(strip);
        var tiles = new List<(Image Image, double Seconds)>();
        for (int index = first; index < last && tiles.Count < 40; index++)
        {
            double x = index * tileWidth;
            var image = new Image { Width = Math.Min(tileWidth, Math.Max(1, width - x)), Height = 52,
                Stretch = Stretch.UniformToFill, IsHitTestVisible = false };
            Canvas.SetLeft(image, x); strip.Children.Add(image);
            double fraction = Math.Clamp((x + image.Width / 2) / Math.Max(1, width), 0, 1);
            tiles.Add((image, item.InSeconds + fraction * (item.OutSeconds - item.InSeconds)));
        }
        if (tiles.Count == 0) return;
        filmstripRequest ??= CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        _ = FillFilmstripAsync(item.Path, tiles, filmstripRevision, filmstripRequest.Token);
    }

    private async Task FillFilmstripAsync(string path, List<(Image Image, double Seconds)> tiles, int revision, CancellationToken token)
    {
        bool entered = false;
        try
        {
            long stamp = File.GetLastWriteTimeUtc(path).Ticks;
            var missing = new List<(Image Image, double Seconds, long Sample)>();
            foreach (var tile in tiles)
            {
                long sample = (long)Math.Round(tile.Seconds * 10);
                if (filmstripFrames.TryGetValue((path, stamp, sample), out var cached)) tile.Image.Source = cached;
                else missing.Add((tile.Image, tile.Seconds, sample));
            }
            if (missing.Count == 0) return;
            await filmstripSlot.WaitAsync(token); entered = true;
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
            budget.CancelAfter(TimeSpan.FromSeconds(10));
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask(budget.Token);
            var clip = await MediaClip.CreateFromFileAsync(file).AsTask(budget.Token);
            var composition = new MediaComposition(); composition.Clips.Add(clip);
            foreach (var tile in missing)
            {
                token.ThrowIfCancellationRequested();
                if (closed || revision != filmstripRevision) return;
                var key = (path, stamp, tile.Sample);
                if (!filmstripFrames.TryGetValue(key, out var bitmap))
                {
                    double seconds = Math.Clamp(tile.Sample / 10d, 0, Math.Max(0, clip.OriginalDuration.TotalSeconds - .001));
                    using var frame = await composition.GetThumbnailAsync(TimeSpan.FromSeconds(seconds), 164, 104,
                        VideoFramePrecision.NearestFrame).AsTask(budget.Token);
                    using var input = frame.AsStreamForRead();
                    var decoded = new BitmapImage(); decoded.BeginInit(); decoded.CacheOption = BitmapCacheOption.OnLoad;
                    decoded.DecodePixelWidth = 164; decoded.StreamSource = input; decoded.EndInit(); decoded.Freeze(); bitmap = decoded;
                    if (filmstripFrames.Count >= 256)
                    {
                        using var keys = filmstripFrames.Keys.GetEnumerator();
                        if (keys.MoveNext()) filmstripFrames.Remove(keys.Current);
                    }
                    filmstripFrames[key] = bitmap;
                }
                if (!closed && revision == filmstripRevision) tile.Image.Source = bitmap;
            }
        }
        // Unavailable codecs leave the honest empty filmstrip surface, never repeated fake frames.
        catch (Exception error) when (error is OperationCanceledException or COMException or IOException or
            UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException) { }
        finally { if (entered) filmstripSlot.Release(); }
    }
}
