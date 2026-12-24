using System;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public bool WindowsTaskbarHideEnabled {get;set;}
    public bool DesktopContextMenuEnabled {get;set;}
    public bool ExplorerStyleEnabled { get; set; }
    public bool InvisibleWindowBordersEnabled { get; set; }
    public bool InvisibleWindowBordersSpecialWindows { get; set; }
    public bool MayFilesOperationStyleEnabled { get; set; }
    public bool ExplorerReplacementEnabled { get; set; }
    public string FileManagerProvider { get; set; } = "MayFiles";
    public string WindowsTaskbarHotkeyModifiers {get;set;}="Ctrl+Alt";
    public string WindowsTaskbarHotkeyKey {get;set;}="B";

    private void NormalizeWindowsShell()
    {
        FileManagerProvider = ExplorerShellCommand.NormalizeProvider(FileManagerProvider);
        if(WindowsTaskbarHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))WindowsTaskbarHotkeyModifiers="Ctrl+Alt";
        if(WindowsTaskbarHotkeyKey is not {Length:1} || WindowsTaskbarHotkeyKey[0]<'A' || WindowsTaskbarHotkeyKey[0]>'Z')WindowsTaskbarHotkeyKey="B";
    }
}

internal static class WindowsShellHotkeyPolicy
{
    internal static uint Modifiers(string value)=>value switch{"Ctrl+Shift"=>6u,"Alt+Shift"=>5u,_=>3u};
    // Letters, digits and F1 to F11. Windows keeps F12 for debuggers.
    internal static readonly string[] Keys=Enumerable.Range('A',26).Concat(Enumerable.Range('0',10)).Select(key=>((char)key).ToString()).Concat(Enumerable.Range(1,11).Select(number=>"F"+number)).ToArray();
    internal static uint KeyCode(string key)=>key.Length==1?key[0]:0x6Fu+uint.Parse(key.AsSpan(1),System.Globalization.CultureInfo.InvariantCulture);
    internal static bool Conflicts(Settings s)
    {
        bool Same(bool enabled,string modifiers,string key)=>enabled && modifiers==s.WindowsTaskbarHotkeyModifiers && key==s.WindowsTaskbarHotkeyKey;
        return Same(s.HotkeyEnabled,s.HotkeyModifiers,s.HotkeyKey) || Same(s.VisibilityHotkeyEnabled,s.VisibilityHotkeyModifiers,s.VisibilityHotkeyKey) || Same(s.TuckHotkeyEnabled,s.TuckHotkeyModifiers,s.TuckHotkeyKey)
            || Same(s.MayDockLibraryHotkeyEnabled,s.MayDockLibraryHotkeyModifiers,s.MayDockLibraryHotkeyKey)
            || Same(s.FocusDimHotkeyEnabled,s.FocusDimHotkeyModifiers,s.FocusDimHotkeyKey)
            || Same(s.CaptureHotkeyEnabled,s.CaptureHotkeyModifiers,s.CaptureHotkeyKey);
    }
}
