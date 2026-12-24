using System;
using System.IO;
using System.Linq;
using System.Text;

namespace MayBi;

// Bytes the local history takes, by kind.
internal readonly record struct HistorySize(long Notifications,long Clipboard,long Activity,long Downloads)
{
    internal long Total=>Notifications+Clipboard+Activity+Downloads;
    internal static HistorySize Measure(string directory,ProductivityService productivity)
    {
        long Size(string name){try{var file=new FileInfo(Path.Combine(directory,name));return file.Exists?file.Length:0;}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){return 0;}}
        long images;try{var folder=new DirectoryInfo(Path.Combine(directory,"clipboard-images"));images=folder.Exists?folder.EnumerateFiles("*.png").Sum(file=>file.Length):0;}
        catch(Exception ex)when(ex is IOException or UnauthorizedAccessException){images=0;}
        return new(Size("notification-history.local.json"),images+productivity.Clips.Sum(clip=>(long)Encoding.UTF8.GetByteCount(clip.Text??"")),
            Size("activity-history.local.json")+Size("foreground-usage.local.json"),Size("recent-downloads.local.json"));
    }
}

internal sealed partial class MayBiTools
{
    internal RecentDownloads RecentDownloads {get;private set;}=null!;
    internal HistorySize MeasureHistory()=>HistorySize.Measure(App.Store.DirectoryPath,App.Productivity);
    internal void AddDownload(string source,string name,long bytes,string path)
    {
        if(IsDisposed)return;
        if(!App.Dispatcher.CheckAccess()){App.Dispatcher.BeginInvoke(()=>AddDownload(source,name,bytes,path));return;}
        RecentDownloads?.Add(source,name,bytes,path,DateTimeOffset.UtcNow);
    }
    internal void AddDownload(string source,string path)
    {
        long bytes=0;try{bytes=new FileInfo(path).Length;}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
        AddDownload(source,Path.GetFileName(path),bytes,path);
    }
    internal void ShowDownload(RecentDownload item){if(item.Path.Length>0)OrganizationOpen(item.Path,true);}
    // Everything MayBi remembers by itself. Downloaded files, notes and pinned clipboard items stay.
    internal void ClearAllHistory()
    {
        App.Notifications.ClearHistory();App.Productivity.ClearUnpinnedClips();
        localJournal.Clear();foregroundUsage.Clear();RecentDownloads.Clear();RaiseChanged();
    }
}
