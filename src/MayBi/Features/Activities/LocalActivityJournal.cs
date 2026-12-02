using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

public sealed class LocalActivityEntry
{
    public string Kind {get;set;}="";
    public DateTimeOffset At {get;set;}
}
public sealed class LocalActivityDocument
{
    public List<LocalActivityEntry> Items {get;set;}=new();
}

// Deliberately accepts only event IDs, never document titles, paths or clipboard/OCR text.
internal sealed class LocalActivityJournal(Store store)
{
    internal const int Limit=300;
    private readonly List<LocalActivityEntry> items=new();
    private bool loaded,enabled,writeBlocked;
    private int days=7;
    private readonly string file=Path.Combine(store.DirectoryPath,"activity-history.local.json");
    internal string Error {get;private set;}="";
    internal IReadOnlyList<LocalActivityEntry> Items=>items;
    internal static string? Caption(string kind)=>kind switch
    {
        "recording-saved"=>"Recording saved","phone-received"=>"File received from phone",
        "phone-sent"=>"File sent to phone","snapshot-pinned"=>"Screen snapshot pinned",
        "profile-applied"=>"MayBi profile applied","audio-profile-applied"=>"Audio profile applied",
        "rule-applied"=>"Local rule applied","video-mode-changed"=>"Cinema mode changed",
        "workspace-restored"=>"Workspace restored","timer-finished"=>"Timer finished",
        "focus-finished"=>"Focus session complete","event-finished"=>"Event countdown finished",
        "download-arrived"=>"Download arrived",_=>null
    };
    internal void Configure(bool collect,int retention,DateTimeOffset now)
    {
        bool first=!loaded;enabled=collect;days=Math.Clamp(retention,1,30);
        if(!loaded)
        {
            loaded=true;
            try
            {
                var info=new FileInfo(file);
                if(info.Exists)items.AddRange((LocalHistoryStorage.Read<LocalActivityDocument>(file,128*1024)?.Items??new()).Where(e=>e!=null&&Caption(e.Kind)!=null));
            }
            catch{writeBlocked=true;Error="Could not read local activity history. Clear history to reset this file.";}
        }
        int count=items.Count;Prune(now);
        // Opening the history page or changing an unrelated setting shouldn't rewrite the journal.
        if((collect||File.Exists(file))&&(first||count!=items.Count||Error.Length>0||(collect&&!File.Exists(file))))Save();
    }
    private void Prune(DateTimeOffset now)
    {
        var keep=items.Where(e=>Caption(e.Kind)!=null&&e.At>=now.AddDays(-days)&&e.At<=now.AddMinutes(1)).OrderByDescending(e=>e.At).Take(Limit).ToArray();
        items.Clear();items.AddRange(keep);
    }
    internal void Record(string kind,DateTimeOffset now)
    {
        if(!enabled||Caption(kind)==null)return;
        items.Insert(0,new(){Kind=kind,At=now});Prune(now);Save();
    }
    internal void Clear(){items.Clear();loaded=true;writeBlocked=false;Save();}
    private void Save()
    {
        if(writeBlocked)return;
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(output,new LocalActivityDocument{Items=items.ToList()});output.Flush(true);}
            File.Move(temp,file,true);Error="";
        }
        catch{Error="Could not save local history.";try{File.Delete(temp);}catch{}}
    }
}

internal static class LocalHistoryStorage
{
    internal static T? Read<T>(string path,int limit)
    {
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
        using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length>limit)throw new IOException();
        byte[] bytes=new byte[(int)input.Length];input.ReadExactly(bytes);return JsonSerializer.Deserialize<T>(bytes);
    }
}

internal sealed record DownloadArrivalEntry(string Path,DateTimeOffset At);
internal sealed class DownloadArrivalHistory
{
    private readonly List<DownloadArrivalEntry> items=new();
    internal IReadOnlyList<DownloadArrivalEntry> Items=>items;
    internal void Add(IEnumerable<string> paths,DateTimeOffset now)
    {
        foreach(string path in paths.Where(System.IO.Path.IsPathFullyQualified).Distinct(StringComparer.OrdinalIgnoreCase))
        {items.RemoveAll(e=>e.Path.Equals(path,StringComparison.OrdinalIgnoreCase));items.Insert(0,new(path,now));}
        if(items.Count>100)items.RemoveRange(100,items.Count-100);
    }
    internal void Clear()=>items.Clear();
}
