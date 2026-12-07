using System;
using System.Windows;
using System.Windows.Input;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void FlushPreferenceChanges()
    {
        Keyboard.ClearFocus();
    }
    private void ResetPreferences(string? category)
    {
        if(MessageBox.Show(this,Localization.Text(category=="Clipboard"?"Reset clipboard capture preferences? This can disable capture and clear clipboard history. A preference backup does not restore clipboard content.":PreferenceReset.Summary(category)),Localization.Text("Reset preferences"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        try
        {
            FlushPreferenceChanges();
            settingsDraft.Stage(PreferenceReset.ResetCandidate(Draft,category),needsBackup:true);
            Navigate(current);Save();
            status.Text=Localization.Text("Apply to reset preferences and save a backup.");
        }
        catch(Exception ex){status.Text=Localization.Text("Reset aborted: ")+ex.Message;app.Store.Log(ex);}
    }
    private void RestorePreferences()
    {
        if(MessageBox.Show(this,Localization.Text("Restore the last preference backup? Startup, clipboard capture/history and saved content are kept."),Localization.Text("Restore preferences"),MessageBoxButton.OKCancel,MessageBoxImage.Question)!=MessageBoxResult.OK)return;
        try
        {
            FlushPreferenceChanges();
            settingsDraft.Stage(PreferenceReset.RestoreCandidate(app.Store,Draft));
            Navigate(current);Save();
            status.Text=Localization.Text("Apply to restore preferences from the backup.");
        }
        catch(Exception ex){status.Text=Localization.Text("Restore aborted: ")+ex.Message;app.Store.Log(ex);}
    }
}
