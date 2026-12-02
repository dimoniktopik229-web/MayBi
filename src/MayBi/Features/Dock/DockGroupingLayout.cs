using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Grouping is only a projection; the user's complete free order remains saved
// and is recovered when the separator is disabled.
internal static class DockGroupingLayout
{
    internal static string[] Arrange(IEnumerable<string> ordered,IEnumerable<string> running,bool separated)
    {
        var all=ordered.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(!separated)return all;
        var right=running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return all.Where(x=>!right.Contains(x)).Concat(all.Where(right.Contains)).ToArray();
    }
    internal static int SeparatorIndex(IReadOnlyList<string> ordered,IEnumerable<string> running,bool separated)
    {
        if(!separated)return -1;var right=running.ToHashSet(StringComparer.OrdinalIgnoreCase);
        for(int i=1;i<ordered.Count;i++)if(right.Contains(ordered[i])&&!right.Contains(ordered[i-1]))return i;
        return -1;
    }
    internal static bool DropPinsRunning(IReadOnlyList<string> ordered,IEnumerable<string> running,bool separated,string id,int slot)
    {
        if(!separated)return false;
        var right=running.ToHashSet(StringComparer.OrdinalIgnoreCase);if(!right.Contains(id))return false;
        int separator=SeparatorIndex(ordered,right,true);
        return separator>0&&slot>=0&&slot<=separator;
    }
}
