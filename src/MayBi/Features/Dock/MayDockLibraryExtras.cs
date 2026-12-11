using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using System.Windows;

namespace MayBi;

public sealed partial class Settings
{
    public Dictionary<string,MayDockLibraryUsage> MayDockLibraryUsage {get;set;}=new(StringComparer.OrdinalIgnoreCase);
}

public sealed class MayDockLibraryUsage
{
    public int Count {get;set;}
    public long LastOpened {get;set;}
}

public sealed class MayDockLibraryWidget
{
    public string Id {get;set;}=Guid.NewGuid().ToString("N");
    public string Kind {get;set;}="Clock";
    public double X {get;set;}=.5;
    public double Y {get;set;}=.5;
    public int Width {get;set;}=260;
    public int Height {get;set;}=180;
    public string Presentation {get;set;}="Numbers";
    public string Tint {get;set;}="Neutral";
    public string ShowWhen {get;set;}="Always";
    public bool ShowLabels {get;set;}=true;
}

internal static class MayDockLibraryExtras
{
    internal static Point[] GridCenters(int columns,int rows,double width,double height,double tileWidth,double tileHeight)
    {
        columns=Math.Max(1,columns);rows=Math.Max(1,rows);
        // End points include the same 4-DIP board inset as app rendering.
        // Every artwork size shares these centres through uniform tile bounds.
        return Enumerable.Range(0,columns*rows).Select(i=>new Point(4+tileWidth/2+(columns<=1?0:(double)(i%columns)/(columns-1))*Math.Max(0,width-tileWidth-8),4+tileHeight/2+(rows<=1?0:(double)(i/columns)/(rows-1))*Math.Max(0,height-tileHeight-8))).ToArray();
    }
    internal static (int Columns,int Rows) FineGrid(int columns,int rows,int precision)
    {
        // Subdivide the app lattice without increasing page capacity or reducing icon size.
        precision=Math.Clamp(precision,1,6);
        return precision==1?(Math.Max(1,columns),Math.Max(1,rows)):(Math.Max(1,columns-1)*precision+1,Math.Max(1,rows-1)*precision+1);
    }
    internal static bool PlaceOnGrid(Settings s,string id,double x,double y,int columns,int rows,int capacity,double width,double height,double tileWidth,double tileHeight)
    {
        if(MayDockLibraryCustomization.IsLocked(s,id)||!double.IsFinite(x)||!double.IsFinite(y)||width<=0||height<=0)return false;
        MayDockLibraryPolicy.EnsurePersonalPages(s,capacity);
        var page=MayDockLibraryPolicy.Pages(s,capacity).FirstOrDefault(p=>p.Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase)));
        if(page==null)return false;
        var locations=MayDockLibraryPolicy.GridLocations(s,page,columns,rows);
        double spanX=Math.Max(1,width-tileWidth-8),spanY=Math.Max(1,height-tileHeight-8);
        Rect Bounds((double X,double Y) p)=>new(4+p.X*spanX,4+p.Y*spanY,tileWidth,tileHeight);
        if(!locations.TryGetValue(id,out var old))return false;var oldBounds=Bounds(old);
        var others=locations.Where(p=>!p.Key.Equals(id,StringComparison.OrdinalIgnoreCase)).ToArray();
        bool Overlap(Rect a,Rect b)=>Math.Min(a.Right,b.Right)-Math.Max(a.Left,b.Left)>.1&&Math.Min(a.Bottom,b.Bottom)-Math.Max(a.Top,b.Top)>.1;
        var settings=MayDockLibraryPolicy.PageSettings(s,page);
        var reserved=(settings?.Decorations??[]).Select(d=>MayDockLibraryCustomization.DecorationBounds(d,width,height))
            .Concat((settings?.Widgets??[]).Select(w=>MayDockLibraryCustomization.WidgetBounds(w,width,height))).ToArray();
        var fine=FineGrid(columns,rows,settings?.GridPrecision??3);
        var centres=GridCenters(fine.Columns,fine.Rows,width,height,tileWidth,tileHeight);
        var desired=new Point(4+Math.Clamp(x,0,1)*spanX+tileWidth/2,4+Math.Clamp(y,0,1)*spanY+tileHeight/2);
        // Whole cells pull twice as strongly as intermediate points, so an
        // approximate drop lands on the regular lattice instead of between
        // columns. A deliberate drop on an intermediate point still keeps it.
        int precision=fine.Columns>Math.Max(1,columns)||fine.Rows>Math.Max(1,rows)?Math.Clamp(settings?.GridPrecision??3,1,6):1;
        bool Whole(int index)=>precision<=1||index%fine.Columns%precision==0&&index/fine.Columns%precision==0;
        var ordered=centres.Select((p,i)=>(Point:p,Weight:(p-desired).LengthSquared*(Whole(i)?.25:1))).OrderBy(p=>p.Weight).Select(p=>p.Point).ToArray();
        void Save(string key,(double X,double Y) point)
        {
            var entry=s.MayDockLibraryPositions.FirstOrDefault(p=>p.Id.Equals(key,StringComparison.OrdinalIgnoreCase));
            if(entry==null){entry=new(){Id=key};s.MayDockLibraryPositions.Add(entry);}entry.X=point.X;entry.Y=point.Y;
        }
        void SavePrecise(string key,(double X,double Y) point)
        {
            if(settings!=null&&!settings.PrecisePositions&&settings.GridPrecision>1)
            {
                foreach(var location in locations)Save(location.Key,location.Value);
                settings.PrecisePositions=true;
            }
            Save(key,point);
        }
        for(int i=0;i<ordered.Length;i++)
        {
            var centre=ordered[i];var next=(X:Math.Clamp((centre.X-tileWidth/2-4)/spanX,0,1),Y:Math.Clamp((centre.Y-tileHeight/2-4)/spanY,0,1));
            var bounds=Bounds(next);if(reserved.Any(r=>Overlap(bounds,r)))continue;var collisions=others.Where(p=>Overlap(bounds,Bounds(p.Value))).ToArray();
            if(collisions.Length==0){SavePrecise(id,next);return true;}
            // Exchange only the deliberately targeted cell and only when its
            // occupant fits safely in the source's previous location.
            if(i==0&&collisions.Length==1&&!MayDockLibraryCustomization.IsLocked(s,collisions[0].Key)&&!reserved.Any(r=>Overlap(oldBounds,r))&&!others.Any(p=>p.Key!=collisions[0].Key&&Overlap(oldBounds,Bounds(p.Value))))
            {SavePrecise(id,next);Save(collisions[0].Key,old);return true;}
        }
        return false;
    }
    internal static readonly string[] WidgetKinds=["Clock","Notes","Calendar","Monitoring","Network","Storage","Battery","Uptime","Focus","Weather","Upcoming"];
    internal static List<MayDockLibraryWidget> NormalizeWidgets(IEnumerable<MayDockLibraryWidget>? widgets)=>(widgets??[])
        .Where(w=>w!=null&&Guid.TryParseExact(w.Id,"N",out _)&&WidgetKinds.Contains(w.Kind)&&double.IsFinite(w.X)&&double.IsFinite(w.Y))
        .DistinctBy(w=>w.Id,StringComparer.Ordinal).Take(MayDockLibraryWidgetPlacement.MaximumPerPage).Select(w=>
        {w.X=Math.Clamp(w.X,0,1);w.Y=Math.Clamp(w.Y,0,1);w.Width=Math.Clamp(w.Width,160,480);w.Height=Math.Clamp(w.Height,112,360);w.Presentation=WidgetPresentation.Meter(w.Presentation);w.ShowWhen=WidgetPresentation.LibraryMode(w.ShowWhen);if(!CustomWidgetCatalog.Tints.Contains(w.Tint))w.Tint="Neutral";return w;}).ToList();
    internal static void NormalizeUsage(Settings s)
    {
        // Keep bounded history even when an app temporarily disappears from the catalog.
        s.MayDockLibraryUsage=(s.MayDockLibraryUsage??new()).Where(p=>!string.IsNullOrWhiteSpace(p.Key)&&p.Key.Length<=32768&&p.Value!=null&&p.Value.Count>0&&p.Value.LastOpened>0)
            .GroupBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderByDescending(p=>p.Value.LastOpened).Take(MayDockLibraryPolicy.MaxApps)
            .ToDictionary(p=>p.Key,p=>new MayDockLibraryUsage{Count=Math.Min(p.Value.Count,1000000),LastOpened=p.Value.LastOpened},StringComparer.OrdinalIgnoreCase);
    }
    internal static void RecordLaunch(Settings s,Shortcut item,long now)
    {
        if(!DockPinPolicy.Valid(item)||now<=0)return;
        string id=MayDockLibraryPolicy.Id(item);
        if(!s.MayDockLibraryUsage.TryGetValue(id,out var value))s.MayDockLibraryUsage[id]=value=new();
        value.Count=Math.Min(999999,Math.Max(0,value.Count))+1;value.LastOpened=now;
        if(s.MayDockLibraryUsage.Count>MayDockLibraryPolicy.MaxApps)NormalizeUsage(s);
    }
    private static bool RibbonApp(Shortcut a)=>DockPinPolicy.Valid(a)&&(a.AppId!=null||a.Target.Equals("ms-settings:",StringComparison.OrdinalIgnoreCase)||new[]{".exe",".lnk",".url"}.Contains(System.IO.Path.GetExtension(a.Target),StringComparer.OrdinalIgnoreCase));
    internal static IEnumerable<Shortcut> KnownPins(Settings s)=>s.MayDockPins.Concat(s.MayDockDisplayProfiles.SelectMany(p=>p.MayDockPins)).Where(RibbonApp);
    internal static IEnumerable<Shortcut> KnownApps(Settings s)=>s.MayDockLibraryCatalog.Concat(s.MayDockLibraryApps).Concat(KnownPins(s)).Where(RibbonApp).DistinctBy(MayDockLibraryPolicy.Id,StringComparer.OrdinalIgnoreCase);
    internal static IReadOnlyDictionary<string,string> KnownWindowKeys(Settings s,IReadOnlyDictionary<string,string> resolved,IReadOnlyDictionary<string,string> pinKeys)
    {
        var match=StringComparer.OrdinalIgnoreCase;var curated=s.MayDockLibraryApps.Concat(KnownPins(s)).Select(MayDockLibraryPolicy.Id).ToHashSet(match);
        var candidates=new Dictionary<string,List<string>>(match);
        void Add(string? key,string id)
        {
            if(string.IsNullOrEmpty(key))return;
            if(!candidates.TryGetValue(key,out var ids))candidates[key]=ids=[];
            if(!ids.Contains(id,match))ids.Add(id);
        }
        foreach(var app in KnownApps(s))
        {
            string id=MayDockLibraryPolicy.Id(app);
            if(resolved.TryGetValue(id,out var key))Add(key,id);
            if(pinKeys.TryGetValue(id,out var pin))Add(pin,id);
            if(app.AppId!=null){Add(DockPinPolicy.Key("",app.AppId),id);continue;}
            string path=Environment.ExpandEnvironmentVariables(app.Target.Trim());
            if(path.Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))path=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),path);
            if(System.IO.Path.IsPathFullyQualified(path)&&System.IO.Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase))Add(DockPinPolicy.Key(path),id);
        }
        var result=new Dictionary<string,string>(match);
        foreach(var (key,ids) in candidates)
        {
            if(ids.Count==1){result[key]=ids[0];continue;}
            // An exact user-curated launch target takes precedence over generic
            // aliases, but two equally plausible profile shortcuts stay unknown.
            var favorites=ids.Where(curated.Contains).ToArray();if(favorites.Length==1)result[key]=favorites[0];else result[key]="";
        }
        return result;
    }
    // Some installed game shortcuts lead through a launcher rather than the
    // game's executable. Match an exact, unique known display name to the
    // game's executable stem only when visibility identifies actual gameplay.
    internal static IReadOnlyDictionary<string,string> KnownGameNames(Settings s)
        =>KnownApps(s).GroupBy(a=>UsageLabel(a.Name),StringComparer.OrdinalIgnoreCase).Where(g=>g.Key.Length>0&&g.Count()==1)
            .ToDictionary(g=>g.Key,g=>MayDockLibraryPolicy.Id(g.Single()),StringComparer.OrdinalIgnoreCase);
    internal static string? MatchGameName(IReadOnlyDictionary<string,string> names,string? path)=>string.IsNullOrWhiteSpace(path)?null:
        names.GetValueOrDefault(UsageLabel(System.IO.Path.GetFileNameWithoutExtension(path)));
    internal static bool RecordForeground(Settings s,string id,long now)
    {
        if(now<=0||!KnownApps(s).Any(a=>MayDockLibraryPolicy.Id(a).Equals(id,StringComparison.OrdinalIgnoreCase)))return false;
        if(s.MayDockLibraryUsage.TryGetValue(id,out var previous)&&now>=previous.LastOpened&&now-previous.LastOpened<60000)return false;
        if(!s.MayDockLibraryUsage.TryGetValue(id,out var value))s.MayDockLibraryUsage[id]=value=new();
        value.Count=Math.Min(999999,Math.Max(0,value.Count))+1;value.LastOpened=now;
        if(s.MayDockLibraryUsage.Count>MayDockLibraryPolicy.MaxApps)NormalizeUsage(s);
        return true;
    }
    private static string UsageLabel(string? name)=>new string((name??"").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());
    internal static IReadOnlyList<Shortcut> RibbonApps(Settings s,string kind,IReadOnlyDictionary<string,long> installed,bool categoriesReady=true,IReadOnlyList<ForegroundUsageBucket>? foreground=null,DateTimeOffset? now=null,IReadOnlyList<string>? runningIds=null)
    {
        var match=StringComparer.OrdinalIgnoreCase;
        var groups=MayDockLibraryCatalog.GroupApps(KnownApps(s));
        var defaults=DockPinPolicy.Defaults().Select(MayDockLibraryPolicy.Id).ToHashSet(match);
        var pins=KnownPins(s).Select(MayDockLibraryPolicy.Id).Where(id=>!defaults.Contains(id)).ToHashSet(match);
        var running=(runningIds??[]).ToHashSet(match);
        var reference=now??DateTimeOffset.Now;var today=DateOnly.FromDateTime(reference.Date);var first=today.AddDays(-6);
        var knownForeground=(foreground??[]).Where(b=>b.Day>=first&&b.Day<=today&&double.IsFinite(b.Seconds)&&b.Seconds>0)
            .GroupBy(b=>UsageLabel(b.App),match).Where(g=>g.Key.Length>0).ToDictionary(g=>g.Key,g=>(Seconds:g.Sum(x=>x.Seconds),Day:g.Max(x=>x.Day),Game:g.Any(x=>x.Game)),match);
        // Match only exact normalized app/target names; an ambiguous name must not
        // attribute another app's foreground time to the wrong shortcut.
        var exactOwners=new Dictionary<string,int>(match);
        string[] Labels(MayDockLibraryCatalog.Group g)=>g.Alternatives.Prepend(g.Main).SelectMany(a=>new[]{UsageLabel(a.Name),UsageLabel(System.IO.Path.GetFileNameWithoutExtension(a.Target))}).Where(k=>k.Length>0).Distinct(match).ToArray();
        var allLabels=groups.Select(Labels).ToArray();
        foreach(var label in allLabels.SelectMany(x=>x))exactOwners[label]=exactOwners.GetValueOrDefault(label)+1;
        var ranked=groups.Select((g,i)=>
        {
            var ids=g.Alternatives.Prepend(g.Main).Select(MayDockLibraryPolicy.Id).ToArray();
            var own=ids.Select(id=>s.MayDockLibraryUsage.GetValueOrDefault(id)).Where(u=>u!=null).ToArray();
            long count=own.Sum(u=>(long)u!.Count),opened=own.Select(u=>u!.LastOpened).DefaultIfEmpty().Max();
            var activity=allLabels[i].Where(k=>exactOwners[k]==1&&knownForeground.ContainsKey(k)).Select(k=>knownForeground[k]).ToArray();
            double seconds=activity.Select(a=>a.Seconds).DefaultIfEmpty().Max();
            long lastActive=activity.Length==0?0:new DateTimeOffset(activity.Max(a=>a.Day).ToDateTime(TimeOnly.MinValue),reference.Offset).ToUnixTimeMilliseconds();
            return (App:g.Main,Count:count,Opened:Math.Max(opened,lastActive),Seconds:seconds,Game:activity.Any(a=>a.Game)||categoriesReady&&MayDockCategorization.Category(g.Main,s)=="Games",Pinned:ids.Any(pins.Contains),Running:ids.Any(running.Contains));
        }).ToArray();
        // Frequent actual use weighs launch count and foreground time, not catalog order.
        var used=ranked.Where(a=>a.Count>0||a.Seconds>0).ToArray();
        double Score(long count,double seconds)=>Math.Log2(1+count)+Math.Log2(1+seconds/300d);
        var frequent=used.OrderByDescending(a=>Score(a.Count,a.Seconds)).ThenByDescending(a=>a.Opened).Select(a=>a.App);
        var recentOpened=used.OrderByDescending(a=>a.Opened).ThenByDescending(a=>Score(a.Count,a.Seconds)).Select(a=>a.App);
        var recentInstall=ranked.Select(a=>a.App).Where(a=>installed.ContainsKey(a.Name)).OrderByDescending(a=>installed[a.Name]).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase);
        var games=ranked.Where(a=>a.Game).OrderByDescending(a=>Score(a.Count,a.Seconds)).ThenByDescending(a=>a.Opened).ThenBy(a=>a.App.Name,StringComparer.CurrentCultureIgnoreCase).Select(a=>a.App);
        IEnumerable<Shortcut> Recommended()
        {
            // The main ribbon is for *my* frequent apps/games and recent opens.
            // Installation dates only belong to their separate explicit filter.
            var tracks=new[]{frequent.Take(12).ToArray(),recentOpened.Take(12).ToArray()};
            for(int i=0;i<tracks.Max(t=>t.Length);i++)foreach(var track in tracks)if(i<track.Length)yield return track[i];
            foreach(var item in ranked.Where(a=>a.Running).Select(a=>a.App))yield return item;
            foreach(var item in ranked.Where(a=>a.Pinned).Select(a=>a.App))yield return item;
            foreach(var item in s.MayDockLibraryApps.Where(RibbonApp))yield return item;
        }
        IEnumerable<Shortcut> result=kind switch
        {
            "Recommended"=>Recommended(),
            "Games"=>games,
            "Installed"=>recentInstall,
            "Frequent"=>frequent,
            "Recent"=>recentOpened,
            _=>[]
        };
        return result.DistinctBy(MayDockLibraryPolicy.Id,match).Take(12).ToArray();
    }
    // Includes room for a compact filter, optional group and overflow buttons.
    internal static int RibbonCapacity(double width,bool groups)=>Math.Clamp((int)((Math.Min(720,width)-132-(groups?36:0))/44),1,12);
    internal static Dictionary<string,long> ReadInstallDates(CancellationToken token)
    {
        var dates=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using var root=RegistryKey.OpenBaseKey(hive,view);using var uninstall=root.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",false);
                if(uninstall==null)continue;
                foreach(string key in uninstall.GetSubKeyNames().Take(1500))
                {
                    token.ThrowIfCancellationRequested();
                    try
                    {
                        using var entry=uninstall.OpenSubKey(key,false);string? name=entry?.GetValue("DisplayName") as string,date=entry?.GetValue("InstallDate") as string;
                        // Only metadata is read. UninstallString and DisplayIcon never become launch targets.
                        if(string.IsNullOrWhiteSpace(name)||!DateTime.TryParseExact(date,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var at)||at<DateTime.Today.AddDays(-30)||at>DateTime.Today)continue;
                        long timestamp=new DateTimeOffset(at).ToUnixTimeMilliseconds();
                        if(!dates.TryGetValue(name,out long prior)||timestamp>prior)dates[name]=timestamp;
                    }
                    catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException){}
                }
            }
            catch(Exception ex) when(ex is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException){}
        }
        return dates;
    }
}
