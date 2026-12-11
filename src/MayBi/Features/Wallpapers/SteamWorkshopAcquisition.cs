using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MayBi;

internal static class SteamWorkshopAcquisition
{
    internal static Uri SearchUri(string query)=>new("https://steamcommunity.com/workshop/browse/?appid=431960&section=readytouseitems&browsesort=textsearch&searchtext="+Uri.EscapeDataString(query.Trim()));
    internal static Uri ItemWebUri(string input)
    {
        string id=WallpaperLibraryService.WorkshopId(input)??throw new ArgumentException("Invalid Workshop item ID.",nameof(input));
        return new("https://steamcommunity.com/sharedfiles/filedetails/?id="+id);
    }

    internal static async Task<WallpaperEntry?> WaitForDownload(string id,IEnumerable<string> roots,CancellationToken cancellation,TimeSpan? timeout=null,TimeSpan? interval=null)
    {
        if(WallpaperLibraryService.WorkshopId(id)!=id)throw new ArgumentException("Invalid Workshop item ID.",nameof(id));
        var libraries=await Task.Run(()=>WallpaperLibraryService.SteamLibraries(roots,cancellation),cancellation);
        DateTime deadline=DateTime.UtcNow+(timeout??TimeSpan.FromMinutes(10));
        string? previous=null;
        while(DateTime.UtcNow<deadline)
        {
            cancellation.ThrowIfCancellationRequested();
            var ready=await Task.Run(()=>FindReady(libraries,id,cancellation),cancellation);
            cancellation.ThrowIfCancellationRequested();
            if(ready is {} found && previous==found.Signature)return found.Entry;
            previous=ready?.Signature;
            await Task.Delay(interval??TimeSpan.FromSeconds(3),cancellation);
        }
        cancellation.ThrowIfCancellationRequested();
        return null;
    }

    internal sealed record Installation(string Root,string Metadata,long MetadataStamp,IReadOnlySet<string> Installed);

    // One bounded metadata read per Steam library and discovery pass.
    internal static Installation? ReadInstallation(string root)
    {
        try
        {
            if(!SafeDirectory(root,"steamapps","workshop"))return null;
            string metadata=Path.Combine(root,"steamapps","workshop","appworkshop_431960.acf");
            var info=new FileInfo(metadata);
            if(!info.Exists||info.Length>2*1024*1024||(info.Attributes&FileAttributes.ReparsePoint)!=0)return null;
            long stamp=info.LastWriteTimeUtc.Ticks;
            string acf=File.ReadAllText(metadata);
            var installed=Regex.Match(acf,"\"WorkshopItemsInstalled\"\\s*\\{(?<items>(?:[^{}]|\\{[^{}]*\\})*)\\}",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1));
            if(!installed.Success)return null;
            var ids=Regex.Matches(installed.Groups["items"].Value,"\"(?<id>[0-9]{1,20})\"\\s*\\{[^{}]*\"manifest\"\\s*\"[0-9]+\"",RegexOptions.CultureInvariant,TimeSpan.FromSeconds(1))
                .Select(m=>m.Groups["id"].Value).ToHashSet(StringComparer.Ordinal);
            if(new FileInfo(metadata).LastWriteTimeUtc.Ticks!=stamp)return null;
            return new(root,metadata,stamp,ids);
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or RegexMatchTimeoutException){return null;}
    }

    private static bool SafeDirectory(string root,params string[] segments)
    {
        if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return false;
        foreach(string segment in segments)
        {
            root=Path.Combine(root,segment);
            if(!Directory.Exists(root)||(File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)return false;
        }
        return true;
    }

    // Steam owns downloads. Observe only completed installation metadata and stable local files.
    internal static (WallpaperEntry Entry,string Signature)? FindReady(IEnumerable<string> libraries,string id,CancellationToken cancellation,bool includeSignature=true)
    {
        cancellation.ThrowIfCancellationRequested();
        if(WallpaperLibraryService.WorkshopId(id)!=id)return null;
        foreach(string root in libraries)
        {
            cancellation.ThrowIfCancellationRequested();
            if(ReadInstallation(root) is {} installation && FindReady(installation,id,cancellation,includeSignature) is {} ready)return ready;
        }
        cancellation.ThrowIfCancellationRequested();
        return null;
    }

    internal static (WallpaperEntry Entry,string Signature)? FindReady(Installation installation,string id,CancellationToken cancellation,bool includeSignature=false)
    {
        cancellation.ThrowIfCancellationRequested();
        if(!installation.Installed.Contains(id)||WallpaperLibraryService.WorkshopId(id)!=id)return null;
        string workshop=Path.Combine(installation.Root,"steamapps","workshop");
        string folder=Path.Combine(workshop,"content","431960",id);
        bool Staging()=>Directory.Exists(Path.Combine(workshop,"downloads","431960",id))||Directory.Exists(Path.Combine(workshop,"temp","431960",id));
        try
        {
            if(Staging()||!SafeDirectory(installation.Root,"steamapps","workshop","content","431960",id))return null;
            var pending=new Stack<string>();pending.Push(folder);var stamps=includeSignature?new List<string>():null;int examined=0;
            while(pending.Count>0)
            {
                cancellation.ThrowIfCancellationRequested();
                string directory=pending.Pop();
                if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0)return null;
                foreach(string entry in Directory.EnumerateFileSystemEntries(directory))
                {
                    cancellation.ThrowIfCancellationRequested();if(++examined>10000)return null;
                    var attributes=File.GetAttributes(entry);
                    if((attributes&FileAttributes.ReparsePoint)!=0)return null;
                    if((attributes&FileAttributes.Directory)!=0)pending.Push(entry);
                    else if(stamps!=null){var info=new FileInfo(entry);stamps.Add(entry+":"+info.Length+":"+info.LastWriteTimeUtc.Ticks);}
                }
            }
            string project=WallpaperLibraryService.ContainedFile(folder,"project.json");
            var item=project.Length>0?WallpaperLibraryService.ReadProject(project,requireComplete:true,cancellation:cancellation):null;
            // A metadata replacement or new staging directory invalidates the snapshot.
            cancellation.ThrowIfCancellationRequested();
            if(item!=null&&!Staging()&&new FileInfo(installation.Metadata).LastWriteTimeUtc.Ticks==installation.MetadataStamp)
                return (item,stamps==null?"":installation.Metadata+":"+installation.MetadataStamp+":"+string.Join("|",stamps.OrderBy(x=>x,StringComparer.Ordinal)));
        }
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException or InvalidOperationException or ArgumentException){}
        cancellation.ThrowIfCancellationRequested();
        return null;
    }
}
