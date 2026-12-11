using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddWindowsAppearanceControls(Dictionary<string,Control> controls,
        Dictionary<string,FrameworkElement> supplements)
    {
        foreach(var entry in WindhawkCatalog.Entries)
        {
            switch(entry.ModId)
            {
                case "macos-minimize-animation":
                    AddMayDockGenieControls(entry.ModId,controls,supplements);
                    break;
                case "file-operation-styler":
                    AddNativeFileOperationControls(entry.ModId,controls,supplements);
                    break;
                case "modern-run-dialog-ui":
                    AddNativeRunDialogControls(entry.ModId,controls,supplements);
                    break;
                case "windows-11-settings-styler":
                    AddNativeSettingsStylerControls(entry.ModId,controls,supplements);
                    break;
                case "invisible-borders":
                    AddSystemBorderControls(entry.ModId, controls, supplements);
                    break;
                case "explorer-steam-games":
                    AddSteamExplorerIntegrationControls(entry.ModId,controls,supplements);
                    break;
                default:
                    controls[entry.ModId]=GeneralAction(entry.Title,"View author preview",
                        ()=>ShowIllustratedPreview(entry.ModId));
                    supplements[entry.ModId]=UI.Caption("Author example. Standalone integration is in development.",11,SettingsTheme.Quiet);
                    break;
            }
        }
    }
}
