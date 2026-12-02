using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal sealed record WorkshopSceneRenderRequest(string Renderer, string Assets, string Source,
    string OutputRoot, int Width = 640, int Height = 360, int Fps = 30, int Seconds = 5,
    int TimeoutSeconds = 180);

internal sealed record WorkshopSceneRenderOutput(string Directory, string Frames, int Width, int Height,
    int Fps, int FrameCount, string RendererVersion);

// An explicit offline experiment. MayBi neither bundles nor discovers/downloads
// this GPL helper or Wallpaper Engine assets. Runtime rendering is a separate
// process; the selected source project is only read. This is not live scene playback.
internal static class WorkshopSceneRenderer
{
    private const long MaxRawBytes = 2L * 1024 * 1024 * 1024;

    internal static async Task<WorkshopSceneRenderOutput> RenderAsync(WorkshopSceneRenderRequest request,
        CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        if (request.Width is < 16 or > 3840 || request.Height is < 16 or > 2160 ||
            request.Fps is < 1 or > 60 || request.Seconds is < 1 or > 30 ||
            request.TimeoutSeconds is < 1 or > 1800)
            throw new InvalidDataException("Scene capture dimensions, duration, frame rate or timeout are outside the supported limits.");
        int count = checked(request.Fps * request.Seconds);
        long bytes = checked((long)request.Width * request.Height * count * 4);
        if (bytes > MaxRawBytes) throw new InvalidDataException("This scene capture would exceed the 2 GB raw-frame limit. Reduce its size or duration.");
        string renderer = RequireFile(request.Renderer, "wpe-render.exe");
        string assets = string.IsNullOrWhiteSpace(request.Assets) ? "" : Path.GetFullPath(request.Assets);
        if (assets.Length > 0 && !System.IO.Directory.Exists(assets)) throw new DirectoryNotFoundException("Select the original assets folder required by this scene renderer.");
        string source = Path.GetFullPath(request.Source);
        if (System.IO.Directory.Exists(source))
            source = File.Exists(Path.Combine(source, "scene.pkg")) ? Path.Combine(source, "scene.pkg") : Path.Combine(source, "scene.json");
        if (!File.Exists(source) || !(Path.GetExtension(source).Equals(".pkg", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(source).Equals("scene.json", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Select a scene.pkg, scene.json or its project folder.");
        string root = Path.GetFullPath(request.OutputRoot);
        string sourceFolder = Path.GetDirectoryName(source)!;
        RejectInside(root, sourceFolder);
        if (assets.Length > 0) RejectInside(root, assets);
        RejectReparseParents(root);
        System.IO.Directory.CreateDirectory(root);
        string jobDirectory = Path.Combine(root, "scene-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(jobDirectory);
        if (assets.Length == 0)
        {
            assets = Path.Combine(jobDirectory, "empty-assets");
            System.IO.Directory.CreateDirectory(assets);
        }
        string output = Path.Combine(jobDirectory, "render");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(request.TimeoutSeconds));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, timeout.Token);
        try
        {
            string version = await RunAsync(renderer, new[] { "--version" }, jobDirectory, "version", linked.Token);
            if (!version.TrimStart().StartsWith("wpe-render ", StringComparison.Ordinal))
                throw new InvalidDataException("The selected executable did not identify itself as wpe-render.");
            string job = Path.Combine(jobDirectory, "job.json");
            await File.WriteAllTextAsync(job, JsonSerializer.Serialize(new
            {
                schema_version = 1, source, assets, output_dir = output,
                width = request.Width, height = request.Height, fps_num = request.Fps, fps_den = 1,
                frames = count, warmup_frames = 0, seed = 1, raw_stdout = false, write_audio = false
            }, new JsonSerializerOptions { WriteIndented = true }), linked.Token);
            await RunAsync(renderer, new[] { "render", "--job", job }, jobDirectory, "renderer", linked.Token);
            string frames = Path.Combine(output, "frames.rgba");
            ValidateReceipt(Path.Combine(output, "result.json"), frames, count, bytes, request.Width, request.Height);
            return new(jobDirectory, frames, request.Width, request.Height, request.Fps, count, version.Trim());
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested && timeout.IsCancellationRequested)
        { throw new TimeoutException("Scene rendering exceeded its time limit. Its process was stopped; diagnostics remain in " + jobDirectory); }
    }

    internal static async Task<string> EncodeVideoAsync(WorkshopSceneRenderOutput rendered, string ffmpeg,
        CancellationToken cancellation = default)
    {
        ffmpeg = RequireFile(ffmpeg, "ffmpeg.exe");
        long expected = checked((long)rendered.Width * rendered.Height * rendered.FrameCount * 4);
        if (expected > MaxRawBytes || !File.Exists(rendered.Frames) || new FileInfo(rendered.Frames).Length != expected)
            throw new InvalidDataException("The rendered frame sequence is incomplete.");
        string target = Path.Combine(rendered.Directory, "scene-" + Guid.NewGuid().ToString("N") + ".mp4");
        string temporary = Path.ChangeExtension(target, ".partial.mp4");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, timeout.Token);
        try
        {
            await RunAsync(ffmpeg, new[] { "-nostdin", "-hide_banner", "-loglevel", "warning", "-n",
                "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", $"{rendered.Width}x{rendered.Height}",
                "-framerate", rendered.Fps.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-i", rendered.Frames, "-frames:v", rendered.FrameCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "-an", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", "-movflags", "+faststart", temporary },
                rendered.Directory, "encoder", linked.Token);
            if (!File.Exists(temporary) || new FileInfo(temporary).Length < 16)
                throw new InvalidDataException("The encoder did not produce a video.");
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, target);
            return target;
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested && timeout.IsCancellationRequested)
        { throw new TimeoutException("Scene video encoding exceeded its time limit; its process was stopped."); }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static void ValidateReceipt(string receiptPath, string frames, int count, long expectedBytes, int width, int height)
    {
        var receiptFile = new FileInfo(receiptPath);
        if (!receiptFile.Exists || receiptFile.Length > 8 * 1024 * 1024)
            throw new InvalidDataException("The renderer did not return a bounded scene receipt.");
        using var receipt = JsonDocument.Parse(File.ReadAllText(receiptPath));
        JsonElement root = receipt.RootElement;
        if (!root.TryGetProperty("status", out var status) || status.GetString() != "complete" ||
            !root.TryGetProperty("written_frames", out var written) || !written.TryGetInt64(out long total) || total != count ||
            !root.TryGetProperty("renderer_error_count", out var errors) || !errors.TryGetInt64(out long errorCount) || errorCount != 0 ||
            !root.TryGetProperty("source_script_error_count", out var scripts) || !scripts.TryGetInt64(out long scriptErrors) || scriptErrors != 0 ||
            !root.TryGetProperty("pixel_format", out var format) || format.GetString() != "rgba8" ||
            !root.TryGetProperty("readback_width", out var rw) || !rw.TryGetInt32(out int readWidth) || readWidth != width ||
            !root.TryGetProperty("readback_height", out var rh) || !rh.TryGetInt32(out int readHeight) || readHeight != height ||
            !File.Exists(frames) || new FileInfo(frames).Length != expectedBytes)
            throw new InvalidDataException("The renderer reported an incomplete or unsupported scene. Review its result and diagnostic log.");
    }

    private static async Task<string> RunAsync(string executable, string[] arguments, string working,
        string logName, CancellationToken cancellation)
    {
        var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true,
            WorkingDirectory = working, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in arguments) start.ArgumentList.Add(argument);
        // The external renderer otherwise writes shader caches to the user's profile.
        string local = Path.Combine(working, "runtime-data");
        System.IO.Directory.CreateDirectory(local);
        start.Environment["LOCALAPPDATA"] = local;
        start.Environment["TEMP"] = local;
        start.Environment["TMP"] = local;
        using var process = new Process { StartInfo = start };
        if (!process.Start()) throw new IOException("The external scene tool could not be started.");
        using var kill = cancellation.Register(() => { try { if (!process.HasExited) process.Kill(true); } catch (InvalidOperationException) { } });
        Task<string> stdout = ReadBoundedAsync(process.StandardOutput, Path.Combine(working, logName + ".stdout.log"), cancellation);
        Task<string> stderr = ReadBoundedAsync(process.StandardError, Path.Combine(working, logName + ".stderr.log"), cancellation);
        await process.WaitForExitAsync(CancellationToken.None);
        await Task.WhenAll(stdout, stderr);
        cancellation.ThrowIfCancellationRequested();
        if (process.ExitCode != 0) throw new IOException("The external scene tool exited with code " + process.ExitCode + ". " + await stderr);
        return await stdout;
    }

    private static async Task<string> ReadBoundedAsync(StreamReader input, string log, CancellationToken cancellation)
    {
        using var output = new StreamWriter(log, false, new UTF8Encoding(false));
        var excerpt = new StringBuilder(); char[] buffer = new char[4096]; int count, written = 0;
        while ((count = await input.ReadAsync(buffer.AsMemory(), cancellation)) > 0)
        {
            int keep = Math.Min(count, 1024 * 1024 - written);
            if (keep > 0) { await output.WriteAsync(buffer.AsMemory(0, keep), cancellation); written += keep; }
            int preview = Math.Min(count, 4096 - excerpt.Length);
            if (preview > 0) excerpt.Append(buffer, 0, preview);
        }
        return excerpt.ToString();
    }

    private static string RequireFile(string path, string name)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path) || !Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Select the external " + name + " executable.", path);
        return path;
    }
    private static void RejectInside(string candidate, string source)
    {
        string prefix = Path.TrimEndingDirectorySeparator(source) + Path.DirectorySeparatorChar;
        if (candidate.Equals(source, StringComparison.OrdinalIgnoreCase) || candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Choose an output folder outside the source project and renderer assets.");
    }
    private static void RejectReparseParents(string path)
    {
        for (DirectoryInfo? current = new(path); current != null; current = current.Parent)
            if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("The capture folder must not traverse directory links.");
    }
}
