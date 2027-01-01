using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace MayBi;

// A trial of the quick setup on a real PC: the scene alone, without MayBi's settings, its other windows or its single copy.
// It changes nothing in Windows or in MayBi and leaves a report next to the program.
//   MayBi.exe --first-run-probe                     a person goes through it
//   MayBi.exe --first-run-probe --pictures <dir>    goes through the steps by itself and keeps a picture of each
//   MayBi.exe --first-run-pictures <dir> <desk>     a real first start on a clean test machine: takes one of the desks below, presses
//                                                   "Try it" and keeps pictures of the drawn desk and of the real one
internal static class SetupProbe
{
    private static readonly Dictionary<string, string> Desks = new()
    {
        ["strip"] = "fin:'line',place:'dock',acc:'#8FC7FF',on:{dock:true,stage:false,note:true,corner:false}",
        ["side"] = "look:'graph',fin:'caps',place:'side',side:[1,.5],edge:'left',on:{dock:true,stage:false,note:false,corner:false}",
        ["windows"] = "look:'warm',fin:'wings',ver:'win',walign:'left',place:'finder',on:{dock:true,stage:false,note:false,corner:false}",
        ["corner"] = "look:'black',fin:'plates',on:{dock:true,stage:true,note:false,corner:true},hc:{tl:'TaskView',tr:'Library',bl:'Start',br:'None',l:'None',r:'None'}",
        ["taskbar"] = "look:'white',fin:'win',on:{dock:false,stage:false,note:false,corner:false}"
    };

    internal static async void Drive(App app, string[] args)
    {
        int at = Array.IndexOf(args, "--first-run-pictures");
        if (at < 0 || at + 2 >= args.Length || !Desks.TryGetValue(args[at + 2], out var desk) || app.SetupPage is not { } scene) return;
        string folder = Path.GetFullPath(args[at + 1]), name = args[at + 2]; Directory.CreateDirectory(folder);
        var ready = new TaskCompletionSource(); var gone = new TaskCompletionSource();
        scene.Message += (message, body) => { if (message == "ready") ready.TrySetResult(); else if (message == "finish") Note("Finish: " + body); };
        scene.Failed += reason => { Note("Failed: " + reason); gone.TrySetResult(); };
        scene.Closed += (_, _) => gone.TrySetResult();
        await Task.WhenAny(ready.Task, gone.Task, Task.Delay(90000));
        if (ready.Task.IsCompletedSuccessfully)
        {
            await Task.Delay(2500); await scene.Core.ExecuteScriptAsync("QS.go('look')"); await Task.Delay(1500);
            await scene.Core.ExecuteScriptAsync("QS.S.from=QS.S.to=" + (desk.Contains("look:") ? "'" + desk.Split("look:'")[1].Split('\'')[0] + "'" : "'wall'") + ";Object.assign(QS.S,{speed:0," + desk + "});QS.go('done')");
            await Task.Delay(6000); Capture(Path.Combine(folder, name + "-1-done.png"));
            await scene.Core.ExecuteScriptAsync("QS.act('try','p0')"); await Task.Delay(330);
            Capture(Path.Combine(folder, name + "-2-drawn.png"));
            await Task.WhenAny(gone.Task, Task.Delay(20000)); await Task.Delay(900);
            Capture(Path.Combine(folder, name + "-3-real.png"));
            await Task.Delay(1700); Capture(Path.Combine(folder, name + "-4-tip.png"));
            if (app.StartMenu is { } start) { start.Open(); await Task.Delay(2500); Capture(Path.Combine(folder, name + "-5-start.png")); }
        }
        else Note("The page did not get ready.");
        var s = app.Settings;
        Note($"{name}: gone {gone.Task.IsCompletedSuccessfully}, dock {s.MayDockEnabled} {s.MayDockEdge}, finder {s.MayFinderLayout}, start {s.StartKind} {s.StartPlace} {s.StartSide} {s.StartWindowsAlign}, pins {string.Join(", ", s.MayDockPins.Select(pin => pin.Name))}");
        File.AppendAllText(Path.Combine(folder, "report.txt"), log.ToString());
        app.Quit();
    }

    private static readonly string[] Steps = ["hello", "look", "fin", "desk", "corners", "start", "win", "notif", "run", "menu", "life", "air", "speed", "ai", "done", "undo"];
    private static readonly StringBuilder log = new();
    private static JsonElement? frames;

    internal static bool TryRun(string[] args)
    {
        if (args.Length == 0 || args[0] != "--first-run-probe") return false;
        string? pictures = args.Length == 3 && args[1] == "--pictures" ? Path.GetFullPath(args[2]) : null;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.DispatcherUnhandledException += (_, e) => { Note("Error: " + e.Exception); e.Handled = true; Save(pictures); app.Shutdown(1); };
        app.Startup += (_, _) => Open(app, pictures);
        Environment.ExitCode = app.Run();
        return true;
    }

    private static async void Open(Application app, string? pictures)
    {
        var scene = new SetupScene(Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0], true);
        var started = System.Diagnostics.Stopwatch.StartNew();
        var ready = new TaskCompletionSource();
        var panels = new List<Window>();
        int code = 0;
        scene.Failed += reason => { Note("Failed: " + reason); code = 1; ready.TrySetResult(); scene.Close(); };
        scene.Closed += async (_, _) =>
        {
            Save(pictures);
            // The panels stay for a moment, so that the change to real windows can be seen.
            if (pictures == null && panels.Count > 0) await Task.Delay(6000);
            foreach (var panel in panels) panel.Close();
            app.Shutdown(code);
        };
        scene.Message += async (name, message) =>
        {
            if (name == "ready") { Note($"Ready after {started.ElapsedMilliseconds} ms, {scene.Screen}"); Note("Graphics: " + scene.Graphics); ready.TrySetResult(); }
            else if (name == "step") { if (message.TryGetProperty("perf", out var perf)) frames = perf; }
            else if (name == "close") await scene.Leave();
            else if (name == "save") Note("Save: " + message.GetProperty("desk"));
            else if (name == "finish")
            {
                Note("Finish: " + message);
                foreach (var panel in message.GetProperty("panels").EnumerateArray()) panels.Add(Panel(panel));
                // One moment for the new windows to be drawn under the page's own ones.
                await Task.Delay(250);
                if (pictures == null) await scene.Leave();
            }
        };
        await scene.Start();
        if (pictures == null) return;
        Directory.CreateDirectory(pictures);
        await Task.WhenAny(ready.Task, Task.Delay(90000));
        if (!ready.Task.IsCompletedSuccessfully || code != 0) { Note("The page did not get ready."); code = 1; scene.Close(); return; }
        foreach (string step in Steps)
        {
            if (step != "hello") await scene.Core.ExecuteScriptAsync("QS.go('" + step + "')");
            await Task.Delay(4500);
            Capture(Path.Combine(pictures, step + ".png"));
        }
        await scene.Core.ExecuteScriptAsync("QS.go('done')"); await Task.Delay(4000);
        await scene.Core.ExecuteScriptAsync("QS.act('try','p0')"); await Task.Delay(1200);
        Capture(Path.Combine(pictures, "try-1-real-over-drawn.png"));
        var leaving = scene.Leave(); await Task.Delay(200);
        Capture(Path.Combine(pictures, "try-2-fading.png"));
        await leaving; Capture(Path.Combine(pictures, "try-3-real.png"));
    }

    // A real window of the same kind as MayBi's panels, standing where the page drew one.
    private static Window Panel(JsonElement at)
    {
        var bounds = (Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]).Bounds;
        int Of(string side, int size) => (int)Math.Round(at.GetProperty(side).GetDouble() * size);
        var window = new Window
        {
            Title = "MayBi probe", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, AllowsTransparency = true, Background = Brushes.Transparent,
            Topmost = true, ShowActivated = false, ShowInTaskbar = false, IsHitTestVisible = false, Left = bounds.Left, Top = bounds.Top, Width = 10, Height = 10,
            Content = new Border
            {
                CornerRadius = new(18), Background = new SolidColorBrush(Color.FromArgb(235, 16, 18, 24)), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), BorderThickness = new(1),
                Child = new TextBlock { Text = "окно MayBi", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            }
        };
        window.SourceInitialized += (_, _) => Native.SetWindowPos(new WindowInteropHelper(window).Handle, new IntPtr(-1),
            bounds.Left + Of("x", bounds.Width), bounds.Top + Of("y", bounds.Height), Of("w", bounds.Width), Of("h", bounds.Height), 0x10);
        window.Show();
        return window;
    }

    private static void Capture(string path)
    {
        var bounds = (Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]).Bounds;
        try
        {
            using var picture = new System.Drawing.Bitmap(bounds.Width, bounds.Height);
            using (var graphics = System.Drawing.Graphics.FromImage(picture)) graphics.CopyFromScreen(bounds.Location, System.Drawing.Point.Empty, bounds.Size);
            picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException) { Note("No picture " + Path.GetFileName(path) + ": " + error.Message); }
    }

    private static void Note(string line) => log.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(' ').AppendLine(line);

    private static void Save(string? pictures)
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
        foreach (string folder in new[] { pictures ?? Path.GetDirectoryName(Environment.ProcessPath)!, Path.GetTempPath() })
        {
            try { Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "maybi-setup-probe.txt"), log.ToString()); return; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
    }
}
