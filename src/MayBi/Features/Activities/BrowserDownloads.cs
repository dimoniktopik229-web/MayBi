using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

// Browsers write unfinished downloads under a temporary name in the downloads folder:
// Chrome / Edge / Brave ".crdownload", Firefox ".part", Opera ".opdownload".
// The final size is not on disk, so progress is indeterminate and only the received bytes and speed are shown.
internal sealed class BrowserDownloads : IDisposable
{
    internal static readonly string[] Patterns={"*.crdownload","*.part","*.opdownload","*.partial"};
    private readonly string folder;
    private readonly Action wake;
    private readonly FileSystemWatcher? watcher;
    private readonly Dictionary<string,SpeedMeter> meters=new(StringComparer.OrdinalIgnoreCase);
    private volatile bool dirty=true;
    internal bool Active {get;private set;}
    internal BrowserDownloads(string folder,Action wake)
    {
        this.folder=folder;this.wake=wake;
        try
        {
            watcher=new FileSystemWatcher(folder){IncludeSubdirectories=false,NotifyFilter=NotifyFilters.FileName|NotifyFilters.Size|NotifyFilters.LastWrite,InternalBufferSize=8192};
            foreach(var pattern in Patterns)watcher.Filters.Add(pattern);
            watcher.Created+=Touched;watcher.Renamed+=Touched;watcher.Deleted+=Touched;watcher.Error+=(_,_)=>{dirty=true;wake();};
            watcher.EnableRaisingEvents=true;
        }
        catch(Exception ex)when(ex is IOException or ArgumentException or UnauthorizedAccessException){watcher?.Dispose();watcher=null;}
    }
    private void Touched(object sender,FileSystemEventArgs e){dirty=true;wake();}
    // MayBi's own URL download already reports exact progress; temporary Office/lock files are not transfers.
    internal static bool Candidate(string name)=>!name.StartsWith(".maybi-download-",StringComparison.OrdinalIgnoreCase)&&!name.StartsWith("~$",StringComparison.Ordinal)&&Patterns.Any(p=>name.EndsWith(p[1..],StringComparison.OrdinalIgnoreCase));
    internal static string DisplayName(string name)
    {
        string stem=Path.GetFileNameWithoutExtension(name);
        // Chrome uses "Unconfirmed 123456.crdownload" until the name is known.
        if(stem.StartsWith("Unconfirmed ",StringComparison.OrdinalIgnoreCase)||stem.StartsWith("Не подтверждено",StringComparison.OrdinalIgnoreCase))return Localization.Text("Browser download");
        return stem.Length>0?stem:name;
    }
    internal ProgressOperation[] Poll(DateTimeOffset now)
    {
        if(!dirty&&!Active)return Array.Empty<ProgressOperation>();
        dirty=false;var result=new List<ProgressOperation>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var pattern in Patterns)
        {
            FileInfo[] files;try{files=new DirectoryInfo(folder).EnumerateFiles(pattern).Take(64).ToArray();}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){continue;}
            foreach(var file in files)
            {
                if(!Candidate(file.Name)||!seen.Add(file.FullName))continue;
                try{file.Refresh();}catch(IOException){continue;}
                if(!file.Exists)continue;
                // A leftover from a failed or cancelled download is not a transfer.
                bool fresh=now.UtcDateTime-file.LastWriteTimeUtc<TimeSpan.FromMinutes(2);
                if(!meters.TryGetValue(file.FullName,out var meter)){if(!fresh)continue;meters[file.FullName]=meter=new();}
                meter.Push(file.Length,now);double speed=meter.Current(now);
                bool stalled=!fresh;if(stalled&&now.UtcDateTime-file.LastWriteTimeUtc>TimeSpan.FromMinutes(10))continue;
                result.Add(new("browser:"+file.FullName,ProgressSource.Browser,DisplayName(file.Name),null,file.Length,null,stalled?0:speed,null,"Downloading",null,file.FullName,stalled,NotifyWhenDone:false));
            }
        }
        foreach(var gone in meters.Keys.Where(k=>!seen.Contains(k)).ToArray())meters.Remove(gone);
        Active=result.Count>0;return result.ToArray();
    }
    public void Dispose()=>watcher?.Dispose();
}
