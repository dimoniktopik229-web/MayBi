using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace MayBi;

// Every way out of the editor asks about unsaved changes in one place: back to the player, the exported video,
// the close button, Alt+F4, the windows the editor belongs to and quitting MayBi.
internal sealed partial class MediaTimelineWindow
{
    // Diagnostics run without a person who could answer.
    private static readonly bool unattended = Array.Exists(Environment.GetCommandLineArgs(), argument => argument == "--isolated-diagnostics");
    private readonly List<Window> guarded = [];
    private Task? projectSaving;
    private string? importedSnapshot;
    private bool leaving, leaveAllowed;
    // Yes saves, No leaves without saving, anything else stays.
    internal Func<MessageBoxResult> AskToSave;
    internal Func<string?> ChooseProjectFile;
    internal Func<string, string, Task> WriteProject = WriteProjectFile;

    // The clip the editor was opened with is not work of the person yet.
    internal bool HasUnsavedChanges => !closed && !unattended && project.Snapshot() is var now && now != savedProjectSnapshot && now != importedSnapshot;

    private MessageBoxResult ShowSaveQuestion() => MessageBox.Show(EditorOwner, Localization.Text("This timeline has unsaved changes. Save them before closing?"),
        Localization.Text("MayBi timeline editor"), MessageBoxButton.YesNoCancel, MessageBoxImage.Question, MessageBoxResult.Cancel);

    // False keeps the editor open with its project.
    internal async Task<bool> ConfirmLeaveAsync()
    {
        if (closed || leaveAllowed) return true;
        if (leaving) return false;
        leaving = true;
        try
        {
            if (projectSaving is { } writing) await writing;
            if (HasUnsavedChanges)
            {
                var answer = AskToSave();
                if (answer == MessageBoxResult.Yes) await SaveProjectAsync();
                // Not written, or changed again while it was being written.
                if (!closed && (answer == MessageBoxResult.Yes ? HasUnsavedChanges : answer != MessageBoxResult.No)) return false;
            }
            return leaveAllowed = true;
        }
        finally { leaving = false; }
    }

    // Quitting MayBi closes every window without asking any of them, so the editors are asked before it.
    internal static async Task<bool> ConfirmLeaveAllAsync()
    {
        var editors = Application.Current?.Windows.OfType<MediaTimelineWindow>().ToArray() ?? [];
        foreach (var editor in editors)
        {
            if (await editor.ConfirmLeaveAsync()) continue;
            foreach (var other in editors) other.leaveAllowed = false;
            return false;
        }
        return true;
    }
    internal static bool AnyUnsavedChanges => Application.Current?.Windows.OfType<MediaTimelineWindow>().Any(editor => editor.HasUnsavedChanges || editor.projectSaving != null) == true;

    // A closing owner or main window takes the editor with it and the editor's own Closing is not raised then, so they are watched too.
    private void GuardClosing()
    {
        void Guard(Window window) { if (!guarded.Contains(window)) { guarded.Add(window); window.Closing += AskBeforeClosing; } }
        for (Window? window = EditorOwner; window != null; window = window.Owner) Guard(window);
        if (Application.Current is { ShutdownMode: ShutdownMode.OnMainWindowClose, MainWindow: { } main }) Guard(main);
    }

    private void StopGuarding()
    {
        foreach (var window in guarded) window.Closing -= AskBeforeClosing;
        guarded.Clear();
    }

    private void AskBeforeClosing(object? sender, CancelEventArgs e)
    {
        if (e.Cancel || leaveAllowed || !HasUnsavedChanges && projectSaving == null) return;
        // The question and the file need time, so this close is called off and repeated after the answer. A shutdown
        // of Windows or of the whole program does not wait for it: there the window is gone before the question.
        e.Cancel = true; var window = (Window)sender!;
        Dispatcher.BeginInvoke(async () =>
        {
            if (closed || !await ConfirmLeaveAsync() || closed) return;
            var own = EditorOwner; own.Close();
            if (window != own && closed) window.Close();
            leaveAllowed = false;
        });
    }

    private async void CloseEditor()
    {
        if (!await ConfirmLeaveAsync() || closed) return;
        if (returnToPlayer != null) returnToPlayer(); else Close();
        leaveAllowed = false;
    }
}
