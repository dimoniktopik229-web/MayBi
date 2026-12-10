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
    private const long Running=256,Paused=512,Started=1024,Downloading=1048576,Staging=2097152,Committing=4194304,Preallocating=524288;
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

// Folder watchers wake the manifest scan. The receive counter is sampled only during downloads.
internal sealed class SteamDownloads : IDisposable
{
    private readonly Action wake;
    private readonly List<FileSystemWatcher> watchers=new();
    private readonly Dictionary<string,(DateTime Stamp,SteamManifest? Manifest)> cache=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.Ordinal);
    private Dictionary<string,long>? received;
    private DateTimeOffset receivedAt;
    // A pause is shown only for a download seen running; old paused updates stay off the island.
    private readonly HashSet<string> running=new(StringComparer.Ordinal);
    private double? receiveRate;
    private string[] libraries=Array.Empty<string>();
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
        if(next.SequenceEqual(libraries,StringComparer.OrdinalIgnoreCase))return;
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
        dirty=true;
    }
    private void Touched(object sender,FileSystemEventArgs e){dirty=true;wake();}
    internal ProgressOperation[] Poll(DateTimeOffset now,out HashSet<string> finished)
    {
        finished=new(StringComparer.Ordinal);
        if(now-librariesRead>TimeSpan.FromMinutes(2))Refresh(now);
        if(!dirty&&!Active)return Array.Empty<ProgressOperation>();
        dirty=false;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var manifests=new List<SteamManifest>();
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
                    if(entry.Manifest is {Active:true} manifest){if(!manifest.IsPaused)running.Add(manifest.AppId);if(running.Contains(manifest.AppId))manifests.Add(manifest);}
                    else if(entry.Manifest is {Complete:true} complete){finished.Add("steam:"+complete.AppId);running.Remove(complete.AppId);}
                }
                catch(Exception ex)when(ex is IOException or UnauthorizedAccessException)
                {if(cache.GetValueOrDefault(file).Manifest is {Active:true} last)manifests.Add(last);}
            }
        }
        foreach(var gone in cache.Keys.Where(k=>!seen.Contains(k)).ToArray())cache.Remove(gone);
        int downloading=manifests.Count(m=>m.Receiving);
        // Adapter totals cannot be attributed to individual games when several download at once.
        double? networkSpeed=downloading==1?ReceiveRate(now):null;
        if(downloading!=1){received=null;receiveRate=null;}
        var result=new List<ProgressOperation>();
        foreach(var manifest in manifests)
        {
            double speed=0;
            if(manifest.Receiving)
            {
                if(!meters.TryGetValue(manifest.AppId,out var meter))meters[manifest.AppId]=meter=new(45);
                meter.Push(manifest.BytesDownloaded,now);speed=networkSpeed??meter.Current(now);
            }
            result.Add(new("steam:"+manifest.AppId,ProgressSource.Steam,manifest.Name,manifest.Fraction,manifest.Done,manifest.Total,speed,
                ProgressText.Eta(manifest.Total,manifest.Done,speed),manifest.Downloads?"Downloading":"Installing",Paused:manifest.IsPaused));
        }
        foreach(var id in meters.Keys.Where(id=>!manifests.Any(m=>m.AppId==id&&m.Receiving)).ToArray())meters.Remove(id);
        Active=result.Count>0;return result.ToArray();
    }
    private double? ReceiveRate(DateTimeOffset now)
    {
        double elapsed=(now-receivedAt).TotalSeconds;if(elapsed<.25)return receiveRate;
        Dictionary<string,long>? next=null;
        try{next=MayFinderAdapters.Capture(hardwareOnly:true).Interfaces.ToDictionary(a=>a.Id,a=>a.Received,StringComparer.Ordinal);}
        catch(NetworkInformationException){}
        var previous=received;received=next;receivedAt=now;
        receiveRate=next is {Count:>0}&&previous!=null&&next.Count==previous.Count&&next.All(p=>previous.TryGetValue(p.Key,out long bytes)&&p.Value>=bytes)
            ?next.Sum(p=>(double)(p.Value-previous[p.Key]))/elapsed:null;
        return receiveRate;
    }
    public void Dispose(){foreach(var watcher in watchers)watcher.Dispose();watchers.Clear();}
}
