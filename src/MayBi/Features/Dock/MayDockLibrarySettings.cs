using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace MayBi;

public sealed partial class Settings
{
    public bool MayDockLibraryEnabled {get;set;}=true;
    public bool MayDockLibraryAutoAdd {get;set;}=true;
    public bool MayDockLibrarySearchAllApps {get;set;}=true;
    public int MayDockLibraryColumns {get;set;}=7;
    public int MayDockLibraryRows {get;set;}=3;
    public int MayDockLibraryIconSize {get;set;}=104;
    public int MayDockLibraryHorizontalSpacing {get;set;}=54;
    public int MayDockLibraryVerticalSpacing {get;set;}=54;
    public int MayDockLibraryAllIconSize {get;set;}=104;
    public int MayDockLibraryAllHorizontalSpacing {get;set;}=54;
    public int MayDockLibraryAllVerticalSpacing {get;set;}=54;
    public int MayDockLibraryAllFieldWidth {get;set;}=100;
    public int MayDockLibraryAllFieldHeight {get;set;}=100;
    public bool MayDockLibraryAllLayoutInitialized {get;set;}
    public bool MayDockLibrarySnapToGrid {get;set;}=true;
    public int MayDockLibraryBlur {get;set;}
    public bool MayDockLibrarySortByCategory {get;set;}
    public string MayDockLibrarySortMode {get;set;}="Original";
    public List<MayDockLibraryPageSettings> MayDockLibraryPages {get;set;}=[];
    public bool MayDockLibraryPagesInitialized {get;set;}
    public int MayDockLibraryPageCapacity {get;set;}=21;
    public Dictionary<string,int> MayDockLibraryItemSizes {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,long> MayDockLibraryAddedAt {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    // Relative board coordinates survive DPI, monitor and page-order changes.
    public List<MayDockLibraryPosition> MayDockLibraryPositions {get;set;}=[];
    public int MayDockLibraryDim {get;set;}
    // The library used to blur and dim the wallpaper by default; it is clear now.
    public bool MayDockLibraryClearMigrated {get;set;}
    public bool MayDockLibraryShowNames {get;set;}=true;
    public bool MayDockLibraryInitialized {get;set;}
    // Apps is the explicitly curated collection; discovery only updates Catalog.
    public List<Shortcut> MayDockLibraryApps {get;set;}=[];
    public List<Shortcut> MayDockLibraryCatalog {get;set;}=[];
    public bool MayDockLibraryPersonalInitialized {get;set;}
    public string MayDockLibraryMode {get;set;}="Mine";
    // A reversible snapshot of the old auto-populated library, including page groups.
    public List<Shortcut> MayDockLibraryLegacyApps {get;set;}=[];
    public List<string> MayDockLibraryLegacyPageBreaks {get;set;}=[];
    public List<string> MayDockLibraryKnownIds {get;set;}=[];
    public List<string> MayDockLibraryPageBreaks {get;set;}=[];
    private void NormalizeMayDockLibrary()=>MayDockLibraryPolicy.Normalize(this);
}

public sealed class MayDockLibraryPosition
{
    public string Id {get;set;}="";
    public double X {get;set;}
    public double Y {get;set;}
}

public sealed partial class MayDockLibraryPageSettings
{
    public string Id {get;set;}="";
    public string Name {get;set;}="";
    public int? Columns {get;set;}
    public int? Rows {get;set;}
    public bool ShowGrid {get;set;}=true;
    public int? FieldWidth {get;set;}
    public int? FieldHeight {get;set;}
    public int GridPrecision {get;set;}=3;
    public bool PrecisePositions {get;set;}
    public List<string> LockedIds {get;set;}=[];
    public List<MayDockLibraryDecoration> Decorations {get;set;}=[];
    public int? IconSize {get;set;}
    public int? HorizontalSpacing {get;set;}
    public int? VerticalSpacing {get;set;}
    public bool? SnapToGrid {get;set;}
    // A placement-mode change affects the next drag, not the existing layout.
    // Saved positions on this page use the full board in either mode.
    public bool PreservePositions {get;set;}
    // Explicit membership gives personal pages an identity even while empty.
    public List<string> AppIds {get;set;}=[];
    public List<MayDockLibraryWidget> Widgets {get;set;}=[];
}

internal static class MayDockLibraryPolicy
{
    internal const int MaxApps=4096;
    private static StringComparer Match=>StringComparer.OrdinalIgnoreCase;
    internal static string Id(Shortcut item)=>DockPinPolicy.Identity(item);
    internal static bool Valid(Shortcut? item)=>DockPinPolicy.Valid(item);
    internal static void Normalize(Settings s)
    {
        MayDockLibraryAdvanced.Normalize(s);
        // Once: values still at the old factory defaults follow the new ones; chosen values stay.
        if(!s.MayDockLibraryClearMigrated)
        {
            if(s.MayDockLibraryBlur==25)s.MayDockLibraryBlur=0;
            if(s.MayDockLibraryDim==48)s.MayDockLibraryDim=0;
            s.MayDockLibraryClearMigrated=true;
        }
        s.MayDockLibraryColumns=Math.Clamp(s.MayDockLibraryColumns,3,10);s.MayDockLibraryRows=Math.Clamp(s.MayDockLibraryRows,1,6);s.MayDockLibraryIconSize=Math.Clamp(s.MayDockLibraryIconSize,52,140);s.MayDockLibraryDim=Math.Clamp(s.MayDockLibraryDim,0,85);
        s.MayDockLibraryPageCapacity=Math.Clamp(s.MayDockLibraryPageCapacity,1,60);
        s.MayDockLibraryHorizontalSpacing=Math.Clamp(s.MayDockLibraryHorizontalSpacing,0,200);s.MayDockLibraryVerticalSpacing=Math.Clamp(s.MayDockLibraryVerticalSpacing,0,200);s.MayDockLibraryBlur=Math.Clamp(s.MayDockLibraryBlur,0,100);
        if(!s.MayDockLibraryAllLayoutInitialized)
        {
            s.MayDockLibraryAllIconSize=s.MayDockLibraryIconSize;s.MayDockLibraryAllHorizontalSpacing=s.MayDockLibraryHorizontalSpacing;s.MayDockLibraryAllVerticalSpacing=s.MayDockLibraryVerticalSpacing;s.MayDockLibraryAllLayoutInitialized=true;
        }
        s.MayDockLibraryAllIconSize=Math.Clamp(s.MayDockLibraryAllIconSize,52,140);s.MayDockLibraryAllHorizontalSpacing=Math.Clamp(s.MayDockLibraryAllHorizontalSpacing,0,200);s.MayDockLibraryAllVerticalSpacing=Math.Clamp(s.MayDockLibraryAllVerticalSpacing,0,200);
        s.MayDockLibraryAllFieldWidth=Math.Clamp(s.MayDockLibraryAllFieldWidth,35,100);s.MayDockLibraryAllFieldHeight=Math.Clamp(s.MayDockLibraryAllFieldHeight,35,100);
        s.MayDockLibraryApps=(s.MayDockLibraryApps??[]).Where(Valid).DistinctBy(Id,Match).Take(MaxApps).ToList();
        s.MayDockLibraryCatalog=(s.MayDockLibraryCatalog??[]).Where(Valid).DistinctBy(Id,Match).Take(MaxApps).ToList();
        s.MayDockLibraryLegacyApps=(s.MayDockLibraryLegacyApps??[]).Where(Valid).DistinctBy(Id,Match).Take(MaxApps).ToList();
        s.MayDockLibraryLegacyPageBreaks=(s.MayDockLibraryLegacyPageBreaks??[]).Where(x=>!string.IsNullOrWhiteSpace(x)).Distinct(Match).Take(MaxApps).ToList();
        s.MayDockLibraryPageBreaks??=[];
        if(!s.MayDockLibraryPersonalInitialized)
        {
            if(s.MayDockLibraryLegacyApps.Count==0)
            {
                s.MayDockLibraryLegacyApps=s.MayDockLibraryApps.ToList();
                s.MayDockLibraryLegacyPageBreaks=s.MayDockLibraryPageBreaks.ToList();
            }
            s.MayDockLibraryCatalog=s.MayDockLibraryCatalog.Concat(s.MayDockLibraryApps).DistinctBy(Id,Match).Take(MaxApps).ToList();
            // The old library was always a full catalogue, even after a single
            // page reorder. It cannot establish which entries belong in Mine.
            // Preserve the old layout as an explicitly importable archive.
            if(s.MayDockLibraryInitialized){s.MayDockLibraryApps=[];s.MayDockLibraryPageBreaks=[];}
            s.MayDockLibraryPersonalInitialized=true;
        }
        if(s.MayDockLibraryMode is not ("All" or "Mine"))s.MayDockLibraryMode="Mine";
        var ids=s.MayDockLibraryApps.Select(Id).ToHashSet(Match);
        if(s.MayDockLibrarySortMode is not ("Original" or "NameAscending" or "NameDescending" or "Category" or "Recent" or "MostUsed"))s.MayDockLibrarySortMode="Original";
        s.MayDockLibraryPages=(s.MayDockLibraryPages??[]).Where(p=>p!=null&&(s.MayDockLibraryPagesInitialized?!string.IsNullOrWhiteSpace(p.Id):ids.Contains(p.Id))).DistinctBy(p=>p.Id,Match).Take(MaxApps).ToList();
        var assigned=new HashSet<string>(Match);
        foreach(var p in s.MayDockLibraryPages)
        {
            p.Widgets=MayDockLibraryExtras.NormalizeWidgets(p.Widgets);
            p.AppIds=(p.AppIds??[]).Where(id=>ids.Contains(id)&&assigned.Add(id)).ToList();
            MayDockLibraryCustomization.Normalize(p);
            p.Name=new string((p.Name??"").Where(c=>!char.IsControl(c)).ToArray()).Trim();if(p.Name.Length>80)p.Name=p.Name[..80];
            if(p.FieldWidth is {} fieldWidth)p.FieldWidth=Math.Clamp(fieldWidth,35,100);
            if(p.FieldHeight is {} fieldHeight)p.FieldHeight=Math.Clamp(fieldHeight,35,100);
            p.GridPrecision=Math.Clamp(p.GridPrecision,1,6);
            if(p.IconSize is {} icon)p.IconSize=Math.Clamp(icon,52,140);
            if(p.HorizontalSpacing is {} horizontal)p.HorizontalSpacing=Math.Clamp(horizontal,0,200);
            if(p.VerticalSpacing is {} vertical)p.VerticalSpacing=Math.Clamp(vertical,0,200);
        }
        if(s.MayDockLibraryPagesInitialized)
        {
            if(s.MayDockLibraryPages.Count==0)s.MayDockLibraryPages.Add(NewPage());
            s.MayDockLibraryPages[^1].AppIds.AddRange(s.MayDockLibraryApps.Select(Id).Where(id=>assigned.Add(id)));
        }
        s.MayDockLibraryItemSizes=(s.MayDockLibraryItemSizes??new()).Where(p=>ids.Contains(p.Key)).GroupBy(p=>p.Key,Match).ToDictionary(g=>g.Key,g=>Math.Clamp(g.First().Value,52,140),Match);
        var allIds=ids.Concat(s.MayDockLibraryCatalog.Select(Id)).ToHashSet(Match);
        s.MayDockLibraryAddedAt=(s.MayDockLibraryAddedAt??new()).Where(p=>allIds.Contains(p.Key)&&p.Value>0).GroupBy(p=>p.Key,Match).ToDictionary(g=>g.Key,g=>g.First().Value,Match);
        s.MayDockLibraryPositions=(s.MayDockLibraryPositions??[]).Where(p=>p!=null&&ids.Contains(p.Id)&&double.IsFinite(p.X)&&double.IsFinite(p.Y)).DistinctBy(p=>p.Id,Match).Take(MaxApps).Select(p=>new MayDockLibraryPosition{Id=p.Id,X=Math.Clamp(p.X,0,1),Y=Math.Clamp(p.Y,0,1)}).ToList();
        s.MayDockLibraryKnownIds=(s.MayDockLibraryKnownIds??[]).Where(x=>!string.IsNullOrWhiteSpace(x)&&x.Length<=32768).Concat(ids).Distinct(Match).Take(MaxApps*4).ToList();
        s.MayDockLibraryPageBreaks=(s.MayDockLibraryPageBreaks??[]).Where(ids.Contains).Distinct(Match).Where(x=>s.MayDockLibraryApps.Count==0||!Match.Equals(x,Id(s.MayDockLibraryApps[0]))).ToList();
        MayDockLibraryExtras.NormalizeUsage(s);
    }
    internal static bool Discover(Settings s,IEnumerable<InstalledApp> found)
    {
        return DiscoverCatalog(s,found.Select(a=>a.ToShortcut()));
    }
    internal static bool DiscoverCatalog(Settings s,IEnumerable<Shortcut> found)
    {
        Normalize(s);
        var catalog=found.Where(Valid).DistinctBy(Id,Match).Take(MaxApps).ToList();
        long discovered=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();bool dated=false;foreach(var item in catalog)dated|=s.MayDockLibraryAddedAt.TryAdd(Id(item),discovered);
        bool changed=dated||!s.MayDockLibraryInitialized||!s.MayDockLibraryCatalog.Select(a=>(Id(a),a.Name)).SequenceEqual(catalog.Select(a=>(Id(a),a.Name)));
        s.MayDockLibraryCatalog=catalog;s.MayDockLibraryInitialized=true;
        s.MayDockLibraryKnownIds=catalog.Select(Id).ToList();
        return changed;
    }
    internal static Shortcut? Find(Settings s,string id)=>s.MayDockLibraryApps.Concat(s.MayDockLibraryCatalog).FirstOrDefault(a=>Match.Equals(Id(a),id));
    internal static bool ImportLegacy(Settings s)
    {
        Normalize(s);var added=s.MayDockLibraryLegacyApps.Where(a=>!s.MayDockLibraryApps.Any(b=>Match.Equals(Id(a),Id(b)))).Take(MaxApps-s.MayDockLibraryApps.Count).ToList();
        if(added.Count==0)return false;
        if(s.MayDockLibraryPagesInitialized)
        {
            var restored=NewPage();s.MayDockLibraryPages.Add(restored);
            foreach(var item in added)
            {
                if(restored.AppIds.Count>0&&s.MayDockLibraryLegacyPageBreaks.Contains(Id(item),Match)){restored=NewPage();s.MayDockLibraryPages.Add(restored);}
                restored.AppIds.Add(Id(item));
            }
            s.MayDockLibraryApps.AddRange(added);EnsurePersonalPages(s,s.MayDockLibraryPageCapacity);return true;
        }
        if(s.MayDockLibraryApps.Count>0)s.MayDockLibraryPageBreaks.Add(Id(added[0]));
        var ids=added.Select(Id).ToHashSet(Match);s.MayDockLibraryPageBreaks.AddRange(s.MayDockLibraryLegacyPageBreaks.Where(ids.Contains));s.MayDockLibraryApps.AddRange(added);Normalize(s);return true;
    }
    internal static bool Add(Settings s,Shortcut item,int? pageIndex=null)
    {
        Normalize(s);
        if(!Valid(item)||s.MayDockLibraryApps.Count>=MaxApps||s.MayDockLibraryApps.Any(a=>Match.Equals(Id(a),Id(item))))return false;
        s.MayDockLibraryApps.Add(item);
        if(s.MayDockLibraryPagesInitialized)
        {
            int destination=pageIndex is {} index&&index>=0&&index<s.MayDockLibraryPages.Count?index:s.MayDockLibraryPages.Count-1;
            s.MayDockLibraryPages[destination].AppIds.Add(Id(item));
            SyncPersonalOrder(s);
        }
        s.MayDockLibraryAddedAt.TryAdd(Id(item),DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        if(!s.MayDockLibraryKnownIds.Contains(Id(item),Match))s.MayDockLibraryKnownIds.Add(Id(item));
        return true;
    }
    internal static bool Remove(Settings s,string id)
    {
        var index=s.MayDockLibraryApps.FindIndex(a=>Match.Equals(Id(a),id));
        if(index<0)return false;
        if(s.MayDockLibraryPagesInitialized)
        {
            foreach(var page in s.MayDockLibraryPages){page.AppIds.RemoveAll(x=>Match.Equals(x,id));page.LockedIds.RemoveAll(x=>Match.Equals(x,id));}
            s.MayDockLibraryApps.RemoveAt(index);s.MayDockLibraryPositions.RemoveAll(p=>Match.Equals(p.Id,id));s.MayDockLibraryItemSizes.Remove(id);SyncPersonalOrder(s);return true;
        }
        bool startsPage=index==0||s.MayDockLibraryPageBreaks.Contains(id,Match);
        string? nextAnchor=index+1<s.MayDockLibraryApps.Count&&!s.MayDockLibraryPageBreaks.Contains(Id(s.MayDockLibraryApps[index+1]),Match)?Id(s.MayDockLibraryApps[index+1]):index>0&&!startsPage?Id(s.MayDockLibraryApps[index-1]):null;
        // When the first cell of a logical page is removed, preserve its boundary on the next cell.
        int marker=s.MayDockLibraryPageBreaks.FindIndex(x=>Match.Equals(x,id));
        if(marker>=0)
        {
            if(index+1<s.MayDockLibraryApps.Count&&!s.MayDockLibraryPageBreaks.Contains(Id(s.MayDockLibraryApps[index+1]),Match))
                s.MayDockLibraryPageBreaks[marker]=Id(s.MayDockLibraryApps[index+1]);
            else s.MayDockLibraryPageBreaks.RemoveAt(marker);
        }
        foreach(var page in s.MayDockLibraryPages.Where(p=>Match.Equals(p.Id,id)).ToArray())
        {
            if(nextAnchor!=null)page.Id=nextAnchor;
            else s.MayDockLibraryPages.Remove(page);
        }
        s.MayDockLibraryApps.RemoveAt(index);s.MayDockLibraryPositions.RemoveAll(p=>Match.Equals(p.Id,id));s.MayDockLibraryItemSizes.Remove(id);return true;
    }
    internal static IReadOnlyList<Shortcut> AllApps(Settings s,string query="",string? category=null,bool categoriesReady=true,bool includePersonal=false)
    {
        query=query.Trim();
        var source=includePersonal?s.MayDockLibraryCatalog.Concat(s.MayDockLibraryApps):s.MayDockLibraryCatalog;
        // A group matches through its main shortcut or any related shortcut; keep the best score for ranking.
        var scores=new Dictionary<string,int>(Match);
        bool hideUtilities=!s.MayDockLibraryShowUtilities;
        var personal=hideUtilities?s.MayDockLibraryApps.Select(Id).ToHashSet(Match):null;
        IEnumerable<Shortcut> visible=MayDockLibraryCatalog.GroupApps(source).Where(g=>
        {
            // Uninstallers, help files and website links stay out of browsing
            // unless the user asked to see them; search still reaches them.
            if(query.Length==0)return !hideUtilities||personal!.Contains(Id(g.Main))||!MayDockLibraryUtilities.IsUtility(g.Main);
            int score=g.Alternatives.Prepend(g.Main).Max(a=>MayDockLibrarySearch.Score(s,a,query));
            if(score<=0)return false;
            string key=Id(g.Main);scores[key]=Math.Max(score,scores.GetValueOrDefault(key));return true;
        }).Select(g=>g.Main).ToArray();
        if(includePersonal)visible=visible.DistinctBy(Id,Match);
        if(category!=null&&categoriesReady)visible=visible.Where(a=>MayDockCategorization.Category(a,s)==category);
        string mode=s.MayDockLibrarySortMode=="Original"&&s.MayDockLibrarySortByCategory?"Category":s.MayDockLibrarySortMode;
        visible=mode switch
        {
            "NameAscending"=>visible.OrderBy(a=>DockPersonalization.Name(s,Id(a),a.Name),StringComparer.CurrentCultureIgnoreCase),
            "NameDescending"=>visible.OrderByDescending(a=>DockPersonalization.Name(s,Id(a),a.Name),StringComparer.CurrentCultureIgnoreCase),
            "Category" when categoriesReady=>MayDockCategorization.Sort(visible,s),
            "Recent"=>visible.OrderByDescending(a=>s.MayDockLibraryAddedAt.GetValueOrDefault(Id(a))).ThenBy(a=>DockPersonalization.Name(s,Id(a),a.Name),StringComparer.CurrentCultureIgnoreCase),
            "MostUsed"=>MostUsed(s,visible),
            _=>visible
        };
        // While searching, the best match comes first; equal matches keep the chosen order.
        if(query.Length>0)visible=visible.OrderByDescending(a=>scores.GetValueOrDefault(Id(a)))
            .ThenByDescending(a=>s.MayDockLibraryUsage.TryGetValue(Id(a),out var usage)?usage.Count:0);
        return visible.ToArray();
    }
    // Most opened first, then most recently opened; never-opened apps keep their name order last.
    internal static IEnumerable<Shortcut> MostUsed(Settings s,IEnumerable<Shortcut> apps)=>apps
        .OrderByDescending(a=>s.MayDockLibraryUsage.TryGetValue(Id(a),out var usage)?usage.Count:0)
        .ThenByDescending(a=>s.MayDockLibraryUsage.TryGetValue(Id(a),out var usage)?usage.LastOpened:0)
        .ThenBy(a=>DockPersonalization.Name(s,Id(a),a.Name),StringComparer.CurrentCultureIgnoreCase);
    internal static List<List<Shortcut>> Pages(Settings s,int capacity,string query="",bool all=false,string? category=null,bool categoriesReady=true,IReadOnlyList<Shortcut>? allApps=null)
    {
        capacity=Math.Max(1,capacity);var result=new List<List<Shortcut>>();var page=new List<Shortcut>();
        if(!all&&string.IsNullOrWhiteSpace(query)&&s.MayDockLibraryPagesInitialized)
        {
            EnsurePersonalPages(s,capacity);
            return SavedPages(s);
        }
        query=query.Trim();var breaks=(all?[]:s.MayDockLibraryPageBreaks).ToHashSet(Match);
        // The library window also needs this filtered/sorted snapshot for its
        // category counts. Share it rather than grouping the catalogue twice.
        bool globalSearch=s.MayDockLibrarySearchAllApps&&query.Length>0;
        IEnumerable<Shortcut> visible=globalSearch
            ?AllApps(s,query,categoriesReady:categoriesReady,includePersonal:true)
            :all?allApps??AllApps(s,query,categoriesReady:categoriesReady):MayDockLibrarySearch.Rank(s,s.MayDockLibraryApps,query);
        if(all&&!globalSearch&&category!=null&&categoriesReady)visible=visible.Where(a=>MayDockCategorization.Category(a,s)==category);
        foreach(var app in visible)
        {
            if(page.Count>=capacity||page.Count>0&&query.Length==0&&breaks.Contains(Id(app))){result.Add(page);page=[];}
            page.Add(app);
        }
        if(page.Count>0||result.Count==0)result.Add(page);return result;
    }
    internal static List<List<Shortcut>> SavedPages(Settings settings)
    {
        var lookup=settings.MayDockLibraryApps.ToDictionary(Id,Match);
        return settings.MayDockLibraryPages.Count==0?[[]]:
            settings.MayDockLibraryPages.Select(page=>page.AppIds.Where(lookup.ContainsKey).Select(id=>lookup[id]).ToList()).ToList();
    }

    internal readonly record struct BoardLayout(int Columns,int Rows,double Icon,double CellX,double CellY,double TileWidth,double TileHeight,double Width,double Height);
    internal static MayDockLibraryPageSettings? PageSettings(Settings s,IReadOnlyList<Shortcut> page,bool create=false,int index=-1)
    {
        if(s.MayDockLibraryPagesInitialized)
            return page.Count>0?s.MayDockLibraryPages.FirstOrDefault(p=>p.AppIds.Contains(Id(page[0]),Match)):index>=0&&index<s.MayDockLibraryPages.Count?s.MayDockLibraryPages[index]:null;
        if(page.Count==0)return null;var ids=page.Select(Id).ToHashSet(Match);var value=s.MayDockLibraryPages.FirstOrDefault(p=>ids.Contains(p.Id));
        if(value==null&&create){value=new(){Id=Id(page[0])};s.MayDockLibraryPages.Add(value);}return value;
    }
    internal static bool Snap(Settings s,IReadOnlyList<Shortcut> page,int pageIndex=-1)=>PageSettings(s,page,index:pageIndex)?.SnapToGrid??s.MayDockLibrarySnapToGrid;
    internal static int ItemSize(Settings s,string id,int pageSize)=>s.MayDockLibraryItemSizes.GetValueOrDefault(id,pageSize);
    internal static (double Width,double Height) FieldSize(double width,double height,int? widthPercent,int? heightPercent)
        => (Math.Min(width,Math.Max(64,width*Math.Clamp(widthPercent??100,35,100)/100d)),Math.Min(height,Math.Max(72,height*Math.Clamp(heightPercent??100,35,100)/100d)));
    internal static BoardLayout PageLayout(Settings s,BoardLayout basis,MayDockLibraryPageSettings? page,double width,double height,int largestItem=0,int requiredItems=0)
    {
        bool field=page?.FieldWidth!=null||page?.FieldHeight!=null;
        double availableWidth=width,availableHeight=height;
        if(field)(width,height)=FieldSize(width,height,page?.FieldWidth,page?.FieldHeight);
        if(page?.Columns!=null||page?.Rows!=null)
        {
            int columns=page.Columns??basis.Columns,rows=page.Rows??basis.Rows;
            // A smaller grid must not hide a personal application.
            rows=Math.Max(rows,(int)Math.Ceiling((double)requiredItems/columns));
            basis=basis with{Columns=columns,Rows=rows};
        }
        if((page==null||page.IconSize==null&&page.HorizontalSpacing==null&&page.VerticalSpacing==null&&page.SnapToGrid==null&&page.Columns==null&&page.Rows==null&&!page.PreservePositions&&!field)&&largestItem<=basis.Icon)return basis;
        // Keep a minimum usable regular tile. The field never loses its apps
        // merely because the requested percentage is smaller than their lattice.
        if(field){width=Math.Min(availableWidth,Math.Max(width,basis.Columns*64));height=Math.Min(availableHeight,Math.Max(height,basis.Rows*72));}
        double icon=page?.IconSize??s.MayDockLibraryIconSize,largest=Math.Max(icon,largestItem);
        double cx=Math.Min(largest+24+(page?.HorizontalSpacing??s.MayDockLibraryHorizontalSpacing),width/basis.Columns);
        double cy=Math.Min(largest+46+(page?.VerticalSpacing??s.MayDockLibraryVerticalSpacing),height/basis.Rows);
        icon=Math.Max(32,Math.Min(icon,Math.Min(cx-24,cy-46)));
        double largestArtwork=Math.Max(32,Math.Min(largest,Math.Min(cx-24,cy-46)));
        bool free=page?.PreservePositions==true||!(page?.SnapToGrid??s.MayDockLibrarySnapToGrid);
        return new(basis.Columns,basis.Rows,icon,cx,cy,Math.Max(56,Math.Min(cx-8,largestArtwork+24)),Math.Max(64,Math.Min(cy-8,largestArtwork+46)),free||field?width:basis.Columns*cx,free||field?height:basis.Rows*cy);
    }
    internal static BoardLayout ResolvePageLayout(Settings settings,BoardLayout basis,MayDockLibraryPageSettings? page,
        double width,double height,IReadOnlyList<Shortcut> apps,bool all,bool filtering)
    {
        if(all||filtering)return basis;
        if(page?.Columns==null&&page?.Rows==null&&apps.Count>basis.Columns*basis.Rows)
        {
            int fitRows=(int)Math.Ceiling((double)apps.Count/basis.Columns);
            double fitY=Math.Min(basis.CellY,height/fitRows);
            double fitIcon=Math.Max(32,Math.Min(basis.Icon,fitY-46));
            basis=basis with{Rows=fitRows,CellY=fitY,Icon=fitIcon,TileHeight=Math.Max(64,Math.Min(fitY-8,fitIcon+46)),Height=fitRows*fitY};
        }
        int largest=apps.Select(item=>settings.MayDockLibraryItemSizes.GetValueOrDefault(Id(item))).DefaultIfEmpty().Max();
        return PageLayout(settings,basis,page,width,height,largest,apps.Count);
    }

    internal readonly record struct TilePlacement(double Icon,Rect Bounds);

    internal static TilePlacement PlaceTile(Settings settings,BoardLayout layout,Shortcut app,int index,bool all,bool filtering,bool snap,
        IReadOnlyDictionary<string,(double X,double Y)>? grid)
    {
        var id=Id(app);
        var saved=!all&&!filtering?settings.MayDockLibraryPositions.FirstOrDefault(item=>item.Id.Equals(id,StringComparison.OrdinalIgnoreCase)):null;
        bool free=!all&&!snap;
        double width=layout.TileWidth,height=layout.TileHeight;
        double maxX=Math.Max(0,layout.Width-width-8),maxY=Math.Max(0,layout.Height-height-8);
        // Free placement starts from the same centred cells as the grid, so
        // a new page looks tidy until the user deliberately moves an icon.
        double x=saved?.X??(free?Math.Max(0,(layout.Width-layout.Columns*layout.CellX)/2+(layout.CellX-width)/2-4+(index%layout.Columns)*layout.CellX)/Math.Max(1,maxX):
            layout.Columns<=1?0:(double)(index%layout.Columns)/(layout.Columns-1));
        double y=saved?.Y??(free?Math.Max(0,(layout.CellY-height)/2-4+(index/layout.Columns)*layout.CellY)/Math.Max(1,maxY):
            layout.Rows<=1?0:(double)(index/layout.Columns)/(layout.Rows-1));
        if(grid?.TryGetValue(id,out var location)==true)(x,y)=location;
        double icon=all?layout.Icon:Math.Min(ItemSize(settings,id,(int)layout.Icon),Math.Max(32,Math.Min(layout.CellX-24,layout.CellY-46)));
        // Whole device-independent pixels keep columns visibly straight;
        // fractional offsets blur edges and make neighbours look uneven.
        return new(icon,new Rect(Math.Round(4+Math.Clamp(x,0,1)*maxX),Math.Round(4+Math.Clamp(y,0,1)*maxY),width,height));
    }

    internal static void SetPagePlacement(Settings s,MayDockLibraryPageSettings page,bool snap,IReadOnlyDictionary<string,(double X,double Y)> positions)
    {
        page.SnapToGrid=snap;page.PreservePositions=true;
        foreach(var (id,point) in positions)
        {
            if(!page.AppIds.Contains(id,Match)||!double.IsFinite(point.X)||!double.IsFinite(point.Y))continue;
            var saved=s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,id));
            if(saved==null){saved=new(){Id=id};s.MayDockLibraryPositions.Add(saved);}
            saved.X=Math.Clamp(point.X,0,1);saved.Y=Math.Clamp(point.Y,0,1);
        }
    }
    internal static BoardLayout Layout(Settings s,double width,double height,bool all)
    {
        width=Math.Max(64,width);height=Math.Max(72,height);
        if(all)(width,height)=FieldSize(width,height,s.MayDockLibraryAllFieldWidth,s.MayDockLibraryAllFieldHeight);
        double icon=Math.Min(all?s.MayDockLibraryAllIconSize:s.MayDockLibraryIconSize,Math.Max(32,Math.Min(width-32,height-54)));
        double cx=icon+24+(all?s.MayDockLibraryAllHorizontalSpacing:s.MayDockLibraryHorizontalSpacing),cy=icon+46+(all?s.MayDockLibraryAllVerticalSpacing:s.MayDockLibraryVerticalSpacing);
        int columns=Math.Max(1,(int)Math.Floor(width/cx)),rows=Math.Max(1,(int)Math.Floor(height/cy));
        if(!all){columns=Math.Min(columns,s.MayDockLibraryColumns);rows=Math.Min(rows,s.MayDockLibraryRows);}
        cx=Math.Min(cx,width/columns);cy=Math.Min(cy,height/rows);
        double tileWidth=Math.Max(56,Math.Min(cx-8,icon+24)),tileHeight=Math.Max(64,Math.Min(cy-8,icon+46));
        bool full=all||!s.MayDockLibrarySnapToGrid;
        return new(columns,rows,icon,cx,cy,tileWidth,tileHeight,full?width:columns*cx,full?height:rows*cy);
    }
    internal static bool Move(Settings s,int capacity,string id,int destination,string? before)
    {
        if(MayDockLibraryCustomization.IsLocked(s,id))return false;
        if(s.MayDockLibraryPagesInitialized)return MovePersonalItem(s,capacity,id,destination,before);
        var pages=Pages(s,capacity);if(destination<0||destination>pages.Count)return false;
        if(before!=null&&Match.Equals(id,before))return false;
        var origin=pages.FirstOrDefault(p=>p.Any(a=>Match.Equals(Id(a),id)));if(origin==null)return false;
        var originSettings=PageSettings(s,origin);
        var target=destination==pages.Count?new List<Shortcut>():pages[destination];
        var item=origin.First(a=>Match.Equals(Id(a),id));
        if(destination==pages.Count){if(origin.Count==1&&ReferenceEquals(origin,pages[^1]))return false;pages.Add(target);}
        origin.Remove(item);int insert=before==null?target.Count:target.FindIndex(a=>Match.Equals(Id(a),before));
        if(originSettings!=null&&origin.Count>0)originSettings.Id=Id(origin[0]);
        if(insert<0)insert=target.Count;
        if(!ReferenceEquals(origin,target)&&target.Count>=Math.Max(1,capacity)&&insert>=target.Count)insert=target.Count-1;
        target.Insert(insert,item);
        // Preserve capacity on a full destination: cascade its final app into the next page.
        for(int p=pages.IndexOf(target);p<pages.Count;p++)
        {
            if(p<0||pages[p].Count<=capacity)break;
            var carry=pages[p][^1];pages[p].RemoveAt(pages[p].Count-1);
            if(p+1==pages.Count)pages.Add([]);pages[p+1].Insert(0,carry);
        }
        pages=pages.Where(p=>p.Count>0).ToList();
        var flattened=pages.SelectMany(p=>p).ToList();var starts=pages.Skip(1).Select(p=>Id(p[0])).ToList();
        if(s.MayDockLibraryApps.Select(Id).SequenceEqual(flattened.Select(Id),Match)&&s.MayDockLibraryPageBreaks.SequenceEqual(starts,Match))return false;
        s.MayDockLibraryApps=flattened;s.MayDockLibraryPageBreaks=starts;return true;
    }
    internal static bool MovePage(Settings s,int capacity,int source,int destination)
    {
        if(s.MayDockLibraryPagesInitialized)
        {
            EnsurePersonalPages(s,capacity);var personal=s.MayDockLibraryPages;
            if(source<0||destination<0||source>=personal.Count||destination>=personal.Count||source==destination)return false;
            var moved=personal[source];personal.RemoveAt(source);personal.Insert(destination,moved);SyncPersonalOrder(s);return true;
        }
        var pages=Pages(s,capacity);
        if(source<0||destination<0||source>=pages.Count||destination>=pages.Count||source==destination)return false;
        var page=pages[source];pages.RemoveAt(source);pages.Insert(destination,page);
        s.MayDockLibraryApps=pages.SelectMany(p=>p).ToList();
        s.MayDockLibraryPageBreaks=pages.Skip(1).Where(p=>p.Count>0).Select(p=>Id(p[0])).ToList();return true;
    }
    private static MayDockLibraryPageSettings NewPage()=>new(){Id="page:"+Guid.NewGuid().ToString("N")};
    internal static void EnsurePersonalPages(Settings s,int capacity)
    {
        capacity=Math.Max(1,capacity);
        if(!s.MayDockLibraryPagesInitialized)
        {
            var groups=Pages(s,capacity);var old=s.MayDockLibraryPages;
            s.MayDockLibraryPages=groups.Select(group=>
            {
                var page=old.FirstOrDefault(p=>group.Any(a=>Match.Equals(Id(a),p.Id)))??NewPage();
                page.Id="page:"+Guid.NewGuid().ToString("N");page.AppIds=group.Select(Id).ToList();return page;
            }).ToList();
            s.MayDockLibraryPageCapacity=capacity;
            s.MayDockLibraryPagesInitialized=true;
        }
        // A smaller monitor or opening the editor must not silently repartition pages.
        capacity=s.MayDockLibraryPageCapacity;
        Normalize(s);
        for(int i=0;i<s.MayDockLibraryPages.Count;i++)
        {
            var page=s.MayDockLibraryPages[i];
            int limit=MayDockLibraryCustomization.Capacity(s,page,capacity);
            if(page.AppIds.Count<=limit)continue;
            var overflow=NewPage();overflow.IconSize=page.IconSize;overflow.HorizontalSpacing=page.HorizontalSpacing;overflow.VerticalSpacing=page.VerticalSpacing;overflow.SnapToGrid=page.SnapToGrid;
            overflow.Columns=page.Columns;overflow.Rows=page.Rows;overflow.ShowGrid=page.ShowGrid;
            overflow.FieldWidth=page.FieldWidth;overflow.FieldHeight=page.FieldHeight;overflow.GridPrecision=page.GridPrecision;overflow.PrecisePositions=page.PrecisePositions;
            // Locked entries stay in this page even when new entries overflow.
            overflow.AppIds=page.AppIds.Where(id=>!page.LockedIds.Contains(id,Match)).TakeLast(page.AppIds.Count-limit).ToList();
            page.AppIds.RemoveAll(id=>overflow.AppIds.Contains(id,Match));if(overflow.AppIds.Count>0)s.MayDockLibraryPages.Insert(i+1,overflow);
        }
        SyncPersonalOrder(s);
    }
    internal static int CreatePage(Settings s,int capacity)
    {
        EnsurePersonalPages(s,capacity);if(s.MayDockLibraryPages.Count>=MaxApps)return s.MayDockLibraryPages.Count-1;
        s.MayDockLibraryPages.Add(NewPage());return s.MayDockLibraryPages.Count-1;
    }
    internal static bool RemoveEmptyPage(Settings s,int index)
    {
        if(!s.MayDockLibraryPagesInitialized||s.MayDockLibraryPages.Count<=1||index<0||index>=s.MayDockLibraryPages.Count||s.MayDockLibraryPages[index].AppIds.Count!=0||s.MayDockLibraryPages[index].Widgets.Count!=0||s.MayDockLibraryPages[index].Decorations.Count!=0)return false;
        s.MayDockLibraryPages.RemoveAt(index);SyncPersonalOrder(s);return true;
    }
    private static void SyncPersonalOrder(Settings s)
    {
        var apps=s.MayDockLibraryApps.ToDictionary(Id,Match);
        s.MayDockLibraryApps=s.MayDockLibraryPages.SelectMany(p=>p.AppIds).Where(apps.ContainsKey).Select(id=>apps[id]).ToList();
        s.MayDockLibraryPageBreaks=s.MayDockLibraryPages.Skip(1).Where(p=>p.AppIds.Count>0).Select(p=>p.AppIds[0]).ToList();
    }
    private static bool MovePersonalItem(Settings s,int capacity,string id,int destination,string? before)
    {
        EnsurePersonalPages(s,capacity);capacity=s.MayDockLibraryPageCapacity;var pages=s.MayDockLibraryPages;
        if(destination<0||destination>pages.Count||Match.Equals(id,before))return false;
        var origin=pages.FirstOrDefault(p=>p.AppIds.Contains(id,Match));if(origin==null)return false;
        if(destination==pages.Count){if(pages.Count>=MaxApps)return false;pages.Add(NewPage());}
        var target=pages[destination];
        if(!ReferenceEquals(origin,target)&&target.AppIds.Count>=MayDockLibraryCustomization.Capacity(s,target,capacity)&&target.AppIds.All(item=>target.LockedIds.Contains(item,Match)))return false;
        var old=origin.AppIds.ToArray();origin.AppIds.RemoveAll(x=>Match.Equals(x,id));
        int insert=before==null?target.AppIds.Count:target.AppIds.FindIndex(x=>Match.Equals(x,before));if(insert<0)insert=target.AppIds.Count;
        int targetLimit=MayDockLibraryCustomization.Capacity(s,target,capacity);
        if(!ReferenceEquals(origin,target)&&target.AppIds.Count>=targetLimit&&insert>=target.AppIds.Count)insert=Math.Max(0,target.AppIds.Count-1);
        target.AppIds.Insert(insert,id);
        for(int i=destination;i<pages.Count&&pages[i].AppIds.Count>MayDockLibraryCustomization.Capacity(s,pages[i],capacity);i++)
        {
            var current=pages[i];int carryIndex=current.AppIds.FindLastIndex(item=>!current.LockedIds.Contains(item,Match));if(carryIndex<0)break;
            var carry=current.AppIds[carryIndex];current.AppIds.RemoveAt(carryIndex);if(i+1==pages.Count)pages.Add(NewPage());pages[i+1].AppIds.Insert(0,carry);
        }
        SyncPersonalOrder(s);return !ReferenceEquals(origin,target)||!old.SequenceEqual(origin.AppIds,Match);
    }
    internal static Dictionary<string,(double X,double Y)> GridLocations(Settings s,IReadOnlyList<Shortcut> page,int columns,int rows)
    {
        columns=Math.Max(1,columns);rows=Math.Max(1,rows);double cx=Math.Max(1,columns-1),cy=Math.Max(1,rows-1);
        var cells=Enumerable.Range(0,columns*rows).Select(i=>(X:columns<=1?0:(i%columns)/cx,Y:rows<=1?0:(i/columns)/cy)).ToList();
        var result=new Dictionary<string,(double X,double Y)>(Match);
        var pageSettings=PageSettings(s,page);
        if(pageSettings?.PreservePositions==true||pageSettings?.PrecisePositions==true)
        {
            // Explicit positions are authoritative. Reserve exact occupied cells
            // before assigning cells to apps newly added to this page.
            foreach(var item in page)
            {
                string id=Id(item);var saved=s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,id));if(saved==null)continue;
                result[id]=(saved.X,saved.Y);
                if(cells.Count>0){var nearest=cells.OrderBy(c=>Math.Pow(c.X-saved.X,2)+Math.Pow(c.Y-saved.Y,2)).First();cells.Remove(nearest);}
            }
        }
        for(int i=0;i<page.Count&&cells.Count>0;i++)
        {
            string id=Id(page[i]);if(result.ContainsKey(id))continue;var saved=s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,id));
            double x=saved?.X??(columns<=1?0:(i%columns)/cx),y=saved?.Y??(rows<=1?0:(i/columns)/cy);
            var nearest=cells.OrderBy(c=>Math.Pow(c.X-x,2)+Math.Pow(c.Y-y,2)).First();cells.Remove(nearest);result[id]=nearest;
        }
        return result;
    }
    /// <summary>Moves every unlocked app on a page to the nearest whole cell of the regular lattice.</summary>
    internal static bool AlignPage(Settings s,MayDockLibraryPageSettings page,IReadOnlyList<Shortcut> items,int columns,int rows)
    {
        columns=Math.Max(1,columns);rows=Math.Max(1,rows);double cx=Math.Max(1,columns-1),cy=Math.Max(1,rows-1);
        var cells=Enumerable.Range(0,columns*rows).Select(i=>(X:columns<=1?0:(i%columns)/cx,Y:rows<=1?0:(i/columns)/cy)).ToList();
        bool changed=page.PrecisePositions||!page.PreservePositions;
        MayDockLibraryPosition? Saved(string id)=>s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,id));
        (double X,double Y) Take((double X,double Y) desired)
        {
            var nearest=cells.OrderBy(c=>Math.Pow(c.X-desired.X,2)+Math.Pow(c.Y-desired.Y,2)).First();cells.Remove(nearest);return nearest;
        }
        // Locked apps stay exactly where they are and reserve their cell first.
        foreach(var item in items)
        {
            string id=Id(item);if(!MayDockLibraryCustomization.IsLocked(s,id)||Saved(id) is not {} locked||cells.Count==0)continue;Take((locked.X,locked.Y));
        }
        for(int i=0;i<items.Count&&cells.Count>0;i++)
        {
            string id=Id(items[i]);if(MayDockLibraryCustomization.IsLocked(s,id)&&Saved(id)!=null)continue;
            var saved=Saved(id);var target=Take(saved!=null?(saved.X,saved.Y):(columns<=1?0:(i%columns)/cx,rows<=1?0:(i/columns)/cy));
            if(saved==null){saved=new(){Id=id};s.MayDockLibraryPositions.Add(saved);changed=true;}
            if(Math.Abs(saved.X-target.X)>.00001||Math.Abs(saved.Y-target.Y)>.00001)changed=true;
            saved.X=target.X;saved.Y=target.Y;
        }
        page.PrecisePositions=false;page.PreservePositions=true;if(!(page.SnapToGrid??s.MayDockLibrarySnapToGrid))page.SnapToGrid=true;
        return changed;
    }
    internal static bool Place(Settings s,string id,double x,double y,int columns,int rows,int? pageCapacity=null)
    {
        if(MayDockLibraryCustomization.IsLocked(s,id)||!double.IsFinite(x)||!double.IsFinite(y)||!s.MayDockLibraryApps.Any(a=>Match.Equals(Id(a),id)))return false;
        columns=Math.Max(1,columns);rows=Math.Max(1,rows);
        x=Math.Clamp(x,0,1);y=Math.Clamp(y,0,1);
        bool swapped=false;
        var page=Pages(s,pageCapacity??Math.Max(1,columns*rows)).First(p=>p.Any(a=>Match.Equals(Id(a),id)));
        if(Snap(s,page))
        {
            int cx=Math.Max(1,columns-1),cy=Math.Max(1,rows-1);
            x=columns<=1?0:Math.Round(x*cx)/cx;y=rows<=1?0:Math.Round(y*cy)/cy;
            var arranged=GridLocations(s,page,columns,rows);
            (double X,double Y) Location(int index)=>arranged[Id(page[index])];
            int origin=page.FindIndex(a=>Match.Equals(Id(a),id));if(!arranged.ContainsKey(id))return false;var old=Location(origin);
            for(int i=0;i<page.Count;i++)
            {
                if(i==origin||!arranged.ContainsKey(Id(page[i])))continue;var occupied=Location(i);
                if(Math.Abs(occupied.X-x)>.00001||Math.Abs(occupied.Y-y)>.00001)continue;
                var otherId=Id(page[i]);if(MayDockLibraryCustomization.IsLocked(s,otherId))return false;var other=s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,otherId));
                if(other==null){other=new(){Id=otherId};s.MayDockLibraryPositions.Add(other);}
                // Swapping occupied cells keeps every app reachable without
                // modifying the curated sequence or any launch metadata.
                other.X=old.X;other.Y=old.Y;swapped=true;break;
            }
        }
        var position=s.MayDockLibraryPositions.FirstOrDefault(p=>Match.Equals(p.Id,id));
        if(position!=null&&Math.Abs(position.X-x)<.00001&&Math.Abs(position.Y-y)<.00001)return swapped;
        if(position==null){position=new(){Id=id};s.MayDockLibraryPositions.Add(position);}
        position.X=x;position.Y=y;return true;
    }
}

