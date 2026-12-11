using System;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayDockLibraryNewLabels {get;set;}=true;
}

// Marks applications that appeared after the library's first scan and have
// not been opened since. The first scan stamps every installed app with the
// same time, so that earliest stamp is the baseline and nothing is "new" on a
// fresh install.
internal static class MayDockLibraryNew
{
    internal static readonly TimeSpan Window=TimeSpan.FromDays(7);
    private const long Grace=60*60*1000;

    internal static bool IsNew(Settings s,string id,long now)
    {
        if(!s.MayDockLibraryNewLabels||s.MayDockLibraryAddedAt is not {Count:>0} added||!added.TryGetValue(id,out long at)||at<=0)return false;
        long baseline=added.Values.Where(v=>v>0).DefaultIfEmpty(at).Min();
        if(at<=baseline+Grace||at>now||now-at>(long)Window.TotalMilliseconds)return false;
        return !(s.MayDockLibraryUsage?.TryGetValue(id,out var usage)==true&&usage.LastOpened>=at);
    }

    internal static bool IsNew(Settings s,string id)=>IsNew(s,id,DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
}
