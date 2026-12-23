using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace MayBi;

// The optional renderer owns simulation and GPU resources. MayBi receives one
// bounded, top-down BGRA frame at a time through a private process pipe.
internal sealed class WorkshopSceneFrames : IDisposable
{
    private readonly Process process;
    private readonly Stream output;
    private readonly Task<string> diagnostics;
    private readonly Task propertyDelivery;
    private int disposed;
    internal int ProcessId => process.Id;

    internal WorkshopSceneFrames(string executable, string source, string assets, int width, int height, int fps,
        IReadOnlyDictionary<string, JsonElement>? properties = null, double? diagnosticEpochMilliseconds = null)
    {
        if (!WallpaperRenderOptions.IsSupportedFrame(width,height) || fps is < 1 or > 120)
            throw new ArgumentOutOfRangeException(nameof(width), "Unsupported scene frame size or rate.");
        string propertyJson = SerializeProperties(properties);
        var start = new ProcessStartInfo(Path.GetFullPath(executable))
        {
            WorkingDirectory = Path.GetDirectoryName(Path.GetFullPath(executable))!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = propertyJson.Length > 0,
            StandardInputEncoding = propertyJson.Length > 0 ? new UTF8Encoding(false) : null
        };
        foreach (string part in new[] { "--scene", Path.GetFullPath(source), "--assets",
            string.IsNullOrWhiteSpace(assets) ? "" : Path.GetFullPath(assets),
            "--width", width.ToString(CultureInfo.InvariantCulture), "--height", height.ToString(CultureInfo.InvariantCulture),
            "--fps", fps.ToString(CultureInfo.InvariantCulture) })
            start.ArgumentList.Add(part);
        if (propertyJson.Length > 0) start.ArgumentList.Add("--properties-stdin");
        if (diagnosticEpochMilliseconds is { } epoch)
        {
            if (!double.IsFinite(epoch) || epoch < 0 || epoch > 32503680000000)
                throw new ArgumentOutOfRangeException(nameof(diagnosticEpochMilliseconds));
            start.ArgumentList.Add("--epoch-ms"); start.ArgumentList.Add(epoch.ToString(CultureInfo.InvariantCulture));
        }
        process = Process.Start(start) ?? throw new InvalidOperationException(Localization.Text("The MayBi scene renderer could not start."));
        RendererJob.Attach(process);
        output = process.StandardOutput.BaseStream;
        diagnostics = ReadDiagnostics(process.StandardError);
        propertyDelivery = propertyJson.Length == 0 ? Task.CompletedTask : DeliverPropertiesAsync(process.StandardInput, propertyJson);
    }

    internal static string SerializeProperties(IReadOnlyDictionary<string, JsonElement>? properties)
    {
        if (properties == null || properties.Count == 0) return "";
        if (properties.Count > 512) throw new InvalidDataException(Localization.Text("Too many scene properties."));
        foreach (var pair in properties)
            if (string.IsNullOrEmpty(pair.Key) || Encoding.UTF8.GetByteCount(pair.Key) > 256 ||
                pair.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False or JsonValueKind.Number or JsonValueKind.String) ||
                pair.Value.ValueKind == JsonValueKind.String && (pair.Value.GetString()?.Length ?? 0) > 4096 ||
                pair.Value.ValueKind == JsonValueKind.Number && (!pair.Value.TryGetDouble(out double number) || !double.IsFinite(number)))
                throw new InvalidDataException(Localization.Text("Unsupported scene property value."));
        string json = JsonSerializer.Serialize(properties);
        if (Encoding.UTF8.GetByteCount(json) > 48 * 1024) throw new InvalidDataException(Localization.Text("Scene properties exceed 48 KiB."));
        return json;
    }

    private static async Task DeliverPropertiesAsync(StreamWriter input, string json)
    {
        try { await input.WriteLineAsync(json).ConfigureAwait(false); await input.FlushAsync().ConfigureAwait(false); }
        finally { input.Dispose(); }
    }

    internal async Task ReadAsync(Memory<byte> frame, TimeSpan timeout, CancellationToken cancellation)
    {
        try
        {
            await propertyDelivery.WaitAsync(timeout, cancellation).ConfigureAwait(false);
            await ReadFrameAsync(output,frame,diagnostics,timeout,cancellation).ConfigureAwait(false);
        }
        catch (TimeoutException ex)
        {
            throw new TimeoutException(Localization.Text("The MayBi scene renderer timed out."), ex);
        }
    }

    internal static async Task ReadFrameAsync(Stream output,Memory<byte> frame,Task<string> diagnostics,TimeSpan timeout,CancellationToken cancellation)
    {
        try
        {
            await output.ReadExactlyAsync(frame, cancellation).AsTask().WaitAsync(timeout, cancellation).ConfigureAwait(false);
        }
        catch (IOException ex)
        {
            string tail = diagnostics.IsCompletedSuccessfully ? diagnostics.Result : "";
            if (tail.Length == 0)
                try { tail = await diagnostics.WaitAsync(TimeSpan.FromMilliseconds(300), cancellation).ConfigureAwait(false); }
                catch (TimeoutException) { }
            throw new InvalidDataException(Localization.Text("The MayBi scene renderer stopped before sending a complete frame."),
                tail.Length == 0 ? ex : new InvalidDataException(tail.Trim(), ex));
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

    // Renderers belong to a job that Windows closes with MayBi, so a crash or a forced exit
    // never leaves a renderer holding the GPU. The handle stays open for the life of the process.
    internal static class RendererJob
    {
        private static readonly Lazy<SafeFileHandle?> job = new(Create, LazyThreadSafetyMode.ExecutionAndPublication);
        internal static bool Attach(Process process)
        {
            var handle = job.Value;
            // Without a job the renderer still exits when MayBi's end of the frame pipe closes.
            return handle != null && AssignProcessToJobObject(handle, process.Handle);
        }
        private static SafeFileHandle? Create()
        {
            var handle = CreateJobObject(IntPtr.Zero, null);
            if (handle.IsInvalid) { handle.Dispose(); return null; }
            var limits = new JobLimits();
            limits.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
            if (SetInformationJobObject(handle, 9, ref limits, (uint)Marshal.SizeOf<JobLimits>())) return handle;
            handle.Dispose();
            return null;
        }
        [StructLayout(LayoutKind.Sequential)] private struct BasicLimits { public long ProcessTime, JobTime; public uint LimitFlags; public UIntPtr MinWorkingSet, MaxWorkingSet; public uint ActiveProcessLimit; public UIntPtr Affinity; public uint PriorityClass, SchedulingClass; }
        [StructLayout(LayoutKind.Sequential)] private struct IoCounters { public ulong ReadOperations, WriteOperations, OtherOperations, ReadBytes, WriteBytes, OtherBytes; }
        [StructLayout(LayoutKind.Sequential)] private struct JobLimits { public BasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string? name);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetInformationJobObject(SafeFileHandle job, int infoClass, ref JobLimits info, uint size);
        [DllImport("kernel32.dll", SetLastError = true)][return: MarshalAs(UnmanagedType.Bool)] private static extern bool AssignProcessToJobObject(SafeFileHandle job, IntPtr process);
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
