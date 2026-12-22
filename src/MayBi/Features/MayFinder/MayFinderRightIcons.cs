using System;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    // Which buttons the right capsule shows, as a comma separated list.
    public string MayFinderRightIcons {get;set;}=MayBi.MayFinderRightIcons.Default;
}
internal static class MayFinderRightIcons
{
    internal const string Default="Language,Tray,Notifications,Control";
    internal static readonly string[] Ids=Default.Split(',');
    // Unknown names are dropped; an empty choice would leave an empty capsule, so it shows everything.
    internal static string Normalize(string? value)
    {
        var chosen=(value??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        var kept=Ids.Where(id=>chosen.Contains(id,StringComparer.OrdinalIgnoreCase)).ToArray();
        return kept.Length==0?Default:string.Join(",",kept);
    }
    internal static bool Shown(Settings settings,string id)=>Normalize(settings.MayFinderRightIcons).Split(',').Contains(id);
}
