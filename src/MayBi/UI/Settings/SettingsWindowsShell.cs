using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void WindowsShellSettings()
    {
        var s=Draft;
        var state=UI.Text("",12,UI.Muted);
        var modifiers=new ComboBox{ItemsSource=new[]{"Ctrl+Alt","Ctrl+Shift","Alt+Shift"},SelectedItem=s.WindowsTaskbarHotkeyModifiers};
        UI.LocalizedName(modifiers,"Windows taskbar shortcut modifiers");
        var key=new ComboBox{ItemsSource=Enumerable.Range('A',26).Select(n=>((char)n).ToString()).ToArray(),SelectedItem=s.WindowsTaskbarHotkeyKey};
        UI.LocalizedName(key,"Windows taskbar shortcut key");
        modifiers.SelectionChanged+=(_,_)=>{s.WindowsTaskbarHotkeyModifiers=modifiers.SelectedItem?.ToString()??"Ctrl+Alt";Save();};
        key.SelectionChanged+=(_,_)=>{s.WindowsTaskbarHotkeyKey=key.SelectedItem?.ToString()??"B";Save();};
        var restore=UI.CaptionButton("Restore Windows taskbars",()=>app.WindowsShell?.Restore());
        var toggle=UI.CaptionButton("Hide / show Windows taskbars",()=>app.WindowsShell?.Toggle());
        void Update()
        {
            state.Text=app.DiagnosticMode?Localization.Text("Windows shell changes are disabled in diagnostics."):
                Localization.Text(app.WindowsShell?.Status??"Windows taskbars are visible")+(app.WindowsShell?.ShortcutRegistered==true?" · "+app.WindowsShell.Shortcut:"");
            toggle.IsEnabled=app.WindowsShell?.ShortcutRegistered==true && s.WindowsTaskbarHideEnabled;
            restore.IsEnabled=!app.DiagnosticMode;
        }
        var section=Section("Original Windows taskbars",
            Check("Hide Windows taskbars on all monitors",s.WindowsTaskbarHideEnabled,v=>s.WindowsTaskbarHideEnabled=v),
            UI.Caption("Default: Ctrl+Alt+B. The shortcut toggles the original taskbars while this option is enabled. A working shortcut is required before MayBi hides them.",11,UI.Muted),modifiers,key,ShortcutPreview("WindowsTaskbar"),state,toggle,restore,
            UI.Caption("Taskbars return when you disable this option or quit MayBi. Shell changes restore them until you use the shortcut again. Restore is also available from the MayBi tray menu.",11,UI.Muted),
            UI.Caption("Only the taskbars are hidden. Windows Start, desktop icons and the Windows key keep their normal behavior.",11,UI.Muted));
        section.Loaded+=(_,_)=>{if(app.WindowsShell!=null)app.WindowsShell.Changed+=Update;Update();};
        section.Unloaded+=(_,_)=>{if(app.WindowsShell!=null)app.WindowsShell.Changed-=Update;};
        page.Children.Add(section);Update();
    }
}
