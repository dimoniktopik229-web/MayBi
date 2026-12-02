using System;

namespace MayBi;

public sealed partial class Settings
{
    public bool WindowsTaskbarHideEnabled {get;set;}
    public bool DesktopContextMenuEnabled {get;set;}
    public string WindowsTaskbarHotkeyModifiers {get;set;}="Ctrl+Alt";
    public string WindowsTaskbarHotkeyKey {get;set;}="B";

    private void NormalizeWindowsShell()
    {
        if(WindowsTaskbarHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))WindowsTaskbarHotkeyModifiers="Ctrl+Alt";
        if(WindowsTaskbarHotkeyKey is not {Length:1} || WindowsTaskbarHotkeyKey[0]<'A' || WindowsTaskbarHotkeyKey[0]>'Z')WindowsTaskbarHotkeyKey="B";
    }
}

internal static class WindowsShellHotkeyPolicy
{
    internal static uint Modifiers(string value)=>value switch{"Ctrl+Shift"=>6u,"Alt+Shift"=>5u,_=>3u};
    internal static bool Conflicts(Settings s)
    {
        bool Same(bool enabled,string modifiers,string key)=>enabled && modifiers==s.WindowsTaskbarHotkeyModifiers && key==s.WindowsTaskbarHotkeyKey;
        return Same(s.HotkeyEnabled,s.HotkeyModifiers,s.HotkeyKey) || Same(s.VisibilityHotkeyEnabled,s.VisibilityHotkeyModifiers,s.VisibilityHotkeyKey) || Same(s.TuckHotkeyEnabled,s.TuckHotkeyModifiers,s.TuckHotkeyKey);
    }
}
