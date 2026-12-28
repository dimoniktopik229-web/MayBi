using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private static string? playerSamplePath;
    private readonly FileOperationPreviewSession fileOperationLiveSession = new();

    internal static async void PreviewWindowsDesktopMenu(FrameworkElement anchor)
    {
        if (App.Current is not { DiagnosticMode: false } app || !anchor.IsLoaded) return;
        var origin = anchor.PointToScreen(new Point(anchor.ActualWidth / 2, anchor.ActualHeight / 2));
        try
        {
            if (await DesktopContextMenuHost.TryPreviewWindowsMenuAsync(origin, () => anchor.IsLoaded))
                return;
        }
        catch (Exception error) { app.Store.Log(error); }
        if (anchor.IsLoaded)
            app.Notify(Localization.Text("Windows desktop menu"),
                Localization.Text("Leave an empty area of the desktop visible and open the preview again."));
    }

    private FrameworkElement AuthorFileOperationLivePreview()
    {
        const string title = "File Operation Styler live preview";
        return LiveWindowsAction("folder", title,
            "Preview uses a sample transfer. Windows File Explorer keeps its standard dialog.",
            "mayfiles-operation-progress-preview", "Open live preview", FileOperationPreviewSession.IsAvailable, () =>
                fileOperationLiveSession.Show(app.Store.DirectoryPath, Draft.FileOperationPreviewOptions ??
                    new Dictionary<string, string>(StringComparer.Ordinal)));
    }

    private FrameworkElement NativeRunMenuLivePreview() => LiveWindowsAction(
        "keyboard", "Modern Run dialog", "Preview opens the Windows Run dialog using your draft.",
        "native-run-preview-scene", "Open live preview", app.NativeRunDialogAvailable && !app.DiagnosticMode,
        () => app.PreviewNativeRunDialog(Draft));

    private FrameworkElement NativeWindowBorderLivePreview() => LiveWindowsAction(
        "screen", "Windows border preview", "Switch the system border on and off in the sample window.",
        "native-window-border-preview-scene", "Open live preview", app.WindowBorders != null &&
            WindowBorderController.IsSupported, () => app.WindowBorders?.OpenPreview(this, Draft.InvisibleWindowBordersEnabled));

    private static FrameworkElement NativeMediaDefaultsLivePreview(string id, App? runtime) => LiveWindowsAction(
        "music", "Default apps for media", id == "mediaDefaults"
            ? "Select MayBi for each format in Windows Default apps."
            : "After setup, choose the formats MayBi should open in Windows Default apps.",
        "general-scene:" + id, "Open Windows settings", runtime is { DiagnosticMode: false },
        LocalMediaRegistration.OpenDefaults, runtime);

    private static FrameworkElement NativePlayerLivePreview(string id, Settings draft, App? runtime)
    {
        LocalMiniPlayerWindow? player = null;
        FrameworkElement? preview = null;
        preview = LiveWindowsAction("music", "MayBi media player", "The preview opens a silent sample in the player using your draft.",
            "general-scene:" + id, "Open live preview", runtime != null, () =>
            {
                player?.Close();
                player = new LocalMiniPlayerWindow(GetPlayerSample(), draft.CopyForPreview());
                if (preview != null && Window.GetWindow(preview) is { } owner) player.Owner = owner;
                player.Closed += (_, _) => player = null;
                player.Show();
            }, runtime);
        preview.Unloaded += (_, _) => player?.Close();
        return preview;
    }

    private static string GetPlayerSample()
    {
        if (File.Exists(playerSamplePath)) return playerSamplePath!;
        const int sampleRate = 8000;
        var samples = new byte[sampleRate * sizeof(short) * 45];
        var folder = Directory.CreateTempSubdirectory("MayBi-player-preview-");
        string target = Path.Combine(folder.FullName, "Preview.wav");
        using var writer = new BinaryWriter(File.Open(target, FileMode.CreateNew));
        writer.Write("RIFF"u8);
        writer.Write(36 + samples.Length);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * sizeof(short));
        writer.Write((short)sizeof(short));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples.Length);
        writer.Write(samples);
        return playerSamplePath = target;
    }

    private FrameworkElement LiveWindowsAction(string glyph, string title, string description, string automationId,
        string actionLabel, bool enabled, Action action) =>
        LiveWindowsAction(glyph, title, description, automationId, actionLabel, enabled, action, app);

    private static FrameworkElement LiveWindowsAction(string glyph, string title, string description, string automationId,
        string actionLabel, bool enabled, Action action, App? runtime)
    {
        var body = WindowsSpecimenBody(glyph, title);
        body.Children.Add(GeneralCaption(description, 11, SettingsTheme.Quiet));
        var feedback = GeneralCaption("", 11, SettingsTheme.Quiet);
        Accessibility.Live(feedback);
        var button = GeneralAction(title, actionLabel, () =>
        {
            feedback.Text = "";
            try { action(); }
            catch (Exception error)
            {
                runtime?.Store.Log(error);
                Accessibility.Announce(feedback, Localization.Text("Could not open the preview."));
            }
        });
        button.IsEnabled = enabled;
        AutomationProperties.SetAutomationId(button, automationId + ":open");
        body.Children.Add(button);
        body.Children.Add(feedback);
        var result = new GeneralPreviewSurface { Child = WindowsSpecimen(body) };
        AutomationProperties.SetName(result, Localization.Text(title));
        AutomationProperties.SetAutomationId(result, automationId);
        return result;
    }
}
