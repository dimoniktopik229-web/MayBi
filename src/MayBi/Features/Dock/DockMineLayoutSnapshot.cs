using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MayBi;

// Explicit allowlist: only the user's Mine collection, its board state and
// visual preferences. Catalog discovery, "recent"/launch history, migration
// archives, private note content, credentials and other settings are absent.
public sealed class MayDockLibraryLayoutSnapshot
{
    public List<Shortcut> Apps {get;set;}=[];
    public List<MayDockLibraryPageSettings> Pages {get;set;}=[];
    public List<MayDockLibraryPosition> Positions {get;set;}=[];
    public Dictionary<string,int> ItemSizes {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<string> PageBreaks {get;set;}=[];
    public bool PagesInitialized {get;set;}
    public int PageCapacity {get;set;}=21;
    public int Columns {get;set;}=7;
    public int Rows {get;set;}=3;
    public int IconSize {get;set;}=104;
    public int HorizontalSpacing {get;set;}=54;
    public int VerticalSpacing {get;set;}=54;
    public bool SnapToGrid {get;set;}=true;
    public int Blur {get;set;}=25;
    public int Dim {get;set;}=48;
    public bool ShowNames {get;set;}=true;
    public List<MayDockAppGroup> Groups {get;set;}=[];
    public Dictionary<string,string> CustomNames {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,string> CustomIcons {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}

internal static class DockMineLayoutPolicy
{
    private static StringComparer Match=>StringComparer.OrdinalIgnoreCase;
    internal static HashSet<string> Ids(IEnumerable<Shortcut> apps,IEnumerable<MayDockAppGroup> groups)
        =>(apps??[]).Where(DockPinPolicy.Valid).Select(DockPinPolicy.Identity)
        .Concat((groups??[]).Where(DockAppGroupPolicy.Valid).Select(DockAppGroupPolicy.Identity))
        .Concat((groups??[]).Where(DockAppGroupPolicy.Valid).SelectMany(g=>(g.Items??[]).Where(DockPinPolicy.Valid).Select(DockPinPolicy.Identity)))
        .ToHashSet(Match);
    private static MayDockLibraryLayoutSnapshot Clone(MayDockLibraryLayoutSnapshot snapshot)
        =>JsonSerializer.Deserialize<MayDockLibraryLayoutSnapshot>(JsonSerializer.Serialize(snapshot))!;
    internal static MayDockLibraryLayoutSnapshot Capture(Settings s)
    {
        var included=Ids(s.MayDockLibraryApps,s.MayDockAppGroups);
        var snapshot=new MayDockLibraryLayoutSnapshot{
            Apps=s.MayDockLibraryApps,Pages=s.MayDockLibraryPages,Positions=s.MayDockLibraryPositions,
            ItemSizes=s.MayDockLibraryItemSizes,PageBreaks=s.MayDockLibraryPageBreaks,
            PagesInitialized=s.MayDockLibraryPagesInitialized,PageCapacity=s.MayDockLibraryPageCapacity,
            Columns=s.MayDockLibraryColumns,Rows=s.MayDockLibraryRows,IconSize=s.MayDockLibraryIconSize,
            HorizontalSpacing=s.MayDockLibraryHorizontalSpacing,VerticalSpacing=s.MayDockLibraryVerticalSpacing,
            SnapToGrid=s.MayDockLibrarySnapToGrid,Blur=s.MayDockLibraryBlur,Dim=s.MayDockLibraryDim,ShowNames=s.MayDockLibraryShowNames,
            Groups=s.MayDockAppGroups,CustomNames=s.MayDockCustomNames.Where(p=>included.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,Match),
            CustomIcons=s.MayDockCustomIcons.Where(p=>included.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,Match)};
        var copy=Clone(snapshot);Normalize(copy);return copy;
    }
    // Normalize imported content in an isolated settings document, never in
    // the active profile. The same live validator handles IDs, memberships,
    // finite coordinates, bounded widgets, decorations and group members.
    internal static void Normalize(MayDockLibraryLayoutSnapshot snapshot)
    {
        var temp=new Settings{
            MayDockLibraryPersonalInitialized=true,MayDockLibraryPagesInitialized=snapshot.PagesInitialized,
            MayDockLibraryApps=snapshot.Apps,MayDockLibraryPages=(snapshot.Pages??[]).Where(p=>p!=null&&!string.IsNullOrWhiteSpace(p.Id)&&p.Id.Length<=32768&&!p.Id.Any(char.IsControl)).Take(MayDockLibraryPolicy.MaxApps).ToList(),MayDockLibraryPositions=snapshot.Positions,
            MayDockLibraryItemSizes=snapshot.ItemSizes,MayDockLibraryPageBreaks=snapshot.PageBreaks,MayDockLibraryPageCapacity=snapshot.PageCapacity,
            MayDockLibraryColumns=snapshot.Columns,MayDockLibraryRows=snapshot.Rows,MayDockLibraryIconSize=snapshot.IconSize,
            MayDockLibraryHorizontalSpacing=snapshot.HorizontalSpacing,MayDockLibraryVerticalSpacing=snapshot.VerticalSpacing,
            MayDockLibraryClearMigrated=true,MayDockLibrarySnapToGrid=snapshot.SnapToGrid,MayDockLibraryBlur=snapshot.Blur,MayDockLibraryDim=snapshot.Dim,MayDockLibraryShowNames=snapshot.ShowNames,
            MayDockAppGroups=snapshot.Groups};
        MayDockLibraryPolicy.Normalize(temp);DockAppGroupPolicy.Normalize(temp);
        snapshot.Apps=temp.MayDockLibraryApps;snapshot.Pages=temp.MayDockLibraryPages;snapshot.Positions=temp.MayDockLibraryPositions;
        snapshot.ItemSizes=temp.MayDockLibraryItemSizes;snapshot.PageBreaks=temp.MayDockLibraryPageBreaks;snapshot.PageCapacity=temp.MayDockLibraryPageCapacity;
        snapshot.Columns=temp.MayDockLibraryColumns;snapshot.Rows=temp.MayDockLibraryRows;snapshot.IconSize=temp.MayDockLibraryIconSize;
        snapshot.HorizontalSpacing=temp.MayDockLibraryHorizontalSpacing;snapshot.VerticalSpacing=temp.MayDockLibraryVerticalSpacing;
        snapshot.SnapToGrid=temp.MayDockLibrarySnapToGrid;snapshot.Blur=temp.MayDockLibraryBlur;snapshot.Dim=temp.MayDockLibraryDim;snapshot.ShowNames=temp.MayDockLibraryShowNames;
        snapshot.Groups=temp.MayDockAppGroups;
        var included=Ids(snapshot.Apps,snapshot.Groups);
        snapshot.CustomNames=(snapshot.CustomNames??new()).Where(p=>included.Contains(p.Key)&&DockPersonalization.ValidName(p.Value))
            .DistinctBy(p=>p.Key,Match).Take(MayDockLibraryPolicy.MaxApps).ToDictionary(p=>p.Key,p=>p.Value.Trim(),Match);
        snapshot.CustomIcons=(snapshot.CustomIcons??new()).Where(p=>included.Contains(p.Key)&&DockPinPolicy.ValidIconPath(p.Value))
            .DistinctBy(p=>p.Key,Match).Take(MayDockLibraryPolicy.MaxApps).ToDictionary(p=>p.Key,p=>p.Value,Match);
    }
    internal sealed record ScopedMetadata(HashSet<string> Ids,Dictionary<string,string> Names,Dictionary<string,string> Icons);
    internal static ScopedMetadata CaptureMetadata(Settings s)
    {
        var included=Ids(s.MayDockLibraryApps,s.MayDockAppGroups);
        return new(included,s.MayDockCustomNames.Where(p=>included.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,Match),
            s.MayDockCustomIcons.Where(p=>included.Contains(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,Match));
    }
    internal static void RestoreMetadata(Settings s,ScopedMetadata metadata)
    {
        foreach(var id in metadata.Ids){s.MayDockCustomNames.Remove(id);s.MayDockCustomIcons.Remove(id);}
        foreach(var pair in metadata.Names)s.MayDockCustomNames[pair.Key]=pair.Value;
        foreach(var pair in metadata.Icons)s.MayDockCustomIcons[pair.Key]=pair.Value;
    }
    internal static void Apply(Settings destination,MayDockLibraryLayoutSnapshot source)
    {
        var copy=Clone(source);Normalize(copy);
        var affected=Ids(destination.MayDockLibraryApps,destination.MayDockAppGroups);
        affected.UnionWith(Ids(copy.Apps,copy.Groups));
        destination.MayDockLibraryPersonalInitialized=true;destination.MayDockLibraryPagesInitialized=copy.PagesInitialized;
        destination.MayDockLibraryApps=copy.Apps;destination.MayDockLibraryPages=copy.Pages;destination.MayDockLibraryPositions=copy.Positions;
        destination.MayDockLibraryItemSizes=copy.ItemSizes;destination.MayDockLibraryPageBreaks=copy.PageBreaks;destination.MayDockLibraryPageCapacity=copy.PageCapacity;
        destination.MayDockLibraryColumns=copy.Columns;destination.MayDockLibraryRows=copy.Rows;destination.MayDockLibraryIconSize=copy.IconSize;
        destination.MayDockLibraryHorizontalSpacing=copy.HorizontalSpacing;destination.MayDockLibraryVerticalSpacing=copy.VerticalSpacing;
        destination.MayDockLibrarySnapToGrid=copy.SnapToGrid;destination.MayDockLibraryBlur=copy.Blur;destination.MayDockLibraryDim=copy.Dim;
        destination.MayDockLibraryShowNames=copy.ShowNames;destination.MayDockAppGroups=copy.Groups;
        // Only personal/group metadata is restored; leave unrelated global
        // icon aliases intact (important with independent dock displays).
        foreach(var id in affected){destination.MayDockCustomNames.Remove(id);destination.MayDockCustomIcons.Remove(id);}
        foreach(var value in copy.CustomNames)destination.MayDockCustomNames[value.Key]=value.Value;
        foreach(var value in copy.CustomIcons)destination.MayDockCustomIcons[value.Key]=value.Value;
    }
}
