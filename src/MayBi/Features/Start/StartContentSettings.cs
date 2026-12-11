using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public string StartContentMode {get;set;}="Recent";
    public bool StartContentEnabled {get;set;}=true;
    public int StartRecommendedRows {get;set;}=2;
    public bool StartRecommendedApps {get;set;}=true;
    public bool StartRecommendedFiles {get;set;}=true;
    internal void NormalizeStartContent()
    {
        if(StartContentMode is not ("Recent" or "Recommended"))StartContentMode="Recent";
        StartRecommendedRows=Math.Clamp(StartRecommendedRows,1,3);
    }
}

internal static class StartContent
{
    internal static bool ShowPinned(Settings settings,int count)=>settings.StartShowPinned&&(!settings.StartHideEmpty||count>0);
    internal static bool ShowRecent(Settings settings,int count)=>settings.StartContentEnabled&&(!settings.StartHideEmpty||count>0);

    internal static StartRecentItem[] Visible(IEnumerable<StartRecentItem> items,Settings settings,bool expanded=false)
    {
        if(!settings.StartContentEnabled)return [];
        var filtered=items.Where(item=>item.Kind=="Recently installed"?settings.StartRecommendedApps:settings.StartRecommendedFiles)
            .OrderByDescending(item=>item.At).DistinctBy(item=>item.Path,StringComparer.OrdinalIgnoreCase);
        return settings.StartContentMode=="Recommended"?filtered.Take(Math.Clamp(settings.StartRecommendedRows,1,3)*2).ToArray():
            (expanded?filtered:filtered.Take(6)).ToArray();
    }
}
