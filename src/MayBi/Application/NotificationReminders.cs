using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

public sealed partial class Settings
{
    public int ExternalNotificationMergeMinutes {get;set;}=5;
}

internal sealed partial class InternalNotifications
{
    private void TrimHistory()
    {
        while(history.Count>HistoryLimit)
        {
            int remove=history.FindLastIndex(entry=>entry.SnoozedUntil==null);
            history.RemoveAt(remove>=0?remove:history.Count-1);
        }
    }

    private void Enqueue(InternalNotice notice,NoticeEntry? entry,DateTimeOffset now)
    {
        if(queue.Count==10)queue.RemoveAt(9);
        queue.Add(new(notice,now,false,entry,entry?.Notice,++nextRevision));
    }

    private void RemovePending(NoticeEntry entry,DateTimeOffset now)
    {
        bool head=queue.Count>0&&ReferenceEquals(queue[0].Entry,entry);
        queue.RemoveAll(item=>ReferenceEquals(item.Entry,entry));
        if(head&&queue.Count>0)queue[0]=queue[0] with{At=now};
    }

    internal bool SnoozeCurrent(long revision,int minutes,DateTimeOffset now)
        =>queue.Count>0&&queue[0].Revision==revision&&queue[0].Entry is {} entry&&Snooze(entry,minutes,now);

    internal bool Snooze(NoticeEntry entry,int minutes,DateTimeOffset now)
    {
        if(minutes is not (15 or 30)||entry.Notice.Kind=="preview")return false;
        // A Windows-only row may be visible before the live watcher sees it.
        if(!history.Contains(entry)&&entry.Notice.ExternalIdentity is {Usable:true} identity)
        {
            var existing=history.FirstOrDefault(other=>other.IncludesIdentity(identity));
            if(existing!=null)entry=existing;
            else history.Insert(0,entry);
        }
        if(!history.Contains(entry))return false;
        entry.SnoozedUntil=now.AddMinutes(minutes);
        entry.Read=true;
        TrimHistory();
        RemovePending(entry,now);
        Publish();
        return true;
    }

    internal void ResumeNotification(NoticeEntry entry,Settings settings,DateTimeOffset now)
    {
        if(entry.SnoozedUntil==null||!history.Contains(entry))return;
        ResumeNotificationCore(entry,settings,now);
        Publish();
    }

    private void ReleaseDueNotifications(Settings settings,DateTimeOffset now)
    {
        bool changed=false;
        for(int index=history.Count-1;index>=0;index--)
        {
            var entry=history[index];
            if(entry.SnoozedUntil is not {} until||until>now||ReminderQuiet(settings,entry.Notice.Kind,now))continue;
            ResumeNotificationCore(entry,settings,now);
            changed=true;
        }
        if(changed)Publish();
    }

    private void ResumeNotificationCore(NoticeEntry entry,Settings settings,DateTimeOffset now)
    {
        entry.SnoozedUntil=null;
        entry.Read=false;
        var notice=entry.Notice;
        if(!Enabled(settings,notice.Kind)||!Route(settings.NotificationDelivery,false).Notch||ReminderQuiet(settings,notice.Kind,now)||
            notice.Kind=="external"&&(!settings.ExternalNotificationPopup||!ExternalNotificationPolicy.Allowed(settings,SourceName(notice))))return;
        Enqueue(notice,entry,now);
    }

    private static bool ReminderQuiet(Settings settings,string kind,DateTimeOffset now)
        =>NotificationPolicy.Quiet(settings,now)&&kind!="test"&&!(kind=="external"&&settings.ExternalNotificationQuietHours);

    private bool RecordExternalRepeat(Settings settings,InternalNotice notice,DateTimeOffset now)
    {
        if(notice.ExternalIdentity is not {Usable:true} identity)return false;
        if(history.Any(entry=>entry.IncludesIdentity(identity)))return true;
        int minutes=ExternalRepeatPolicy.Minutes(settings.ExternalNotificationMergeMinutes);
        if(minutes==0)return false;
        var repeat=history.FirstOrDefault(entry=>ExternalRepeatPolicy.Matches(entry,notice,notice.Detail,now,minutes));
        if(repeat==null)return false;
        repeat.RecordRepeat(identity);
        Publish();
        return true;
    }
}

internal static class ExternalRepeatPolicy
{
    internal static int Minutes(int value)=>value is 0 or 15?value:5;

    internal static bool Matches(NoticeEntry entry,InternalNotice notice,string body,DateTimeOffset at,int minutes)
    {
        if(minutes<=0||entry.Notice.Kind!="external"||notice.Kind!="external"||string.IsNullOrWhiteSpace(notice.AppId))return false;
        if(!string.Equals(entry.Notice.AppId,notice.AppId,StringComparison.OrdinalIgnoreCase)||entry.Notice.Title!=notice.Title||
            (entry.UnmaskedExternalBody??entry.Notice.Detail)!=body)return false;
        TimeSpan elapsed=(notice.ExternalIdentity?.CreatedAt??at)-(entry.Notice.ExternalIdentity?.CreatedAt??entry.At);
        return elapsed>=TimeSpan.Zero&&elapsed<=TimeSpan.FromMinutes(minutes);
    }

    internal static IEnumerable<NoticeEntry> DisplayHistory(IReadOnlyList<NoticeEntry> local,NoticeEntry[]? windows,int minutes)
    {
        if(windows==null)return local;
        var remaining=new List<NoticeEntry>();
        foreach(var entry in windows.OrderBy(item=>item.At))
        {
            if(entry.Notice.ExternalIdentity is not {Usable:true} identity){remaining.Add(entry);continue;}
            if(local.Any(row=>row.IncludesIdentity(identity))||remaining.Any(row=>row.IncludesIdentity(identity)))continue;
            var repeated=remaining.LastOrDefault(row=>Matches(row,entry.Notice,entry.UnmaskedExternalBody??entry.Notice.Detail,entry.At,minutes));
            if(repeated==null)remaining.Add(new(entry.Notice,entry.At){Read=entry.Read,UnmaskedExternalBody=entry.UnmaskedExternalBody});
            else repeated.RecordRepeat(identity);
        }
        return local.Concat(remaining);
    }
}
