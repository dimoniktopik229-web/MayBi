using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using Microsoft.Win32;

namespace MayBi;

// Steam app manifests (steamapps/appmanifest_*.acf) in KeyValues text.
internal sealed record SteamManifest(string AppId,string Name,long Flags,long BytesToDownload,long BytesDownloaded,long BytesToStage,long BytesStaged)
{
    // Steam EAppState bits: update running, started ("1026" while downloading), downloading, staging, committing, preallocating.
    private const long Running=256,Started=1024,Downloading=1048576,Staging=2097152,Committing=4194304,Preallocating=524288;
    internal const long Paused=512;
    private bool Installing=>(Flags&(Staging|Committing|Preallocating))!=0;
    internal bool IsPaused=>(Flags&Paused)!=0;
    internal bool Active=>IsPaused?Remaining:Installing||(Flags&(Running|Started|Downloading))!=0&&Remaining;
    internal bool Complete=>Flags==4&&!Remaining; // Fully installed, with no update required.
    private bool Remaining=>Downloads||BytesToStage>0&&BytesStaged<BytesToStage;
    internal bool Downloads=>BytesToDownload>0&&BytesDownloaded<BytesToDownload;
    internal bool Receiving=>Downloads&&!IsPaused&&((Flags&Downloading)!=0||!Installing&&(Flags&(Running|Started))!=0);
    private bool NetworkProgress=>Downloads||BytesToStage<=0;
    internal long Done=>NetworkProgress?BytesDownloaded:BytesStaged;
    internal long Total=>NetworkProgress?BytesToDownload:BytesToStage;
    internal double? Fraction=>Total>0?Math.Clamp((double)Done/Total,0,1):null;

    internal static SteamManifest? Parse(string text)
    {
        var values=SteamKeyValues.TopLevel(text,"AppState");
        if(!values.TryGetValue("appid",out var id)||id.Length==0)return null;
        long Number(string key)=>values.TryGetValue(key,out var v)&&long.TryParse(v,out long n)?n:0;
        return new(id,values.GetValueOrDefault("name")??("Steam "+id),Number("StateFlags"),Number("BytesToDownload"),Number("BytesDownloaded"),Number("BytesToStage"),Number("BytesStaged"));
    }
}

internal static class SteamKeyValues
{
    private static IEnumerable<string> Tokens(string text)
    {
        for(int i=0;i<text.Length;i++)
        {
            char c=text[i];
            if(c is '{' or '}'){yield return c.ToString();continue;}
            if(c=='/'&&i+1<text.Length&&text[i+1]=='/'){while(i<text.Length&&text[i]!='\n')i++;continue;}
            if(c!='"')continue;
            var value=new System.Text.StringBuilder();
            for(i++;i<text.Length&&text[i]!='"';i++){if(text[i]=='\\'&&i+1<text.Length){i++;value.Append(text[i] switch{'n'=>'\n','t'=>'\t',_=>text[i]});}else value.Append(text[i]);}
            yield return "\""+value;
        }
    }
    // The direct string values of a root block, e.g. AppState { "appid" "10" ... }.
    internal static Dictionary<string,string> TopLevel(string text,string root)
    {
        var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);int depth=0;string? key=null;bool inside=false;
        foreach(var token in Tokens(text))
        {
            if(token=="{"){if(depth==0&&string.Equals(key,root,StringComparison.OrdinalIgnoreCase))inside=true;depth++;key=null;continue;}
            if(token=="}"){depth--;if(depth==0&&inside)break;key=null;continue;}
            string value=token[1..];
            if(key==null){key=value;continue;}
            if(inside&&depth==1)result[key]=value;key=null;
        }
        return result;
    }
    // Every "path" in libraryfolders.vdf (nested library blocks).
    internal static string[] LibraryPaths(string text)
    {
        var paths=new List<string>();string? key=null;
        foreach(var token in Tokens(text))
        {
            if(token is "{" or "}"){key=null;continue;}
            string value=token[1..];
            if(key==null){key=value;continue;}
            if(string.Equals(key,"path",StringComparison.OrdinalIgnoreCase))paths.Add(value);key=null;
        }
        return paths.ToArray();
    }
}

// The manifest remains authoritative. The displayed floor absorbs jitter when a rewrite catches up.
internal sealed class SteamTransferProgress
{
    private long? downloaded;
    private long shown,extra;
    internal long Update(SteamManifest manifest,long? received,bool single)
    {
        if(!manifest.Downloads){downloaded=null;shown=extra=0;return manifest.Done;}
        if(!single||received==null||downloaded!=manifest.BytesDownloaded)extra=0;
        else extra+=Math.Min(received.Value,manifest.Total-extra);
        downloaded=manifest.BytesDownloaded;
        long cap=(long)(manifest.Total*.99m);
        long estimate=downloaded.Value+Math.Min(extra,Math.Max(0,cap-downloaded.Value));
        return shown=Math.Min(manifest.Total,Math.Max(shown,estimate));
    }
}

// Follows Steam's content log for pauses: "update canceled" or a "(Suspended)" state until the update runs again.
internal sealed class SteamSuspensions
{
    private static readonly System.Text.RegularExpressions.Regex Line=new(@"AppID (\d+) (?:(?<stop>update canceled :|state changed : .*\(Suspended\))|(?<run>update started|App update changed : Running Update(?!.*Stopping)))");
    private readonly HashSet<string> apps=new(StringComparer.Ordinal);
    private string? log;
    private long offset;
    internal bool Contains(string app)=>apps.Contains(app);
    internal void Read(string[] libraries)
    {
        // The log sits beside the main library: <Steam>\steamapps and <Steam>\logs.
        log??=libraries.Select(l=>Path.Combine(Path.GetDirectoryName(l)??l,"logs","content_log.txt")).FirstOrDefault(File.Exists);
        if(log==null)return;
        try
        {
            using var stream=new FileStream(log,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            if(stream.Length<offset){offset=0;apps.Clear();}
            if(stream.Length==offset)return;
            // The first look only needs the recent past; later ones only what was added.
            stream.Position=Math.Max(offset,stream.Length-(256<<10));
            var bytes=new byte[stream.Length-stream.Position];stream.ReadExactly(bytes);
            int end=Array.LastIndexOf(bytes,(byte)'\n')+1;
            offset=stream.Position-bytes.Length+end;
            Apply(System.Text.Encoding.UTF8.GetString(bytes,0,end));
        }
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){}
    }
    internal void Apply(string text)
    {
        foreach(var line in text.Split('\n'))
        {
            var match=Line.Match(line);if(!match.Success)continue;
            if(match.Groups["stop"].Success)apps.Add(match.Groups[1].Value);else apps.Remove(match.Groups[1].Value);
        }
    }
}

// Folder watchers wake the manifest scan. The receive counter is sampled only during downloads.
internal sealed class SteamDownloads : IDisposable
{
    // Without downloads nothing else looks for a library added later, or for Steam installed later.
    internal const int IdleLook=125_000;
    private readonly Action wake;
    private readonly object watchGate=new();
    private bool disposed;
    private readonly List<FileSystemWatcher> watchers=new();
    private readonly Dictionary<string,(DateTime Stamp,SteamManifest? Manifest)> cache=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.Ordinal);
    private readonly Dictionary<string,SteamTransferProgress> progress=new(StringComparer.Ordinal);
    private readonly HashSet<string> nearEnd=new(StringComparer.Ordinal);
    private Dictionary<string,long>? received;
    private string? receivingApp;
    private DateTimeOffset receivedAt;
    // A pause is shown only for a download seen running; old paused updates stay off the island.
    private readonly HashSet<string> running=new(StringComparer.Ordinal);
    private double? receiveRate;
    private string[] libraries=Array.Empty<string>();
    private ProgressOperation[] lastOperations=Array.Empty<ProgressOperation>();
    private readonly SteamSuspensions suspensions=new();
    private DateTimeOffset librariesRead;
    private volatile bool dirty=true;
    internal bool Active {get;private set;}
    internal SteamDownloads(Action wake){this.wake=wake;Refresh(DateTimeOffset.UtcNow);}

    internal static string? SteamRoot()
    {
        try{using var key=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");return key?.GetValue("SteamPath") is string path&&path.Length>0?Path.GetFullPath(path.Replace('/','\\')):null;}
        catch(Exception ex)when(ex is System.Security.SecurityException or IOException or UnauthorizedAccessException or ArgumentException){return null;}
    }
    private void Refresh(DateTimeOffset now)
    {
        librariesRead=now;
        var found=new List<string>();var root=SteamRoot();
        if(root!=null)
        {
            found.Add(Path.Combine(root,"steamapps"));
            try{var vdf=Path.Combine(root,"steamapps","libraryfolders.vdf");if(File.Exists(vdf))found.AddRange(SteamKeyValues.LibraryPaths(File.ReadAllText(vdf)).Select(p=>Path.Combine(p.Replace(@"\\",@"\"),"steamapps")));}
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){}
        }
        var next=found.Where(Directory.Exists).Select(p=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p))).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        lock(watchGate)
        {
            if(disposed||next.SequenceEqual(libraries,StringComparer.OrdinalIgnoreCase))return;
            libraries=next;foreach(var watcher in watchers)watcher.Dispose();watchers.Clear();
            foreach(var library in libraries)
            {
                try
                {
                    var watcher=new FileSystemWatcher(library,"appmanifest_*.acf"){NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size,IncludeSubdirectories=false};
                    watcher.Changed+=Touched;watcher.Created+=Touched;watcher.Renamed+=Touched;watcher.Deleted+=Touched;watcher.Error+=(_,_)=>Touched(this,null!);
                    watcher.EnableRaisingEvents=true;watchers.Add(watcher);
                }
                catch(Exception ex)when(ex is IOException or ArgumentException or UnauthorizedAccessException){}
            }
        }
        dirty=true;
    }
    private void Touched(object sender,FileSystemEventArgs e){dirty=true;wake();}
    internal ProgressOperation[] Poll(DateTimeOffset now,out HashSet<string> finished)
    {
        finished=new(StringComparer.Ordinal);
        if(now-librariesRead>TimeSpan.FromMinutes(2))Refresh(now);
        if(!dirty&&!Active)return lastOperations;
        dirty=false;suspensions.Read(libraries);var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var manifests=new List<SteamManifest>();
        foreach(var library in libraries)
        {
            IEnumerable<string> files;try{files=Directory.EnumerateFiles(library,"appmanifest_*.acf").Take(4000).ToArray();}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){continue;}
            foreach(var file in files)
            {
                seen.Add(file);
                try
                {
                    var stamp=File.GetLastWriteTimeUtc(file);
                    cache.TryGetValue(file,out var entry);
                    if(entry.Stamp!=stamp&&SteamManifest.Parse(File.ReadAllText(file)) is {} parsed)cache[file]=entry=(stamp,parsed);
                    // Pausing in Steam leaves the manifest as it was; only the content log says "Suspended".
                    var current=entry.Manifest is {} listed&&suspensions.Contains(listed.AppId)?listed with{Flags=listed.Flags|SteamManifest.Paused}:entry.Manifest;
                    if(current is {Active:true} manifest){if(!manifest.IsPaused)running.Add(manifest.AppId);if(running.Contains(manifest.AppId))manifests.Add(manifest);}
                    else if(current is {Complete:true} complete){finished.Add("steam:"+complete.AppId);running.Remove(complete.AppId);}
                }
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException)
                {if(cache.GetValueOrDefault(file).Manifest is {Active:true} last)manifests.Add(last);}
            }
        }
        foreach(var gone in cache.Keys.Where(k=>!seen.Contains(k)).ToArray())cache.Remove(gone);
        var downloading=manifests.Where(m=>m.Receiving).Take(2).ToArray();
        // Adapter totals cannot be attributed to individual games when several download at once.
        string? single=downloading.Length==1?downloading[0].AppId:null;
        if(single!=receivingApp){received=null;receiveRate=null;receivedAt=default;receivingApp=single;}
        long? delta=null;
        double? networkSpeed=single!=null?ReceiveRate(now,out delta):null;
        var result=new List<ProgressOperation>();
        foreach(var manifest in manifests)
        {
            double speed=0;
            if(manifest.Receiving)
            {
                if(!meters.TryGetValue(manifest.AppId,out var meter))meters[manifest.AppId]=meter=new(45);
                meter.Push(manifest.BytesDownloaded,now);speed=networkSpeed??meter.Current(now);
            }
            if(!progress.TryGetValue(manifest.AppId,out var counter))progress[manifest.AppId]=counter=new();
            long done=counter.Update(manifest,delta,manifest.Receiving&&manifest.AppId==single);
            double? fraction=manifest.Total>0?Math.Clamp((double)done/manifest.Total,0,1):null;
            result.Add(new("steam:"+manifest.AppId,ProgressSource.Steam,manifest.Name,fraction,done,manifest.Total,speed,
                ProgressText.Eta(manifest.Total,done,speed),manifest.Downloads?"Downloading":"Installing",Paused:manifest.IsPaused));
        }
        foreach(var id in meters.Keys.Where(id=>!manifests.Any(m=>m.AppId==id&&m.Receiving)).ToArray())meters.Remove(id);
        foreach(var id in progress.Keys.Where(id=>!manifests.Any(m=>m.AppId==id)).ToArray())progress.Remove(id);
        var activeIds=result.Select(o=>o.Id).ToHashSet(StringComparer.Ordinal);
        finished.UnionWith(nearEnd.Where(id=>!activeIds.Contains(id)));
        nearEnd.Clear();
        nearEnd.UnionWith(manifests.Where(m=>m.Fraction is >=ProgressActivities.FinishFraction).Select(m=>"steam:"+m.AppId));
        // Keep looking while paused by the log: resuming rewrites the log before any manifest.
        Active=manifests.Any(m=>!m.IsPaused||suspensions.Contains(m.AppId));return lastOperations=result.ToArray();
    }
    private double? ReceiveRate(DateTimeOffset now,out long? delta)
    {
        delta=0;
        double elapsed=(now-receivedAt).TotalSeconds;if(elapsed<.25)return receiveRate;
        Dictionary<string,long>? next=null;
        try{next=MayFinderAdapters.Capture(hardwareOnly:true).Interfaces.ToDictionary(a=>a.Id,a=>a.Received,StringComparer.Ordinal);}
        catch(NetworkInformationException){}
        var previous=received;received=next;receivedAt=now;
        delta=next is {Count:>0}&&previous!=null&&next.Count==previous.Count&&next.All(p=>previous.TryGetValue(p.Key,out long bytes)&&p.Value>=bytes)
            ?next.Sum(p=>p.Value-previous[p.Key]):null;
        return receiveRate=delta/elapsed;
    }
    public void Dispose(){lock(watchGate){disposed=true;foreach(var watcher in watchers)watcher.Dispose();watchers.Clear();}}
}
