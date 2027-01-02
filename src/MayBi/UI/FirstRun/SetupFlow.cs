using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Forms = System.Windows.Forms;

namespace MayBi;

// The settings as they were before the quick setup, kept on the disk while it goes on. A start of MayBi that finds them puts them back.
public sealed class SetupReturn
{
    internal const string Document = "setup-return";
    public string Settings { get; set; } = "";

    internal static bool Waiting(string folder) => File.Exists(Path.Combine(folder, Document + ".json"));
    internal static void Forget(Store store) => File.Delete(Path.Combine(store.DirectoryPath, Document + ".json"));

    internal static void Recover(Store store, Settings settings)
    {
        if (!Waiting(store.DirectoryPath)) return;
        if (SettingsPresetPolicy.Apply(store.Load<SetupReturn>(Document).Settings, settings)) store.Save("settings", settings);
        Forget(store);
    }
}

// The quick setup from its first screen to the last. It goes on over the live desk, so every choice is put in place at once;
// leaving before "Try it" gives everything back, and a setup that was closed earlier is offered again at the next start.
internal sealed class SetupFlow
{
    private readonly App app;
    private readonly SetupScene scene;
    private readonly SetupLive live;
    private readonly string before;
    private Task turn = Task.CompletedTask;
    private FloatingNoteData? note;
    private List<Shortcut>? pins;
    private (bool Waiting, double? At) width;
    private bool settled, busy, staged;
    private long moved;
    private int running;
    internal bool Moves => running > 0 || Environment.TickCount64 - moved < 1500;

    internal SetupFlow(App app)
    {
        this.app = app; before = SettingsPresetPolicy.Capture(app.Settings);
        scene = new SetupScene(Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0], SetupProbe.Live) { May = app.Assistant.Options.Enabled && app.Store.Load<WelcomeState>("welcome").Completed };
        live = new(app, scene);
        scene.Message += Receive;
        scene.Failed += reason => { app.Store.Log(new InvalidOperationException("Quick setup page: " + reason)); bool first = !settled; scene.Close(); if (first) app.ShowWelcomeWindow(); };
        scene.Closed += () => { GiveBack(); live.Dispose(); app.SetupClosed(this); };
    }

    internal SetupScene Scene => scene;
    internal void Activate() => scene.Activate();

    internal void Start()
    {
        app.Store.Save(SetupReturn.Document, new SetupReturn { Settings = before });
        TaskbarGuard.Ensure(app.Store.DirectoryPath);
        // The setup begins on a plain Windows desk. The island belongs to the question until the end.
        live.Hold(["isl"]);
        if (!Put(null)) { scene.Close(); return; }
        _ = live.ReadButtons(); _ = scene.Start();
    }

    private void Receive(string name, JsonElement message)
    {
        switch (name)
        {
            // These go one after another, and the page waits for the answer.
            case "snap": Next(message, async kinds => { var shots = await live.Shots(kinds); return new { shots, real = await live.Describe(true) }; }); break;
            case "apply": Next(message, async kinds =>
            {
                var desk = SetupDesk.Read(message.GetProperty("desk")); bool empty = message.TryGetProperty("bare", out var bare) && bare.GetBoolean();
                // The open windows fly into the cards of MayStage, and back when it goes.
                bool stage = !empty && desk.On.GetValueOrDefault("stage"), moves = stage != staged && desk.Speed < 2;
                if (moves) if (stage) live.Hold(["stage"]); else live.Scatter(Pace(desk.Speed));
                live.Hold(kinds);
                // Put together away from the interface; only the finished settings reach it.
                var timer = SetupProbe.Clock(); var draft = new SettingsDraft(app.Settings); var ready = Pins(); await Task.Run(() => Compose(draft.Working, empty ? null : desk, true, ready)); timer("composed");
                bool done = Put(draft, desk, empty); staged = stage; timer("applied");
                app.WindowsShell?.EndSetupHide();
                await live.Settle(); timer("settled");
                if (moves && stage) _ = live.Gather(Pace(desk.Speed));
                var real = await live.Describe(true); timer("drawn");
                return new { done, real };
            }); break;
            case "release": Next(message, async kinds => { live.Release(kinds); await Task.Delay(40); return new { }; }); break;
            case "hold": Next(message, async kinds => { live.Hold(kinds); if (kinds.Contains("bar")) app.WindowsShell?.HideForSetup(); await Task.Delay(1); return new { real = await live.Describe(false) }; }); break;
            case "width":
                // The question changes its width every frame; the capsules follow the newest one.
                bool waiting = width.Waiting; moved = Environment.TickCount64;
                width = (true, message.GetProperty("w").ValueKind == JsonValueKind.Number ? message.GetProperty("w").GetDouble() * scene.Bounds.Width / Native.Scale(Forms.Screen.PrimaryScreen!) : null);
                if (!waiting) app.Dispatcher.BeginInvoke(() => { width.Waiting = false; if (!settled) app.FollowSetup(width.At); }, System.Windows.Threading.DispatcherPriority.Render);
                break;
            case "sweep": app.DesktopDock?.Dock.SetupSweep(); if (message.TryGetProperty("again", out var speed)) live.OpenAgain(Pace(speed.GetInt32())); break;
            case "step": live.Step = message.GetProperty("step").GetString() ?? ""; app.SetupHoldsCorners = live.Step is "hello" or "melt" or "corners" or "back"; break;
            case "start": if (message.GetProperty("open").GetBoolean()) app.StartMenu?.Open(); else app.StartMenu?.Collapse(); break;
            case "save" or "finish" or "load" or "close": Press(name, message); break;
            case "gone": scene.Close(); break;
        }
    }

    // As fast as the page moves at the chosen speed.
    private static double Pace(int speed) => speed == 1 ? 1.9 : 1;

    private void Next(JsonElement message, Func<string[], Task<object>> work)
    {
        string[] kinds = message.GetProperty("groups").EnumerateArray().Select(kind => kind.GetString() ?? "").ToArray(); int id = message.GetProperty("id").GetInt32();
        running++; turn = Run(turn);
        async Task Run(Task earlier)
        {
            await earlier;
            object answer = new { done = false };
            try { answer = await work(kinds); }
            catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { app.Store.Log(error); live.Release(kinds); }
            running--; moved = Environment.TickCount64;
            scene.Send(new { type = "answer", id, answer });
        }
    }

    private void Press(string name, JsonElement message)
    {
        if (busy) return;
        try
        {
            switch (name)
            {
                case "save": SavePreset(SetupDesk.Read(message.GetProperty("desk"))); break;
                case "finish":
                    var desk = SetupDesk.Read(message.GetProperty("desk"));
                    if (!Put(desk, last: true)) return;
                    ApplyAssistant(desk.Ai); Done();
                    if (message.TryGetProperty("tips", out _)) SetupTip.Show(app, message);
                    break;
                case "load": if (PickSettings() is { } loaded && Write(settings => SettingsPresetPolicy.Apply(SettingsPresetPolicy.Capture(loaded), settings))) Done(); break;
                case "close":
                    if (!Put(null)) return;
                    // Nothing of MayBi stays in sight; the top edge of the screen or the tray brings the island.
                    if (!app.InterfaceHidden) app.ToggleInterface();
                    Done(); break;
            }
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            app.Store.Log(error);
            // A desk that could not be saved is still on the screen and can be used.
            if (name == "save") app.Notify(Localization.Text("Quick setup"), Localization.Text("The preset file could not be saved.")); else scene.Close();
        }
    }

    // From here on the desk is the person's own; the settings as they were stay in "Back to before" among the presets.
    private void Done()
    {
        busy = settled = true;
        var library = SettingsPresetPolicy.Normalize(app.Store.Load<SettingsPresetLibrary>(SettingsPresetPolicy.Document));
        library.Before = before; app.Store.Save(SettingsPresetPolicy.Document, library);
        app.Store.Save("settings", app.Settings); WelcomeSetup.Complete(app.Store); if (!SetupProbe.Live) SetupReturn.Forget(app.Store);
        app.FollowSetup(null); app.SetupHoldsCorners = false; live.Release(["isl", "dock", "fin", "start", "note", "stage"]);
        scene.Send(new { type = "finished" });
    }

    // Left in the middle: everything stands again as it did before the first step.
    internal void GiveBack()
    {
        if (settled) return;
        settled = true; app.FollowSetup(null); app.SetupHoldsCorners = false; app.WindowsShell?.EndSetupHide();
        try
        {
            if (note != null) app.Tools.DesktopNotes.Delete(note);
            if (Write(settings => SettingsPresetPolicy.Apply(before, settings))) { app.Store.Save("settings", app.Settings); SetupReturn.Forget(app.Store); }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidOperationException) { app.Store.Log(error); }
    }

    // Each choice is laid over the settings as they were, so a choice taken back leaves nothing behind. Without a desk Windows stands alone.
    private void Compose(Settings settings, SetupDesk? desk, bool sight, List<Shortcut> programs)
    {
        SettingsPresetPolicy.Apply(before, settings);
        if (desk == null) { SetupDesk.Clear(settings); return; }
        desk.Apply(settings, programs); if (sight) SetupDesk.KeepInSight(settings);
    }

    private bool Put(SetupDesk? desk, bool last = false)
    {
        var draft = new SettingsDraft(app.Settings); Compose(draft.Working, desk, !last, Pins());
        return Put(draft, desk, desk == null);
    }

    // The settings are written down once, with the last choice; until then the file keeps what was before the setup.
    private bool Put(SettingsDraft draft, SetupDesk? desk, bool bare)
    {
        if (!app.ApplySettingsDraft(draft, false)) { app.Notify(Localization.Text("Quick setup"), Localization.Text(app.SettingsApplyError)); return false; }
        if (!bare && desk?.On.GetValueOrDefault("note") == true && app.Tools.DesktopNotes.Document.Items.Count == 0) 
            note = app.Tools.DesktopNotes.Create(.985, .085); // At the right under the capsule, where the page brings it.
        return true;
    }

    private bool Write(Action<Settings> change)
    {
        var draft = new SettingsDraft(app.Settings); change(draft.Working);
        return app.ApplySettingsDraft(draft, false);
    }

    private void ApplyAssistant(string choice)
    {
        bool on = choice != "off";
        if (app.Assistant.Options.Enabled == on) return;
        app.Assistant.Options.Enabled = on; app.Assistant.SaveOptions();
    }

    private void SavePreset(SetupDesk desk)
    {
        var copy = new SettingsDraft(app.Settings).Working; Compose(copy, desk, false, Pins());
        var library = SettingsPresetPolicy.Normalize(app.Store.Load<SettingsPresetLibrary>(SettingsPresetPolicy.Document));
        if (SettingsPresetPolicy.Save(library, Localization.Text("My desk"), copy, DateTime.UtcNow)) app.Store.Save(SettingsPresetPolicy.Document, library);
        else app.Notify(Localization.Text("Quick setup"), Localization.Text("You can save up to 24 presets."));
    }

    private Settings? PickSettings()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localization.Text("Load MayBi settings"), Filter = "MayBi backup|*" + SettingsBackupFile.Extension + "|JSON|*.json"
        };
        scene.Show(false); bool picked = dialog.ShowDialog() == true; scene.Show(true);
        if (!picked) return null;
        try { return SettingsBackupFile.ImportCandidate(SettingsBackupFile.Read(dialog.FileName), app.Settings, out _); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or JsonException)
        {
            app.Store.Log(error);
            app.Notify(Localization.Text("Quick setup"), Localization.Text("Loading settings failed: ") + Localization.Text(error.Message));
            return null;
        }
    }

    // Windows deletes its own link when a program is unpinned from the taskbar, so the dock gets a copy.
    private List<Shortcut> Pins()
    {
        if (pins != null || scene.Pins.Count == 0) return pins ?? [];
        string folder = Path.Combine(app.Store.DirectoryPath, "dock-links");
        return pins = scene.Pins.Select(pin =>
        {
            if (!pin.Target.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return pin;
            try
            {
                Directory.CreateDirectory(folder);
                string copy = Path.Combine(folder, Path.GetFileName(pin.Target)); File.Copy(pin.Target, copy, true);
                return new Shortcut { Name = pin.Name, Target = copy, AppId = pin.AppId };
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { app.Store.Log(error); return pin; }
        }).ToList();
    }
}
