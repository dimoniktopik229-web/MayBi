using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MayBi;

public sealed class RecentDownload
{
    public string Name {get;set;}="";
    // "Browser", "Steam", "Phone" or "MayBi".
    public string Source {get;set;}="";
    public long Bytes {get;set;}
    public DateTimeOffset At {get;set;}
    // Empty when there is no single file to show, as with a Steam game.
    public string Path {get;set;}="";
}

// The last finished downloads with where they came from. Kept only on this PC; removing an entry never touches the file itself.
internal sealed class RecentDownloads
{
    internal const int Limit=50;
    internal static readonly string[] Sources=["Browser","Steam","Phone","MayBi"];
    private readonly List<RecentDownload> items=new();
    private readonly string file;
    private bool blocked;
    internal event Action? Changed;
    internal IReadOnlyList<RecentDownload> Items=>items;
    internal string Error {get;private set;}="";
    internal RecentDownloads(Store store)
    {
        file=Path.Combine(store.DirectoryPath,"recent-downloads.local.json");
        try
        {
            if(File.Exists(file))items.AddRange((LocalHistoryStorage.Read<RecentDownload[]>(file,2*1024*1024)??[]).Where(Valid).OrderByDescending(item=>item.At).Take(Limit));
        }
        catch{blocked=true;Error="Could not read the list of downloads. Clear history to reset this file.";}
    }
    private static bool Valid(RecentDownload? item)=>item!=null&&!string.IsNullOrWhiteSpace(item.Name)&&item.Name.Length<=260&&item.Path!=null&&item.Path.Length<=2048&&item.Bytes>=0&&Sources.Contains(item.Source);
    internal void Add(string source,string name,long bytes,string path,DateTimeOffset now)
    {
        var item=new RecentDownload{Source=source,Name=name.Length>260?name[..260]:name,Bytes=Math.Max(0,bytes),Path=path,At=now};
        if(!Valid(item))return;
        if(path.Length>0)items.RemoveAll(old=>string.Equals(old.Path,path,StringComparison.OrdinalIgnoreCase));
        items.Insert(0,item);if(items.Count>Limit)items.RemoveRange(Limit,items.Count-Limit);
        Save();
    }
    internal void Remove(RecentDownload item){if(items.Remove(item))Save();}
    internal void Clear(){if(items.Count==0&&!blocked)return;items.Clear();blocked=false;Save();}
    private void Save()
    {
        if(!blocked)try{LocalHistoryStorage.Write(file,items);Error="";}catch{Error="Could not save the list of downloads.";}
        Changed?.Invoke();
    }
}
