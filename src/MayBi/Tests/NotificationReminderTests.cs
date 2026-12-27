using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class NotificationReminderTests
{
    internal static void Run(Action<string,bool> test)
    {
        var now=DateTimeOffset.UtcNow.AddMinutes(-1);
        var settings=new Settings{NotificationDelivery="Notch",ExternalNotifications=true};
        var center=new InternalNotifications();
        center.Post(settings,new("focus","Pause me","One alert"),false,_=>{},now);
        center.Post(settings,new("timer","Other timer","Keep available"),false,_=>{},now.AddSeconds(1));
        var scheduled=center.History.Single(entry=>entry.Notice.Title=="Pause me");
        bool snoozed=center.Snooze(scheduled,15,now.AddSeconds(2));
        test("Snoozing one current card removes only its own queue entry",snoozed&&center.Count==1&&center.Current?.Title=="Other timer"&&scheduled.SnoozedUntil==now.AddMinutes(15).AddSeconds(2));
        center.Dismiss();
        center.Heartbeat(settings,now.AddMinutes(15),()=>false);
        test("A snoozed notice does not return before its deadline",center.Count==0&&scheduled.SnoozedUntil!=null);
        center.Heartbeat(settings,now.AddMinutes(15).AddSeconds(2),()=>false);
        test("A due notice returns once, unread, with its original time and history identity",center.Count==1&&center.Current?.Title=="Pause me"&&scheduled.At==now&&scheduled.SnoozedUntil==null&&!scheduled.Read&&center.History.Count==2);

        var mirror=new InternalNotifications();int forwarded=0;
        InternalNotice External(uint id,string app,string body,DateTimeOffset time)=>new("external","Build finished",body,null,"Builder",app,new(id,app,time));
        mirror.Post(settings,External(1,"Synthetic.Builder","green",now),false,_=>forwarded++,now);
        long revision=mirror.CurrentRevision;
        mirror.Post(settings,External(2,"Synthetic.Builder","green",now.AddSeconds(1)),false,_=>forwarded++,now.AddSeconds(1));
        mirror.Post(settings,External(2,"Synthetic.Builder","green",now.AddSeconds(1)),false,_=>forwarded++,now.AddSeconds(2));
        test("Identical external delivery with distinct Windows IDs increments once without reopening its popup",mirror.History.Count==1&&mirror.History[0].RepeatCount==2&&mirror.Count==1&&mirror.CurrentRevision==revision&&forwarded==0);
        mirror.Post(settings,External(3,"Synthetic.Builder","red",now.AddSeconds(3)),false,_=>{},now.AddSeconds(3));
        mirror.Post(settings,External(4,"Synthetic.Other","green",now.AddSeconds(4)),false,_=>{},now.AddSeconds(4));
        mirror.Post(settings,External(5,"Synthetic.Builder","green",now.AddMinutes(6)),false,_=>{},now.AddMinutes(6));
        test("Changed body, different app, and arrivals outside the repeat window remain separate",mirror.History.Count==4&&mirror.Count==4);
        settings.ExternalNotificationMergeMinutes=0;
        mirror.Post(settings,External(6,"Synthetic.Builder","green",now.AddMinutes(6).AddSeconds(1)),false,_=>{},now.AddMinutes(6).AddSeconds(1));
        test("Disabling external grouping keeps later identical alerts separate",mirror.History.Count==5&&mirror.Count==5);

        NoticeEntry WindowsRow(uint id,string body)=>new(External(id,"Synthetic.Builder","",now.AddSeconds(id)),now.AddSeconds(id)){UnmaskedExternalBody=body};
        var snapshot=ExternalRepeatPolicy.DisplayHistory([], [WindowsRow(6,"A"),WindowsRow(7,"A"),WindowsRow(8,"B")],5).ToArray();
        test("Windows history groups identical hidden bodies without confusing different hidden messages",snapshot.Length==2&&snapshot[0].RepeatCount==2&&snapshot[1].RepeatCount==1&&snapshot.All(row=>row.Notice.Detail==""));

        var read=new[]{WindowsRow(9,"A")};
        test("Turning off Windows notification reading takes the ones already read out of the panel",
            ReferenceEquals(StartCompanionPanel.ShownWindowsNotices(new Settings{ExternalNotifications=true},read),read)&&StartCompanionPanel.ShownWindowsNotices(new Settings{ExternalNotifications=false},read)==null);

        string directory=Path.Combine(Path.GetTempPath(),"MayBi-notification-reminder-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var storage=new InternalNotifications();storage.ConfigureHistory(directory,true,7,now);
            storage.Post(settings,new("timer","Synthetic persisted timer","Ready"),false,_=>{},now);
            storage.Snooze(storage.History.Single(),30,now);
            var restored=new InternalNotifications();restored.ConfigureHistory(directory,true,7,now);
            test("Opted-in local history reloads a scheduled card without turning it into a new event",restored.History.SingleOrDefault() is {} saved&&saved.SnoozedUntil==now.AddMinutes(30)&&saved.At==now&&restored.Count==0);
            restored.ConfigureHistory(directory,false,7,now);
            test("Disabling saved history removes the reminders file while keeping the current session's schedule",restored.History.SingleOrDefault()?.SnoozedUntil==now.AddMinutes(30)&&!File.Exists(Path.Combine(directory,"notification-history.local.json")));
        }
        finally{if(File.Exists(Path.Combine(directory,"notification-history.local.json")))File.Delete(Path.Combine(directory,"notification-history.local.json"));Directory.Delete(directory);}
    }
}
