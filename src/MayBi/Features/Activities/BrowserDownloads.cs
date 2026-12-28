using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

// The partial file drives liveness and byte counts. Chromium History or Firefox downloads.json can supply a total and an outcome.
internal sealed class BrowserDownloads : IDisposable
{
    internal static readonly string[] Patterns={"*.crdownload","*.part","*.opdownload","*.partial"};
    private readonly string folder;
    private readonly Action wake;
    private readonly Func<IEnumerable<string>> histories,firefoxStores;
    private readonly Action<string>? arrived;
    private readonly FileSystemWatcher? watcher;
    private readonly ConcurrentQueue<RenamedEventArgs> renames=new();
    private readonly Dictionary<string,Transfer> transfers=new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,Stamp> stopped=new(StringComparer.OrdinalIgnoreCase);
    private ProgressOperation[] lastOperations=Array.Empty<ProgressOperation>();
    private DateTimeOffset historyAt;
    private readonly Dictionary<string,(string Mark,Dictionary<string,ChromiumDownloadHistory.Download> Rows)> historyRead=new(StringComparer.OrdinalIgnoreCase);
    private volatile bool dirty=true,active,disposed;
    internal bool Active=>active;
    // How many times a History file was copied and queried.
    internal int HistoryCopies {get;private set;}

    private sealed record Stamp(long Length,DateTime Written,DateTime Created);
    private sealed class Transfer(string id)
    {
        internal readonly string Id=id;
        internal readonly SpeedMeter Meter=new();
        internal string? Target;
        internal Stamp? Baseline;
        internal ChromiumDownloadHistory.Download? History;
        internal ProgressOperation? Last;
        internal long Length=-1;
        internal DateTime LastGrowth;
        internal void SetTarget(string target)
        {
            if(string.Equals(target,Target,StringComparison.OrdinalIgnoreCase))return;
            Target=target;Baseline=FileStamp(target);
        }
    }

    internal BrowserDownloads(string folder,Action wake,Func<IEnumerable<string>>? histories=null,Func<IEnumerable<string>>? firefoxStores=null,Action<string>? arrived=null)
    {
        this.arrived=arrived;
        this.folder=folder;this.wake=wake;this.histories=histories??ChromiumDownloadHistory.ProfileHistories;this.firefoxStores=firefoxStores??FirefoxDownloadStore.ProfileStores;
        try
        {
            watcher=new FileSystemWatcher(folder){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite,InternalBufferSize=8192};
            foreach(var pattern in Patterns)watcher.Filters.Add(pattern);
            watcher.Created+=Touched;watcher.Renamed+=Renamed;watcher.Deleted+=Touched;
            watcher.Changed+=(sender,e)=>{if(!Active)Touched(sender,e);};
            watcher.Error+=(_,_)=>{dirty=true;wake();};
            watcher.EnableRaisingEvents=true;
        }
        catch(Exception ex)when(ex is IOException or ArgumentException or UnauthorizedAccessException){watcher?.Dispose();watcher=null;}
    }
    private void Touched(object sender,FileSystemEventArgs e){dirty=true;wake();}
    private void Renamed(object sender,RenamedEventArgs e){renames.Enqueue(e);Touched(sender,e);}
    // MayBi's own URL download already reports exact progress; temporary Office/lock files are not transfers.
    internal static bool Candidate(string name)=>!name.StartsWith(".maybi-download-",StringComparison.OrdinalIgnoreCase)&&!name.StartsWith("~$",StringComparison.Ordinal)&&Patterns.Any(p=>name.EndsWith(p[1..],StringComparison.OrdinalIgnoreCase));
    internal static string DisplayName(string name)
    {
        string stem=Path.GetFileNameWithoutExtension(name);
        // Chrome uses "Unconfirmed 123456.crdownload" until the name is known.
        if(stem.StartsWith("Unconfirmed ",StringComparison.OrdinalIgnoreCase)||stem.StartsWith("Не подтверждено",StringComparison.OrdinalIgnoreCase))return Localization.Text("Browser download");
        return stem.Length>0?stem:name;
    }
    private static Stamp? FileStamp(string path)
    {
        try{var file=new FileInfo(path);return file.Exists?new(file.Length,file.LastWriteTimeUtc,file.CreationTimeUtc):null;}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return null;}
    }
    internal ProgressOperation[] Poll(DateTimeOffset now,Action<ProgressOperation[]>? firstSample=null)
    {
        if(!dirty&&!Active&&transfers.Count==0)return lastOperations;
        dirty=false;
        var files=new Dictionary<string,Stamp>(StringComparer.OrdinalIgnoreCase);
        foreach(var pattern in Patterns)
        {
            try
            {
                foreach(string path in Directory.EnumerateFiles(folder,pattern).Take(64))
                    if(Candidate(Path.GetFileName(path))&&FileStamp(path) is {} stamp)files.TryAdd(path,stamp);
            }
            catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){return lastOperations;}
        }
        var finals=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        while(renames.TryDequeue(out var renamed))
        {
            if(!transfers.TryGetValue(renamed.OldFullPath,out var transfer))
            {
                // A small file can start and finish between two polls.
                if(Candidate(renamed.OldName??"")&&!Candidate(renamed.Name??"")&&DownloadsLocation.FinalName(renamed.FullPath)&&File.Exists(renamed.FullPath))Arrived(renamed.FullPath);
                continue;
            }
            if(Candidate(renamed.Name??""))
            {
                if(renamed.FullPath.Equals(renamed.OldFullPath,StringComparison.OrdinalIgnoreCase)||!transfers.TryAdd(renamed.FullPath,transfer))continue;
                transfers.Remove(renamed.OldFullPath);
                transfer.SetTarget(Path.ChangeExtension(renamed.FullPath,null));
            }
            else if(DownloadsLocation.FinalName(renamed.FullPath))finals[renamed.OldFullPath]=renamed.FullPath;
        }
        var ended=new List<ProgressOperation>();
        foreach(string path in transfers.Keys.Where(p=>!files.ContainsKey(p)).ToArray())
        {
            var transfer=transfers[path];transfers.Remove(path);
            var final=transfer.Target==null?null:FileStamp(transfer.Target);
            bool finished=finals.TryGetValue(path,out var renamedTo)&&File.Exists(renamedTo)||
                final is {Length:>0}&&final!=transfer.Baseline;
            if(finished)Arrived(renamedTo!=null&&File.Exists(renamedTo)?renamedTo:transfer.Target!);
            if(!finished&&transfer.Last is {} last)ended.Add(last with{State=ProgressOperationState.Cancelled});
        }
        foreach(string path in stopped.Keys.Where(p=>!files.ContainsKey(p)).ToArray())stopped.Remove(path);
        var samples=new List<(string Path,Stamp Stamp,Transfer Transfer,bool Stalled)>();
        foreach(var (path,stamp) in files)
        {
            if(stopped.TryGetValue(path,out var previous))
            {
                if(previous.Created==stamp.Created&&stamp.Length<=previous.Length)continue;
                stopped.Remove(path);
            }
            var age=now.UtcDateTime-stamp.Written;
            if(!transfers.TryGetValue(path,out var transfer))
            {
                if(age>=TimeSpan.FromMinutes(2))continue;
                transfers[path]=transfer=new("browser:"+path);transfer.SetTarget(Path.ChangeExtension(path,null));
            }
            if(transfer.Length!=stamp.Length){transfer.Length=stamp.Length;transfer.LastGrowth=now.UtcDateTime;}
            if(transfer.LastGrowth>stamp.Written)age=now.UtcDateTime-transfer.LastGrowth;
            if(age>=TimeSpan.FromMinutes(10)){transfers.Remove(path);continue;}
            samples.Add((path,stamp,transfer,age>=TimeSpan.FromMinutes(2)));
        }
        active=samples.Any(s=>!s.Stalled);
        if(now-historyAt>=TimeSpan.FromSeconds(1))
        {
            string[] paths=samples.Where(s=>!s.Stalled&&(IsChromium(s.Path)||IsFirefox(s.Path))).Select(s=>s.Path).ToArray();
            if(paths.Length>0)
            {
                historyAt=now;
                // Publish new partials before a large or busy History file can delay their first paint.
                if(firstSample!=null&&samples.Any(s=>s.Transfer.Last==null))
                {
                    firstSample(samples.Select(s=>Sample(s.Path,s.Stamp,s.Transfer,s.Stalled,now)).Concat(ended).ToArray());
                    ended.Clear();
                }
                ReadHistory(paths);
            }
        }
        var visible=new List<ProgressOperation>();
        foreach(var (path,stamp,transfer,stalled) in samples)
        {
            var operation=Sample(path,stamp,transfer,stalled,now);
            if(operation.Terminal){ended.Add(operation);transfers.Remove(path);stopped[path]=stamp;}
            else visible.Add(operation);
        }
        active=visible.Any(o=>!o.Paused);lastOperations=visible.ToArray();
        return ended.Count==0?lastOperations:visible.Concat(ended).ToArray();
    }

    private void Arrived(string path){try{arrived?.Invoke(path);}catch{/* The list of downloads never stops progress. */}}
    private void ReadHistory(string[] paths)
    {
        var matches=new Dictionary<string,ChromiumDownloadHistory.Download>(StringComparer.OrdinalIgnoreCase);
        string[] firefox=paths.Where(IsFirefox).ToArray();
        if(firefox.Length>0)
            foreach(string store in firefoxStores())
                foreach(var (path,row) in FirefoxDownloadStore.Read(store,firefox))matches[path]=row;
        foreach(string history in paths.Any(IsChromium)?histories():Array.Empty<string>())
        {
            if(disposed)return;
            string[] present=paths.Where(p=>IsChromium(p)&&File.Exists(p)).ToArray();if(present.Length==0)break;
            // A History file can be hundreds of megabytes: copy it only when it or the wanted paths changed.
            string mark=ChromiumDownloadHistory.Mark(history)+"|"+string.Join("|",present);
            if(!historyRead.TryGetValue(history,out var known)||known.Mark!=mark)
            {
                HistoryCopies++;
                var rows=ChromiumDownloadHistory.TryRead(history,present);
                known=(mark,rows??new());
                // A failed read is tried again at the next poll.
                if(rows!=null)historyRead[history]=known;else historyRead.Remove(history);
            }
            foreach(var (path,row) in known.Rows)
                if(!matches.TryGetValue(path,out var old)||!path.Equals(old.CurrentPath,StringComparison.OrdinalIgnoreCase)&&path.Equals(row.CurrentPath,StringComparison.OrdinalIgnoreCase))
                    matches[path]=row;
        }
        foreach(var (path,row) in matches)
        {
            var transfer=transfers[path];transfer.History=row;
            if(Path.IsPathFullyQualified(row.TargetPath))transfer.SetTarget(row.TargetPath);
        }
    }
    private static bool IsChromium(string path)=>path.EndsWith(".crdownload",StringComparison.OrdinalIgnoreCase);
    private static bool IsFirefox(string path)=>path.EndsWith(".part",StringComparison.OrdinalIgnoreCase);
    private static ProgressOperation Sample(string path,Stamp stamp,Transfer transfer,bool stalled,DateTimeOffset now)
    {
        var history=transfer.History;
        long? total=history?.Total is >0?history.Total:null;
        long done=Math.Max(stamp.Length,history?.Received??0);
        if(total is long limit)done=Math.Min(done,limit);
        transfer.Meter.Push(stamp.Length,now);
        double speed=stalled?0:transfer.Meter.Current(now);
        var state=history?.Status??ProgressOperationState.Running;
        if(state==ProgressOperationState.Running&&stalled)state=ProgressOperationState.Paused;
        // Firefox's partial file carries a random infix; its store knows the real name.
        string name=IsFirefox(path)&&history?.TargetPath is {Length:>0} final?Path.GetFileName(final):DisplayName(Path.GetFileName(path));
        return transfer.Last=new(transfer.Id,ProgressSource.Browser,name,
            total is long size?(double)done/size:null,done,total,speed,ProgressText.Eta(total,done,speed),"Downloading",Path:path,NotifyWhenDone:false,State:state);
    }
    public void Dispose(){disposed=true;watcher?.Dispose();}
}
