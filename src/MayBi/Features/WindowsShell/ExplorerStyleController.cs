using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MayBi;

internal sealed class ExplorerStyleController : IDisposable
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RestoreTimeout = TimeSpan.FromSeconds(8);
    private const string Off = "Explorer styling is off";
    private const string Starting = "Explorer styling is starting";
    private const string Waiting = "Waiting for a File Explorer window";
    private const string Active = "Explorer styling is active";
    private const string Restoring = "Restoring Windows Explorer appearance";
    private const string Restored = "Windows Explorer appearance restored";
    private const string UnavailableBuild = "Explorer styling is unavailable on this Windows build";
    private const string UnavailableTheme = "Explorer styling requires the dark Windows theme without high contrast";
    private const string MissingPayload = "Explorer styling component is unavailable";
    private const string Diagnostics = "Explorer styling is unavailable in diagnostics";
    private const string StartFailed = "Explorer styling could not start";
    private const string RestoreUnconfirmed = "Could not confirm restoration of Windows Explorer appearance";

    private readonly App app;
    private readonly Func<ProcessStartInfo?> createStartInfo;
    private readonly object gate = new();
    private string? unavailableStatus;
    private string status;
    private bool? lastPreference;
    private bool disposed;
    private Session? requested;
    private Task tail = Task.CompletedTask;

    internal ExplorerStyleController(App app) : this(app, CheckPrerequisites(app), () => GetStartInfo(app)) { }

    internal ExplorerStyleController(App app, nint fixtureWindow) : this(app,
        app.DiagnosticMode && fixtureWindow != 0 ? CheckSupportedPayload(app) : Diagnostics,
        () => GetStartInfo(app, fixtureWindow)) { }

    internal ExplorerStyleController(App app, string? unavailableStatus, Func<ProcessStartInfo?> createStartInfo)
    {
        this.app = app;
        this.unavailableStatus = unavailableStatus;
        this.createStartInfo = createStartInfo;
        status = unavailableStatus ?? Off;
        app.SettingsChanged += Configure;
        Configure();
    }

    internal event Action? Changed;
    internal bool IsAvailable { get { lock (gate) return unavailableStatus == null; } }
    internal string Status { get { lock (gate) return status; } }

    private void Configure()
    {
        lock (gate)
        {
            bool enable = app.Settings.ExplorerStyleEnabled && !app.Settings.ExplorerReplacementEnabled;
            if (disposed || lastPreference == enable) return;
            lastPreference = enable;
            if (!enable)
            {
                RequestRestore();
                return;
            }

            if (unavailableStatus != null || requested != null) return;
            var next = new Session();
            requested = next;
            SetStatus(Starting);
            Task previous = tail;
            // Opening a new session must wait for the previous helper to exit and confirm cleanup.
            tail = Task.Run(() => RunAfterAsync(previous, next));
        }
    }

    internal Task RestoreAsync()
    {
        lock (gate) return RequestRestore();
    }

    private Task RequestRestore()
    {
        if (requested is { } session)
        {
            requested = null;
            SetStatus(Restoring);
            session.Stop.TrySetResult();
        }
        else if (tail.IsCompleted && unavailableStatus == null && status != Restored)
            SetStatus(Off);
        return tail;
    }

    private async Task RunAfterAsync(Task previous, Session session)
    {
        await previous.ConfigureAwait(false);
        Result result = await StartSessionAsync(session).ConfigureAwait(false);
        lock (gate)
        {
            if (ReferenceEquals(requested, session)) requested = null;
            unavailableStatus ??= result switch
            {
                Result.MissingPayload => MissingPayload,
                Result.Unsupported => UnavailableBuild,
                Result.ThemeUnsupported => UnavailableTheme,
                Result.RestoreUnconfirmed => RestoreUnconfirmed,
                _ => null
            };
            if (unavailableStatus != null) SetStatus(unavailableStatus);
            else if (requested == null)
                SetStatus(result switch
                {
                    Result.Restored => Restored,
                    Result.StartFailed => session.Stop.Task.IsCompleted ? Off : StartFailed,
                    _ => Off
                });
        }
    }

    private async Task<Result> StartSessionAsync(Session session)
    {
        Process? process = null;
        try
        {
            lock (gate)
                if (!CanStart(session)) return Result.Skipped;

            ProcessStartInfo? info = createStartInfo();
            if (info == null) return Result.MissingPayload;

            lock (gate)
            {
                if (!CanStart(session)) return Result.Skipped;
                process = Process.Start(info);
            }
            if (process == null) return Result.StartFailed;

            using (process) return await RunHelperAsync(process, session).ConfigureAwait(false);
        }
        catch (Exception error) when (IsLaunchError(error))
        {
            app.Store.Log(error);
            if (process != null) return Result.RestoreUnconfirmed;
            return error is BadImageFormatException or InvalidDataException ? Result.MissingPayload : Result.StartFailed;
        }
    }

    private bool CanStart(Session session) => !disposed && unavailableStatus == null && ReferenceEquals(requested, session);

    private async Task<Result> RunHelperAsync(Process process, Session session)
    {
        using var monitor = new CancellationTokenSource();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        StreamReader? reader = null;
        bool inputClosed = false;
        try
        {
            reader = process.StandardOutput;
            Task exit = process.WaitForExitAsync(monitor.Token);
            Task<Result> output = ReadStatusAsync(reader, session, ready, monitor.Token);
            using var startup = new CancellationTokenSource();
            Task first = await Task.WhenAny(ready.Task, output, exit, session.Stop.Task,
                Task.Delay(StartupTimeout, startup.Token)).ConfigureAwait(false);
            startup.Cancel();
            if (first == ready.Task)
                await Task.WhenAny(output, exit, session.Stop.Task).ConfigureAwait(false);

            bool sendRestore = !output.IsCompletedSuccessfully || output.Result == Result.RestoreUnconfirmed;
            CloseInput(process, sendRestore);
            inputClosed = true;

            using var deadline = new CancellationTokenSource(RestoreTimeout);
            await Task.WhenAll(exit, output).WaitAsync(deadline.Token).ConfigureAwait(false);
            Result result = await output.ConfigureAwait(false);
            if (result == Result.Restored)
            {
                if (process.ExitCode != 0) return Result.RestoreUnconfirmed;
                if (!ready.Task.IsCompleted && !session.Stop.Task.IsCompleted) return Result.StartFailed;
            }
            return result;
        }
        catch (Exception error) when (error is OperationCanceledException || IsLaunchError(error))
        {
            app.Store.Log(error);
            return Result.RestoreUnconfirmed;
        }
        finally
        {
            if (!inputClosed) CloseInput(process, sendRestore: true);
            monitor.Cancel();
            reader?.Dispose();
        }
    }

    private async Task<Result> ReadStatusAsync(StreamReader output, Session session, TaskCompletionSource ready,
        CancellationToken cancellation)
    {
        while (await output.ReadLineAsync(cancellation).ConfigureAwait(false) is { } line)
        {
            switch (line)
            {
                case "READY" when !ready.Task.IsCompleted:
                    ready.TrySetResult();
                    break;
                case "WAITING" when ready.Task.IsCompleted:
                    UpdateRunningStatus(session, Waiting);
                    break;
                case "ACTIVE" when ready.Task.IsCompleted:
                    UpdateRunningStatus(session, Active);
                    break;
                case "RESTORED":
                    return Result.Restored;
                case "UNSUPPORTED" when !ready.Task.IsCompleted:
                    return Result.Unsupported;
                case "THEME_UNAVAILABLE":
                    return Result.ThemeUnsupported;
                case "ERROR" when !ready.Task.IsCompleted:
                    return Result.StartFailed;
                default:
                    return Result.RestoreUnconfirmed;
            }
        }
        return Result.RestoreUnconfirmed;
    }

    private static void CloseInput(Process process, bool sendRestore)
    {
        try
        {
            using StreamWriter input = process.StandardInput;
            if (sendRestore)
            {
                input.NewLine = "\n";
                input.WriteLine("restore");
            }
        }
        catch (Exception error) when (error is IOException or InvalidOperationException)
        {
            // The worker can close its end of the pipe before MayBi receives the final status.
        }
    }

    private void UpdateRunningStatus(Session session, string value)
    {
        lock (gate)
            if (ReferenceEquals(requested, session)) SetStatus(value);
    }

    private void SetStatus(string value)
    {
        if (status == value) return;
        status = value;
        if (!disposed && !app.Dispatcher.HasShutdownStarted)
            app.Dispatcher.BeginInvoke(new Action(() => { if (!disposed) Changed?.Invoke(); }));
    }

    public void Dispose()
    {
        Task restoration;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            app.SettingsChanged -= Configure;
            restoration = RequestRestore();
        }

        // The worker owns the pipes and never waits for the UI dispatcher.
        if (!restoration.Wait(RestoreTimeout + TimeSpan.FromSeconds(1)))
        {
            lock (gate)
            {
                unavailableStatus = RestoreUnconfirmed;
                SetStatus(RestoreUnconfirmed);
            }
        }
    }

    private static string? CheckPrerequisites(App app)
    {
        if (app.DiagnosticMode || Array.Exists(Environment.GetCommandLineArgs(), arg =>
            arg is "--self-test" or "--diagnostics" or "--isolated-diagnostics" or "--explorer-only" or "--open-folder"))
            return Diagnostics;
        return CheckSupportedPayload(app);
    }

    private static string? CheckSupportedPayload(App app)
    {
        if (!OperatingSystem.IsWindows() || RuntimeInformation.OSArchitecture != Architecture.X64 ||
            RuntimeInformation.ProcessArchitecture != Architecture.X64 || Environment.OSVersion.Version.Build != 26300)
            return UnavailableBuild;
        try
        {
            using RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using RegistryKey? version = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (version?.GetValue("UBR") is not 9974) return UnavailableBuild;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            app.Store.Log(error);
            return UnavailableBuild;
        }
        return ExplorerStylePayload.IsEmbedded ? null : MissingPayload;
    }

    private static ProcessStartInfo? GetStartInfo(App app, nint fixtureWindow = default)
    {
        string? executable = ExplorerStylePayload.Extract(app);
        if (executable == null || !Path.IsPathFullyQualified(executable) || !File.Exists(executable)) return null;

        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(executable)!,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = Encoding.UTF8
        };
        info.ArgumentList.Add("--parent");
        info.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        if (fixtureWindow != 0)
        {
            info.ArgumentList.Add("--fixture-window");
            info.ArgumentList.Add(((nuint)fixtureWindow).ToString(CultureInfo.InvariantCulture));
        }
        return info;
    }

    private static bool IsLaunchError(Exception error) => error is Win32Exception or IOException or InvalidDataException or
        BadImageFormatException or InvalidOperationException or UnauthorizedAccessException or SecurityException or ArgumentException;

    private enum Result { Skipped, MissingPayload, Unsupported, ThemeUnsupported, StartFailed, Restored, RestoreUnconfirmed }

    private sealed class Session
    {
        internal TaskCompletionSource Stop { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
