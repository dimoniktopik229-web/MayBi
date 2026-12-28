using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private const string WindowsIntegrationCategory="WindowsIntegration";
    private const string WindowsTaskbarSection="Original Windows taskbars";

    private static readonly GeneralGroup[] WindowsIntegrationGroups =
    [
        new("Windows File Explorer","Windows File Explorer","Choose how folders and drives open, or restore Windows File Explorer.","folder","windows",
        [
            new("explorerReplacement","Use the selected file manager in Windows","Open folders, drives and Win+E with the selected file manager.","folder"),
            new("explorerReplacementRestore","Restore Windows File Explorer","Return folder opening and Win+E to their previous Windows handlers.","restore")
        ]),
        new(WindowsTaskbarSection,WindowsTaskbarSection,"Hide or restore the original taskbars, configure the recovery shortcut and set MayDock clearance.","version","windows",
        [
            new("windowsTaskbars","Allow hiding Windows taskbars","Apply to hide the original taskbars after the recovery shortcut is registered. Disabling restores them.","version"),
            new("windowsTaskbarModifiers","Windows taskbar shortcut modifiers","Choose the modifier keys for the taskbar recovery shortcut.","choose"),
            new("windowsTaskbarKey","Windows taskbar shortcut key","Choose the letter for the taskbar recovery shortcut.","keyboard"),
            new("windowsTaskbarToggle","Hide / show Windows taskbars","Immediate action using the saved permission and registered recovery shortcut.","eye"),
            new("windowsTaskbarRestore","Restore Windows taskbars","Immediate recovery action. Also available from the MayBi tray menu.","restore"),
            new("dockTaskbar","Keep clear of Windows taskbar","Keep MayDock inside the working area when an original taskbar is visible.","behavior")
        ]),
        new("Desktop and Start","Desktop and Start","Choose what opens from the desktop and from the Windows key.","home","windows",
        [
            new("desktopContextMenu","MayBi desktop context menu","Right-click an empty desktop area to open MayBi's menu. Shift+right-click opens the Windows menu.","behavior"),
            new("winStart","Win opens MayBi Start","Win opens MayBi Start; Ctrl+Win opens Windows Start. Other Win shortcuts keep working.","home")
        ]),
        new("Windows volume keys","Windows volume keys","Choose which volume indicator appears when you use the standard volume keys.","music","windows",
        [
            new("volumeKeys","Use MayBi for standard volume keys","Optional: MayBi handles the standard volume up, volume down and mute keys instead of Windows. Some device-specific keys may still show the Windows indicator.","music")
        ]),
        new("Windows media defaults","Windows media defaults","Offer MayBi in Windows Default apps and configure its player.","screen","windows",
        [
            new("mediaRegistration","Offer MayBi for photo, video and audio files","Apply opens Windows Settings for choosing or restoring media defaults.","screen"),
            new("mediaDefaults","Default apps for media","Choose which apps open media files from File Explorer.","folder"),
            new("mediaExpanded","Show media tools on open","You can also reveal tools with the arrow at the top of the viewer.","view"),
            new("mediaPinned","Keep player windows on top","Use this as the starting position for new viewer windows.","screen"),
            new("mediaAutoPlay","Play video and audio automatically","When off, the file opens ready for you to press Play.","music"),
            new("mediaRewind","Rewind step","How far the player jumps back with the button or Left key.","clock"),
            new("mediaForward","Fast-forward step","How far the player jumps forward with the button or Right key.","clock"),
            new("mediaMenuColors","Media menu colors","Choose the background and selection colors for photo, video and audio menus.","palette")
        ]),
        new("Windows appearance mods", "Windows appearance mods",
            "MayBi tools and author previews for Windows appearance.", "palette", "windows",
            WindhawkCatalog.Entries.Select(entry =>
                new GeneralOption(entry.ModId, entry.Title, entry.Description, entry.Glyph)).ToArray())
    ];

    private void WindowsIntegrationSettings()
    {
        var controls=new Dictionary<string,Control>();
        var supplements=new Dictionary<string,FrameworkElement>();
        AddGeneralWindowsControls(controls,supplements);
        AddWindowsAppearanceControls(controls,supplements);
        BuildIllustratedSettings(WindowsIntegrationGroups,
            controls.ToDictionary(entry=>entry.Key,entry=>(FrameworkElement)entry.Value),
            WindowsIntegrationPreview,
            supplements,WindowsIntegrationOverview);
    }

    private static SettingsSearchItem WindowsIntegrationTarget(string optionId)
    {
        foreach(var group in WindowsIntegrationGroups)
        {
            var option=group.Options.FirstOrDefault(item=>item.Id==optionId);
            if(option!=null)
                return new(option.Title,WindowsIntegrationCategory,group.Section,GeneralControlId(option.Id),option.Description);
        }
        return new("Windows integration",WindowsIntegrationCategory,"","","");
    }

    private Button WindowsIntegrationLink(string optionId)
        =>UI.CaptionButton("Open Windows integration",()=>OpenSettingsSearchResult(WindowsIntegrationTarget(optionId)));
}
