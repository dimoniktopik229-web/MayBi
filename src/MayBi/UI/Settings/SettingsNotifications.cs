using System;
using System.Collections.Generic;
using System.Windows;
using Microsoft.Win32;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddNotificationDownloadEditors(Settings s,Dictionary<string,FrameworkElement> controls,Dictionary<string,FrameworkElement> supplements)
    {
        var folder=NotificationStatus();

        string EffectivePath()
        {
            if(s.DownloadsFolder.Length>0)return s.DownloadsFolder;
            if(app.DiagnosticMode)return @"C:\MayBi demo\Windows Downloads";
            try{return DownloadArrivals.KnownFolder();}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                return Localization.Text("Downloads folder unavailable.");
            }
        }

        void UpdatePath()=>Accessibility.Announce(folder,EffectivePath());
        void ChangeFolder(string path)
        {
            if(string.Equals(s.DownloadsFolder,path,StringComparison.Ordinal))return;
            s.DownloadsFolder=path;
            UpdatePath();
            Save();
            RefreshOpenNotificationPreview();
        }

        void ChooseFolder()
        {
            if(app.DiagnosticMode)
            {
                ChangeFolder(@"C:\MayBi demo\Incoming");
                return;
            }
            var dialog=new OpenFolderDialog{Title=Localization.Text("Choose a download folder to monitor")};
            if(dialog.ShowDialog(this)==true)ChangeFolder(dialog.FolderName);
        }

        UpdatePath();
        controls["watch"]=GeneralSwitch(s.DownloadsEnabled,value=>s.DownloadsEnabled=value);
        controls["folder"]=GeneralAction("Download folder","Choose folder…",ChooseFolder);
        controls["defaultFolder"]=GeneralAction("Restore Windows Downloads","Restore folder",()=>ChangeFolder(""));
        supplements["folder"]=folder;
    }
}
