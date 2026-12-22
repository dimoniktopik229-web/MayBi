using System;

namespace MayBi;

internal static class StartSectionTests
{
    internal static void Run(Action<string,bool> check)
    {
        var fresh=new Settings();fresh.NormalizeStartMenu();
        check("The fresh menu keeps every section and source",fresh.StartShowSearch&&fresh.StartShowMonitoring&&fresh.StartSearchApps&&fresh.StartSearchWeb&&
            fresh.StartSectionOrder=="Greeting,Search,Pinned,Recent,Monitoring,Tools");
        var plan=StartSections.Arrange(fresh.StartSectionOrder);
        check("The usual order keeps greeting and search on top and tools at the bottom",string.Join(",",plan.Top)=="Greeting,Search"&&
            string.Join(",",plan.List)=="Pinned,Recent,Monitoring"&&plan.ToolsFixed&&!plan.RecentApart);
        check("A broken order is completed",string.Join(",",StartSections.Parse("Tools,x,Tools"))=="Tools,Greeting,Search,Pinned,Recent,Monitoring");
        plan=StartSections.Arrange("Search,Monitoring,Greeting,Recent,Tools,Pinned");
        check("A dragged order moves sections into the list",string.Join(",",plan.Top)=="Search"&&
            string.Join(",",plan.List)=="Monitoring,Greeting,Recent,Tools,Pinned"&&!plan.ToolsFixed&&plan.RecentApart);
        fresh.StartShowMonitoring=false;
        check("Hidden monitoring is not measured",MayFinderWidgets.StreamsForView(fresh,"start")==default);
    }
}
