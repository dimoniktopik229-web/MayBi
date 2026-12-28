using System;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class App
{
    private RunDialogWindow? runDialog;
    private RunDialogHistory? runHistory;

    internal void OpenRunDialog()
    {
        if (quitting) return;
        if (runDialog != null)
        {
            runDialog.FocusCommand();
            return;
        }

        runHistory ??= DiagnosticMode
            ? new RunDialogHistory(null, ["notepad.exe \"Sample notes.txt\"", "ms-settings:", "%TEMP%"])
            : new RunDialogHistory(Store.DirectoryPath);
        string provider = Settings.FileManagerProvider;
        runDialog = new RunDialogWindow(runHistory, DiagnosticMode
            ? _ => Task.FromResult<string?>(null)
            : text => Task.Run(() => RunDialogCommand.Launch(text, path => ExplorerLaunch.TryStartProvider(provider, path))),
            allowBrowse: !DiagnosticMode);
        runDialog.Closed += (_, _) => runDialog = null;
        runDialog.Show();
        runDialog.FocusCommand();
    }
}
