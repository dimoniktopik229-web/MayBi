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
    // Where the MayBi buttons at the start end and those at the end begin.
    // -1 when there are none, or no apps between them.
    internal static (int Leading,int Trailing) UtilityEdges(IReadOnlyList<string> ordered,bool startApart=false)
    {
        static bool Utility(string id)=>id.StartsWith("utility:",StringComparison.OrdinalIgnoreCase);
        int first=0,last=ordered.Count;
        // With Start in the dock its icon and the search are a section of their own, and the line stands right after them.
        if(startApart)while(first<ordered.Count&&(ordered[first].Equals(DockLayoutPolicy.Start,StringComparison.OrdinalIgnoreCase)||ordered[first].Equals(DockLayoutPolicy.Search,StringComparison.OrdinalIgnoreCase)))first++;
        if(first==0)while(first<ordered.Count&&Utility(ordered[first]))first++;
        if(first==ordered.Count)return (-1,-1);
        while(last>0&&Utility(ordered[last-1]))last--;
        return (first>0?first:-1,last<ordered.Count?last:-1);
    }
    internal static bool DropPinsRunning(IReadOnlyList<string> ordered,IEnumerable<string> running,bool separated,string id,int slot)
    {
        if(!separated)return false;
        var right=running.ToHashSet(StringComparer.OrdinalIgnoreCase);if(!right.Contains(id))return false;
        int separator=SeparatorIndex(ordered,right,true);
        return separator>0&&slot>=0&&slot<=separator;
    }
}
