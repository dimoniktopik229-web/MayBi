using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayDockLibraryAutoRefresh {get;set;}=true;
    public List<MayDockSmartCollection> MayDockSmartCollections {get;set;}=[];
    public List<string> MayDockLibraryRibbonPins {get;set;}=[];
    public Dictionary<string,string?> MayDockLibraryIconImportUndo {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public int MayDockLibraryLabelSize {get;set;}=13;
    public string MayDockLibraryLabelMode {get;set;}="Always";
    public string MayDockLibraryIconShape {get;set;}="Rounded";
    public int MayDockLibraryShadow {get;set;}=0;
    public bool MayDockLibraryAlignmentGuides {get;set;}=true;
}

public sealed partial class MayDockLibraryPageSettings
{
    public string PageIcon {get;set;}="";
    public string CoverPath {get;set;}="";
    public string Material {get;set;}="Inherit";
    public int MaterialOpacity {get;set;}=55;
    public int? Blur {get;set;}
    public bool? ShowNames {get;set;}
    public int? LabelSize {get;set;}
    public string LabelMode {get;set;}="Inherit";
    public string IconShape {get;set;}="Inherit";
    public int? Shadow {get;set;}
}

public sealed class MayDockSmartCollection
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Name {get;set;}="";
    public string NameContains {get;set;}="";
    public string TargetContains {get;set;}="";
    public string Category {get;set;}="";
    public bool UsedOnly {get;set;}
}

internal static class MayDockLibraryAdvanced
{
    internal static readonly string[] Shapes=["Rounded","Original","Circle","Square"];
    internal static readonly string[] Materials=["Inherit","Glass","Solid","Warm","Cool"];
    internal static string PageIcon(string? text)
    {
        string clean=new string((text??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();
        var starts=StringInfo.ParseCombiningCharacters(clean);return starts.Length>3?clean[..starts[3]]:clean;
    }
    internal static void Normalize(Settings s)
    {
        s.MayDockLibraryLabelSize=Math.Clamp(s.MayDockLibraryLabelSize,10,20);
        if(s.MayDockLibraryLabelMode is not ("Always" or "Hover"))s.MayDockLibraryLabelMode="Always";
        s.MayDockLibraryShadow=Math.Clamp(s.MayDockLibraryShadow,0,100);
        MayDockLibraryPreferences.Normalize(s);
        if(!Shapes.Contains(s.MayDockLibraryIconShape))s.MayDockLibraryIconShape="Rounded";
        s.MayDockLibraryRibbonPins=(s.MayDockLibraryRibbonPins??[]).Where(DockPersonalization.ValidId).Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
        s.MayDockSmartCollections=(s.MayDockSmartCollections??[]).Where(c=>c!=null&&Guid.TryParseExact(c.Id,"N",out _)).DistinctBy(c=>c.Id).Take(24).ToList();
        foreach(var c in s.MayDockSmartCollections)
        {c.Name=MayDockLibraryCustomization.CleanText(c.Name);c.NameContains=MayDockLibraryCustomization.CleanText(c.NameContains);c.TargetContains=MayDockLibraryCustomization.CleanText(c.TargetContains);if(!MayDockCategorization.Categories.Contains(c.Category))c.Category="";}
        s.MayDockLibraryIconImportUndo=(s.MayDockLibraryIconImportUndo??new()).Where(p=>DockPersonalization.ValidId(p.Key)&&(p.Value==null||DockPinPolicy.ValidIconPath(p.Value))).Take(4096).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.OrdinalIgnoreCase);
    }
    internal static void NormalizePage(MayDockLibraryPageSettings p)
    {
        p.PageIcon=PageIcon(p.PageIcon);
        if(!LocalImage(p.CoverPath))p.CoverPath="";
        if(!Materials.Contains(p.Material))p.Material="Inherit";
        p.MaterialOpacity=Math.Clamp(p.MaterialOpacity,0,100);
        if(p.Blur is {} blur)p.Blur=Math.Clamp(blur,0,100);
        if(p.LabelSize is {} size)p.LabelSize=Math.Clamp(size,10,20);
        if(p.LabelMode is not ("Inherit" or "Always" or "Hover"))p.LabelMode="Inherit";
        if(p.Shadow is {} shadow)p.Shadow=Math.Clamp(shadow,0,100);
        if(p.IconShape!="Inherit"&&!Shapes.Contains(p.IconShape))p.IconShape="Inherit";
    }
    internal static bool LocalImage(string? path)=>!string.IsNullOrEmpty(path)&&MayDockLibraryIcons.Local(path)&&new[]{".png",".jpg",".jpeg",".bmp",".ico"}.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);
    // Collections are queries over known launch targets. No personal membership is written.
    internal static IReadOnlyList<Shortcut> Collection(Settings s,MayDockSmartCollection collection,string query="",bool categoriesReady=true)
        =>MayDockLibraryCatalog.GroupApps(s.MayDockLibraryCatalog.Concat(s.MayDockLibraryApps).DistinctBy(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase)).Select(g=>g.Main)
        .Where(a=>(collection.NameContains.Length==0||DockPersonalization.Name(s,MayDockLibraryPolicy.Id(a),a.Name).Contains(collection.NameContains,StringComparison.CurrentCultureIgnoreCase))
            &&(collection.TargetContains.Length==0||a.Target.Contains(collection.TargetContains,StringComparison.OrdinalIgnoreCase))
            &&(collection.Category.Length==0||categoriesReady&&MayDockCategorization.Category(a,s)==collection.Category)
            &&(!collection.UsedOnly||s.MayDockLibraryUsage.ContainsKey(MayDockLibraryPolicy.Id(a)))
            &&(query.Trim().Length==0||MayDockLibrarySearch.Score(s,a,query)>0))
        .OrderByDescending(a=>query.Trim().Length==0?0:MayDockLibrarySearch.Score(s,a,query))
        .ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();
    internal static IReadOnlyList<Shortcut> Ribbon(Settings s,IReadOnlyList<Shortcut> ranked)
    {
        var known=MayDockLibraryExtras.KnownApps(s).ToDictionary(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase);
        return s.MayDockLibraryRibbonPins.Where(known.ContainsKey).Select(id=>known[id]).Concat(ranked).DistinctBy(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase).Take(12).ToArray();
    }
    internal static IReadOnlyList<(Shortcut App,string Path)> IconMatches(IEnumerable<Shortcut> apps,IEnumerable<string> paths)
    {
        var names=apps.DistinctBy(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase).GroupBy(a=>a.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
        return paths.Where(p=>MayDockLibraryIcons.Local(p)&&new[]{".png",".ico"}.Contains(Path.GetExtension(p),StringComparer.OrdinalIgnoreCase))
            .GroupBy(Path.GetFileNameWithoutExtension,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1&&names.ContainsKey(g.Key!)).Select(g=>(names[g.Key!],g.Single())).ToArray();
    }
    internal static void ApplyImportedIcons(Settings s,IReadOnlyDictionary<string,string> icons)
    {
        if(icons.Count==0)return;
        s.MayDockLibraryIconImportUndo=icons.Keys.ToDictionary(id=>id,id=>s.MayDockCustomIcons.TryGetValue(id,out var old)?old:null,StringComparer.OrdinalIgnoreCase);
        foreach(var entry in icons)s.MayDockCustomIcons[entry.Key]=entry.Value;
    }
    internal static void RestoreImportedIcons(Settings s)
    {
        foreach(var pair in s.MayDockLibraryIconImportUndo){if(pair.Value==null)s.MayDockCustomIcons.Remove(pair.Key);else s.MayDockCustomIcons[pair.Key]=pair.Value;}
        s.MayDockLibraryIconImportUndo.Clear();
    }
    internal static bool ApplyPreset(Settings s,MayDockLibraryPageSettings page,string preset)
    {
        var values=preset switch{"Compact"=>(8,4,64,16),"Balanced"=>(7,3,104,54),"Spacious"=>(5,2,128,80),_=>(0,0,0,0)};
        if(values.Item1==0||page.AppIds.Count>values.Item1*values.Item2||page.LockedIds.Count>0||page.Widgets.Count>0||page.Decorations.Count>0)return false;
        page.Columns=values.Item1;page.Rows=values.Item2;page.IconSize=values.Item3;page.HorizontalSpacing=page.VerticalSpacing=values.Item4;
        page.FieldWidth=page.FieldHeight=100;page.SnapToGrid=true;page.PreservePositions=page.PrecisePositions=false;
        s.MayDockLibraryPositions.RemoveAll(p=>page.AppIds.Contains(p.Id,StringComparer.OrdinalIgnoreCase));return true;
    }
    // Edge and centre alignment only affects the dragged object, never its neighbours.
    internal static (Rect Bounds,double? X,double? Y) Align(Rect desired,IEnumerable<Rect> others,double threshold=8)
    {
        var other=others.ToArray();double dx=threshold,dy=threshold;double? lineX=null,lineY=null;
        foreach(var r in other)
        {
            foreach(double target in new[]{r.Left,r.Left+r.Width/2,r.Right})foreach(double source in new[]{desired.Left,desired.Left+desired.Width/2,desired.Right})
                if(Math.Abs(target-source)<Math.Abs(dx)){dx=target-source;lineX=target;}
            foreach(double target in new[]{r.Top,r.Top+r.Height/2,r.Bottom})foreach(double source in new[]{desired.Top,desired.Top+desired.Height/2,desired.Bottom})
                if(Math.Abs(target-source)<Math.Abs(dy)){dy=target-source;lineY=target;}
        }
        desired.Offset(lineX!=null?dx:0,lineY!=null?dy:0);return(desired,lineX,lineY);
    }
}
