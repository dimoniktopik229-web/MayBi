using System.Diagnostics;
using System.Reflection;
using MayBi;

return args.Length > 0 && args[0] == "--synthetic-style-helper"
    ? await RunHelper(args[1], args[2], int.Parse(args[3]))
    : await RunChecks();

static async Task<int> RunChecks()
{
    using (var diagnostics = new ExplorerStyleController(new App { DiagnosticMode = true, Settings = { ExplorerStyleEnabled = true } }))
        Require(!diagnostics.IsAvailable && diagnostics.Status == "Explorer styling is unavailable in diagnostics", "Diagnostics could start an Explorer styling process.");
    using (var fixtureOutsideDiagnostics = new ExplorerStyleController(new App { Settings = { ExplorerStyleEnabled = true } }, 1))
        Require(!fixtureOutsideDiagnostics.IsAvailable, "A production application could use the diagnostics fixture path.");

    var app = new App();
    using (var fixture = new Fixture("restore"))
    using (var style = new ExplorerStyleController(app, null, fixture.Start))
    {
        Require(style.IsAvailable && fixture.Starts == 0, "The default preference started the helper.");
        app.ApplyEnabled(true);
        await WaitUntil(() => style.Status == "Explorer styling is active");
        await style.RestoreAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Require(style.Status == "Windows Explorer appearance restored" && File.Exists(fixture.Marker("complete-1")),
            "Restore did not send the command, close stdin, and wait for a confirmation.");
        app.ApplyEnabled(true);
        Require(fixture.Starts == 1, "Reapplying an unchanged opt-in restarted the restored helper.");
    }

    app = new App();
    using (var fixture = new Fixture("hold-first-restore"))
    using (var style = new ExplorerStyleController(app, null, fixture.Start))
    {
        app.ApplyEnabled(true);
        await WaitUntil(() => style.Status == "Explorer styling is active");
        app.ApplyEnabled(false);
        await WaitUntil(() => File.Exists(fixture.Marker("stop-1")));
        app.ApplyEnabled(true);
        await Task.Delay(150);
        Require(fixture.Starts == 1, "A replacement helper started before the first one finished restoration.");
        File.WriteAllText(fixture.Marker("release"), "");
        await WaitUntil(() => fixture.Starts == 2 && style.Status == "Explorer styling is active");
        style.Dispose();
        Require(File.Exists(fixture.Marker("complete-2")), "Disposing MayBi did not wait for the active helper to restore.");
    }

    app = new App();
    using (var fixture = new Fixture("restore-error"))
    using (var style = new ExplorerStyleController(app, null, fixture.Start))
    {
        app.ApplyEnabled(true);
        await WaitUntil(() => style.Status == "Explorer styling is active");
        await style.RestoreAsync().WaitAsync(TimeSpan.FromSeconds(10));
        Require(!style.IsAvailable && style.Status == "Could not confirm restoration of Windows Explorer appearance",
            "An unconfirmed restoration was reported as success or allowed another helper to start.");
        app.ApplyEnabled(false);
        app.ApplyEnabled(true);
        Require(fixture.Starts == 1, "An unconfirmed restoration permitted a replacement helper.");
    }

    app = new App();
    using (var fixture = new Fixture("unsupported"))
    using (var style = new ExplorerStyleController(app, null, fixture.Start))
    {
        app.ApplyEnabled(true);
        await WaitUntil(() => !style.IsAvailable);
        Require(style.Status == "Explorer styling is unavailable on this Windows build", "The compatibility refusal went unreported.");
    }

    app = new App();
    using (var style = new ExplorerStyleController(app, null, () => throw new BadImageFormatException("Synthetic invalid payload")))
    {
        app.ApplyEnabled(true);
        await WaitUntil(() => !style.IsAvailable);
        Require(style.Status == "Explorer styling component is unavailable", "An invalid embedded payload went unreported.");
    }

    app = new App();
    using (var fixture = new Fixture("silent-start"))
    using (var style = new ExplorerStyleController(app, null, fixture.Start))
    {
        app.ApplyEnabled(true);
        await WaitUntil(() => style.Status == "Explorer styling could not start");
        Require(File.Exists(fixture.Marker("complete-1")), "The startup timeout did not allow the helper to exit gracefully.");
    }

    Console.WriteLine("PASS Explorer style controller diagnostics, opt-in, restore, serialization, and startup failure handling");
    return 0;
}

static async Task<int> RunHelper(string folder, string scenario, int ordinal)
{
    if (scenario == "unsupported")
    {
        Console.WriteLine("UNSUPPORTED");
        return 2;
    }

    if (scenario != "silent-start")
    {
        Console.WriteLine("READY");
        Console.WriteLine("WAITING");
        Console.WriteLine("ACTIVE");
    }
    string? command = await Console.In.ReadLineAsync();
    if (command != "restore" || await Console.In.ReadLineAsync() != null)
        return 3;

    File.WriteAllText(Path.Combine(folder, "stop-" + ordinal), "");
    if (scenario == "hold-first-restore" && ordinal == 1)
        await WaitUntil(() => File.Exists(Path.Combine(folder, "release")));
    if (scenario == "restore-error")
    {
        Console.WriteLine("ERROR");
        return 4;
    }

    File.WriteAllText(Path.Combine(folder, "complete-" + ordinal), "");
    Console.WriteLine("RESTORED");
    return 0;
}

static async Task WaitUntil(Func<bool> condition)
{
    var stopwatch = Stopwatch.StartNew();
    while (!condition())
    {
        Require(stopwatch.Elapsed < TimeSpan.FromSeconds(7), "Timed out waiting for the synthetic helper.");
        await Task.Delay(15);
    }
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Fixture : IDisposable
{
    private readonly string folder = Path.Combine(AppContext.BaseDirectory, "fixture-" + Guid.NewGuid().ToString("N"));
    private readonly string scenario;
    private int starts;

    internal Fixture(string scenario)
    {
        this.scenario = scenario;
        Directory.CreateDirectory(folder);
    }

    internal int Starts => Volatile.Read(ref starts);

    internal string Marker(string name) => Path.Combine(folder, name);

    internal ProcessStartInfo Start()
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true
        };
        if (Path.GetFileNameWithoutExtension(info.FileName).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            info.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        info.ArgumentList.Add("--synthetic-style-helper");
        info.ArgumentList.Add(folder);
        info.ArgumentList.Add(scenario);
        info.ArgumentList.Add(Interlocked.Increment(ref starts).ToString());
        return info;
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(folder)) File.Delete(file);
        Directory.Delete(folder);
    }
}

namespace MayBi
{
    internal sealed class App
    {
        internal bool DiagnosticMode { get; init; }
        internal Settings Settings { get; } = new();
        internal Dispatcher Dispatcher { get; } = new();
        internal Store Store { get; } = new();
        internal event Action? SettingsChanged;

        internal void ApplyEnabled(bool value)
        {
            Settings.ExplorerStyleEnabled = value;
            SettingsChanged?.Invoke();
        }
    }

    internal sealed class Settings
    {
        internal bool ExplorerStyleEnabled { get; set; }
        internal bool ExplorerReplacementEnabled { get; set; }
    }

    internal sealed class Dispatcher
    {
        internal bool HasShutdownStarted => false;
        internal void BeginInvoke(Action callback) => ThreadPool.QueueUserWorkItem(_ => callback());
    }

    internal sealed class Store
    {
        internal void Log(Exception error) => Debug.WriteLine(error);
    }

    internal static class ExplorerStylePayload
    {
        internal static bool IsEmbedded => throw new InvalidOperationException("The test must never access a production payload.");
        internal static string? Extract(App app) => throw new InvalidOperationException("The test must never extract a production payload.");
    }
}
