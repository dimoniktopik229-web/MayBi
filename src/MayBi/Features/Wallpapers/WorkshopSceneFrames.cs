using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

// The optional renderer owns simulation and GPU resources. MayBi receives one
// bounded, top-down BGRA frame at a time through a private process pipe.
internal sealed class WorkshopSceneFrames : IDisposable
{
    private readonly Process process;
    private readonly Stream output;
    private readonly Task<string> diagnostics;
    private int disposed;
    internal int ProcessId => process.Id;

    internal WorkshopSceneFrames(string executable, string source, string assets, int width, int height, int fps)
    {
        if (width is < 1 or > 1920 || height is < 1 or > 1080 || fps is < 1 or > 60)
            throw new ArgumentOutOfRangeException(nameof(width), "Unsupported scene frame size or rate.");
        var start = new ProcessStartInfo(Path.GetFullPath(executable))
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executable))!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (string part in new[] { "--scene", Path.GetFullPath(source), "--assets",
            string.IsNullOrWhiteSpace(assets) ? "" : Path.GetFullPath(assets),
            "--width", width.ToString(CultureInfo.InvariantCulture), "--height", height.ToString(CultureInfo.InvariantCulture),
            "--fps", fps.ToString(CultureInfo.InvariantCulture) })
            start.ArgumentList.Add(part);
        process = Process.Start(start) ?? throw new InvalidOperationException(Localization.Text("The MayBi scene renderer could not start."));
        output = process.StandardOutput.BaseStream;
        diagnostics = ReadDiagnostics(process.StandardError);
    }

    internal async Task ReadAsync(Memory<byte> frame, TimeSpan timeout, CancellationToken cancellation)
    {
        try
        {
            await output.ReadExactlyAsync(frame, cancellation).AsTask().WaitAsync(timeout, cancellation).ConfigureAwait(false);
        }
        catch (EndOfStreamException ex)
        {
            string tail = diagnostics.IsCompletedSuccessfully ? diagnostics.Result : "";
            if (tail.Length == 0)
                try { tail = await diagnostics.WaitAsync(TimeSpan.FromMilliseconds(300), cancellation).ConfigureAwait(false); }
                catch (TimeoutException) { }
            throw new InvalidDataException(Localization.Text("The MayBi scene renderer stopped before sending a complete frame."),
                tail.Length == 0 ? ex : new InvalidDataException(tail.Trim(), ex));
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException(Localization.Text("The MayBi scene renderer timed out."), ex);
        }
    }

    private static async Task<string> ReadDiagnostics(StreamReader error)
    {
        var tail = new StringBuilder(4096);
        var buffer = new char[1024];
        try
        {
            while (await error.ReadAsync(buffer.AsMemory()).ConfigureAwait(false) is int count && count > 0)
            {
                tail.Append(buffer, 0, count);
                if (tail.Length > 4096) tail.Remove(0, tail.Length - 4096);
            }
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException) { }
        return tail.ToString();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        finally
        {
            output.Dispose();
            process.Dispose();
        }
    }
}
