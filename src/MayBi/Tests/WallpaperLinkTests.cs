using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Threading;
using MayBi.WallpaperWeb;

namespace MayBi;

internal static class WallpaperLinkTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        // Failures reach the controller through its dispatcher.
        static void Pump()
        {
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,()=>frame.Continue=false);
            Dispatcher.PushFrame(frame);
        }
        static WallpaperEntry Link(string address,string picture="")=>new(){Path=address,Kind=WallpaperLibraryService.Kind(address),Name="Site",PreviewPath=picture};
        test("A wallpaper link takes only plain web addresses and keeps pages away from the home network",()=>
        {
            string? Open(string? text)=>LinkPolicy.Parse(text)?.AbsoluteUri;
            Assert(Open(" clouds.example/live ")=="https://clouds.example/live"&&Open("http://a.example/?x=1#y")=="http://a.example/?x=1#y"&&Open("localhost:8123/panel")=="https://localhost:8123/panel"&&Open("http://192.168.1.5/")=="http://192.168.1.5/","A usable address was refused.");
            foreach(string? bad in new[]{null,""," ","word","file:///C:/Windows/win.ini",@"C:\pages\index.html",@"\\server\share\a.html","javascript:alert(1)","data:text/html,x","about:blank","edge://settings","ftp://a.example/","mailto:a@b.example","https://user:pass@a.example/","https://a.example/a b","https://","maybi://setup","https://wallpaper.local/player","https://a.example/"+new string('a',LinkPolicy.MaximumLength)})
                Assert(Open(bad)==null,"An address was accepted: "+bad);
            var video=new Uri("https://www.youtube.com/watch?list=x&v=abcdefghi_1&t=5");
            Assert(LinkPolicy.YouTubeId(video)=="abcdefghi_1"&&LinkPolicy.YouTubeId(new("https://youtu.be/abcdefghi_1?t=3"))=="abcdefghi_1"&&LinkPolicy.YouTubeId(new("https://youtube.com/shorts/abcdefghi_1"))=="abcdefghi_1","A YouTube video was not recognised.");
            Assert(LinkPolicy.YouTubeId(new("https://youtube.com.example.org/watch?v=abcdefghi_1"))==null&&LinkPolicy.YouTubeId(new("https://www.youtube.com/watch?v=\"><b>aaaaa"))==null&&LinkPolicy.YouTubeId(new("https://www.youtube.com/"))==null,"A foreign page or a damaged id became a YouTube video.");
            Assert(LinkPolicy.IsVideo(video)&&LinkPolicy.IsVideo(new("https://a.example/sea.MP4?x=1"))&&!LinkPolicy.IsVideo(new("https://a.example/page.html")),"Videos and sites were mixed up.");
            string rules=LinkPolicy.ResolverRules(new("https://a.example/"));
            foreach(string host in new[]{"localhost","127.*.*.*","192.168.*.*","10.*.*.*","172.16.*.*","172.31.*.*","::1"})Assert(rules.Contains("MAP "+host+" ~NOTFOUND"),"A page can reach "+host);
            Assert(!rules.Contains("172.32.")&&LinkPolicy.ResolverRules(new("http://192.168.1.5:8123/")).StartsWith("EXCLUDE 192.168.1.5, ",StringComparison.Ordinal),"The user's own address was closed.");
            // IPv6 home addresses are closed, while sites whose names start the same way stay open.
            Assert(rules.Contains("MAP [fc* ~NOTFOUND")&&rules.Contains("MAP [fd* ~NOTFOUND")&&!rules.Contains("MAP fc")&&!rules.Contains("MAP fd"),"A site whose name starts with fc or fd is closed.");
            var here=new Uri("https://a.example/live");
            Assert(LinkPolicy.MayNavigate("https://b.example/",null)&&LinkPolicy.MayNavigate("https://a.example/live?2",here)&&LinkPolicy.MayNavigate("https://www.a.example/",here)&&!LinkPolicy.MayNavigate("https://b.example/",here)&&!LinkPolicy.MayNavigate("https://nota.example/",here)&&!LinkPolicy.MayNavigate("file:///C:/",null)&&!LinkPolicy.MayNavigate("about:blank",here),"A page may leave its site.");
            Assert(LinkPolicy.Temporary("Disconnected")&&LinkPolicy.Temporary("HTTP 503")&&!LinkPolicy.Temporary("HTTP 404")&&!LinkPolicy.Temporary("CertificateIsInvalid"),"Lasting and passing failures were mixed up.");
        });
        test("A link becomes a library wallpaper with the usual pauses, sound and recovery",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string picture=files.File("site.jpg");
            var settings=new Settings{WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false,WallpaperPauseGames=true};
            var desktop=new WallpaperTests.FakeDesktop();
            using var manager=new WallpaperController(settings,_=>{},desktop,runtimeStatusPath:Path.Combine(files.Directory,"wallpaper-runtime.json"));
            var entry=manager.AddLink(new("https://clouds.example/live","Живые облака",picture,false));
            Assert(entry is {Kind:"Web",Name:"Живые облака",Path:"https://clouds.example/live"}&&entry.AddedAt!=null&&manager.AddLink(new("https://clouds.example/live","Again",picture,false))==entry&&settings.WallpaperLibrary.Count==1,"The link was not added once.");
            var loaded=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;loaded.Normalize();
            Assert(loaded.WallpaperLibrary.Single() is {Kind:"Web",Path:"https://clouds.example/live"},"The link did not survive a restart.");
            loaded.WallpaperLibrary[0].Path="file://server/page.html";loaded.Normalize();
            Assert(!WallpaperLink.IsLink(loaded.WallpaperLibrary[0]),"A file address became a link.");
            Assert(WallpaperController.ReadProperties(Link("https://a.example/data.json")).Count==0&&WallpaperMetadata.Read(entry).Bytes==0,"The address was read as a file.");
            manager.Apply(entry,[desktop.Displays[0]],"Fill",.4,null,.9,3);
            var page=desktop.Web.Single();page.Opened=true;
            Assert(page.Entry=="https://clouds.example/live"&&page is {Volume:.4,Brightness:.9,Blur:3}&&settings.WallpaperAssignments.Single().NativeWebApproved,"The page did not open with its own look.");
            manager.GameScreen=()=>System.Drawing.Rectangle.Empty;manager.Tick();Assert(page.Paused,"The page kept working during a game.");
            manager.GameScreen=()=>null;manager.Tick();Assert(!page.Paused,"The page did not go on after the game.");
            Assert(WallpaperRotationPolicy.Pool(settings,false).Contains(entry),"A link was left out of changing wallpapers.");
            manager.Remove(entry);Assert(page.Disposed&&settings.WallpaperLibrary.Count==0,"Removing the link left its page open.");
        });
        test("A site without the internet is tried again quietly until it answers",()=>
        {
            using var files=new WallpaperTests.Fixture();
            var settings=new Settings{WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false,WallpaperPauseGames=false};
            string picture=Path.Combine(files.Directory,"site.png");File.WriteAllBytes(picture,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg=="));
            var entry=Link("https://clouds.example/live",picture);settings.WallpaperLibrary.Add(entry);
            var desktop=new WallpaperTests.FakeDesktop();var logged=new List<Exception>();
            using var manager=new WallpaperController(settings,logged.Add,desktop,runtimeStatusPath:Path.Combine(files.Directory,"wallpaper-runtime.json"));
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);manager.Clock=()=>now;
            void Lose(string reason){desktop.Web.Last().Failed!(new WallpaperLinkException(reason));Pump();}
            void Wait(TimeSpan time){now+=time;manager.Tick();}
            manager.Apply(entry,[desktop.Displays[0]],"Fill",0);
            // Far more often than an ordinary wallpaper may fail.
            for(int i=0;i<12;i++)
            {
                Lose("Disconnected");Assert(manager.Status==WallpaperController.WaitingSiteStatus&&manager.Recovering,"MayBi gave the site up.");
                Wait(TimeSpan.FromSeconds(5));Assert(desktop.Web.Count==i+1,"The site was tried again without a pause.");
                Wait(WallpaperController.SiteDelays[^1]);Assert(desktop.Web.Count==i+2,"The site was not tried again.");
            }
            Assert(logged.Count==1,"Every try was written to the log.");
            Assert(desktop.Covers.Count==1,"The site's picture was not shown once while waiting: "+desktop.Covers.Count);
            Lose("Timeout");desktop.Network=false;int tries=desktop.Web.Count;
            desktop.Displays[0]=desktop.Displays[0] with{Bounds=new(0,0,1280,720)};manager.RefreshDisplays();
            Assert(desktop.Covers.Count==2&&manager.Recovering,"The picture did not follow the new screen size.");
            for(int i=0;i<20;i++)Wait(TimeSpan.FromMinutes(1));
            Assert(desktop.Web.Count==tries,"A browser was started without any network.");
            desktop.Network=true;Wait(TimeSpan.FromMinutes(1));Assert(desktop.Web.Count==tries+1,"The site did not come back with the network.");
            desktop.Web.Last().Opened=true;Wait(TimeSpan.FromSeconds(1));
            Assert(manager.Status==WallpaperController.RestoredStatus&&!manager.Recovering,"The answering site still counts as lost: "+manager.Status);
            manager.Apply(entry,[desktop.Displays[0]],"Fill",0);tries=desktop.Web.Count;
            Lose("HTTP 404");Wait(TimeSpan.FromHours(1));
            Assert(desktop.Web.Count==tries&&!manager.Recovering&&manager.Status!=WallpaperController.WaitingSiteStatus,"A page that does not exist was tried again.");
        });
        test("Each site, scene and video keeps its own look and changes it without a restart",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string renderer=files.File(WallpaperSceneHost.Executable);files.File("scene.pkg");
            var scene=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.pkg\",\"general\":{\"properties\":{\"rain\":{\"type\":\"bool\",\"text\":\"Rain\",\"value\":true}}}}"));
            var site=Link("https://clouds.example/live");var photo=new WallpaperEntry{Path=files.File("photo.png"),Kind="Image"};
            var settings=new Settings{WallpaperLibrary=[site,scene,photo],WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false,WallpaperPauseGames=false,WallpaperVolume=50};
            var desktop=new WallpaperTests.FakeDesktop();
            using var manager=new WallpaperController(settings,_=>{},desktop,new WallpaperEngineClient(_=>{},_=>false));
            var left=new[]{desktop.Displays[0]};
            Assert(manager.SupportsAppearance(site,left),"Sites have no brightness.");
            manager.Apply(site,left,"Fill",.2);var page=desktop.Web.Single();page.Opened=true;
            manager.Adjust(site,left,brightness:.9);manager.Adjust(site,left,blur:4,volume:.6);
            Assert(desktop.Web.Count==1&&page is {Brightness:.9,Blur:4,Volume:.3}&&settings.WallpaperAssignments.Single() is {Brightness:.9,Blur:4,Volume:.6},"The site was restarted or lost a setting.");
            manager.Adjust(site,[desktop.Displays[1]],brightness:.5);
            Assert(page.Brightness==.9&&manager.FindPreferences(site,[desktop.Displays[1]])!.Brightness==.5&&settings.WallpaperAssignments.Count==1,"Another display changed this one or got a wallpaper.");
            manager.ApplyNativeScene(scene,left,"Fill",renderer,"");manager.Tick();
            var drawn=desktop.Scenes.Single().Surface;drawn.LiveProperties=true;
            manager.Adjust(scene,left,brightness:.7,blur:2);
            manager.ApplySelectedProperties(scene,left,new Dictionary<string,JsonElement>{["rain"]=JsonSerializer.SerializeToElement(false)});
            Assert(desktop.Scenes.Count==1&&drawn is {Brightness:.7,Blur:2}&&drawn.Updates.Single()["rain"].ValueKind==JsonValueKind.False,"The scene was restarted for its own settings.");
            var own=manager.FindPreferences(scene,left)!;
            Assert(own is {Brightness:.7,Blur:2}&&!own.Properties["rain"].GetBoolean()&&manager.FindPreferences(site,left) is {Brightness:.9,Blur:4,Volume:.6},"One wallpaper took the look of another.");
            bool refused=false;try{manager.Adjust(photo,left,brightness:.5);}catch(NotSupportedException){refused=true;}Assert(refused,"A photo pretended to change live.");
        });
        test("Recent wallpapers come back with their own look and forget nothing on the screen",()=>
        {
            using var files=new WallpaperTests.Fixture();
            var a=WallpaperLibraryService.Import(files.File("a.mp4"));var b=WallpaperLibraryService.Import(files.File("b.mp4"));var site=Link("https://clouds.example/live");
            var settings=new Settings{WallpaperLibrary=[a,b,site],WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false};
            var desktop=new WallpaperTests.FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);manager.Clock=()=>now;var left=new[]{desktop.Displays[0]};
            string Strip()=>string.Join(",",manager.Recent().Select(item=>(item.Current?"*":"")+item.Entry.Name));
            Assert(Strip()=="","The strip was not empty at first.");
            manager.Apply(site,left,"Fill",.3,null,.8,2);now=now.AddDays(1);manager.Apply(a,left,"Fit",.5,null,.6,0,1.25);now=now.AddDays(1);manager.Apply(b,left,"Fill",0);
            Assert(Strip()=="*b,a,Site"&&manager.Recent()[1].At==now&&manager.Recent()[2].At==now.AddDays(-1),"The order or the moment is wrong: "+Strip());
            manager.PutBack(site,left);
            Assert(Strip()=="*Site,b,a"&&desktop.Web.Last() is {Volume:.3,Brightness:.8,Blur:2},"The site came back without its look: "+Strip());
            manager.PutBack(a,left);Assert(desktop.Videos.Last() is {Placement:"Fit",Volume:.5,Brightness:.6,Speed:1.25}&&settings.WallpaperRecent.Count==3,"The video came back without its look or twice.");
            manager.Apply(b,[desktop.Displays[1]],"Fill",0);Assert(Strip()=="*a,*b,Site","Two displays are not both current: "+Strip());
            File.Delete(a.Path);bool lost=false;try{manager.PutBack(a,left);}catch(FileNotFoundException){lost=true;}
            Assert(lost&&!desktop.Videos.Last(v=>v.Placement=="Fit").Disposed&&Strip()=="*a,*b,Site","A deleted file took the present wallpaper away.");
            manager.ClearRecent();Assert(Strip()=="*a,*b","Clearing kept old wallpapers or lost the ones on the screens: "+Strip());
            manager.Stop();Assert(Strip()=="a,b","A stopped video still counts as shown.");
            manager.Remove(b);Assert(Strip()=="a","A removed wallpaper stayed in the strip.");
            settings.WallpaperRecent=[new(){EntryId="gone"},null!,new(){EntryId=a.Id},new(){EntryId=a.Id}];settings.Normalize();
            Assert(settings.WallpaperRecent.Single().EntryId==a.Id,"Damaged history was kept.");
            for(int i=0;i<40;i++)WallpaperRecentPolicy.Touch(settings.WallpaperRecent,"id"+i,now);
            Assert(settings.WallpaperRecent.Count==WallpaperRecentPolicy.Maximum&&settings.WallpaperRecent[0].EntryId=="id39","The history has no limit.");
        });
        test("Recent wallpapers are dated like the mockup",()=>
        {
            try
            {
                Localization.Configure(new Settings{UiLanguage="ru"});
                var now=new DateTime(2026,12,23,10,0,0);
                string At(int day,int hour=12,int month=12,int year=2026)=>WallpaperRecentPolicy.Label(new DateTime(year,month,day,hour,0,0),false,now);
                Assert(WallpaperRecentPolicy.Label(now,true,now)=="Сейчас"&&At(23,0)=="Сегодня"&&At(22,23)=="Вчера"&&At(21)=="Понедельник"&&At(20)=="20 декабря"&&At(18)=="18 декабря","The labels differ from the mockup: "+At(21)+", "+At(18));
                Assert(At(18,12,12,2025)=="18 декабря 2025"&&WallpaperRecentPolicy.Label(null,false,now)=="","An old or unknown date is unclear.");
                Localization.Configure(new Settings{UiLanguage="en"});
                Assert(At(21)=="Monday"&&At(18)=="December 18","The English labels are wrong: "+At(18));
            }
            finally{Localization.Configure(new Settings());}
        });
        test("An older settings copy keeps the recent wallpapers",()=>
        {
            using var files=new WallpaperTests.Fixture();var store=new Store(files.Directory);
            var site=Link("https://clouds.example/live");
            var older=System.Text.Json.Nodes.JsonNode.Parse(JsonSerializer.Serialize(new Settings{Width=344,WallpaperLibrary=[site]}))!.AsObject();
            older.Remove(nameof(Settings.WallpaperRecent));
            File.WriteAllText(Path.Combine(files.Directory,"preference-backup.json"),older.ToJsonString());
            var settings=new Settings{WallpaperLibrary=[site],WallpaperRecent=[new(){EntryId=site.Id,At=new DateTime(2026,12,1,0,0,0,DateTimeKind.Utc)}]};
            var restored=PreferenceReset.RestoreCandidate(store,settings);
            Assert(restored.Width==344&&restored.WallpaperRecent.Single().EntryId==site.Id,"The copy was refused or emptied the strip.");
            Assert(!CustomizationProfile.CustomizationKeys.Contains(nameof(Settings.WallpaperRecent)),"The history leaves the computer with a shared setup.");
        });
    }
}
