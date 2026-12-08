using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Media.MediaProperties;
using Windows.Media.Transcoding;
using Windows.Storage;

namespace MayBi;

internal static class LocalVideoExport
{
    internal static (TimeSpan Start, TimeSpan EndOffset) TrimOffsets(TimeSpan start, TimeSpan end, TimeSpan duration)
    {
        if (end > duration) end = duration;
        if (!LocalMiniPlayerWindow.IsRepeatRange(start, end, duration))
            throw new ArgumentException(Localization.Text("Set A and B at least 0.3 seconds apart."));
        return (start, duration - end);
    }

    internal static async Task WriteAsync(string source, string destination, TimeSpan start, TimeSpan end,
        CancellationToken cancellation, IProgress<double>? progress = null)
    {
        if (!LocalMiniPlayerWindow.IsLocalFile(source)) throw new FileNotFoundException();
        string output = Path.GetFullPath(destination);
        if (!string.Equals(Path.GetExtension(output), ".mp4", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException();
        if (File.Exists(output)) throw new IOException(Localization.Text("Choose a new file name to save a copy."));

        var file = await StorageFile.GetFileFromPathAsync(source).AsTask(cancellation).ConfigureAwait(false);
        var clip = await MediaClip.CreateFromFileAsync(file).AsTask(cancellation).ConfigureAwait(false);
        var props = clip.GetVideoEncodingProperties();
        if (props.Width == 0 || props.Height == 0) throw new NotSupportedException();
        (clip.TrimTimeFromStart, clip.TrimTimeFromEnd) = TrimOffsets(start, end, clip.OriginalDuration);
        var profile = MediaEncodingProfile.CreateMp4(VideoEncodingQuality.HD720p);
        profile.Video.Width = props.Width;
        profile.Video.Height = props.Height;
        if (props.Bitrate > 0) profile.Video.Bitrate = props.Bitrate;
        if (props.PixelAspectRatio.Numerator > 0 && props.PixelAspectRatio.Denominator > 0)
        {
            profile.Video.PixelAspectRatio.Numerator = props.PixelAspectRatio.Numerator;
            profile.Video.PixelAspectRatio.Denominator = props.PixelAspectRatio.Denominator;
        }
        if (clip.EmbeddedAudioTracks.Count == 0) profile.Audio = null;
        if (props.FrameRate.Numerator > 0 && props.FrameRate.Denominator > 0)
        {
            profile.Video.FrameRate.Numerator = props.FrameRate.Numerator;
            profile.Video.FrameRate.Denominator = props.FrameRate.Denominator;
        }

        string temporary = Path.Combine(Path.GetDirectoryName(output)!, ".maybi-" + Guid.NewGuid().ToString("N") + ".mp4");
        var composition = new MediaComposition();
        try
        {
            using (File.Open(temporary, FileMode.CreateNew, FileAccess.Write)) { }
            var target = await StorageFile.GetFileFromPathAsync(temporary).AsTask(cancellation).ConfigureAwait(false);
            composition.Clips.Add(clip);
            var result = await composition.RenderToFileAsync(target, MediaTrimmingPreference.Precise, profile)
                .AsTask(cancellation, progress).ConfigureAwait(false);
            if (result != TranscodeFailureReason.None || new FileInfo(temporary).Length == 0)
                throw new NotSupportedException(result.ToString());
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, output);
        }
        finally
        {
            composition.Clips.Clear();
            try { File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
