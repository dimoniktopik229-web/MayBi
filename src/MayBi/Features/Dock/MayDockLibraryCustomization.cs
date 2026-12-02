using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

public sealed class MayDockLibraryDecoration
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Kind {get;set;}="Section";
    public string Text {get;set;}="";
    // Typed reference: no synthetic Shortcut or duplicate group membership.
    public string? GroupIdentity {get;set;}
    public double X {get;set;}
    public double Y {get;set;}
    public int Width {get;set;}=240;
    public int Height {get;set;}=32;
}

internal static class MayDockLibraryCustomization
{
    private static readonly StringComparer Match=StringComparer.OrdinalIgnoreCase;
    internal const int MaximumDecorations=40;
    internal static readonly string[] Kinds=["Section","Label","Separator","Spacer"];
    internal static string CleanText(string? text)
    {
        string clean=new string((text??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();
        return clean.Length>80?clean[..80]:clean;
    }
    internal static void Normalize(MayDockLibraryPageSettings page)
    {
        MayDockLibraryAdvanced.NormalizePage(page);
        if(page.Columns is {} columns)page.Columns=Math.Clamp(columns,3,10);
        if(page.Rows is {} rows)page.Rows=Math.Clamp(rows,1,6);
        page.LockedIds=(page.LockedIds??[]).Where(id=>page.AppIds.Contains(id,Match)).Distinct(Match).ToList();
        page.Decorations=(page.Decorations??[]).Where(d=>d!=null&&Guid.TryParseExact(d.Id,"N",out _)&&(Kinds.Contains(d.Kind)||d.Kind=="Group"&&DockAppGroupPolicy.IsGroupId(d.GroupIdentity))&&double.IsFinite(d.X)&&double.IsFinite(d.Y))
            .DistinctBy(d=>d.Id,Match).Take(MaximumDecorations).Select(d=>
            {
                if(d.Kind!="Group")d.GroupIdentity=null;
                d.Text=CleanText(d.Text);d.X=Math.Clamp(d.X,0,1);d.Y=Math.Clamp(d.Y,0,1);
                d.Width=Math.Clamp(d.Width,44,1000);d.Height=Math.Clamp(d.Height,12,360);
                return d;
            }).ToList();
    }
    internal static int Capacity(Settings s,MayDockLibraryPageSettings page,int fallback)
        =>Math.Max(page.LockedIds.Count,page.Columns!=null||page.Rows!=null?(page.Columns??s.MayDockLibraryColumns)*(page.Rows??s.MayDockLibraryRows):fallback);
    internal static bool IsLocked(Settings s,string id)=>s.MayDockLibraryPages.Any(p=>p.LockedIds.Contains(id,Match));
    internal static Rect DecorationBounds(MayDockLibraryDecoration d,double width,double height)
    {
        double itemWidth=Math.Min(d.Width,Math.Max(1,width-8)),itemHeight=Math.Min(d.Height,Math.Max(1,height-8));
        return new(4+d.X*Math.Max(0,width-itemWidth-8),4+d.Y*Math.Max(0,height-itemHeight-8),itemWidth,itemHeight);
    }
    internal static Rect WidgetBounds(MayDockLibraryWidget widget,double width,double height,int? newWidth=null,int? newHeight=null,double? newX=null,double? newY=null)
    {
        double w=Math.Min(newWidth??widget.Width,Math.Max(1,width-8)),h=Math.Min(newHeight??widget.Height,Math.Max(1,height-8));
        return new(4+(newX??widget.X)*Math.Max(0,width-w-8),4+(newY??widget.Y)*Math.Max(0,height-h-8),w,h);
    }
    internal static bool Overlap(Rect a,Rect b)=>Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left)>.1&&Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)>.1;
    internal static bool IsUnoccupied(Rect candidate,System.Collections.Generic.IEnumerable<Rect> occupied)=>!occupied.Any(bounds=>Overlap(candidate,bounds));
    internal static void SetDecorationPosition(MayDockLibraryDecoration d,Rect bounds,double width,double height)
    {
        d.X=Math.Clamp((bounds.X-4)/Math.Max(1,width-bounds.Width-8),0,1);
        d.Y=Math.Clamp((bounds.Y-4)/Math.Max(1,height-bounds.Height-8),0,1);
    }
}

// Keep snapshots entirely local to the personal collection. Never restore the All
// catalog, discovery history, launch usage, unrelated settings, or shared note.
internal sealed class MayDockLibraryLayoutHistory
{
    public sealed record Snapshot(List<MayDockLibraryPageSettings> Pages,List<MayDockLibraryPosition> Positions,List<Shortcut> Apps,Dictionary<string,int> ItemSizes,List<string> PageBreaks);
    private readonly List<(string State,string? Page)> past=[];
    private static string Capture(Settings s)=>JsonSerializer.Serialize(new Snapshot(s.MayDockLibraryPages,s.MayDockLibraryPositions,s.MayDockLibraryApps,s.MayDockLibraryItemSizes,s.MayDockLibraryPageBreaks));
    internal void Push(Settings s,string? page)
    {
        var state=Capture(s);if(past.Count>0&&past[^1].State==state)return;
        past.Add((state,page));if(past.Count>20)past.RemoveAt(0);
    }
    internal bool CanUndo=>past.Count>0;
    internal void Clear()=>past.Clear();
    internal bool Undo(Settings s,out string? page)
    {
        page=null;string current=Capture(s);
        while(past.Count>0)
        {
            var previous=past[^1];past.RemoveAt(past.Count-1);if(previous.State==current)continue;
            var restored=JsonSerializer.Deserialize<Snapshot>(previous.State)!;
            s.MayDockLibraryPages=restored.Pages;s.MayDockLibraryPositions=restored.Positions;s.MayDockLibraryApps=restored.Apps;
            s.MayDockLibraryItemSizes=new(restored.ItemSizes,Match);s.MayDockLibraryPageBreaks=restored.PageBreaks;
            page=previous.Page;return true;
        }
        return false;
    }
    private static StringComparer Match=>StringComparer.OrdinalIgnoreCase;
}
