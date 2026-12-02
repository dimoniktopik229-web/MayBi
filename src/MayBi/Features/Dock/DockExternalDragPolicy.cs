using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

internal static class DockExternalDragPolicy
{
    // A desktop launcher is a pinning target, not a document to pass to
    // whichever running application happens to be under the pointer.
    private static readonly HashSet<string> Launchers=new(StringComparer.OrdinalIgnoreCase){".lnk",".url",".exe",".appref-ms"};
    internal static bool LauncherDrop(IReadOnlyCollection<string> paths)=>paths.Count>0&&paths.All(path=>!string.IsNullOrWhiteSpace(path)&&Launchers.Contains(Path.GetExtension(path)));
}
