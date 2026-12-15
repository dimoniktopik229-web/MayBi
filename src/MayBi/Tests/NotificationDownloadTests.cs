using System;
using System.IO;
using System.Linq;

namespace MayBi;
internal static class NotificationDownloadTests
{
    internal static void Run(Action<string,Action> test)
    {
        void Assert(bool pass){if(!pass)throw new Exception("Notification/download fixture failed.");}
        test("Notification defaults, routing, toggles, cap, grouping, delivery failure and timeout",()=>
        {
            var s=new Settings();Assert(s.NotificationDelivery=="Notch");
            Assert(InternalNotifications.Route("Notch",true)==(false,true));Assert(InternalNotifications.Route("Both",false)==(true,true));Assert(InternalNotifications.Route("Off",false)==(false,false));
            var manager=new InternalNotifications();var now=DateTimeOffset.UtcNow;int windows=0;
            void Post(string kind,bool hidden=false)=>manager.Post(s,new(kind,"title","detail"),hidden,_=>windows++,now);
            Post("timer",true);Assert(windows==1 && manager.Count==0);
            s.NotificationDelivery="Both";Post("timer");Assert(windows==2 && manager.Count==1);
            s.NotifyTimer=false;Post("timer");Assert(manager.Count==1 && windows==2);
            s.NotificationDelivery="Off";Post("failure");Assert(manager.Count==1 && windows==2);
            s.NotificationDelivery="Notch";for(int i=0;i<20;i++)Post("failure");Assert(manager.Count==10);
            manager.Tick(now.AddHours(1),true);Assert(manager.Count==10);manager.Tick(now.AddHours(1).AddSeconds(13),false);Assert(manager.Count==9);
            manager.Clear();manager.Post(s,new("downloads","one","inferred",new[]{"a"}),false,_=>{},now);manager.Post(s,new("downloads","two","inferred",new[]{"a","b"}),false,_=>{},now.AddSeconds(1));Assert(manager.Count==1 && manager.Current!.Files!.SequenceEqual(new[]{"a","b"}));
            manager.Tick(now.AddMinutes(1),true);manager.Post(s,new("downloads","later burst","inferred",new[]{"c"}),false,_=>{},now.AddMinutes(1));Assert(manager.Count==2);
            s.NotificationDelivery="Both";manager.Post(s,new("failure","failure","delivery"),false,_=>throw new IOException(),now);Assert(manager.Count==3);
            s.CountdownSoundFile=@"C:\private-fixture";Assert(!CustomizationProfile.Export(s).Contains("private-fixture") && !CustomizationProfile.Export(s).Contains("DownloadsEnabled"));
        });
        test("Displayed download groups freeze through drag, dismiss and subsequent bursts",()=>
        {
            var manager=new InternalNotifications();var settings=new Settings();var now=DateTimeOffset.UtcNow;
            void Post(string[] files,int seconds)=>manager.Post(settings,new("downloads","Download ready","inferred",files),false,_=>{},now.AddSeconds(seconds));
            Post(new[]{"a"},0);manager.MarkDisplayed();var displayed=manager.Current;
            // The displayed snapshot is also the outgoing drag payload; queued arrivals cannot replace it.
            Post(new[]{"b"},1);Post(new[]{"c"},2);
            Assert(manager.Count==2 && ReferenceEquals(displayed,manager.Current) && displayed!.Files!.SequenceEqual(new[]{"a"}));
            manager.Tick(now.AddMinutes(1),true);Assert(ReferenceEquals(displayed,manager.Current));
            manager.Dismiss();Assert(manager.Count==1 && manager.Current!.Files!.SequenceEqual(new[]{"b","c"}));
            manager.MarkDisplayed();Post(new[]{"d"},3);manager.Dismiss();Assert(manager.Current!.Files!.SequenceEqual(new[]{"d"}));
            manager.Clear();Post(Enumerable.Range(0,40).Select(i=>"file-"+i).ToArray(),0);Post(new[]{"overflow"},1);
            Assert(manager.Count==2 && manager.Current!.Files!.Length==40);manager.Dismiss();Assert(manager.Current!.Files!.Single()=="overflow");
        });
        test("Notification heartbeat only queries pointer engagement while an alert is queued",()=>
        {
            var manager=new InternalNotifications();var settings=new Settings{NotificationSeconds=12};var now=DateTimeOffset.UtcNow;int reads=0;bool engaged=true;
            bool Busy(){reads++;return engaged;}
            for(int i=0;i<60;i++)manager.Heartbeat(settings,now.AddSeconds(i),Busy);
            Assert(reads==0&&manager.Count==0);
            manager.Post(settings,new("timer","Timer","Ended"),false,_=>{},now);
            manager.Heartbeat(settings,now.AddSeconds(20),Busy);Assert(reads==1&&manager.Count==1);
            engaged=false;manager.Heartbeat(settings,now.AddSeconds(25),Busy);Assert(reads==2&&manager.Count==1);
            manager.Heartbeat(settings,now.AddSeconds(33),Busy);Assert(reads==3&&manager.Count==0);
            manager.Post(settings,new("failure","Failure","Fixture"),false,_=>{},now);
            settings.NotificationsSnoozedUntil=now.AddMinutes(3);
            manager.Heartbeat(settings,now.AddSeconds(1),Busy);Assert(reads==3&&manager.Count==0);
            settings.ExternalNotifications=true;settings.ExternalNotificationPopup=true;settings.ExternalNotificationQuietHours=true;
            manager.Post(settings,new("external","External","Allowed in quiet hours"),false,_=>{},now);
            manager.Heartbeat(settings,now.AddSeconds(1),Busy);Assert(reads==4&&manager.Count==1);
        });
        foreach(int size in new[]{41,128})test($"Single {size}-file arrival retains every original across delivery and dismissal",()=>
        {
            string root=Path.Combine(Path.GetTempPath(),"MayBi-notice-batch-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
            try
            {
                var originals=Enumerable.Range(0,size).Select(i=>Path.Combine(root,$"arrival-{i:D3}.txt")).ToArray();
                foreach(string path in originals)File.WriteAllText(path,"completed download");
                foreach(string mode in new[]{"Notch","Windows","Both"})
                {
                    var manager=new InternalNotifications();var settings=new Settings{NotificationDelivery=mode};var windows=new System.Collections.Generic.List<InternalNotice>();
                    // Same single incoming notice boundary used by App.PostNotice.
                    manager.Post(settings,new("downloads",$"{size} downloads ready","Folder arrival inferred; drag originals or add to shelf",originals),false,windows.Add,DateTimeOffset.UtcNow);
                    var expected=originals.Chunk(40).ToArray();
                    void Check(InternalNotice notice,string[] files)
                    {
                        Assert(notice.Files!.SequenceEqual(files) && notice.Files!.All(File.Exists));
                        Assert(notice.Title==(files.Length==1?"Download ready":$"{files.Length} downloads ready"));
                    }
                    Assert(windows.Count==(mode=="Notch"?0:expected.Length));
                    for(int i=0;i<windows.Count;i++)Check(windows[i],expected[i]);
                    Assert(manager.Count==(mode=="Windows"?0:expected.Length));
                    if(mode=="Windows")continue;
                    var accessible=new System.Collections.Generic.List<string>();
                    foreach(var files in expected)
                    {
                        manager.MarkDisplayed();var displayed=manager.Current!;Check(displayed,files);
                        // Overlay drag and shelf actions consume this same displayed Files snapshot.
                        accessible.AddRange(displayed.Files!);manager.Dismiss();
                    }
                    Assert(manager.Count==0 && accessible.SequenceEqual(originals) && accessible.Distinct(StringComparer.OrdinalIgnoreCase).Count()==size);
                }
            }
            finally{Directory.Delete(root,true);}
        });
        test("Browser progress distinguishes final names from partial and temporary files",()=>
        {
            Assert(!DownloadsLocation.FinalName("a.part")&&!DownloadsLocation.FinalName("a.crdownload")&&!DownloadsLocation.FinalName("~a.tmp")&&DownloadsLocation.FinalName("a.pdf"));
        });
    }
}
