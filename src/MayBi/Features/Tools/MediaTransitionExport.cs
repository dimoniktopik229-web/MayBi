using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media.Editing;
using Windows.Storage;

namespace MayBi;

internal static class MediaTransitionExport
{
    internal static async Task WriteAsync(string first, string second, TimeSpan firstIn, TimeSpan firstOut,
        TimeSpan secondIn, TimeSpan secondOut, string ffmpeg, string destination, double seconds, string transition,
        CancellationToken cancellation, IProgress<double>? progress = null)
    {
        first = Path.GetFullPath(first); second = Path.GetFullPath(second); ffmpeg = Path.GetFullPath(ffmpeg);
        string output = Path.GetFullPath(destination);
        if (!LocalMiniPlayerWindow.IsLocalFile(first) || !LocalMiniPlayerWindow.IsLocalFile(second) || !LocalMiniPlayerWindow.IsLocalFile(ffmpeg) ||
            !Path.GetFileName(ffmpeg).Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(L("Choose two local videos and your ffmpeg.exe."));
        if (!Path.GetExtension(output).Equals(".mp4", StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(L("Choose an MP4 destination."));
        if (File.Exists(output)) throw new IOException(L("Choose a new file name to save a copy."));
        if (transition is not ("fade" or "fadeblack" or "wipeleft")) throw new ArgumentException(L("Choose a supported transition."));
        cancellation.ThrowIfCancellationRequested();
        var a = await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(first).AsTask(cancellation)).AsTask(cancellation);
        var b = await MediaClip.CreateFromFileAsync(await StorageFile.GetFileFromPathAsync(second).AsTask(cancellation)).AsTask(cancellation);
        double da = Range(firstIn, firstOut, a.OriginalDuration), db = Range(secondIn, secondOut, b.OriginalDuration);
        if (!double.IsFinite(seconds) || seconds < .1 || seconds > 5 || seconds >= Math.Min(da, db))
            throw new ArgumentException(L("The transition must last at least 0.1 seconds and be shorter than both clips."));
        var geometry = a.GetVideoEncodingProperties(); var other = b.GetVideoEncodingProperties();
        if (geometry.Width < 2 || geometry.Height < 2 || other.Width < 2 || other.Height < 2) throw new ArgumentException(L("Both sources must contain video."));
        double factor = Math.Min(1, Math.Min(1920d / geometry.Width, 1080d / geometry.Height));
        int width = Math.Max(2, (int)(geometry.Width * factor) / 2 * 2), height = Math.Max(2, (int)(geometry.Height * factor) / 2 * 2);
        string Video(int index, TimeSpan from, double duration) => $"[{index}:v:0]trim=start={N(from.TotalSeconds)}:duration={N(duration)},setpts=PTS-STARTPTS,scale={width}:{height}:force_original_aspect_ratio=decrease,pad={width}:{height}:(ow-iw)/2:(oh-ih)/2,setsar=1,fps=30,format=yuv420p,settb=AVTB[v{index}]";
        string Audio(int index, TimeSpan from, double duration, bool exists) => exists
            ? $"[{index}:a:0]atrim=start={N(from.TotalSeconds)}:duration={N(duration)},asetpts=PTS-STARTPTS,aresample=48000,aformat=sample_fmts=fltp:channel_layouts=stereo,apad,atrim=duration={N(duration)}[a{index}]"
            : $"anullsrc=r=48000:cl=stereo,atrim=duration={N(duration)},asetpts=PTS-STARTPTS[a{index}]";
        string filter = Video(0, firstIn, da) + ";" + Video(1, secondIn, db) + ";" +
            $"[v0][v1]xfade=transition={transition}:duration={N(seconds)}:offset={N(da - seconds)}[v];" +
            Audio(0, firstIn, da, a.EmbeddedAudioTracks.Count > 0) + ";" + Audio(1, secondIn, db, b.EmbeddedAudioTracks.Count > 0) + ";" +
            $"[a0][a1]acrossfade=d={N(seconds)}:c1=tri:c2=tri[a]";
        string temporary = Path.Combine(Path.GetDirectoryName(output)!, ".maybi-transition-" + Guid.NewGuid().ToString("N") + ".mp4");
        var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = Path.GetDirectoryName(ffmpeg)! };
        foreach (string arg in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-nostats", "-progress", "pipe:1", "-n", "-i", first, "-i", second,
            "-filter_complex", filter, "-map", "[v]", "-map", "[a]", "-c:v", "libx264", "-preset", "veryfast", "-crf", "20", "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "192k", "-t", N(da + db - seconds), "-map_metadata", "-1", "-movflags", "+faststart", temporary }) info.ArgumentList.Add(arg);
        try
        {
            using var process = new Process { StartInfo = info };
            if (!process.Start()) throw new IOException(L("FFmpeg did not start."));
            using var stop = cancellation.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { } });
            Task<string> errors = Drain(process.StandardError);
            Task updates = Progress(process.StandardOutput, da + db - seconds, progress);
            await process.WaitForExitAsync(); await updates; string failure = await errors;
            cancellation.ThrowIfCancellationRequested();
            if (process.ExitCode != 0 || !File.Exists(temporary) || new FileInfo(temporary).Length < 32)
                throw new IOException(L("FFmpeg could not render the transition.") + " " + failure);
            File.Move(temporary, output); progress?.Report(100);
        }
        finally { try { File.Delete(temporary); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }
    private static double Range(TimeSpan from, TimeSpan to, TimeSpan duration)
    {
        double end = Math.Min(to.TotalSeconds, duration.TotalSeconds);
        if (from < TimeSpan.Zero || end - from.TotalSeconds < .1) throw new ArgumentException(L("Choose a video interval lasting at least 0.1 seconds."));
        return end - from.TotalSeconds;
    }
    private static string L(string key) => Localization.Text(key);
    private static string N(double value) => value.ToString("0.#########", CultureInfo.InvariantCulture);
    private static async Task<string> Drain(StreamReader reader)
    {
        var result = new StringBuilder(); var buffer = new char[2048]; int count;
        while ((count = await reader.ReadAsync(buffer)) > 0) { result.Append(buffer, 0, count); if (result.Length > 8192) result.Remove(0, result.Length - 8192); }
        return result.ToString().Trim();
    }
    private static async Task Progress(StreamReader reader, double duration, IProgress<double>? progress)
    {
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal) && double.TryParse(line.AsSpan(12), NumberStyles.Float, CultureInfo.InvariantCulture, out double microseconds))
                progress?.Report(Math.Clamp(microseconds / 1_000_000 / duration * 100, 0, 99.9));
    }
}
