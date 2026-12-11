using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public List<string> HomePinnedSettings { get; set; } = [];
}

internal abstract record HomePin(string Id,string Area,string Title);
internal sealed record HomePinToggle(string Id,string Area,string Title,Func<Settings,bool> Get,Action<Settings,bool> Set)
    : HomePin(Id,Area,Title);
internal sealed record HomePinSlider(string Id,string Area,string Title,Func<Settings,double> Get,Action<Settings,double> Set,
    double Min,double Max,double Step,string Unit) : HomePin(Id,Area,Title);
internal sealed record HomePinChoice(string Id,string Area,string Title,Func<Settings,string> Get,Action<Settings,string> Set,
    IReadOnlyList<(string Key,string Label)> Options) : HomePin(Id,Area,Title);

internal static class HomePinRegistry
{
    internal const int Limit=8;
    // IDs are serialized in HomePinnedSettings. Keep them independent of captions and property names.
    internal static readonly IReadOnlyList<HomePin> All=Array.AsReadOnly<HomePin>(
    [
        new HomePinToggle("island.hover-preview","Island","Preview on hover",s=>s.HoverPeek,(s,value)=>s.HoverPeek=value),
        new HomePinToggle("island.two-stage-hover","Island","Two-stage reveal",s=>s.TwoStageHover,(s,value)=>s.TwoStageHover=value),
        new HomePinSlider("island.hover-delay","Island","Hover delay",s=>s.HoverDelayMs,(s,value)=>s.HoverDelayMs=(int)value,80,900,10,"ms"),
        new HomePinToggle("island.tuck-maximized","Island","Tuck above maximized apps",s=>s.HideMaximized,(s,value)=>s.HideMaximized=value),

        new HomePinToggle("start.greeting","MayBi Start","Show greeting and date",s=>s.StartShowGreeting,(s,value)=>s.StartShowGreeting=value),
        new HomePinToggle("start.pinned-apps","MayBi Start","Show pinned apps",s=>s.StartShowPinned,(s,value)=>s.StartShowPinned=value),
        new HomePinChoice("start.content","MayBi Start","Start menu content",s=>s.StartContentMode,(s,value)=>s.StartContentMode=value,
            [("Recent","Recent"),("Recommended","Recommended")]),
        new HomePinSlider("start.background-dim","MayBi Start","Dim background (%)",s=>s.StartBackgroundDim,(s,value)=>s.StartBackgroundDim=value,0,85,1,"%"),

        // Use shared preferences so a Home edit has the same target with independent displays enabled.
        new HomePinToggle("dock.shared-app-icons","MayDock and Library","Unified Dock and library icons",s=>s.MayDockSharedAppIcons,(s,value)=>s.MayDockSharedAppIcons=value),
        new HomePinToggle("dock.library-show-names","MayDock and Library","Show application names in library",s=>s.MayDockLibraryShowNames,(s,value)=>s.MayDockLibraryShowNames=value),
        new HomePinSlider("dock.library-icon-size","MayDock and Library","Library icon size",s=>s.MayDockLibraryIconSize,(s,value)=>s.MayDockLibraryIconSize=(int)value,52,140,4,"px"),
        new HomePinSlider("dock.library-dim","MayDock and Library","Library wallpaper dimming",s=>s.MayDockLibraryDim,(s,value)=>s.MayDockLibraryDim=(int)value,0,85,5,"%"),

        new HomePinToggle("capsules.show-right","Capsules","Show right capsule",s=>s.MayFinderRightCapsuleEnabled,(s,value)=>s.MayFinderRightCapsuleEnabled=value),
        new HomePinToggle("capsules.right-auto-hide","Capsules","Automatically hide MayFinder controls",s=>s.MayFinderControlsAutoHide,(s,value)=>s.MayFinderControlsAutoHide=value),
        new HomePinToggle("capsules.left-auto-hide","Capsules","Automatically hide the left capsule",s=>s.MayFinderLeftCapsuleAutoHide,(s,value)=>s.MayFinderLeftCapsuleAutoHide=value),

        new HomePinSlider("appearance.island-opacity","Appearance","Opacity",s=>s.Opacity*100,(s,value)=>s.Opacity=value/100,65,100,1,"%"),
        new HomePinSlider("appearance.glass-intensity","Appearance","Glass intensity",s=>s.GlassStrength*100,(s,value)=>s.GlassStrength=value/100,0,100,1,"%"),
        new HomePinToggle("appearance.reduce-motion","Appearance","Reduce motion",s=>s.ReduceMotion,(s,value)=>s.ReduceMotion=value),
        new HomePinToggle("appearance.bold-headings","Appearance","Bold panel and tool headings",s=>s.BoldHeadings,(s,value)=>s.BoldHeadings=value),

        new HomePinToggle("notifications.quiet-hours","Notifications","Scheduled quiet hours",s=>s.QuietHours,(s,value)=>s.QuietHours=value),
        new HomePinToggle("notifications.timer-finished","Notifications","Timer finished",s=>s.NotifyTimer,(s,value)=>s.NotifyTimer=value),
        new HomePinSlider("notifications.display-time","Notifications","Notification display time",s=>s.NotificationSeconds,(s,value)=>s.NotificationSeconds=value,4,30,1,"s"),
        new HomePinChoice("notifications.animation","Notifications","Notification animation",s=>s.NotificationAnimation,(s,value)=>s.NotificationAnimation=value,
            [("Lift","Lift up"),("Fade","Fade in"),("Soft scale","Gentle scale")])
    ]);

    private static readonly Dictionary<string,HomePin> ById=All.ToDictionary(pin=>pin.Id,StringComparer.Ordinal);

    internal static HomePin Get(string id)=>ById[id];

    internal static List<string> Normalize(IEnumerable<string>? ids) =>
        ids?.Where(id=>id!=null && ById.ContainsKey(id)).Distinct(StringComparer.Ordinal).Take(Limit).ToList() ?? [];

    internal static bool Move(List<string> ids,string id,int direction)
    {
        int index=ids.IndexOf(id);
        int destination=index+direction;
        if(direction is not (-1 or 1) || index<0 || destination<0 || destination>=ids.Count)return false;
        (ids[index],ids[destination])=(ids[destination],ids[index]);
        return true;
    }
}
