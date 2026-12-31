using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayStageGroupByApp {get;set;}
    public bool MayStageCompactStack {get;set;}=true;
    public bool MayStageAutoSize {get;set;}=true;
    public List<string> MayStagePrivateApps {get;set;}=[];
    // Programs whose windows never appear in the stage. Applies on every display.
    public List<string> MayStageExcludedApps {get;set;}=[];
    public List<MayStageWindowGroup> MayStageGroups {get;set;}=[];
    // Look and arranging options apply on every display.
    public string MayStageCardStyle {get;set;}="Glass";
    public bool MayStageHighlightActive {get;set;}=true;
    public bool MayStageTitlesOnHover {get;set;}
    public string MayStageOrder {get;set;}="Opened";
    public string MayStageMiddleClick {get;set;}="None";
    public string MayStageArrange {get;set;}="Off";
    public int MayStageArrangeGap {get;set;}=16;
}

public sealed class MayStageWindowGroup
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public List<MayStageGroupMember> Members {get;set;}=[];
}
public sealed record MayStageGroupMember(string App,string Caption);

internal sealed record StageWindowCollection(string Id,string Name,DockWindow[] Windows,bool Manual);

internal static class MayStagePolicy
{
    // The saved entry of a window that leaves a group. Its title may have changed since it joined,
    // so an entry another window of the group still answers to is not the one.
    internal static MayStageGroupMember? Member(MayStageWindowGroup group,DockWindow window,IEnumerable<DockWindow> others)
    {
        string id=AppIdentity(window);
        var same=group.Members.Where(m=>m.App.Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray();
        var taken=others.Where(o=>AppIdentity(o).Equals(id,StringComparison.OrdinalIgnoreCase)).Select(o=>o.Title).ToList();
        return same.FirstOrDefault(m=>m.Caption==window.Title)??same.FirstOrDefault(m=>!taken.Contains(m.Caption))??same.FirstOrDefault();
    }
    internal static string AppIdentity(DockWindow window)=>DockPinPolicy.Valid(window.Shortcut)?DockPinPolicy.Identity(window.Shortcut):"";
    internal static bool Private(Settings settings,DockWindow window)
        =>settings.MayStagePrivateApps.Contains(AppIdentity(window),StringComparer.OrdinalIgnoreCase);
    internal static bool Shows(Settings settings,IMayDockSurfaceSettings surface,DockWindow window)
        =>(window.Minimized?surface.MayStageIncludeMinimized:surface.MayStageIncludeOpen)&&
          !settings.MayStageExcludedApps.Contains(AppIdentity(window),StringComparer.OrdinalIgnoreCase);
    internal static void SetPrivate(Settings settings,DockWindow window,bool value)
    {
        string id=AppIdentity(window);if(id.Length==0)return;
        settings.MayStagePrivateApps.RemoveAll(a=>a.Equals(id,StringComparison.OrdinalIgnoreCase));
        if(value)settings.MayStagePrivateApps.Add(id);
    }
    internal static bool ValidApp(string? id)=>!string.IsNullOrWhiteSpace(id)&&id.Length<=4096&&!id.Any(char.IsControl)&&
        (id.StartsWith("target:",StringComparison.OrdinalIgnoreCase)||id.StartsWith("app:",StringComparison.OrdinalIgnoreCase));
    internal static readonly string[] CardStyles=["Glass","Soft","Framed"];
    internal static readonly string[] Orders=["Opened","Recent"];
    internal static readonly string[] MiddleClickActions=["None","Close","Minimize"];
    internal static string Choice(string? value,string[] allowed)=>allowed.FirstOrDefault(a=>a.Equals(value,StringComparison.OrdinalIgnoreCase))??allowed[0];
    // Order, stacks and the middle button belong to one display once it has its own choice.
    // The settings page writes through the Set methods with the display it shows.
    // Only windows of one app lie in a stack; a group the person made of different apps stays open.
    internal static bool OneApp(StageWindowCollection group)=>group.Windows.Length>1&&(!group.Manual||
        AppIdentity(group.Windows[0]) is {Length:>0} first&&group.Windows.All(w=>AppIdentity(w).Equals(first,StringComparison.OrdinalIgnoreCase)));
    internal static string Order(Settings settings,IMayDockSurfaceSettings surface)=>(surface as MayDockDisplayProfile)?.MayStageOrder??settings.MayStageOrder;
    internal static bool Stacks(Settings settings,IMayDockSurfaceSettings surface)=>(surface as MayDockDisplayProfile)?.MayStageCompactStack??settings.MayStageCompactStack;
    internal static string MiddleClick(Settings settings,IMayDockSurfaceSettings surface)=>(surface as MayDockDisplayProfile)?.MayStageMiddleClick??settings.MayStageMiddleClick;
    internal static void SetOrder(Settings settings,IMayDockSurfaceSettings surface,string value)
    {if(surface is MayDockDisplayProfile profile)profile.MayStageOrder=value;else settings.MayStageOrder=value;}
    internal static void SetStacks(Settings settings,IMayDockSurfaceSettings surface,bool value)
    {if(surface is MayDockDisplayProfile profile)profile.MayStageCompactStack=value;else settings.MayStageCompactStack=value;}
    internal static void SetMiddleClick(Settings settings,IMayDockSurfaceSettings surface,string value)
    {if(surface is MayDockDisplayProfile profile)profile.MayStageMiddleClick=value;else settings.MayStageMiddleClick=value;}
    internal static void Normalize(Settings settings)
    {
        settings.MayStageCardStyle=Choice(settings.MayStageCardStyle,CardStyles);
        settings.MayStageOrder=Choice(settings.MayStageOrder,Orders);
        settings.MayStageMiddleClick=Choice(settings.MayStageMiddleClick,MiddleClickActions);
        settings.MayStageArrange=Choice(settings.MayStageArrange,MayStageArrange.Modes);
        settings.MayStageArrangeGap=Math.Clamp(settings.MayStageArrangeGap,0,48);
        settings.MayStagePrivateApps=(settings.MayStagePrivateApps??[]).Where(ValidApp).Distinct(StringComparer.OrdinalIgnoreCase).Take(4096).ToList();
        settings.MayStageExcludedApps=(settings.MayStageExcludedApps??[]).Where(ValidApp).Distinct(StringComparer.OrdinalIgnoreCase).Take(256).ToList();
        settings.MayStageGroups=(settings.MayStageGroups??[]).Where(g=>g!=null&&Guid.TryParseExact(g.Id,"N",out _)&&DockPersonalization.ValidName(g.Name))
            .DistinctBy(g=>g.Id,StringComparer.Ordinal).Take(64).ToList();
        foreach(var group in settings.MayStageGroups)
        {
            group.Name=group.Name.Trim();
            group.Members=(group.Members??[]).Where(m=>m!=null&&ValidApp(m.App)&&m.Caption!=null&&m.Caption.Length<=512)
                .Distinct().Take(128).ToList();
        }
    }
    // Remember exact live identities during caption changes. Saved app/caption
    // pairs only bind a newly opened HWND when that choice is unambiguous.
    internal static StageWindowCollection[] Collections(Settings settings,IReadOnlyList<DockWindow> windows,Dictionary<DockWindowIdentity,string> live,bool stacks=false)
    {
        var assigned=new HashSet<DockWindowIdentity>();var groups=new List<StageWindowCollection>();
        foreach(var group in settings.MayStageGroups)
        {
            var members=new List<DockWindow>();
            var bound=new HashSet<MayStageGroupMember>();
            foreach(var window in windows.Where(w=>live.TryGetValue(new(w.Handle,w.Pid),out var id)&&id==group.Id))
            {
                var identity=new DockWindowIdentity(window.Handle,window.Pid);if(assigned.Contains(identity))continue;
                live[identity]=group.Id;assigned.Add(identity);members.Add(window);
                string app=AppIdentity(window);
                var descriptor=group.Members.FirstOrDefault(m=>!bound.Contains(m)&&m.App.Equals(app,StringComparison.OrdinalIgnoreCase)&&m.Caption==window.Title)
                    ??group.Members.FirstOrDefault(m=>!bound.Contains(m)&&m.App.Equals(app,StringComparison.OrdinalIgnoreCase));
                if(descriptor!=null)bound.Add(descriptor);
            }
            foreach(var member in group.Members)
            {
                if(bound.Contains(member))continue;
                var candidates=windows.Where(w=>!assigned.Contains(new(w.Handle,w.Pid))&&!live.ContainsKey(new(w.Handle,w.Pid))&&AppIdentity(w).Equals(member.App,StringComparison.OrdinalIgnoreCase)).ToArray();
                var exact=candidates.Where(w=>w.Title==member.Caption).ToArray();
                var window=exact.Length==1?exact[0]:exact.Length==0&&candidates.Length==1&&settings.MayStageGroups.Sum(g=>g.Members.Count(m=>m.App.Equals(member.App,StringComparison.OrdinalIgnoreCase)))==1?candidates[0]:null;
                if(window==null)continue;
                var identity=new DockWindowIdentity(window.Handle,window.Pid);live[identity]=group.Id;assigned.Add(identity);members.Add(window);
            }
            if(members.Count>0)groups.Add(new(group.Id,group.Name,windows.Where(members.Contains).ToArray(),true));
        }
        var remaining=windows.Where(w=>!assigned.Contains(new(w.Handle,w.Pid))).ToArray();
        foreach(var window in remaining)
        {
            var identity=new DockWindowIdentity(window.Handle,window.Pid);if(assigned.Contains(identity))continue;
            string app=AppIdentity(window);
            var members=(stacks||settings.MayStageGroupByApp)&&app.Length>0?remaining.Where(w=>AppIdentity(w).Equals(app,StringComparison.OrdinalIgnoreCase)).ToArray():[window];
            foreach(var member in members)assigned.Add(new(member.Handle,member.Pid));
            groups.Add(new(members.Length>1?"auto:"+app:$"single:{window.Pid}:{window.Handle}",window.Name,members,false));
        }
        // The input order already encodes explicit Stage priority/pinning.
        var positions=windows.Select((w,i)=>(w.Handle,i)).ToDictionary(p=>p.Handle,p=>p.i);
        return groups.OrderBy(g=>g.Windows.Min(w=>positions[w.Handle])).ToArray();
    }
    internal static double AdaptiveSize(double configured,double available,int count,bool enabled)
        =>!enabled||count<=1?configured:Math.Clamp((available-Math.Max(0,count-1)*12)/Math.Max(1,count)-40,72,configured);
}
