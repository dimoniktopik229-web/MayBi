using System;
using System.Collections.Generic;
using System.Linq;

namespace MayBi;

internal static class NotificationCenterTests
{
    internal static void Run(Action<string,bool> test)
    {
        NotificationReminderTests.Run(test);
        var now=new DateTimeOffset(2026,11,7,12,0,0,TimeSpan.Zero);
        var notch=new Settings{NotificationDelivery="Notch"};
        var queue=new InternalNotifications();
        queue.Post(notch,new("timer","Timer finished","Done"),false,_=>{},now);
        test("Every delivered alert is kept in the center as unread",queue.History.Count==1 && queue.Unread==1 && queue.Count==1);
        queue.MarkDisplayed();
        test("Showing the popup marks its center entry read",queue.Unread==0);
        queue.Dismiss();
        test("Dismissing the popup keeps the history entry",queue.Count==0 && queue.History.Count==1);
        int windows=0;
        queue.Post(new Settings{NotificationDelivery="Windows"},new("updates","Update ready","Restart to install"),false,_=>windows++,now.AddSeconds(5));
        test("Windows-only alerts still appear in the center",windows==1 && queue.History[0].Notice.Title=="Update ready" && queue.Count==0);
        queue.Post(new Settings{NotificationDelivery="Notch",NotifyTimer=false},new("timer","Muted","Off"),false,_=>{},now.AddSeconds(6));
        test("Turned-off alert kinds are not recorded",queue.History.All(e=>e.Notice.Title!="Muted"));
        queue.Post(new Settings{NotificationDelivery="Notch",NotificationsSnoozedUntil=now.AddHours(1)},new("focus","Focus complete","Break"),false,_=>{},now.AddSeconds(7));
        test("Snoozed alerts are kept for later without a popup",queue.History[0].Notice.Title=="Focus complete" && !queue.History[0].Read && queue.Count==0);
        queue.Post(notch,new("preview","Preview","Sample"),false,_=>{},now.AddSeconds(8));
        test("Settings previews never fill the center",queue.History.All(e=>e.Notice.Kind!="preview"));
        queue.Post(notch,new("downloads","Download ready","Downloads",new[]{"a.txt"}),false,_=>{},now.AddSeconds(20));
        queue.Post(notch,new("downloads","Download ready","Downloads",new[]{"b.txt"}),false,_=>{},now.AddSeconds(21));
        test("Download bursts merge into one center entry",queue.History[0].Notice.Files!.Length==2 && queue.History.Count(e=>e.Notice.Kind=="downloads")==1);
        int published=0;Action count=()=>published++;queue.Changed+=count;
        int unread=queue.Unread;var opened=queue.History.First(e=>!e.Read);
        queue.MarkRead(opened);queue.MarkRead(opened);queue.Changed-=count;
        test("Reading one notification updates the bell at once and only once",opened.Read && queue.Unread==unread-1 && published==1);
        queue.MarkAllRead();
        test("Mark all read clears the badge",queue.Unread==0);
        queue.Remove(queue.History[0]);
        test("Single entries can be removed",queue.History.All(e=>e.Notice.Kind!="downloads"));
        for(int i=0;i<70;i++)queue.Post(notch,new("failure","Alert "+i,""),false,_=>{},now.AddMinutes(i+1));
        test("History keeps the newest fifty alerts",queue.History.Count==InternalNotifications.HistoryLimit && queue.History[0].Notice.Title=="Alert 69");
        queue.ClearHistory();
        test("Clear empties the center",queue.History.Count==0 && queue.Unread==0);
        var mirror=new InternalNotifications();int forwarded=0;
        var external=new Settings{NotificationDelivery="Both",ExternalNotifications=true};
        mirror.Post(external,new("external","Your answer is ready","Claude finished",null,"Claude","Claude.App"),false,_=>forwarded++,now);
        test("Alerts from other apps reach the center and pop up without echoing to Windows",mirror.History.Count==1 && mirror.Count==1 && forwarded==0 && mirror.History[0].Notice.Source=="Claude");
        external.ExternalNotificationPopup=false;
        mirror.Post(external,new("external","New message","Hi",null,"Telegram","Telegram.App"),false,_=>forwarded++,now.AddSeconds(5));
        test("Pop-ups for other apps can be turned off while the center still records them",mirror.History.Count==2 && mirror.Count==1 && forwarded==0);
        mirror.Post(new Settings{ExternalNotifications=false},new("external","Hidden","x",null,"Discord",""),false,_=>{},now.AddSeconds(6));
        test("Other apps are ignored until the person turns the feature on",mirror.History.Count==2);
        var muted=new Settings{ExternalNotificationMuted={"Telegram"}};
        test("Muted apps are filtered by name, ignoring case",!ExternalNotificationPolicy.Allowed(muted,"telegram") && ExternalNotificationPolicy.Allowed(muted,"Claude"));
        var many=new Settings{ExternalNotificationMuted=System.Linq.Enumerable.Range(1,101).Select(i=>"App "+i).ToList()};many.Normalize();
        test("The 101st muted app stays muted after saving",!ExternalNotificationPolicy.Allowed(many,"App 101") && !ExternalNotificationPolicy.Allowed(many,"App 1"));
        test("MayBi's own Windows balloons are never mirrored back",ExternalNotificationPolicy.IsOwn("MayBi","") && ExternalNotificationPolicy.IsOwn("App","Test.MayBi") && !ExternalNotificationPolicy.IsOwn("Claude","Claude"));
        test("First line becomes the title and remaining message paragraphs are preserved",ExternalNotificationPolicy.Split("Claude",new[]{"Done"," Your file is ready ","Open it"})==("Done","Your file is ready"+Environment.NewLine+"Open it") && ExternalNotificationPolicy.Split("Claude",System.Array.Empty<string>())==("Claude",""));
        test("Notification icon identities include desktop senders without accepting shell paths",AppIconCache.NotificationIdentity("Windows.Defender.SecurityCenter")&&AppIconCache.NotificationIdentity("Microsoft.Windows.SecHealthUI_cw5n1h2txyewy!SecHealthUI")&&!AppIconCache.NotificationIdentity("shell:AppsFolder\\other")&&!AppIconCache.NotificationIdentity("..\\other")&&!AppIconCache.NotificationIdentity("https://example.com/icon.png"));
        int identityReads=0;var snapshot=new ExternalNotificationSnapshot<uint>(id=>{identityReads++;return id;});
        test("The first notification snapshot is a baseline; later snapshots report only new ids",snapshot.Observe(new uint[]{1,2}).Count==0&&snapshot.Observe(new uint[]{1,2,3}).SequenceEqual(new uint[]{3}));
        var unchanged=Enumerable.Range(1,64).Select(i=>(uint)i).ToArray();snapshot.Reset();snapshot.Observe(unchanged);snapshot.Observe(unchanged);identityReads=0;
        bool idleEmpty=true;
        for(int i=0;i<40;i++)idleEmpty&=ReferenceEquals(snapshot.Observe(unchanged),Array.Empty<uint>());
        test("Idle notification polling examines each ID once and shares the empty result",idleEmpty&&identityReads==unchanged.Length*40);
        test("Notification snapshot deletion, ID reappearance and reset preserve baseline semantics",snapshot.Observe(new uint[]{1,2}).Count==0&&snapshot.Observe(new uint[]{2,4,1,3}).SequenceEqual(new uint[]{4,3})&&ResetBaseline());
        bool ResetBaseline(){snapshot.Reset();return snapshot.Observe(new uint[]{5,6}).Count==0&&snapshot.Observe(new uint[]{5,6,7}).SequenceEqual(new uint[]{7});}
        IEnumerable<uint> FailedSnapshot(){yield return 8;throw new InvalidOperationException("Synthetic enumeration failure");}
        bool failedSnapshotRejected=false;try{snapshot.Observe(FailedSnapshot());}catch(InvalidOperationException){failedSnapshotRejected=true;}
        test("A failed notification snapshot does not forget known IDs or consume unseen IDs",failedSnapshotRejected&&snapshot.Observe(new uint[]{5,6,7,8,8}).SequenceEqual(new uint[]{8,8})&&snapshot.Observe(new uint[]{5,6,7,8}).Count==0);
        var retry=new ExternalNotificationRetry();bool firstLogged=retry.Failed("a",now);var firstDelay=retry.Delay;int repeats=0;
        for(int i=1;i<=20;i++)if(retry.Failed("a",now.AddMinutes(i)))repeats++;
        test("A refused notification read is logged once and retried less often, up to a minute",firstLogged&&repeats==0&&firstDelay==TimeSpan.FromSeconds(3)&&retry.Delay==TimeSpan.FromMinutes(1));
        test("Another error, or the same one an hour later, is logged again",retry.Failed("b",now.AddMinutes(21))&&!retry.Failed("b",now.AddMinutes(22))&&retry.Failed("b",now.AddMinutes(82)));
        retry.Succeeded();test("A successful read returns to the normal pace",retry.Delay==TimeSpan.FromMilliseconds(1500));
        var payloads=new ExternalNotificationSnapshot<(uint Id,string Title)>(item=>item.Id);
        test("Unchanged notification IDs stay suppressed, while reappearing IDs deliver the current payload",payloads.Observe(new[]{(1u,"Initial")}).Count==0&&payloads.Observe(new[]{(1u,"Edited")}).Count==0&&payloads.Observe(Array.Empty<(uint,string)>()).Count==0&&payloads.Observe(new[]{(1u,"Reposted")}).SequenceEqual(new[]{(1u,"Reposted")}));
        var night=new Settings{NotificationDelivery="Notch",ExternalNotifications=true,NotificationsSnoozedUntil=now.AddHours(1)};var quiet=new InternalNotifications();
        quiet.Post(night,new("external","Late message","x",null,"Telegram",""),false,_=>{},now);
        test("Quiet hours keep other apps silent unless allowed",quiet.Count==0 && quiet.History.Count==1);
        night.ExternalNotificationQuietHours=true;quiet.Post(night,new("external","Allowed","y",null,"Telegram",""),false,_=>{},now);
        test("Show during quiet hours lets other apps pop up",quiet.Count==1 && !quiet.CurrentDisplayed);
        quiet.MarkDisplayed();test("A shown banner is not shown again",quiet.CurrentDisplayed);
        test("Banner lifetime stays short and readable",OverlayWindow.BannerSeconds(new Settings{NotificationSeconds=30})==30 && OverlayWindow.BannerSeconds(new Settings{NotificationSeconds=2})==4);
        var tester=new InternalNotifications();int toWindows=0;
        tester.Post(new Settings{NotificationDelivery="Off",NotifyFailures=false,NotificationsSnoozedUntil=now.AddHours(1)},new("test","Test notification","x",null,"MayBi"),false,_=>toWindows++,now);
        test("A test notification always reaches the dock and the center",tester.Count==1 && tester.History.Count==1 && toWindows==0);
        tester.Post(new Settings(),new("test","Test","x",null,"MayBi"),true,_=>toWindows++,now);
        test("A hidden dock sends the test to Windows instead",toWindows==1);
        test("Avatars without a logo use a stable initial and colour",NoticeAvatar.Initial(" telegram")=="T" && NoticeAvatar.Initial("")=="?" && NoticeAvatar.Color("Claude")==NoticeAvatar.Color("claude"));
        test("Relative times read naturally",NotificationCenterText.Ago(now,now.AddSeconds(-20))=="Just now" && NotificationCenterText.Ago(now,now.AddMinutes(-5))=="5 min ago" && NotificationCenterText.Ago(now,now.AddHours(-3))=="3 h ago");

        var repeated=new InternalNotifications();int changes=0;
        repeated.Changed+=()=>changes++;
        var identical=new InternalNotice("timer","Same title","Same message");
        repeated.Post(notch,identical,false,_=>{},now);
        repeated.Post(notch,identical,false,_=>{},now.AddSeconds(1));
        long firstRevision=repeated.CurrentRevision;
        repeated.MarkDisplayed();
        test("Displaying one of two identical notices marks only its own history entry and refreshes unread badges",repeated.Unread==1 && repeated.History[1].Read && !repeated.History[0].Read && changes==3);
        repeated.MarkDisplayed();test("Reopening the same notice does not republish or mark another entry",changes==3 && repeated.Unread==1);
        repeated.Dismiss();test("Successive identical notice payloads have distinct popup revisions",firstRevision!=repeated.CurrentRevision);
        repeated.MarkDisplayed();test("The second identical notification can be read independently",repeated.Unread==0);

        var merged=new InternalNotifications();
        void Download(string file,int seconds)=>merged.Post(notch,new("downloads","Download ready","Fixture",new[]{file}),false,_=>{},now.AddSeconds(seconds));
        Download("a",0);Download("b",1);merged.MarkDisplayed();
        test("A grouped download popup marks its matching merged history entry read",merged.Count==1 && merged.History.Single().Notice.Files!.SequenceEqual(new[]{"a","b"}) && merged.Unread==0);
        Download("c",2);merged.MarkDisplayed();
        test("Reopening a frozen download popup leaves the later arrival unread",merged.Count==2 && merged.Unread==1 && merged.Current!.Files!.SequenceEqual(new[]{"a","b"}));
        merged.Dismiss();merged.MarkDisplayed();test("Displaying the later download reads the updated history group",merged.Unread==0);

        var timed=new InternalNotifications();
        timed.Post(notch,new("timer","First",""),false,_=>{},now);
        timed.Post(notch,new("timer","Second",""),false,_=>{},now.AddSeconds(1));
        timed.Tick(now.AddSeconds(13),false,12);timed.Tick(now.AddSeconds(14),false,12);
        test("A queued alert gets a full lifetime even when its predecessor times out",timed.Count==1 && timed.Current!.Title=="Second");
        timed.Tick(now.AddSeconds(26),false,12);test("The successor expires after its own lifetime",timed.Count==0 && timed.History.Count==2);

        var places=new Settings{NotificationDelivery="Notch",NoticePlaces=new(){["timer"]="Card",["update"]="Nowhere",["focus"]="Moon",["other"]="Card"}};places.Normalize();
        test("Unknown places and kinds of alerts are dropped",places.NoticePlaces.Count==2 && NoticeLook.Place(places,new("timer","",""))==NoticeLook.Card && NoticeLook.Place(places,new("focus","",""))==NoticeLook.Island);
        var rules=new Settings{NotificationDelivery="Notch",ExternalNotifications=true,ExternalNotificationPopup=false,ExternalNotificationPlaces=new(){["Telegram"]="Card",["Mail"]="List",["Other"]="Moon"}};rules.Normalize();
        InternalNotice From(string program)=>new("external","Title","Text",null,program,"");
        var ruled=new InternalNotifications();ruled.Post(rules,From("telegram"),false,_=>{},now);ruled.Post(rules,From("Other"),false,_=>{},now);
        test("A program with its own place pops up there even when the rest stay in the list",ruled.Count==1&&ruled.History.Count==2&&rules.ExternalNotificationPlaces.Count==2&&NoticeLook.Place(rules,From("TELEGRAM"))==NoticeLook.Card);
        rules.ExternalNotificationPopup=true;ruled.Clear();ruled.Post(rules,From("Mail"),false,_=>{},now);
        test("A program sent to the list never pops up",ruled.Count==0&&ruled.Unread==3);
        var warned=new InternalNotifications();var hush=new Settings{NotificationDelivery="Notch",NotificationsSnoozedUntil=now.AddHours(1)};
        warned.Post(hush,new("smart-warning","Low disk","",Reason:"disk:C:"),false,_=>{},now);int kept=warned.Count;hush.SmartWarningsFollowQuiet=false;warned.Post(hush,new("smart-warning","Low disk","",Reason:"disk:C:"),false,_=>{},now);
        test("Smart warnings stay silent in quiet hours unless told otherwise",kept==0&&warned.Count==1);
        var silent=new InternalNotifications();silent.Post(places,new("updates","New version",""),false,_=>{},now);
        test("An alert sent nowhere stays in the list without a popup",silent.Count==0 && silent.Unread==1);
        test("Alert looks fall back to the first one",NoticeLook.Normalize("Neon")==NoticeLook.Glow && NoticeLook.Normalize("Line")==NoticeLook.Line);
        var disk=new InternalNotice("smart-warning","Low","",Reason:"disk:C:\\");
        test("A warning names its reason and what it is about",NoticeLook.Reason(disk)=="disk" && NoticeLook.Subject(disk)=="C:\\" && NoticeLook.For(disk).Icon=="drive" && NoticeLook.Subject(new("timer","","",Reason:"timer:"))=="");
        InternalNotice App(string source)=>new("external","Anna","Hello",null,source,"id");
        test("Only a messenger shows a person",NoticeLook.Messenger(App("Telegram Desktop")) && NoticeLook.Messenger(App("Microsoft Teams")) && !NoticeLook.Messenger(App("SignalRGB")) && !NoticeLook.Messenger(App("Online Shop")));
        var spoken=new InternalNotifications();InternalNotice copied=new("failure","File copied","x",Reason:InternalNotifications.PlainMessage),broken=new("failure","Could not copy file","x");
        spoken.Post(new Settings{NotifyFailures=false},broken,false,_=>{},now);spoken.Post(new Settings{NotifyFailures=false},copied,false,_=>{},now);
        test("Turning failure alerts off keeps ordinary messages",spoken.Count==1&&spoken.History.Count==1&&spoken.Current==copied);
        spoken.Clear();var noErrors=new Settings{NoticePlaces=new(){["error"]="Nowhere"}};spoken.Post(noErrors,broken,false,_=>{},now);spoken.Post(noErrors,copied,false,_=>{},now);
        test("Failures sent nowhere wait in the list while ordinary messages still appear",spoken.Count==1&&spoken.Current==copied&&spoken.History.Count==3);
        spoken.Clear();spoken.Post(new Settings{NotificationDelivery="Off"},copied,false,_=>{},now);
        test("Alerts turned off altogether silence ordinary messages too",spoken.Count==0);
        test("Ordinary messages keep the look they had",NoticeLook.For(copied)==NoticeLook.For(broken));
        CalendarEvent Meeting(int minutes)=>new(){Id="meeting",Title="Meeting",Start=now.AddMinutes(minutes),End=now.AddMinutes(minutes+30)};
        var reminders=new EventReminders();var day=new[]{Meeting(20)};
        test("An event is announced once, fifteen minutes ahead",reminders.Due(day,now)==null && reminders.Due(day,now.AddMinutes(5))!=null && reminders.Due(day,now.AddMinutes(6))==null);
        reminders.Later("meeting");
        test("Remind me later repeats it closer to the start",reminders.Due(day,now.AddMinutes(10))==null && reminders.Due(day,now.AddMinutes(15))!=null && reminders.Due(day,now.AddMinutes(16))==null && reminders.Due(day,now.AddMinutes(25))==null);
    }
}
