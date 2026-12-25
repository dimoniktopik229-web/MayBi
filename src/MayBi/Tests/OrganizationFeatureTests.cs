using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class OrganizationFeatureTests
{
    internal static void Run(Action<string,Action> test)
    {
        test("Organization: explicit URL downloads stream real loopback bytes, measure progress and cancel safely",()=>
        {
            string parent=Path.GetFullPath(Path.GetTempPath()),root=Path.Combine(parent,"MayBi-url-download-"+Guid.NewGuid().ToString("N"));
            try{MayBiUrlDownloadTests.Exercise(root,(name,passed)=>{if(!passed)throw new InvalidOperationException(name);}).GetAwaiter().GetResult();}
            finally{if(Directory.Exists(root)&&Path.GetFullPath(root).StartsWith(parent,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(root).StartsWith("MayBi-url-download-",StringComparison.Ordinal))Directory.Delete(root,true);}
        });
        static void Assert(bool value){if(!value)throw new InvalidOperationException("Organization feature assertion failed.");}
        static void Fixture(Action<string> action)
        {
            string parent=Path.GetFullPath(Path.GetTempPath()),root=Path.Combine(parent,"MayBi-organization-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try{action(root);}finally{if(Path.GetFullPath(root).StartsWith(parent,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(root).StartsWith("MayBi-organization-",StringComparison.Ordinal))Directory.Delete(root,true);}
        }
        test("Organization: foreground usage is opt-in, aggregates bounded time and excludes private fields",()=>Fixture(root=>
        {
            var now=DateTimeOffset.Now;var usage=new ForegroundUsageHistory(new(root));usage.Configure(false,7,now);usage.Add("SyntheticEditor",false,5,now);Assert(usage.Buckets.Count==0&&!File.Exists(Path.Combine(root,"foreground-usage.local.json")));
            usage.Configure(true,7,now);usage.Add("SyntheticEditor",false,5,now);usage.Add("SyntheticEditor",false,3,now);usage.Add("SyntheticGame",true,5,now);usage.Add("C:\\private\\document",false,5,now);usage.Add("SyntheticEditor",false,90,now);
            Assert(usage.Totals(1,now).Length==2&&usage.Totals(1,now).First(e=>e.App=="SyntheticEditor").Seconds==8);usage.Flush();string saved=File.ReadAllText(Path.Combine(root,"foreground-usage.local.json"));Assert(!saved.Contains("private")&&!saved.Contains("Title")&&!saved.Contains("Path"));
            var restored=new ForegroundUsageHistory(new(root));restored.Configure(false,7,now);Assert(restored.Totals(7,now).Sum(e=>e.Seconds)==13);restored.Configure(false,1,now.AddDays(2));Assert(restored.Buckets.Count==0);
        }));
        test("Organization: journal is opt-in, bounded and stores no caller text",()=>Fixture(root=>
        {
            var now=DateTimeOffset.UtcNow;var journal=new LocalActivityJournal(new(root));journal.Configure(false,7,now);journal.Record("timer-finished",now);Assert(journal.Items.Count==0&&!File.Exists(Path.Combine(root,"activity-history.local.json")));
            journal.Configure(true,7,now);journal.Record("private file name / arbitrary action",now);Assert(journal.Items.Count==0);
            for(int i=0;i<350;i++)journal.Record("timer-finished",now.AddMilliseconds(i));Assert(journal.Items.Count==300);
            string json=File.ReadAllText(Path.Combine(root,"activity-history.local.json"));Assert(!json.Contains("private file")&&!json.Contains("Path")&&!json.Contains("Detail"));
            journal.Configure(false,1,now.AddDays(2));Assert(journal.Items.Count==0);Assert(!Directory.EnumerateFiles(root).Any(p=>p.EndsWith(".bak")));
        }));
        test("Organization: notification persistence is explicit, loses actions and erases on disable",()=>Fixture(root=>
        {
            var now=DateTimeOffset.UtcNow;var settings=new Settings{QuietHours=false,NotificationDelivery="Off",NotifyDownloads=true};var notices=new InternalNotifications();
            notices.ConfigureHistory(root,false,7,now);notices.Post(settings,new("downloads","Example title","Example detail",new[]{"C:\\Private\\original.txt"}),false,_=>{},now);
            Assert(!File.Exists(Path.Combine(root,"notification-history.local.json")));
            notices.ConfigureHistory(root,true,7,now);string json=File.ReadAllText(Path.Combine(root,"notification-history.local.json"));Assert(!json.Contains("Private")&&!json.Contains("Files")&&!json.Contains("ExternalIdentity"));
            var restored=new InternalNotifications();restored.ConfigureHistory(root,true,7,now);Assert(restored.History.Count==1&&restored.History[0].Notice.Files==null&&restored.History[0].Notice.ExternalIdentity==null);
            restored.ConfigureHistory(root,false,7,now);Assert(!File.Exists(Path.Combine(root,"notification-history.local.json")));
        }));
        test("Organization: zero days keeps history for good",()=>Fixture(root=>
        {
            var settings=new Settings{LocalActivityRetentionDays=0,NotificationHistoryRetentionDays=-4};settings.Normalize();
            Assert(settings.LocalActivityRetentionDays==0&&settings.NotificationHistoryRetentionDays==0&&Settings.Retention(99)==30);
            var now=DateTimeOffset.UtcNow;var store=new Store(root);
            var journal=new LocalActivityJournal(store);journal.Configure(true,0,now);journal.Record("timer-finished",now);journal.Configure(true,0,now.AddYears(2));Assert(journal.Items.Count==1);
            var usage=new ForegroundUsageHistory(store);usage.Configure(true,0,now);usage.Add("SyntheticEditor",false,5,now);usage.Configure(true,0,now.AddYears(2));Assert(usage.Buckets.Count==1);
            var notices=new InternalNotifications();notices.ConfigureHistory(root,true,0,now);
            notices.Post(new Settings{QuietHours=false,NotificationDelivery="Off",NotifyDownloads=true},new("downloads","Title","Detail"),false,_=>{},now);
            var later=new InternalNotifications();later.ConfigureHistory(root,true,0,now.AddYears(2));Assert(later.History.Count==1);
        }));
        test("Organization: recent downloads are kept, bounded and cleared without touching the files",()=>Fixture(root=>
        {
            var now=DateTimeOffset.UtcNow;var store=new Store(root);var downloads=new RecentDownloads(store);
            string file=Path.Combine(root,"report.pdf");File.WriteAllText(file,"synthetic");
            downloads.Add("Browser","report.pdf",9,file,now);downloads.Add("Browser","report.pdf",9,file,now.AddSeconds(1));downloads.Add("Torrent","x",1,"",now);
            Assert(downloads.Items.Count==1);
            for(int i=0;i<60;i++)downloads.Add("Steam","Game "+i,1,"",now.AddMinutes(i+1));
            var restored=new RecentDownloads(store);Assert(restored.Items.Count==RecentDownloads.Limit&&restored.Items[0].Name=="Game 59"&&restored.Items[0].Source=="Steam");
            restored.Clear();Assert(new RecentDownloads(store).Items.Count==0&&File.Exists(file));
        }));
        test("Organization: the island lists the last downloads once and says when they came",()=>
        {
            var now=new DateTime(2026,12,24,18,0,0);
            RecentDownload Item(string name,DateTime at,long bytes=2_516_582,string path="")=>new(){Name=name,Source="Browser",Bytes=bytes,At=new(at),Path=path};
            var current=new ProgressOperation("b",ProgressSource.Browser,"Report.zip",1,1,1,0,null,Path:@"C:\Synthetic\Report.zip",State:ProgressOperationState.Completed);
            var earlier=OverlayWindow.EarlierDownloads(current,[Item("report.ZIP",now),Item("Other",now,1,@"c:\synthetic\report.zip"),Item("A",now),Item("B",now),Item("C",now)]);
            Assert(earlier.Select(item=>item.Name).SequenceEqual(new[]{"A","B"}));
            Assert(OverlayWindow.ArrivedLine(Item("A",now.AddHours(-7)),now).StartsWith(ProgressText.Bytes(2_516_582)+" · ")&&OverlayWindow.ArrivedLine(Item("A",now.AddDays(-1),0),now)==Localization.Text("Yesterday").ToLower(Localization.DisplayCulture));
        });
        test("Organization: notification query combines source and message without changing stored text",()=>
        {
            var rows=new[]{new NoticeEntry(new("external","Итог","Обновление готово",Source:"Example"),DateTimeOffset.UtcNow),new NoticeEntry(new("timer","Timer","Finished"),DateTimeOffset.UtcNow)};
            Assert(InternalNotifications.Filter(rows,"ГОТОВО","example").Count()==1);Assert(!InternalNotifications.Filter(rows,"готово","MayBi").Any());Assert(rows[0].Notice.Detail=="Обновление готово");
            Assert(InternalNotifications.Filter(rows,"MayBi","").Single()==rows[1]);
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                var timer=new NoticeEntry(new("timer","Timer finished","Your timer has finished."),DateTimeOffset.UtcNow);
                Assert(InternalNotifications.Filter(new[]{timer},Localization.Text(timer.Notice.Title),"MayBi").Single()==timer&&timer.Notice.Title=="Timer finished");
            }
            finally{Localization.Configure(new Settings());}
        });
        test("Organization: refreshing unchanged histories avoids disk rewrites, while retention still prunes",()=>Fixture(root=>
        {
            var now=DateTimeOffset.UtcNow;var stamp=now.AddDays(-10).UtcDateTime;
            var journal=new LocalActivityJournal(new(root));journal.Configure(true,7,now);journal.Record("timer-finished",now.AddDays(-2));
            string activityPath=Path.Combine(root,"activity-history.local.json");File.SetLastWriteTimeUtc(activityPath,stamp);stamp=File.GetLastWriteTimeUtc(activityPath);
            journal.Configure(true,7,now);Assert(File.GetLastWriteTimeUtc(activityPath)==stamp&&journal.Items.Count==1);
            journal.Configure(true,1,now);Assert(journal.Items.Count==0&&File.GetLastWriteTimeUtc(activityPath)!=stamp);
            var notices=new InternalNotifications();var settings=new Settings{NotificationDelivery="Off",NotifyTimer=true};notices.ConfigureHistory(root,true,7,now);
            notices.Post(settings,new("timer","Timer finished","Your timer has finished."),false,_=>{},now.AddDays(-2));
            string noticePath=Path.Combine(root,"notification-history.local.json");File.SetLastWriteTimeUtc(noticePath,stamp);stamp=File.GetLastWriteTimeUtc(noticePath);
            notices.ConfigureHistory(root,true,7,now);notices.RefreshHistoryRetention();Assert(File.GetLastWriteTimeUtc(noticePath)==stamp&&notices.History.Count==1);
            notices.ConfigureHistory(root,true,1,now);Assert(notices.History.Count==0&&File.GetLastWriteTimeUtc(noticePath)!=stamp);
        }));
        test("Organization: search commands remain allowlisted and never use query as a target",()=>
        {
            Assert(StartUniversalSearch.Actions("история").Any(e=>e.Id=="tools-history"));Assert(StartUniversalSearch.Actions("powershell -Command remove-item").Length==0);
            Assert(StartUniversalSearch.Settings("Theme").Any());Assert(StartUniversalSearch.Commands.All(e=>e.Id is "files" or "timer" or "focus" or "notifications"||e.Id.StartsWith("tools-",StringComparison.Ordinal)));
        });
    }
}
