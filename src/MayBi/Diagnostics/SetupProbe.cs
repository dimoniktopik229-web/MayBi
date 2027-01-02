using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Forms = System.Windows.Forms;

namespace MayBi;

// A trial of the quick setup on a real PC: the whole of MayBi, but on a copy of the settings that lies next to the program.
// The MayBi that is in use closes for that time and opens again afterwards; its settings are only read.
//   MayBi.exe --first-run-probe                            a person goes through it
//   MayBi.exe --first-run-probe --pictures <dir> [desk]    on a clean test machine: goes through the steps by itself, or puts one of
//                                                          the desks below in place, and keeps pictures of the screen
internal static class SetupProbe
{
    private static readonly string[] args = Environment.GetCommandLineArgs().Skip(1).ToArray();
    internal static bool Live { get; } = args.Length > 0 && args[0] == "--first-run-probe";
    private static readonly string? pictures = args.Length >= 3 && args[1] == "--pictures" ? Path.GetFullPath(args[2]) : null;
    private static readonly string folder = pictures ?? AppContext.BaseDirectory;
    internal static string Profile { get; } = Path.Combine(folder, "profile");
    private static string? inUse;

    private static readonly Dictionary<string, string> Desks = new()
    {
        ["strip"] = "fin:'line',place:'dock',acc:'#8FC7FF',on:{dock:true,stage:false,note:true,corner:false}",
        ["idle"] = "fin:'line',place:'finder',on:{dock:true,stage:true,note:true,corner:true},hc:{tl:'Library',tr:'Library',bl:'None',br:'ShowDesktop',l:'None',r:'None'}",
        ["side"] = "look:'graph',fin:'caps',place:'side',side:[1,.5],edge:'left',on:{dock:true,stage:false,note:false,corner:false}",
        ["windows"] = "look:'warm',fin:'wings',ver:'win',walign:'left',place:'finder',on:{dock:true,stage:false,note:false,corner:false}",
        ["corner"] = "look:'black',fin:'plates',on:{dock:true,stage:true,note:false,corner:true},hc:{tl:'TaskView',tr:'Library',bl:'Start',br:'None',l:'None',r:'None'}",
        ["taskbar"] = "look:'white',fin:'win',on:{dock:false,stage:false,note:false,corner:false}"
    };
    private static readonly string[] Steps = ["look", "fin", "desk", "corners", "start", "win", "notif", "run", "menu", "life", "air", "speed", "ai", "done", "undo"];
    private static readonly StringBuilder log = new();
    private static JsonElement? frames;

    // Before anything of MayBi starts: asks, lets the MayBi in use close, and takes the copy of its settings.
    internal static async Task<bool> Step()
    {
        if (Directory.Exists(Profile)) Directory.Delete(Profile, true);
        Directory.CreateDirectory(Profile);
        if (pictures != null)
        {
            // A server keeps its movements off, and then there would be nothing to film.
            SystemParametersInfo(0x1043, 0, 1, 2); return true;
        }
        bool running = Mutex.TryOpenExisting(@"Local\MayBi.Desktop", out var mutex); mutex?.Dispose();
        string text = "Проба идёт прямо на вашем рабочем столе. На это время она спрячет панель задач Windows и поставит свои панели. При выходе всё вернётся.\n\n" +
            "Ваши настройки MayBi не меняются, проба работает на их копии." + (running ? "\n\nОткрытый MayBi сейчас закроется и сам откроется после пробы." : "") + "\n\nНачать?";
        if (Forms.MessageBox.Show(text, "Проба быстрой настройки MayBi", Forms.MessageBoxButtons.OKCancel, Forms.MessageBoxIcon.Information) != Forms.DialogResult.OK) return false;
        string saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MayBi", "settings.json");
        if (running)
        {
            inUse = Process.GetProcessesByName("MayBi").Where(process => process.Id != Environment.ProcessId).Select(PathOf).FirstOrDefault(path => path != null);
            if (EventWaitHandle.TryOpenExisting(@"Local\MayBi.Exit", out var exit)) using (exit) exit.Set();
            for (int i = 0; i < 100 && Mutex.TryOpenExisting(@"Local\MayBi.Desktop", out var still); i++) { still.Dispose(); await Task.Delay(200); }
            if (Mutex.TryOpenExisting(@"Local\MayBi.Desktop", out var left))
            {
                left.Dispose(); inUse = null;
                Forms.MessageBox.Show("MayBi не закрылся. Закройте его из трея и запустите пробу ещё раз.", "Проба быстрой настройки MayBi");
                return false;
            }
        }
        if (File.Exists(saved)) File.Copy(saved, Path.Combine(Profile, "settings.json"), true);
        return true;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SystemParametersInfo(uint action, uint number, nint value, uint flags);

    private static string? PathOf(Process process)
    {
        try { return process.MainModule?.FileName; } catch (Exception error) when (error is System.ComponentModel.Win32Exception or InvalidOperationException) { return null; }
    }

    // The very end of the program: everything of the trial is gone, the MayBi in use may come back.
    internal static void Leave()
    {
        if (!Live) return;
        Save();
        if (inUse != null) Process.Start(new ProcessStartInfo(inUse) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(inUse), Arguments = "--background" })?.Dispose();
    }

    internal static async void Drive(App app)
    {
        if (!Live || app.SetupPage is not { } scene) return;
        var started = Stopwatch.StartNew(); bool tried = false;
        var ready = new TaskCompletionSource(); var gone = new TaskCompletionSource();
        scene.Failed += reason => { Note("Failed: " + reason); gone.TrySetResult(); };
        scene.Closed += () =>
        {
            gone.TrySetResult(); if (pictures != null) return;
            if (!tried) { app.Quit(); return; }
            app.Notify("Проба", "Посмотрели? Значок MayBi в трее, «Выход»: всё вернётся как было.");
        };
        scene.Message += (name, message) =>
        {
            if (name == "ready") { Note($"Ready after {started.ElapsedMilliseconds} ms, {scene.Screen}"); Note("Graphics: " + scene.Graphics); ready.TrySetResult(); }
            else if (name == "step") { if (message.TryGetProperty("perf", out var perf)) frames = perf; }
            else if (name is "note") Note("Page: " + message.GetProperty("text"));
            else if (name is "save" or "finish") { Note(name + ": " + message.GetProperty("desk")); tried |= name == "finish"; }
        };
        if (pictures == null) return;
        await Task.WhenAny(ready.Task, gone.Task, Task.Delay(90000));
        if (ready.Task.IsCompletedSuccessfully)
        {
            await Task.Delay(3500);
            if (args.Length > 3 && Desks.TryGetValue(args[3], out var desk)) await Desk(app, scene, gone.Task, args[3], desk); else await Walk(app, scene, gone.Task);
        }
        else { Note("The page did not get ready."); Environment.ExitCode = 1; }
        var s = app.Settings;
        Note($"gone {gone.Task.IsCompletedSuccessfully}, dock {s.MayDockEnabled} {s.MayDockEdge}, finder {s.MayFinderLayout}, start {s.StartKind} {s.StartPlace} {s.StartSide} {s.StartWindowsAlign}, pins {string.Join(", ", s.MayDockPins.Select(pin => pin.Name))}");
        app.Quit();
    }

    private static async Task Walk(App app, SetupScene scene, Task gone)
    {
        Capture("hello");
        // The look is checked with all of its glass, whatever this machine is advised.
        await scene.Core.ExecuteScriptAsync("QS.setSpeed(0)");
        // The taskbar melts into the dock: several pictures on the way.
        var melt = Film("melt", 30); await scene.Core.ExecuteScriptAsync("QS.act('begin','p0')"); await melt;
        await Task.Delay(3500);
        foreach (string step in Steps)
        {
            await scene.Core.ExecuteScriptAsync("QS.go('" + step + "')");
            await Task.Delay(4500); Capture(step);
            if (step is "look" or "corners") Note("Pictures that fly, filled: " + await scene.Core.ExecuteScriptAsync(Filled));
            if (step == "look")
            {
                var wave = Film("wave", 25); await scene.Core.ExecuteScriptAsync("QS.act('warm','d1')"); await wave;
                await Task.Delay(1500); await scene.Core.ExecuteScriptAsync("QS.act('wall','d0')"); await Task.Delay(2500);
            }
            if (step == "desk")
            {
                // The open windows fly into the cards, the dock is pulled to the left edge by the mouse, and the windows fly back.
                var gather = Film("gather", 20); await scene.Core.ExecuteScriptAsync("QS.act('stage','d1')"); await gather; await Task.Delay(1500);
                if (app.DesktopDock?.Dock is { IsVisible: true } dock) { var at = FullscreenSurfaceVisibility.Painted(dock); var pull = Film("pull", 26); await Task.Run(() => Pull((int)at.Left + 7, (int)(at.Top + at.Height / 2), .03, .5)); await pull; await Task.Delay(1000); await scene.Core.ExecuteScriptAsync("QS.setEdge('bottom')"); await Task.Delay(2000); }
                var scatter = Film("scatter", 16); await scene.Core.ExecuteScriptAsync("QS.act('stage','d1')"); await scatter; await Task.Delay(1000);
            }
            if (step == "start" && ((app.MayFinder?.SetupStart is { IsVisible: true } mark ? mark : null) ?? app.DesktopDock?.Dock?.SetupIcons().FirstOrDefault(item => item.Key.EndsWith("start", StringComparison.OrdinalIgnoreCase)).Icon) is { IsVisible: true } icon)
            {
                var at = icon.PointToScreen(new(icon.ActualWidth / 2, icon.ActualHeight / 2)); var hand = Film("hand", 26); await Task.Run(() => Pull((int)at.X, (int)at.Y, .05, .93)); await hand; await Task.Delay(1500);
            }
            if (step == "speed") { var again = Film("again", 20); await scene.Core.ExecuteScriptAsync("QS.setSpeed(1)"); await again; await scene.Core.ExecuteScriptAsync("QS.setSpeed(0)"); await Task.Delay(1500); }
        }
        if (gone.IsCompleted) Environment.ExitCode = 1;
    }

    // Takes the dock by its end, where no icon is, or the icon of Start, and lets go of it at a part of the screen.
    private static void Pull(int x, int y, double across, double down)
    {
        var screen = (Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]).Bounds;
        SetCursorPos(x, y); Thread.Sleep(300); mouse_event(2, 0, 0, 0, 0); Thread.Sleep(60);
        for (int i = 1; i <= 50; i++) { double t = i / 50d; t = t * t * (3 - 2 * t); SetCursorPos((int)(x + (screen.Left + screen.Width * across - x) * t), (int)(y + (screen.Top + screen.Height * down - y) * t)); Thread.Sleep(16); }
        Thread.Sleep(150); mouse_event(4, 0, 0, 0, 0); Thread.Sleep(900); SetCursorPos(screen.Left + screen.Width / 2, screen.Top + screen.Height - 250);
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern void mouse_event(uint flags, int x, int y, uint data, nuint extra);

    // How much of each small picture is not empty; an empty one would fly unseen.
    private const string Filled = "[...document.images].filter(i=>/shot/.test(i.src)&&i.naturalWidth).map(i=>{const c=document.createElement('canvas');c.width=i.naturalWidth;c.height=i.naturalHeight;const x=c.getContext('2d');x.drawImage(i,0,0);const d=x.getImageData(0,0,c.width,c.height).data;let n=0;for(let k=3;k<d.length;k+=4)n+=d[k]>20;return c.width+'x'+c.height+' '+Math.round(n*400/d.length)+'%'}).join(', ')";

    private static async Task Desk(App app, SetupScene scene, Task gone, string name, string desk)
    {
        await scene.Core.ExecuteScriptAsync("QS.go('look')"); await Task.Delay(2500);
        await scene.Core.ExecuteScriptAsync("QS.S.from=QS.S.to=" + (desk.Contains("look:") ? "'" + desk.Split("look:'")[1].Split('\'')[0] + "'" : "'wall'") + ";Object.assign(QS.S,{speed:0," + desk + "});QS.go('done')");
        await Task.Delay(7000); Capture(name + "-1-done");
        await scene.Core.ExecuteScriptAsync("QS.act('try','p0')");
        await Task.WhenAny(gone, Task.Delay(20000)); await Task.Delay(900); Capture(name + "-2-real");
        if (name == "idle") { await Task.Delay(40000); return; }
        await Task.Delay(1700); Capture(name + "-3-tip");
        if (app.StartMenu is { } start) { start.Open(); await Task.Delay(2500); Capture(name + "-4-start"); if (app.Settings.StartKind == "Windows") Forms.SendKeys.SendWait("{ESC}"); else start.Collapse(); await Task.Delay(600); }
        if (!gone.IsCompleted) Environment.ExitCode = 1;
    }

    // Pictures of a movement, one each 100 ms, away from the interface so that they do not wait for it.
    private static Task Film(string name, int count) => Task.Run(() =>
    {
        var clock = Stopwatch.StartNew(); var frames = new List<(long At, System.Drawing.Bitmap Picture)>();
        for (int i = 0; i < count; i++)
        {
            while (clock.ElapsedMilliseconds < i * 100) Thread.Sleep(2);
            if (Screen() is { } picture) frames.Add((clock.ElapsedMilliseconds, picture));
        }
        foreach (var (at, picture) in frames) using (picture) picture.Save(Path.Combine(folder, $"{name}-{at:0000}.png"), System.Drawing.Imaging.ImageFormat.Png);
    });

    private static void Capture(string name) { using var picture = Screen(); picture?.Save(Path.Combine(folder, name + ".png"), System.Drawing.Imaging.ImageFormat.Png); }

    private static System.Drawing.Bitmap? Screen()
    {
        var bounds = (Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]).Bounds;
        try
        {
            var picture = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
            using (var graphics = System.Drawing.Graphics.FromImage(picture)) graphics.CopyFromScreen(bounds.Location, System.Drawing.Point.Empty, bounds.Size);
            return picture;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException) { Note("No picture: " + error.Message); return null; }
    }

    // How long each part of a change holds the interface, and who takes more than a frame of it.
    internal static Action<string> Clock()
    {
        var clock = Stopwatch.StartNew(); long last = 0;
        return Live ? part => { long now = clock.ElapsedMilliseconds; if (now - last > 30) Note($"{part} in {now - last} ms"); last = now; } : _ => { };
    }

    internal static void Timed(Action? changed)
    {
        foreach (var one in changed?.GetInvocationList().Cast<Action>() ?? [])
        {
            var clock = Stopwatch.StartNew(); one();
            if (clock.ElapsedMilliseconds > 12) Note($"   {one.Method.DeclaringType?.Name}.{one.Method.Name}: {clock.ElapsedMilliseconds} ms");
        }
    }

    private static void Note(string line) => log.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(' ').AppendLine(line);

    private static void Save()
    {
        if (frames is { ValueKind: JsonValueKind.Object } steps)
        {
            log.AppendLine("step: frames, per second, longest ms, slower than 25 ms, sharpness");
            foreach (var step in steps.EnumerateObject())
            {
                double Of(string key) => step.Value.TryGetProperty(key, out var value) ? value.GetDouble() : 0;
                if (Of("sum") > 0) log.AppendLine(string.Create(CultureInfo.InvariantCulture, $"{step.Name}: {Of("n")}, {Of("n") * 1000 / Of("sum"):0.0}, {Of("max"):0}, {Of("slow")}, {Of("cap"):0.##}"));
            }
        }
        foreach (string place in new[] { folder, Path.GetTempPath() })
        {
            try { Directory.CreateDirectory(place); File.WriteAllText(Path.Combine(place, "maybi-setup-probe.txt"), log.ToString()); return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
