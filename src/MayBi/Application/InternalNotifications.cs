using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

// Source/AppId describe alerts mirrored from other Windows apps (Kind "external").
// Reason says what an alert is about ("disk:C:\\", "hung:1234"), so its look and buttons fit it.
internal sealed record InternalNotice(string Kind,string Title,string Detail,string[]? Files=null,string? Source=null,string? AppId=null,ExternalNotificationIdentity? ExternalIdentity=null,string? Reason=null);
// One row in the notification center. Disk history is separately opt-in.
internal sealed class NoticeEntry(InternalNotice notice,DateTimeOffset at)
{
    internal InternalNotice Notice { get; set; }=notice;
    internal DateTimeOffset At { get; set; }=at;
    internal bool Read { get; set; }
    internal DateTimeOffset? SnoozedUntil {get;set;}
    internal int RepeatCount {get;set;}=1;
    internal string? UnmaskedExternalBody {get;init;}
    private HashSet<ExternalNotificationIdentity>? repeatIdentities;
    internal bool IncludesIdentity(ExternalNotificationIdentity identity)=>Notice.ExternalIdentity==identity||repeatIdentities?.Contains(identity)==true;
    internal void RecordRepeat(ExternalNotificationIdentity identity)
    {
        repeatIdentities??=new();
        if(repeatIdentities.Count<128)repeatIdentities.Add(identity);
        RepeatCount=Math.Min(9999,RepeatCount+1);
    }
}

// Ephemeral and dispatcher-owned. Delivery errors never feed back into the queue.
internal sealed partial class InternalNotifications
{
    // Keep an exact association with the recorded history row. The user can
    // receive two equal-looking notices, and merged downloads create a new
    // payload on both the queue and history sides.
    private readonly record struct PendingNotice(InternalNotice Notice,DateTimeOffset At,bool Displayed,NoticeEntry? Entry,InternalNotice? RecordedNotice,long Revision);
    private readonly List<PendingNotice> queue=new();
    private long nextRevision;
    private DateTimeOffset lastDownloadAt;
    // An ordinary message of MayBi itself, such as "File copied": turning failures off or sending them nowhere must not hide it.
    internal const string PlainMessage="message";
    internal const int HistoryLimit=50;
    private readonly List<NoticeEntry> history=new();
    // Newest first. Includes alerts delivered only to Windows, muted by quiet hours or already dismissed.
    internal IReadOnlyList<NoticeEntry> History=>history;
    internal int Unread=>history.Count(e=>!e.Read&&e.SnoozedUntil==null);
    internal void MarkAllRead(){if(history.All(e=>e.Read))return;foreach(var entry in history)entry.Read=true;Publish();}
    internal void MarkRead(NoticeEntry entry){if(entry.Read)return;entry.Read=true;Publish();}
    internal void Remove(NoticeEntry entry){if(history.Remove(entry)){RemovePending(entry,DateTimeOffset.UtcNow);Publish();}}
    internal void ClearHistory(){history.Clear();historyStorageBlocked=false;Publish();}
    private NoticeEntry Record(InternalNotice notice,DateTimeOffset now,bool read)
    {
        // Download bursts already merge into one popup; keep the center equally tidy.
        if(notice.Kind=="downloads" && history.FirstOrDefault() is {Notice.Kind:"downloads",SnoozedUntil:null} head && now-head.At<TimeSpan.FromSeconds(3))
        {
            var files=(head.Notice.Files??Array.Empty<string>()).Concat(notice.Files??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(files.Length<=40){head.Notice=new("downloads",files.Length==1?"Download ready":$"{files.Length} downloads ready",notice.Detail,files);head.At=now;head.Read&=read;return head;}
        }
        var entry=new NoticeEntry(notice,now){Read=read};history.Insert(0,entry);
        TrimHistory();
        return entry;
    }
    internal int Count=>queue.Count;
    internal bool CurrentDisplayed=>queue.Count>0 && queue[0].Displayed;
    internal InternalNotice? Current=>queue.FirstOrDefault().Notice;
    internal long CurrentRevision=>queue.Count==0?0:queue[0].Revision;
    internal int CurrentRepeatCount=>queue.Count==0?1:queue[0].Entry?.RepeatCount??1;
    internal bool CanSnoozeCurrent=>queue.Count>0&&queue[0].Entry is {} entry&&history.Contains(entry);
    internal void MarkDisplayed()
    {
        if(queue.Count==0||queue[0].Displayed)return;
        var head=queue[0];queue[0]=head with{Displayed=true};
        // A later download can extend the same history row while an older
        // popup is open. Do not mark that unseen extension as read.
        if(head.Entry is {Read:false} entry && ReferenceEquals(entry.Notice,head.RecordedNotice) && history.Contains(entry))
        {entry.Read=true;Publish();}
    }
    internal event Action? Changed;
    private void Publish(){SaveHistory();try{Changed?.Invoke();}catch{/* Never notify about notification-delivery failures. */}}
    internal static bool Enabled(Settings s,string kind)=>kind switch{"test" or "gif" or "smart-warning" or "event-complete" or "rights"=>true,"external"=>s.ExternalNotifications,"timer"=>s.NotifyTimer,"focus"=>s.NotifyFocus,"event"=>s.NotifyEvents,"downloads"=>s.NotifyDownloads,"updates"=>s.NotifyUpdates,"game"=>s.GameBoostIslandNotice,"weather"=>s.WeatherRainWarning,_=>s.NotifyFailures};
    internal static bool SpeaksInQuietHours(Settings settings,string kind)=>
        kind=="external"&&settings.ExternalNotificationQuietHours||kind=="smart-warning"&&!settings.SmartWarningsFollowQuiet;
    internal static (bool Notch,bool Windows) Route(string mode,bool hidden)=>mode switch{"Windows"=>(false,true),"Both"=>(!hidden,true),"Off"=>(false,false),_=>(!hidden,hidden)};
    internal void Post(Settings settings,InternalNotice notice,bool hidden,Action<InternalNotice> windows,DateTimeOffset now,bool insideOnly=false)
    {
        bool plain=notice.Reason==PlainMessage;
        if(!plain&&!Enabled(settings,notice.Kind))return;
        if(notice.Kind=="external"&&RecordExternalRepeat(settings,notice,now))return;
        // A test the person asked for always shows, even in quiet hours.
        if(NotificationPolicy.Quiet(settings,now) && notice.Kind!="test" && !SpeaksInQuietHours(settings,notice.Kind)){if(notice.Kind!="preview"){Record(notice,now,false);Publish();}return;}
        // Watcher iterations can deliver up to 128 arrivals. Bound each payload before
        // either delivery route, so every original remains accessible after dismissal.
        if(notice.Kind=="downloads" && notice.Files is {Length:>40} arrivals)
        {
            foreach(var files in arrivals.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(40))
                Post(settings,new("downloads",files.Length==1?"Download ready":$"{files.Length} downloads ready",notice.Detail,files),hidden,windows,now);
            return;
        }
        var route=insideOnly?(Notch:true,Windows:false):Route(settings.NotificationDelivery,hidden);
        // Mirrored alerts already appeared in Windows: never send them back, and pop up only on request.
        if(notice.Kind=="external")route=(route.Notch && NoticeLook.PopsUp(settings,notice) && !hidden,false);
        if(notice.Kind=="test")route=(!hidden,hidden);
        // A kind sent nowhere only waits in the list.
        if(!plain&&NoticeLook.Place(settings,notice)==NoticeLook.Nowhere)route=(false,false);
        var entry=notice.Kind!="preview"?Record(notice,now,false):null;
        if(route.Windows)try{windows(notice);}catch{/* Do not recurse on delivery failures. */}
        if(!route.Notch){Publish();return;}
        if(notice.Kind=="downloads" && queue.LastOrDefault() is var last && last.Notice?.Kind=="downloads" && !last.Displayed && (last.Notice.Files??Array.Empty<string>()).Concat(notice.Files??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).Count()<=40 && now-lastDownloadAt<TimeSpan.FromSeconds(3))
        {
            var files=(last.Notice.Files??Array.Empty<string>()).Concat(notice.Files??Array.Empty<string>()).Distinct(StringComparer.OrdinalIgnoreCase).Take(40).ToArray();
            queue[^1]=new(new("downloads",files.Length==1?"Download ready":$"{files.Length} downloads ready",notice.Detail,files),now,false,entry,entry?.Notice,++nextRevision);
        }
        else Enqueue(notice,entry,now);
        if(notice.Kind=="downloads")lastDownloadAt=now;
        Publish();
    }
    internal void Tick(DateTimeOffset now,bool busy,double seconds=12)
    {if(queue.Count==0)return;if(busy){queue[0]=queue[0] with{At=now};return;}if(now-queue[0].At>TimeSpan.FromSeconds(seconds))DismissAt(now);}
    internal void Heartbeat(Settings settings,DateTimeOffset now,Func<bool> busy)
    {
        // Pointer hit testing and quiet-hours policy only matter while an
        // alert is queued. The next posted alert is still handled immediately.
        if(queue.Count>0)
        {
            string kind=queue[0].Notice.Kind;
            if(NotificationPolicy.Quiet(settings,now)&&kind!="preview"&&!SpeaksInQuietHours(settings,kind))Clear();
            else Tick(now,busy(),settings.NotificationSeconds);
        }
        ReleaseDueNotifications(settings,now);
    }
    // The next alert gets its full lifetime from the moment it reaches the front, not from arrival.
    internal void Dismiss()=>DismissAt(DateTimeOffset.UtcNow);
    private void DismissAt(DateTimeOffset now){if(queue.Count>0){queue.RemoveAt(0);if(queue.Count>0)queue[0]=queue[0] with{At=now};Publish();}}
    internal void Clear(){queue.Clear();Publish();}
    // Moves the first waiting alert that matches to the front.
    internal void Promote(Func<InternalNotice,bool> wanted)
    {
        int index=queue.FindIndex(item=>wanted(item.Notice));if(index<=0)return;
        var item=queue[index] with{At=DateTimeOffset.UtcNow};queue.RemoveAt(index);queue.Insert(0,item);Publish();
    }
}
