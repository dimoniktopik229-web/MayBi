using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

public sealed class SavedNotice
{
    public string Kind {get;set;}="";
    public string Title {get;set;}="";
    public string Detail {get;set;}="";
    public string Source {get;set;}="";
    public DateTimeOffset At {get;set;}
    public bool Read {get;set;}
    public DateTimeOffset? SnoozedUntil {get;set;}
    public int RepeatCount {get;set;}=1;
}
internal sealed partial class InternalNotifications
{
    private string? historyFile;
    private bool persistHistory,historyLoaded,historyStorageBlocked;
    private int retentionDays=7;
    internal string PersistenceError {get;private set;}="";
    internal void ConfigureHistory(string directory,bool enabled,int days,DateTimeOffset now)
    {
        bool initialEnable=enabled&&(!persistHistory||!historyLoaded);
        historyFile=Path.Combine(directory,"notification-history.local.json");retentionDays=Math.Clamp(days,1,30);
        persistHistory=enabled;
        if(enabled&&!historyLoaded)
        {
            historyLoaded=true;
            try
            {
                var file=new FileInfo(historyFile);
                if(file.Exists)
                {
                    var saved=LocalHistoryStorage.Read<SavedNotice[]>(historyFile,2*1024*1024)??[];
                    foreach(var e in saved.Where(e=>e!=null&&Retained(e.At,e.SnoozedUntil,now)).OrderBy(e=>e.At).TakeLast(HistoryLimit))
                        history.Add(new(new(Bound(e.Kind,64),Bound(e.Title,500),Bound(e.Detail,3000),Source:string.IsNullOrEmpty(e.Source)?null:Bound(e.Source,200)),e.At)
                        {Read=e.Read,SnoozedUntil=ReminderDate(e.SnoozedUntil,now),RepeatCount=e.Kind=="external"?Math.Clamp(e.RepeatCount,1,9999):1});
                    history.Sort((a,b)=>b.At.CompareTo(a.At));TrimHistory();
                }
            }
            catch{historyStorageBlocked=true;PersistenceError="Could not read local notification history. Clear history to reset this file.";}
        }
        if(!enabled)
        {
            // This single-purpose file has no backups. Disabling persistence removes its content.
            try{if(File.Exists(historyFile))File.Delete(historyFile);historyStorageBlocked=false;PersistenceError="";}catch{PersistenceError="Could not remove saved notification history.";}
        }
        else SaveHistory(now,onlyIfPruned:!initialEnable);
    }
    private static string Bound(string? value,int limit)=>value==null?"":value.Length<=limit?value:value[..limit];
    private static DateTimeOffset? ReminderDate(DateTimeOffset? until,DateTimeOffset now)=>until<=now.AddMinutes(31)?until:null;
    private bool Retained(DateTimeOffset original,DateTimeOffset? until,DateTimeOffset now)
        =>original<=now.AddMinutes(1)&&(original>=now.AddDays(-retentionDays)||ReminderDate(until,now)>=now.AddDays(-retentionDays));
    private void SaveHistory(DateTimeOffset? at=null,bool onlyIfPruned=false)
    {
        if(!persistHistory||historyFile==null||historyStorageBlocked)return;
        var now=at??DateTimeOffset.UtcNow;int removed=history.RemoveAll(e=>!Retained(e.At,e.SnoozedUntil,now));
        if(onlyIfPruned&&removed==0&&PersistenceError.Length==0&&File.Exists(historyFile))return;
        var saved=history.Take(HistoryLimit).Select(e=>new SavedNotice{Kind=Bound(e.Notice.Kind,64),Title=Bound(e.Notice.Title,500),Detail=Bound(e.Notice.Detail,3000),Source=Bound(e.Notice.Source,200),At=e.At,Read=e.Read,SnoozedUntil=e.SnoozedUntil,RepeatCount=e.RepeatCount}).ToArray();
        string temp=historyFile+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            if(File.Exists(historyFile)&&(File.GetAttributes(historyFile)&FileAttributes.ReparsePoint)!=0)throw new IOException();
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(output,saved);output.Flush(true);}
            File.Move(temp,historyFile,true);PersistenceError="";
        }
        catch{PersistenceError="Could not save local notification history.";try{File.Delete(temp);}catch{}}
    }
    internal void RefreshHistoryRetention(){if(persistHistory)SaveHistory(onlyIfPruned:true);}
    internal static string SourceName(InternalNotice notice)=>string.IsNullOrWhiteSpace(notice.Source)?(notice.Kind=="external"?"Windows":"MayBi"):notice.Source;
    internal static IEnumerable<NoticeEntry> Filter(IEnumerable<NoticeEntry> entries,string query,string source)
    {
        query=query.Trim();return entries.Where(e=>
        {
            var notice=e.Notice;string name=SourceName(notice);
            if(source.Length>0&&!string.Equals(name,source,StringComparison.CurrentCultureIgnoreCase))return false;
            if(query.Length==0)return true;
            string visible=notice.Kind=="external"?notice.Title+" "+notice.Detail:Localization.Text(notice.Title)+" "+Localization.Text(notice.Detail);
            return (visible+" "+name).Contains(query,StringComparison.CurrentCultureIgnoreCase)
                || (notice.Title+" "+notice.Detail+" "+name).Contains(query,StringComparison.CurrentCultureIgnoreCase);
        });
    }
}
