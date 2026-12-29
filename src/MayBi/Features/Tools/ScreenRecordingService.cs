using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using ScreenRecorderLib;
using Forms = System.Windows.Forms;

namespace MayBi;

internal sealed record CaptureSource(string Title, string? Display, IntPtr Window, Rectangle Bounds)
{
    public override string ToString() => Title;
}
internal sealed record CaptureRecordingOptions(bool Limit720p, int Fps, bool SystemAudio, bool Microphone,
    int Quality = 85, int BitrateMbps = 0, string Codec = "H264", string SystemEndpoint = "", string MicrophoneEndpoint = "", int MaximumHeight = 0,
    bool Pointer = true, bool MicrophoneAuto = false, int MicrophoneVolume = 100, int GifRate = 0)
{
    // A GIF has no sound, keeps to 720 lines and takes its frames from the video that is written beside it.
    internal CaptureRecordingOptions Ready() => GifRate <= 0 ? this : this with { Limit720p = true, Fps = GifRate <= 10 ? 24 : 30, SystemAudio = false, Microphone = false, Codec = "H264" };
}
// Path is where the file really lies. HasVideo is true only for a finished new recording, also when it kept its temporary name.
internal sealed record CaptureRecordingResult(string Path, string? Error, bool HasVideo = false);
internal enum RecordingKept { Nothing, Temporary, Published }

// Native Media Foundation owns capture, composition and encoding on its worker threads.
// Each source is created only after the user has chosen it and pressed Record.
internal sealed class ScreenRecordingService : IDisposable
{
    private readonly SemaphoreSlim commands = new(1, 1);
    private Recorder? recorder;
    private FileStream? output;
    private string outputPath = "";
    private GifRecording? gif;
    internal bool IsGif => gif != null;
    // The video is written beside the chosen file and takes its name only once a recording has run,
    // so a start that fails or is cancelled leaves an existing video as it was.
    internal string WritingPath { get; private set; } = "";
    private bool recorded;
    private string? finalizeError;
    // The outcome once the file is closed and named; the recorder's own report knows nothing of the name.
    private CaptureRecordingResult? settled;
    private static string NotFinalized => Localization.Text("The video could not be finalized. Try recording again.");
    private TaskCompletionSource<CaptureRecordingResult>? completion;
    private readonly Stopwatch clock = new();
    private CaptureAudioSource? microphone;
    private LoopbackAudioSource? computerSound;
    private readonly object levels = new();
    private float microphoneLevel = 1, computerLevel = 1;
    private bool microphoneOff, computerOff;
    // Null when the video was started without this track; it cannot be added on the way.
    internal bool? SoundOn => computerSound == null ? null : !computerOff;
    internal bool? MicrophoneOn => microphone == null ? null : !microphoneOff;
    // The real size and rate of the running video, also after the compatibility retry.
    internal string Quality { get; private set; } = "";
    private MicrophoneListener? voice;
    private int disposed;
    internal TimeSpan Elapsed => clock.Elapsed;
    internal bool IsPaused { get; private set; }
    internal bool IsRecording { get; private set; }
    internal bool UsedCompatibilityMode { get; private set; }
    // Set only by owned-window operation diagnostics; ordinary recordings keep
    // native tracing disabled and never create a diagnostic log.
    internal string? DiagnosticNativeLogPath { get; set; }
    internal Task<CaptureRecordingResult> Finished => completion?.Task ?? Task.FromResult(new CaptureRecordingResult("", null));
    internal static IReadOnlyList<CaptureSource> Displays() => Forms.Screen.AllScreens.Select((s, i) => new CaptureSource(Localization.Text("Display") + " " + (i + 1) + (s.Primary ? " · " + Localization.Text("Primary") : ""), s.DeviceName, IntPtr.Zero, s.Bounds)).ToArray();
    internal static IReadOnlyList<CaptureSource> Windows() => Recorder.GetWindows().Where(w => !string.IsNullOrWhiteSpace(w.Title)).Select(w =>
    {
        GetWindowRect(w.Handle, out var r); return new CaptureSource(w.Title, null, w.Handle, Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
    }).Where(w => w.Bounds.Width > 1 && w.Bounds.Height > 1).ToArray();

    internal async Task Start(CaptureSource source, CaptureRecordingOptions options, string path, CancellationToken token)
    {
        await commands.WaitAsync(token);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed)!=0,this);
            if (recorder != null) throw new InvalidOperationException("A recording is already running.");
            options = options.Ready();
            UsedCompatibilityMode = false; clock.Reset();
            try { await Begin(source, options, path, true, token); }
            catch (Exception) when (!token.IsCancellationRequested)
            {
                await Release();
                // H.265 often has no software encoder in Windows, so the retry always writes H.264.
                // Retrying changes only encoding parameters, never the selected area or audio consent.
                UsedCompatibilityMode = true;
                await Begin(source, options with { Limit720p = true, Fps = 30, Codec = options.Codec == "H265" ? "H264" : options.Codec }, path, false, token);
            }
            recorded = true;
            IsRecording = true; IsPaused = false; clock.Start();
            if (options.Microphone && options.MicrophoneAuto) FollowVoice(options.MicrophoneEndpoint);
        }
        catch { await Release(); throw; }
        finally { commands.Release(); }
    }

    private async Task Begin(CaptureSource source, CaptureRecordingOptions options, string path, bool hardware, CancellationToken token)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        completion = new(TaskCreationOptions.RunContinuationsAsynchronously); var done = completion;
        await Task.Run(() =>
        {
            var settings = CreateOptions(source, options, hardware);
            if (DiagnosticNativeLogPath is string nativeLogPath)
            {
                GetWindowThreadProcessId(source.Window,out uint ownerProcess);
                if (!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics") || source.Window == IntPtr.Zero || ownerProcess != Environment.ProcessId)
                    throw new InvalidOperationException("Native capture tracing requires an owned isolated diagnostic window.");
                settings.LogOptions = new LogOptions { IsLogEnabled = true, LogFilePath = Path.GetFullPath(nativeLogPath), LogSeverityLevel = LogLevel.Info };
            }
            lock (levels)
            {
                microphone = settings.AudioOptions.AudioSources.OfType<CaptureAudioSource>().FirstOrDefault(); computerSound = settings.AudioOptions.AudioSources.OfType<LoopbackAudioSource>().FirstOrDefault();
                microphoneLevel = microphone?.Volume ?? 1; computerLevel = computerSound?.Volume ?? 1; microphoneOff = computerOff = false;
            }
            Quality = options.GifRate > 0 ? MayBiTools.GifQuality(options.GifRate) : FormattableString.Invariant($"{settings.OutputOptions.OutputFrameSize.Height:0}p · {CapturePresets.Rate(options.Fps)}");
            if (options.GifRate > 0)
            {
                settings.OutputOptions.IsVideoFramePreviewEnabled = true; settings.OutputOptions.VideoFramePreviewSize = settings.OutputOptions.OutputFrameSize;
                gif = new GifRecording(Path.ChangeExtension(UnfinishedPath(path), ".gif"), options.GifRate);
            }
            var current = Recorder.CreateRecorder(settings); recorder = current;
            current.OnStatusChanged += (_, e) => { if (e.Status == RecorderStatus.Recording) started.TrySetResult(); };
            if (gif is { } writer) current.OnFrameRecorded += (_, e) => { if (e.BitmapData is { } frame && IsRecording && !IsPaused) writer.Add(frame.Data, frame.Stride, frame.Width, frame.Height, clock.Elapsed); };
            current.OnRecordingComplete += (_, e) => { clock.Stop(); IsRecording = false; done.TrySetResult(new(path, null)); started.TrySetException(new InvalidOperationException("Recording ended before it started.")); };
            current.OnRecordingFailed += (_, e) => { clock.Stop(); IsRecording = false; done.TrySetResult(new(path, e.Error)); started.TrySetException(new InvalidOperationException(e.Error)); };
            // The library's filename overload fails on existing files without
            // checking SHCreateStreamOnFileEx's HRESULT. Own a checked stream so
            // both Save dialog overwrite and a compatibility retry are reliable.
            outputPath = path; finalizeError = null; settled = null; recorded = false;
            WritingPath = UnfinishedPath(path);
            output = new FileStream(WritingPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.Read);
            current.Record(output);
        }, token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(20), token);
    }

    internal static RecorderOptions CreateOptions(CaptureSource source, CaptureRecordingOptions options, bool hardware)
    {
        var sources = new List<RecordingSourceBase>();
        if (source.Window != IntPtr.Zero)
        {
            if (!IsWindow(source.Window)) throw new InvalidOperationException("The selected window closed. Choose another source.");
            sources.Add(new WindowRecordingSource(source.Window) { IsBorderRequired = true });
        }
        else if (source.Display != null) sources.Add(new DisplayRecordingSource(source.Display) { RecorderApi = RecorderApi.WindowsGraphicsCapture, IsBorderRequired = true });
        else
        {
            foreach (var monitor in Forms.Screen.AllScreens)
            {
                var part = Rectangle.Intersect(source.Bounds, monitor.Bounds); if (part.Width <= 0 || part.Height <= 0) continue;
                sources.Add(new DisplayRecordingSource(monitor.DeviceName)
                {
                    RecorderApi = RecorderApi.WindowsGraphicsCapture, IsBorderRequired = true,
                    SourceRect = new ScreenRect(part.Left - monitor.Bounds.Left, part.Top - monitor.Bounds.Top, part.Width, part.Height),
                    Position = new ScreenPoint(part.Left - source.Bounds.Left, part.Top - source.Bounds.Top),
                    OutputSize = new ScreenSize(part.Width, part.Height), AnchorPoint = Anchor.TopLeft
                });
            }
        }
        if (sources.Count == 0) throw new InvalidOperationException("The selected source is unavailable.");
        var dimensions = OutputSize(source.Bounds.Width, source.Bounds.Height, options.Limit720p);
        if (!options.Limit720p && options.MaximumHeight is 1080 or 1440 or 2160 && dimensions.Height > options.MaximumHeight)
        {
            double scale = (double)options.MaximumHeight / dimensions.Height;
            dimensions = new(Math.Max(2, (int)(dimensions.Width * scale) / 2 * 2), options.MaximumHeight);
        }
        var audio = new List<AudioSourceBase>();
        // An empty endpoint lets the recorder resolve the default when capture starts.
        if (options.SystemAudio)
        {
            if (options.SystemEndpoint.Length > 0 && !Recorder.GetSystemAudioLoopbackDevices().Any(d => d.DeviceName == options.SystemEndpoint)) throw new InvalidOperationException("Selected output disconnected. Choose another audio device.");
            audio.Add(new LoopbackAudioSource(options.SystemEndpoint));
        }
        if (options.Microphone)
        {
            if (options.MicrophoneEndpoint.Length > 0 && !Recorder.GetSystemAudioCaptureDevices().Any(d => d.DeviceName == options.MicrophoneEndpoint)) throw new InvalidOperationException("Selected microphone disconnected. Choose another audio device.");
            audio.Add(new CaptureAudioSource(options.MicrophoneEndpoint) { Volume = options.MicrophoneAuto ? 1 : Math.Clamp(options.MicrophoneVolume, 0, 100) / 100f });
        }
        return new RecorderOptions
        {
            SourceOptions = new SourceOptions { RecordingSources = sources },
            OutputOptions = new OutputOptions { RecorderMode = RecorderMode.Video, OutputFrameSize = new ScreenSize(dimensions.Width, dimensions.Height), Stretch = StretchMode.Uniform },
            VideoEncoderOptions = new VideoEncoderOptions
            {
                Encoder = options.Codec == "H265"
                    ? new H265VideoEncoder { EncoderProfile = H265Profile.Main, BitrateMode = options.BitrateMbps > 0 ? H265BitrateControlMode.CBR : H265BitrateControlMode.Quality }
                    : new H264VideoEncoder { EncoderProfile = options.Codec == "H264Main" ? H264Profile.Main : H264Profile.High, BitrateMode = options.BitrateMbps > 0 ? H264BitrateControlMode.CBR : H264BitrateControlMode.Quality },
                Framerate = CapturePresets.Rate(options.Fps), Quality = Math.Clamp(options.Quality, 30, 100), Bitrate = options.BitrateMbps > 0 ? Math.Clamp(options.BitrateMbps, 1, 50) * 1_000_000 : 4_000_000, IsHardwareEncodingEnabled = hardware,
                // The native component waits for source frames before starting
                // the shared audio/video clock, so fixed FPS has no black pre-roll.
                IsFixedFramerate = true, IsThrottlingDisabled = false, IsMp4FastStartEnabled = true
            },
            AudioOptions = new AudioOptions { IsAudioEnabled = audio.Count > 0, AudioSources = audio, Channels = AudioChannels.Stereo, Bitrate = AudioBitrate.bitrate_192kbps },
            MouseOptions = new MouseOptions { IsMousePointerEnabled = options.Pointer, IsMouseClicksDetected = options.Pointer },
            LogOptions = new LogOptions { IsLogEnabled = false }
        };
    }
    internal static Size OutputSize(int width, int height, bool limit720p)
    {
        if (width < 2 || height < 2 || (long)width * height > 64_000_000) throw new InvalidOperationException("Choose a smaller recording area.");
        double scale = limit720p ? Math.Min(1, Math.Min(1280d / width, 720d / height)) : 1;
        return new(Math.Max(2, (int)(width * scale) / 2 * 2), Math.Max(2, (int)(height * scale) / 2 * 2));
    }
    // The recorder itself has one fixed volume for a microphone, so the level is measured beside it
    // and the volume of the running recording is moved. Losing the measurement only leaves the last volume.
    private void FollowVoice(string endpoint)
    {
        var gain = new MicrophoneGain(); float applied = 1;
        voice = new MicrophoneListener(endpoint, peak =>
        {
            float next = gain.Next(peak);
            if (Math.Abs(next - applied) < .04f || microphone is not { } source || recorder is not { } current || !IsRecording) return;
            lock (levels)
            {
                applied = microphoneLevel = next; if (microphoneOff) return;
                source.Volume = next;
                try { current.GetDynamicOptionsBuilder().SetUpdatedAudioSource(source).Apply(); }
                catch (Exception error) when (error is ObjectDisposedException or InvalidOperationException) { /* The recording is ending. */ }
            }
        }, _ => { });
    }
    // The track stays in the video and only falls silent, so it can come back at any moment.
    internal void SetSound(bool voiceTrack, bool on)
    {
        lock (levels)
        {
            AudioSourceBase? source = voiceTrack ? microphone : computerSound;
            if (source == null || recorder is not { } current || !IsRecording) return;
            source.Volume = on ? voiceTrack ? microphoneLevel : computerLevel : 0;
            current.GetDynamicOptionsBuilder().SetUpdatedAudioSource(source).Apply();
            if (voiceTrack) microphoneOff = !on; else computerOff = !on;
        }
    }
    internal async Task TogglePause()
    {
        await commands.WaitAsync(); try
        {
            if (recorder == null || !IsRecording) return;
            await Task.Run(() => { if (IsPaused) recorder.Resume(); else recorder.Pause(); });
            IsPaused = !IsPaused; if (IsPaused) clock.Stop(); else clock.Start();
        }
        finally { commands.Release(); }
    }
    internal async Task<CaptureRecordingResult> Stop()
    {
        CaptureRecordingResult result;
        await commands.WaitAsync(); try
        {
            // Stop is also used after a terminal callback and may be repeated.
            // Preserve its result after cleanup instead of turning a failed
            // recording into a successful save on the next Stop.
            if (recorder == null) return settled ?? (completion?.Task is { IsCompletedSuccessfully: true } finished ? finished.Result : new(outputPath, NotFinalized));
            await Task.Run(() => recorder.Stop()); clock.Stop();
            // A timeout cannot interrupt native finalization. Disposing an
            // active native manager suppresses its terminal callback while
            // still waiting for the same worker, losing the eventual result.
            // Retain ownership until that callback, then release normally.
            // Bound the wait: a native recorder that never reports completion
            // must not leave Stop/Pause/Start waiting on this gate forever.
            var completed = Finished;
            if (await Task.WhenAny(completed, Task.Delay(TimeSpan.FromMinutes(2))) != completed)
                return new(outputPath, finalizeError = NotFinalized);
            result = await completed;
        }
        finally { try { await Release(); } finally { commands.Release(); } }
        // Release names the file, which can fail after the recorder itself succeeded.
        return settled ?? result;
    }
    private async Task Release()
    {
        voice?.Dispose(); voice = null; lock (levels) { microphone = null; computerSound = null; }
        var old = recorder; recorder = null;
        var stream=output;output=null;
        try { await ReleaseResources(()=>old==null?Task.CompletedTask:Task.Run(() => { try { old.Stop(); } finally { old.Dispose(); } }),stream,()=>{IsRecording=IsPaused=false;clock.Stop();}); }
        finally
        {
            if (stream != null)
            {
                string? failure = finalizeError ?? (completion?.Task is { IsCompletedSuccessfully: true } done ? done.Result.Error : NotFinalized);
                bool saved = failure == null;
                string written = WritingPath, target = outputPath;
                if (gif is { } picture)
                {
                    gif = null;
                    bool whole = await FinishGif(picture, clock.Elapsed) && new FileInfo(picture.WritingPath) is { Exists: true, Length: > 0 };
                    // The video is only the source of the GIF. It stays when the GIF did not work out.
                    if (whole) { DeleteQuietly(WritingPath); written = picture.WritingPath; }
                    else
                    {
                        DeleteQuietly(picture.WritingPath);
                        target = Path.ChangeExtension(outputPath, ".mp4");
                        failure ??= Localization.Text("The GIF could not be made, the video is in the recordings folder.");
                    }
                }
                // A name nobody chose must not replace a video that is already there.
                var kept = KeepRecording(written, target, recorded, saved && target == outputPath);
                if (saved && kept.State == RecordingKept.Nothing) failure = NotFinalized;
                else if (saved && kept.State == RecordingKept.Temporary) failure = Localization.Text("The video could not take the chosen name. It is saved here:") + " " + kept.Path;
                settled = new(kept.Path, finalizeError = failure, saved && kept.State != RecordingKept.Nothing);
            }
            else if (gif is { } unused) { gif = null; await FinishGif(unused, default); DeleteQuietly(unused.WritingPath); }
        }
    }
    private static async Task<bool> FinishGif(GifRecording picture, TimeSpan end)
    {
        try { return await picture.Finish(end); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException) { return false; }
        finally { picture.Dispose(); }
    }
    private static void DeleteQuietly(string path) { try { File.Delete(path); } catch (Exception error) when (error is IOException or UnauthorizedAccessException) { /* An unfinished file is left behind. */ } }
    internal static string UnfinishedPath(string path) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!,
        Path.GetFileNameWithoutExtension(path) + ".unfinished-" + Guid.NewGuid().ToString("N")[..8] + ".mp4");
    // Says whether the file got the chosen name, still lies under its temporary one, or holds nothing new, and where it is.
    // A broken recording never replaces a video that was already there.
    internal static (RecordingKept State, string Path) KeepRecording(string written, string path, bool recorded, bool saved)
    {
        try
        {
            var file = new FileInfo(written);
            if (!file.Exists) return (RecordingKept.Nothing, path);
            if (!recorded || file.Length == 0) { DeleteQuietly(written); return (RecordingKept.Nothing, path); }
            if (!saved && File.Exists(path)) return (RecordingKept.Temporary, written);
            File.Move(written, path, true);
            return (RecordingKept.Published, path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return File.Exists(written) ? (RecordingKept.Temporary, written) : (RecordingKept.Nothing, path); }
    }
    // Native failure must never leave a video locked or an activity running.
    internal static async Task ReleaseResources(Func<Task> releaseRecorder,Stream? stream,Action reset)
    {
        try { await releaseRecorder(); }
        finally { try { if(stream!=null)await stream.DisposeAsync(); } finally { reset(); } }
    }
    // Quitting MayBi finishes the file while the interface still answers. After the deadline the process
    // goes on closing instead of waiting a second time in Dispose.
    internal async Task FinishBeforeExit(Task saving, TimeSpan deadline)
    {
        if (await Task.WhenAny(saving, Task.Delay(deadline)) != saving) Interlocked.Exchange(ref disposed, 1);
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposed,1)!=0)return;
        // Only an active recording needs finalizing; otherwise never block the caller (often the UI thread).
        if(recorder==null)return;
        try { Task.Run(Stop).Wait(TimeSpan.FromSeconds(35)); }
        catch { /* A failed recorder has no further usable output. */ }
    }
    [StructLayout(LayoutKind.Sequential)] private struct NativeRect { internal int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
}
