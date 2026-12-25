using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MayBi;

public sealed partial class App
{
    private QuickLookWindow? quickLook;
    private int quickLookRequest;

    // The files a place shows, in its order. One file alone is leafed through with its folder.
    internal async void LookAtFiles(IEnumerable<string> paths, string current, Action? closed = null)
    {
        var given = paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        int mine = ++quickLookRequest;
        var (row, index) = await Task.Run(() => QuickLook.Row(given, current));
        if (quitting || mine != quickLookRequest) { closed?.Invoke(); return; }
        LookAt(row.Select(QuickLook.File).ToArray(), index, closed);
    }

    internal void LookAt(IReadOnlyList<QuickLookItem> items, int index, Action? closed = null)
    {
        quickLookRequest++;
        quickLook?.Close();
        if (quitting || items.Count == 0) { closed?.Invoke(); return; }
        var window = quickLook = new QuickLookWindow(items, index, live: !DiagnosticMode);
        window.Closed += (_, _) => { if (quickLook == window) quickLook = null; closed?.Invoke(); };
        window.Present();
    }
}
