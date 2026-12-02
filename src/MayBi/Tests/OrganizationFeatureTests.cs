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
        test("Organization: arrival list deduplicates original paths and caps session metadata",()=>
        {
            var history=new DownloadArrivalHistory();string root=Path.GetFullPath(Path.GetTempPath());var now=DateTimeOffset.UtcNow;
            history.Add(Enumerable.Range(0,140).Select(i=>Path.Combine(root,"synthetic-"+i+".txt")),now);Assert(history.Items.Count==100);
            string path=history.Items[0].Path;history.Add(new[]{path,path},now.AddSeconds(1));Assert(history.Items.Count==100&&history.Items.Count(e=>e.Path==path)==1);history.Clear();Assert(history.Items.Count==0);
        });
    }
}
