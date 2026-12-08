using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

internal sealed record MediaClipEffectOptions(string Crop = "Original", double Brightness = 0, double Contrast = 1,
    double Saturation = 1, string Color = "Original", double Speed = 1, double FadeIn = 0, double FadeOut = 0,
    bool Sharpen = false);

internal static class MediaClipEffects
{
    internal static async Task WriteAsync(string source, string ffmpeg, string destination, TimeSpan? start,
        TimeSpan? end, MediaClipEffectOptions options, CancellationToken cancellation, IProgress<double>? progress = null)
    {
        source = Path.GetFullPath(source); ffmpeg = Path.GetFullPath(ffmpeg);
        string output = Path.GetFullPath(destination);
        if (!LocalMiniPlayerWindow.IsLocalFile(source) || !LocalMiniPlayerWindow.IsLocalFile(ffmpeg) ||
            !Path.GetFileName(ffmpeg).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException(Localization.Text("Choose a local video and an explicitly selected ffmpeg.exe."));
        if (!Path.GetExtension(output).Equals(".mp4", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(Localization.Text("Choose an MP4 destination."));
        if (File.Exists(output)) throw new IOException(Localization.Text("Choose a new file name to save a copy."));
        Validate(options);
        cancellation.ThrowIfCancellationRequested();
        var input = await StorageFile.GetFileFromPathAsync(source).AsTask(cancellation).ConfigureAwait(false);
        var clip = await MediaClip.CreateFromFileAsync(input).AsTask(cancellation).ConfigureAwait(false);
        double from = start?.TotalSeconds ?? 0, to = end?.TotalSeconds ?? clip.OriginalDuration.TotalSeconds;
        to = Math.Min(to, clip.OriginalDuration.TotalSeconds);
        if (!double.IsFinite(from) || !double.IsFinite(to) || from < 0 || to - from < .1)
            throw new ArgumentException(Localization.Text("Choose a video interval lasting at least 0.1 seconds."));
        double duration = (to - from) / options.Speed;
        string temporary = Path.Combine(Path.GetDirectoryName(output)!, ".maybi-effects-" + Guid.NewGuid().ToString("N") + ".mp4");
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(ffmpeg)! };
        string[] args = ["-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-n",
            "-ss", Number(from), "-i", source, "-map", "0:v:0", "-map", "0:a:0?", "-sn", "-dn",
            "-vf", VideoFilter(options, to - from), "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p"];
        foreach (string arg in args) info.ArgumentList.Add(arg);
        if (clip.EmbeddedAudioTracks.Count > 0)
        {
            info.ArgumentList.Add("-af"); info.ArgumentList.Add(AudioFilter(options, to - from));
            info.ArgumentList.Add("-c:a"); info.ArgumentList.Add("aac"); info.ArgumentList.Add("-b:a"); info.ArgumentList.Add("192k");
        }
        foreach (string arg in new[] { "-t", Number(duration), "-map_metadata", "-1", "-movflags", "+faststart", temporary }) info.ArgumentList.Add(arg);
        try
        {
            using var process = new Process { StartInfo = info };
            if (!process.Start()) throw new IOException(Localization.Text("FFmpeg did not start."));
            using var stop = cancellation.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { } });
            // Drain both streams concurrently and bound retained diagnostics.
            Task<string> errors = ReadErrors(process.StandardError);
            Task updates = ReadProgress(process.StandardOutput, duration, progress);
            await process.WaitForExitAsync().ConfigureAwait(false);
            await updates.ConfigureAwait(false);
            string failure = await errors.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || !File.Exists(temporary) || new FileInfo(temporary).Length < 32)
                throw new IOException(Localization.Text("FFmpeg could not render the selected effects.") + " " + failure);
            cancellation.ThrowIfCancellationRequested(); File.Move(temporary, output); progress?.Report(100);
        }
        finally
        {
            try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    internal static string VideoFilter(MediaClipEffectOptions options, double sourceDuration, string? previewScale = null)
    {
        Validate(options);
        var filters = new System.Collections.Generic.List<string> { "trim=duration=" + Number(sourceDuration), "setpts=(PTS-STARTPTS)/" + Number(options.Speed) };
        double aspect = options.Crop switch { "16:9" => 16d / 9, "9:16" => 9d / 16, "1:1" => 1, _ => 0 };
        if (aspect > 0) filters.Add("crop=w='trunc(min(iw,ih*" + Number(aspect) + ")/2)*2':h='trunc(min(ih,iw/" + Number(aspect) + ")/2)*2'");
        // Keep sharpening at source scale so its kernel matches the saved video.
        if (previewScale != null && !options.Sharpen && options.Color is ("Warm" or "Cool")) filters.Add(previewScale);
        double saturation = options.Color == "Monochrome" ? 0 : options.Saturation;
        filters.Add("eq=brightness=" + Number(options.Brightness) + ":contrast=" + Number(options.Contrast) + ":saturation=" + Number(saturation));
        if (options.Color == "Warm") filters.Add("colorbalance=rs=.08:bs=-.06");
        if (options.Color == "Cool") filters.Add("colorbalance=rs=-.06:bs=.08");
        if (options.Sharpen) filters.Add("unsharp=5:5:.45:3:3:0");
        AddFades(filters, options, sourceDuration / options.Speed, false);
        filters.Add("pad=ceil(iw/2)*2:ceil(ih/2)*2"); filters.Add("setsar=1");
        return string.Join(",", filters);
    }
    internal static string AudioFilter(MediaClipEffectOptions options, double sourceDuration)
    {
        Validate(options);
        var filters = new System.Collections.Generic.List<string> { "atrim=duration=" + Number(sourceDuration), "asetpts=PTS-STARTPTS" };
        double speed = options.Speed;
        while (speed < .5) { filters.Add("atempo=.5"); speed /= .5; }
        while (speed > 2) { filters.Add("atempo=2"); speed /= 2; }
        filters.Add("atempo=" + Number(speed));
        AddFades(filters, options, sourceDuration / options.Speed, true);
        return string.Join(",", filters);
    }
    private static void AddFades(System.Collections.Generic.List<string> filters, MediaClipEffectOptions options, double duration, bool audio)
    {
        string name = audio ? "afade" : "fade";
        double fadeIn = Math.Min(options.FadeIn, duration / 2), fadeOut = Math.Min(options.FadeOut, duration / 2);
        if (fadeIn > 0) filters.Add(name + "=t=in:st=0:d=" + Number(fadeIn));
        if (fadeOut > 0) filters.Add(name + "=t=out:st=" + Number(duration - fadeOut) + ":d=" + Number(fadeOut));
    }
    private static void Validate(MediaClipEffectOptions o)
    {
        if (o.Crop is not ("Original" or "16:9" or "9:16" or "1:1") || o.Color is not ("Original" or "Monochrome" or "Warm" or "Cool") ||
            !In(o.Brightness, -.5, .5) || !In(o.Contrast, .5, 2) || !In(o.Saturation, 0, 2) || !In(o.Speed, .25, 4) || !In(o.FadeIn, 0, 10) || !In(o.FadeOut, 0, 10))
            throw new ArgumentException(Localization.Text("The selected effect values are outside their supported ranges."));
    }
    private static bool In(double n, double min, double max) => double.IsFinite(n) && n >= min && n <= max;
    private static string Number(double n) => n.ToString("0.#########", CultureInfo.InvariantCulture);
    private static async Task<string> ReadErrors(StreamReader stream)
    {
        var buffer = new char[2048]; var errors = new StringBuilder(); int count;
        while ((count = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        { errors.Append(buffer, 0, count); if (errors.Length > 8192) errors.Remove(0, errors.Length - 8192); }
        return errors.ToString().Trim();
    }
    private static async Task ReadProgress(StreamReader stream, double duration, IProgress<double>? progress)
    {
        string? line;
        while ((line = await stream.ReadLineAsync().ConfigureAwait(false)) != null)
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal) && double.TryParse(line.AsSpan(12), NumberStyles.Float, CultureInfo.InvariantCulture, out double microseconds))
                progress?.Report(Math.Clamp(microseconds / 1_000_000 / duration * 100, 0, 99.9));
    }
}
