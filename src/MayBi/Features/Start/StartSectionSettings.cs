using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// What MayBi Start shows and where it searches. Every default is the menu as it was.
public sealed partial class Settings
{
    // Comma separated ids from StartSections.Ids, from the top of the menu down.
    public string StartSectionOrder {get;set;}="Greeting,Search,Pinned,Recent,Monitoring,Tools";
    public bool StartShowSearch {get;set;}=true;
    public bool StartShowMonitoring {get;set;}=true;
    // Installed programs in search results, and the "search the web" row.
    public bool StartSearchApps {get;set;}=true;
    public bool StartSearchWeb {get;set;}=true;
}

internal static class StartSections
{
    internal static readonly string[] Ids=["Greeting","Search","Pinned","Recent","Monitoring","Tools"];
    // Unknown and repeated ids are dropped; a missing section returns to the end.
    internal static string[] Parse(string? text)=>(text??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries)
        .Where(id=>Array.IndexOf(Ids,id)>=0).Concat(Ids).Distinct().ToArray();
    internal static string Join(IEnumerable<string> ids)=>string.Join(",",Parse(string.Join(",",ids)));

    // Greeting and search stay fixed above the scrolling list while they lead the order.
    internal static (string[] Top,string[] List,bool ToolsFixed,bool RecentApart) Arrange(string? order)
    {
        var ids=Parse(order);
        var top=ids.TakeWhile(id=>id is "Greeting" or "Search").ToArray();
        var list=ids.Skip(top.Length).ToArray();
        bool toolsFixed=list.Length>0&&list[^1]=="Tools";
        if(toolsFixed)list=list[..^1];
        return(top,list,toolsFixed,Array.IndexOf(ids,"Recent")!=Array.IndexOf(ids,"Pinned")+1);
    }
}
