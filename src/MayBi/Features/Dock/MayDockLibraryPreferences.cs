using System;
using System.Linq;

namespace MayBi;

// Library preferences added with the list view, the global hotkey, utility
// filtering, the New label and themes. Kept in one place so a reset of the
// MayDock category and an old backup both treat them the same way.
public sealed partial class Settings
{
    public string MayDockLibraryView {get;set;}="Grid";
    public bool MayDockLibraryHotkeyEnabled {get;set;}=true;
    public string MayDockLibraryHotkeyModifiers {get;set;}="Ctrl+Alt";
    public string MayDockLibraryHotkeyKey {get;set;}="L";
    public bool MayDockLibraryShowUtilities {get;set;}=false;
}

internal static class MayDockLibraryPreferences
{
    internal static readonly string[] Views=["Grid","List"];
    internal static void Normalize(Settings s)
    {
        MayDockLibraryThemes.Normalize(s);HotCornerPolicy.Normalize(s);MayDockLibraryCategoryLook.Normalize(s);
        if(!Views.Contains(s.MayDockLibraryView))s.MayDockLibraryView="Grid";
        if(s.MayDockLibraryHotkeyModifiers is not ("Ctrl+Alt" or "Ctrl+Shift" or "Alt+Shift"))s.MayDockLibraryHotkeyModifiers="Ctrl+Alt";
        if(s.MayDockLibraryHotkeyKey is not {Length:1}||s.MayDockLibraryHotkeyKey[0]<'A'||s.MayDockLibraryHotkeyKey[0]>'Z')s.MayDockLibraryHotkeyKey="L";
    }
}
