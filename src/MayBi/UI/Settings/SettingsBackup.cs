using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

// Save settings to a file and load them from one. Loading only fills the draft:
// the owner reviews it and presses Apply, exactly like a reset.
public sealed partial class SettingsWindow
{
    private string backupCategory = "MayDock";

    private ComboBox BackupScopeBox()
    {
        var categories = PreferenceReset.Categories.Where(pair => pair.Value.Length > 0).Select(pair => pair.Key).ToArray();
        var scope = new ComboBox
        {
            ItemsSource = categories.Select(CategoryTitle).ToArray(),
            SelectedIndex = Math.Max(0, Array.IndexOf(categories, backupCategory))
        };
        scope.SelectionChanged += (_, _) => { if (scope.SelectedIndex >= 0) backupCategory = categories[scope.SelectedIndex]; };
        return scope;
    }

    private void ExportSettingsBackup(string? category)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = Localization.Text("Save MayBi settings"),
            Filter = "MayBi backup|*" + SettingsBackupFile.Extension,
            FileName = category == null ? "MayBi-settings" + SettingsBackupFile.Extension : "MayBi-" + category + SettingsBackupFile.Extension
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            FlushPreferenceChanges();
            File.WriteAllText(dialog.FileName, SettingsBackupFile.Export(Draft, category));
            status.Text = Localization.Text("Settings saved to a file.");
        }
        catch (Exception ex) { status.Text = Localization.Text("Saving settings failed: ") + ex.Message; app.Store.Log(ex); }
    }

    private void ImportSettingsBackup()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = Localization.Text("Load MayBi settings"),
            Filter = "MayBi backup|*" + SettingsBackupFile.Extension + "|JSON|*.json"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            FlushPreferenceChanges();
            if (new FileInfo(dialog.FileName).Length > SettingsBackupFile.MaxBytes) throw new InvalidDataException("The backup file is too large.");
            var candidate = SettingsBackupFile.ImportCandidate(File.ReadAllText(dialog.FileName), Draft, out int applied);
            settingsDraft.Stage(candidate);
            Navigate(current); Save();
            status.Text = Localization.Format("Apply to load {0} settings from the file.", applied);
        }
        catch (Exception ex) { status.Text = Localization.Text("Loading settings failed: ") + ex.Message; app.Store.Log(ex); }
    }
}
