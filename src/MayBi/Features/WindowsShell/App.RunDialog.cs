using System;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class App
{
    private RunDialogWindow? runDialog;
    private RunDialogHistory? runHistory;
    private RunKeyHook? runKeys;
    private bool runKeysPaused, runLookWatched, runLookChanged;
    private string runLook = "";

    // Win + R belongs to MayBi only while its own window is chosen; the styled Windows dialog keeps the original route.
    private void ConfigureRunKeys()
    {
        bool wanted = !DiagnosticMode && !quitting && Settings.NativeRunDialogEnabled && Settings.RunDialogKind == "MayBi" && !WindowsRunList.Forbidden();
        if (!wanted) { runKeys?.Dispose(); runKeys = null; return; }
        if (runKeys != null) return;
        var visibility = VisibilityCoordinator.For(this);
        visibility.Changed -= PauseRunKeys;
        visibility.Changed += PauseRunKeys;
        PauseRunKeys(visibility.Current);
        runKeys = new RunKeyHook(Dispatcher, () => !Volatile.Read(ref runKeysPaused), OpenRunDialog);
        _ = RunSuggestions.Load();
    }

    // In a game the keys stay with Windows, as they do for Start.
    private void PauseRunKeys(VisibilitySnapshot snapshot) => Volatile.Write(ref runKeysPaused, StartKeyPolicy.SuspendFor(snapshot));

    internal void OpenRunDialog()
    {
        if (quitting) return;
        if (runDialog is { Resting: false })
        {
            runDialog.FocusCommand();
            return;
        }
        // The kept window has the colours, words and sizes it was made with: after a change, or on another display, a new one is made.
        if (!runLookWatched)
        {
            runLookWatched = true;
            void Changed() => runLookChanged = true;
            SettingsChanged += Changed; ThemeInk.Changed += Changed; WallpaperTint.Changed += Changed;
        }
        var screen = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        double scale = Native.Scale(screen);
        string look = screen.DeviceName + screen.Bounds + scale + Accessibility.TextScale + Accessibility.HighContrast + StartCards.Accent().Color;
        if (runLookChanged || runLook != look) runDialog?.Close();

        runHistory ??= DiagnosticMode
            ? new RunDialogHistory(null, ["notepad.exe \"Sample notes.txt\"", "ms-settings:", "%TEMP%"])
            : new RunDialogHistory(Store.DirectoryPath, windows: new WindowsRunList());
        runHistory.Join();
        if (runDialog != null) { runDialog.Return(screen.WorkingArea, scale); return; }
        (runLookChanged, runLook) = (false, look);
        string provider = Settings.FileManagerProvider;
        runDialog = new RunDialogWindow(runHistory, DiagnosticMode
            ? (_, _) => Task.FromResult<string?>(null)
            : (text, administrator) => Task.Run(() => RunDialogCommand.Launch(text, administrator, path => ExplorerLaunch.TryStartProvider(provider, path))),
            live: !DiagnosticMode) { Keep = true };
        runDialog.Closed += (_, _) => runDialog = null;
        runDialog.Show();
        runDialog.FocusCommand();
    }
}
