using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// The notification center's "All / Downloads / Apps" filter.
internal static class NotificationKindFilter
{
    internal const string All="all",Downloads="downloads",Apps="apps";
    internal static readonly string[] Kinds={All,Downloads,Apps};
    internal static bool Matches(InternalNotice notice,string kind)=>kind switch
    {
        Downloads=>notice.Kind=="downloads",
        Apps=>notice.Kind=="external",
        _=>true
    };
    internal static IEnumerable<NoticeEntry> Apply(IEnumerable<NoticeEntry> entries,string kind)=>entries.Where(e=>Matches(e.Notice,kind));
    internal static int Count(IEnumerable<NoticeEntry> entries,string kind)=>entries.Count(e=>Matches(e.Notice,kind));
    internal static string Caption(string kind)=>kind switch{Downloads=>"Downloads",Apps=>"Apps",_=>"All"};
}
