using System;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MayBi;

internal interface ISceneSound : IDisposable
{
    // Sound since the last call as the scene renderer takes it, or null while it is silent.
    string? Next();
}

// The last half second of what the computer plays, as 48 kHz stereo with 16 bits.
internal sealed class SceneSoundBuffer
{
    // The renderer looks at 4096 stereo frames at once, so older sound is of no use to it.
    internal const int Rate = 48000, Window = 4096;
    private readonly short[] ring = new short[Rate];
    private const int Frames = Rate / 2;
    private long written, loud = -Window - 1;
    private float left, right;
    private double phase;

    internal void Add(ReadOnlySpan<byte> data, int rate, int channels, int bytes, bool floating)
    {
        double step = rate / (double)Rate;
        int second = channels > 1 ? bytes : 0;
        lock (ring)
            for (int at = 0; at + bytes * channels <= data.Length; at += bytes * channels)
            {
                float nextLeft = Sample(data[at..], bytes, floating), nextRight = Sample(data[(at + second)..], bytes, floating);
                for (; phase < 1; phase += step)
                {
                    int slot = (int)(written % Frames) * 2;
                    ring[slot] = Pack(left + (nextLeft - left) * phase);
                    ring[slot + 1] = Pack(right + (nextRight - right) * phase);
                    if (ring[slot] != 0 || ring[slot + 1] != 0) loud = written;
                    written++;
                }
                phase--;
                (left, right) = (nextLeft, nextRight);
            }
    }

    internal string? Read(ref long position)
    {
        short[] part;
        lock (ring)
        {
            long start = Math.Max(position, written - Window);
            position = written;
            // Programs that are silent often keep sending zeros. The renderer falls silent by itself.
            if (start >= written || written - loud > Window) return null;
            part = new short[(written - start) * 2];
            for (int i = 0; i < part.Length; i++) part[i] = ring[((start + i / 2) % Frames + Frames) % Frames * 2 + i % 2];
        }
        return Convert.ToBase64String(MemoryMarshal.AsBytes<short>(part));
    }

    private static short Pack(double value) => double.IsFinite(value) ? (short)(Math.Clamp(value, -1, 1) * short.MaxValue) : (short)0;
    private static float Sample(ReadOnlySpan<byte> at, int bytes, bool floating) => floating ? BitConverter.ToSingle(at) : bytes switch
    {
        2 => BitConverter.ToInt16(at) / 32768f,
        3 => ((at[0] | at[1] << 8 | at[2] << 16) << 8) / 2147483648f,
        _ => BitConverter.ToInt32(at) / 2147483648f
    };
}

// One capture of the default output for all scenes. It runs only while a scene that looks at the sound
// is playing, stays in memory, and follows the person to another output device.
internal sealed class SceneSound : ISceneSound
{
    private static readonly object sync = new();
    private static readonly TimeSpan check = TimeSpan.FromSeconds(2);
    private static SceneSoundBuffer buffer = new();
    private static WasapiLoopbackCapture? capture;
    private static MMDevice? device;
    private static Timer? timer;
    private static int listeners, failures;
    private static volatile bool stopped;
    internal static Action<Exception>? Report { get; set; }

    private readonly SceneSoundBuffer source;
    private long position;
    private bool disposed;

    private SceneSound(SceneSoundBuffer source) => this.source = source;

    internal static ISceneSound Listen()
    {
        lock (sync)
        {
            if (listeners++ == 0)
            {
                buffer = new();
                failures = 0;
                timer = new Timer(_ => Watch(), null, TimeSpan.Zero, check);
            }
            return new SceneSound(buffer);
        }
    }

    public string? Next() => source.Read(ref position);

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        lock (sync)
        {
            if (--listeners > 0) return;
            timer?.Dispose();
            timer = null;
            Close();
        }
    }

    private static void Watch()
    {
        // The last look can still be running, for example while Windows starts the audio service.
        if (!Monitor.TryEnter(sync)) return;
        try
        {
            if (listeners == 0) return;
            using var outputs = new MMDeviceEnumerator();
            if (!outputs.HasDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)) { Close(); return; }
            var output = outputs.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            if (capture != null && !stopped && device?.ID == output.ID) { output.Dispose(); return; }
            Close();
            device = output;
            Open(output);
            failures = 0;
            timer?.Change(check, check);
        }
        catch (Exception error)
        {
            Close();
            if (failures++ == 0) Report?.Invoke(error);
            timer?.Change(TimeSpan.FromMilliseconds(Math.Max(check.TotalMilliseconds, AudioCaptureDiagnostics.RetryDelay(failures))), check);
        }
        finally { Monitor.Exit(sync); }
    }

    private static void Open(MMDevice output)
    {
        stopped = false;
        var opened = capture = new WasapiLoopbackCapture(output);
        var format = opened.WaveFormat;
        int bytes = format.BitsPerSample / 8;
        bool floating = format.Encoding == WaveFormatEncoding.IeeeFloat ||
            format is WaveFormatExtensible extended && extended.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71");
        if (!AudioCaptureDiagnostics.SupportedFormat(format.BitsPerSample, format.Channels, floating))
            throw new NotSupportedException("Unsupported output sample format.");
        var target = buffer;
        opened.DataAvailable += (_, sound) => target.Add(sound.Buffer.AsSpan(0, sound.BytesRecorded), format.SampleRate, format.Channels, bytes, floating);
        opened.RecordingStopped += (_, _) => { if (ReferenceEquals(capture, opened)) stopped = true; };
        opened.StartRecording();
    }

    private static void Close()
    {
        var (old, output) = (capture, device);
        capture = null;
        device = null;
        try { old?.StopRecording(); old?.Dispose(); }
        catch (Exception error) when (error is COMException or InvalidOperationException) { }
        output?.Dispose();
    }
}
