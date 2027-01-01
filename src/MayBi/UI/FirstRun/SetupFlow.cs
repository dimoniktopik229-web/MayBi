using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace MayBi;

// The quick setup from its first screen to the real desk. Nothing is changed before "Try it", "My settings" or "Close" after
// "Give Windows back"; a setup that is closed earlier is offered again at the next start.
internal sealed class SetupFlow
{
    private readonly App app;
    private readonly SetupScene scene;
    private bool busy;

    internal SetupFlow(App app)
    {
        this.app = app;
        scene = new SetupScene(Forms.Screen.PrimaryScreen ?? Forms.Screen.AllScreens[0]) { May = app.Assistant.Options.Enabled && app.Store.Load<WelcomeState>("welcome").Completed };
        scene.Message += Receive;
        scene.Failed += reason => { app.Store.Log(new InvalidOperationException("Quick setup page: " + reason)); scene.Close(); if (!busy) app.ShowWelcomeWindow(); };
        scene.Closed += (_, _) => app.SetupClosed(this);
    }

    internal SetupScene Scene => scene;
    internal void Start() => _ = scene.Start();
    internal void Activate() => scene.Activate();

    private async void Receive(string name, JsonElement message)
    {
        if (busy) return;
        try
        {
            switch (name)
            {
                case "save": SavePreset(SetupDesk.Read(message.GetProperty("desk"))); break;
                case "finish":
                    busy = true;
                    var desk = SetupDesk.Read(message.GetProperty("desk"));
                    if (!Apply(s => desk.Apply(s, Pins()))) return;
                    ApplyAssistant(desk.Ai);
                    if (desk.On.GetValueOrDefault("note") && app.Tools.DesktopNotes.Document.Items.Count == 0) app.NewNote();
                    await Reveal();
                    SetupTip.Show(app, message);
                    break;
                case "load":
                    busy = true;
                    if (PickSettings() is { } loaded && Apply(s => SettingsPresetPolicy.Apply(SettingsPresetPolicy.Capture(loaded), s))) await Reveal();
                    else busy = false;
                    break;
                case "close": busy = true; 
                    if (!Apply(SetupDesk.Clear)) return;
                    // Nothing of MayBi stays in sight; the top edge of the screen or the tray brings the island.
                    if (!app.InterfaceHidden) app.ToggleInterface();
                    await Reveal(); break;
            }
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            app.Store.Log(error);
            // A desk that could not be saved is still on the screen and can be used.
            if (name == "save") MessageBox.Show(scene, Localization.Text("The preset file could not be saved."), "MayBi"); else Refuse(error.Message);
        }
    }

    // One step: the settings as they were stay in "Back to before" among the presets.
    private bool Apply(Action<Settings> change)
    {
        var draft = new SettingsDraft(app.Settings) { ReturnPoint = new(SettingsPresetPolicy.Capture(app.Settings)) };
        change(draft.Working);
        if (!app.ApplySettingsDraft(draft)) { Refuse(app.SettingsApplyError); return false; }
        WelcomeSetup.Complete(app.Store);
        return true;
    }

    private void Refuse(string reason)
    {
        scene.Close();
        app.Notify(Localization.Text("Quick setup"), Localization.Text(reason));
    }

    // MayBi's own windows come back under the page, get a moment to be drawn, and the page melts into them.
    private async Task Reveal()
    {
        app.ShowPanelsAfterSetup();
        await app.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
        await Task.Delay(500);
        await scene.Leave();
    }

    private void ApplyAssistant(string choice)
    {
        bool on = choice != "off";
        if (app.Assistant.Options.Enabled == on) return;
        app.Assistant.Options.Enabled = on; app.Assistant.SaveOptions();
    }

    private void SavePreset(SetupDesk desk)
    {
        var copy = new SettingsDraft(app.Settings).Working; desk.Apply(copy, Pins());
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
        if (dialog.ShowDialog(scene) != true) return null;
        try { return SettingsBackupFile.ImportCandidate(SettingsBackupFile.Read(dialog.FileName), app.Settings, out _); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException or JsonException)
        {
            app.Store.Log(error);
            MessageBox.Show(scene, Localization.Text("Loading settings failed: ") + Localization.Text(error.Message), "MayBi");
            return null;
        }
    }

    // Windows deletes its own link when a program is unpinned from the taskbar, so the dock gets a copy.
    private List<Shortcut> Pins()
    {
        string folder = Path.Combine(app.Store.DirectoryPath, "dock-links");
        return scene.Pins.Select(pin =>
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
