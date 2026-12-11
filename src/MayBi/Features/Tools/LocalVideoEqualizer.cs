using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// Preparation is explicit: normal playback never launches an encoder.
internal static class LocalVideoEqualizer
{
    internal sealed record Options(double BassDb = 0, double MidDb = 0, double TrebleDb = 0)
    {
        internal bool IsFlat => BassDb == 0 && MidDb == 0 && TrebleDb == 0;
    }

    internal static Options Preset(string id) => id switch
    {
        "Flat" => new(),
        "Bass" => new(6, 0, -2),
        "Voice" => new(-4, 4, 2),
        "Bright" => new(-2, 0, 5),
        _ => throw new ArgumentException("Unknown equalizer preset.", nameof(id))
    };

    // Release the player's media source before disposing the lease (Windows holds open media files).
    internal sealed class Lease(string path, string? directory) : IDisposable
    {
        internal string Path { get; } = path;
        public void Dispose()
        {
            if (directory == null) return;
            try { File.Delete(Path); Directory.Delete(directory); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }

    private const long MaximumBytes = 2L * 1024 * 1024 * 1024;
    private static readonly SemaphoreSlim PreparationSlot = new(1, 1);

    internal static async Task<Lease> PrepareAsync(string source, Options options, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(options);
        Validate(options);
        source = Path.GetFullPath(source);
        cancellation.ThrowIfCancellationRequested();
        if (!File.Exists(source)) throw new FileNotFoundException("Video source was not found.", source);
        if (options.IsFlat) return new Lease(source, null);
        if (new FileInfo(source).Length > MaximumBytes)
            throw new NotSupportedException("Equalizer preparation is limited to videos smaller than 2 GiB.");
        await PreparationSlot.WaitAsync(cancellation).ConfigureAwait(false);
        string? directory = null;
        try
        {
            string encoder = await BundledFFmpeg.GetPathAsync(cancellation).ConfigureAwait(false)
                ?? throw new NotSupportedException("The bundled audio encoder is unavailable.");
            directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "MayBi-video-eq-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            string output = System.IO.Path.Combine(directory, "playback.mp4");
            var info = new ProcessStartInfo(encoder)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(encoder)!
            };
            // Require an audio track. Copy the original compressed video bitstream unchanged.
            foreach (string argument in new[] { "-nostdin", "-hide_banner", "-loglevel", "error", "-n",
                "-protocol_whitelist", "file,pipe", "-i", source, "-map", "0:v:0", "-map", "0:a:0",
                "-sn", "-dn", "-c:v", "copy", "-af", AudioFilter(options), "-c:a", "aac", "-b:a", "192k",
                "-threads", "2", "-fs", MaximumBytes.ToString(CultureInfo.InvariantCulture), output })
                info.ArgumentList.Add(argument);
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            budget.CancelAfter(TimeSpan.FromMinutes(20));
            using var process = new Process { StartInfo = info };
            if (!process.Start()) throw new IOException("The audio encoder did not start.");
            using var stop = budget.Token.Register(() => Stop(process));
            Task<string> errors = DrainAsync(process.StandardError);
            await process.WaitForExitAsync().ConfigureAwait(false);
            string failure = await errors.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            if (budget.IsCancellationRequested) throw new TimeoutException("Audio equalizer preparation exceeded its time limit.");
            long size = File.Exists(output) ? new FileInfo(output).Length : 0;
            // FFmpeg's -fs can produce a successful but truncated file; never publish it.
            if (size >= MaximumBytes - 1024 * 1024)
                throw new IOException("Equalizer output reached its 2 GiB temporary-file limit.");
            if (process.ExitCode != 0 || size < 32)
                throw new IOException("Audio equalizer preparation failed. " + failure);
            cancellation.ThrowIfCancellationRequested();
            var lease = new Lease(output, directory);
            directory = null;
            return lease;
        }
        finally
        {
            if (directory != null) new Lease(System.IO.Path.Combine(directory, "playback.mp4"), directory).Dispose();
            PreparationSlot.Release();
        }
    }

    internal static string AudioFilter(Options options)
    {
        Validate(options);
        // Reserve headroom for boosts; do not auto-normalize away intentional cuts.
        double headroom = Math.Max(0, options.BassDb) + Math.Max(0, options.MidDb) + Math.Max(0, options.TrebleDb);
        return "volume=" + N(-headroom) + "dB,bass=g=" + N(options.BassDb) + ":f=120:w=0.5," +
            "equalizer=f=1000:t=o:w=1:g=" + N(options.MidDb) + ",treble=g=" + N(options.TrebleDb) + ":f=6000:w=0.5";
    }

    private static void Validate(Options options)
    {
        foreach (double gain in new[] { options.BassDb, options.MidDb, options.TrebleDb })
            if (!double.IsFinite(gain) || gain < -12 || gain > 12)
                throw new ArgumentOutOfRangeException(nameof(options), "Equalizer gains must be between -12 and +12 dB.");
    }
    private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static void Stop(Process process)
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception error) when (error is InvalidOperationException or Win32Exception) { }
    }
    private static async Task<string> DrainAsync(StreamReader reader)
    {
        var buffer = new char[2048]; var result = new StringBuilder(); int count;
        while ((count = await reader.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            result.Append(buffer, 0, count);
            if (result.Length > 8192) result.Remove(0, result.Length - 8192);
        }
        return result.ToString().Trim();
    }
}
