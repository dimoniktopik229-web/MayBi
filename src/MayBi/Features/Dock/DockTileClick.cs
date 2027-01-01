using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace MayBi;

internal enum DockTileClick { Ordinary, NewWindow, Administrator, NextWindow }

// The clicks of the Windows taskbar on the icons of the dock.
internal static class DockTileClicks
{
    internal static DockTileClick Read(ModifierKeys keys,bool middle,int windows,bool launchable)
    {
        bool control=keys.HasFlag(ModifierKeys.Control),shift=keys.HasFlag(ModifierKeys.Shift);
        if(launchable&&control&&shift&&!middle)return DockTileClick.Administrator;
        if(launchable&&(middle||shift&&!control))return DockTileClick.NewWindow;
        return control&&!shift&&!middle&&windows>1?DockTileClick.NextWindow:DockTileClick.Ordinary;
    }
    // From another app its last used window comes first, then one after another. The list arrives in the order
    // the windows lie on the screen, which every step changes, so the steps go by handle.
    internal static DockWindow Next(IReadOnlyList<DockWindow> windows,nint foreground)
    {
        if(!windows.Any(w=>w.Handle==foreground))return windows.FirstOrDefault(w=>!w.Minimized)??windows[0];
        var steady=windows.OrderBy(w=>(long)w.Handle).ToArray();
        return steady.FirstOrDefault(w=>(long)w.Handle>foreground)??steady[0];
    }
}
