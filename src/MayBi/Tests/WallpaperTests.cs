using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class WallpaperTests
{
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        WorkshopSceneMediaTests.Run(test);WallpaperRenderTests.Run(test);WallpaperParallaxTests.Run(test);WallpaperLinkTests.Run(test);
        test("Windows lock picture is rewritten only for a new wallpaper and lock state is read from Windows",()=>
        {
            var monitor=new WallpaperMonitor("DISPLAY1","Main",0,new System.Drawing.Rectangle(0,0,1920,1080),true);
            var entry=new WallpaperEntry{Id="a",Path=@"C:\W\a.mp4",Kind="Video"};
            var first=new LiveLockSurface(monitor,null,"Fill",entry,12.5);
            Assert(LiveLockScreen.LockFrameKey(first)==LiveLockScreen.LockFrameKey(first with{PositionSeconds=40}),"A later frame of the same video counted as a new wallpaper.");
            Assert(LiveLockScreen.LockFrameKey(first)!=LiveLockScreen.LockFrameKey(first with{Entry=new WallpaperEntry{Id="b",Path=@"C:\W\b.mp4",Kind="Video"}}),"A new wallpaper kept the old lock picture.");
            Assert(LiveLockScreen.LockFrameKey(first)!=LiveLockScreen.LockFrameKey(first with{Placement="Fit"}),"A new placement kept the old lock picture.");
            Assert(LiveLockScreen.LockFrameKey(first with{Entry=null})=="","A screen without a wallpaper produced a key.");
            Assert(SessionLockState.Interpret(0)==true&&SessionLockState.Interpret(1)==false&&SessionLockState.Interpret(-1)==null,"Session lock flags were misread.");
        });
        test("Wallpaper playlist takes favourites, skips unapproved web pages and never repeats in a row",()=>
        {
            var settings=new Settings();
            WallpaperEntry E(string id,string kind,bool fav=false)=>new(){Id=id,Name=id,Path="C:\\"+id,Kind=kind,Favorite=fav};
            settings.WallpaperLibrary=[E("a","Image"),E("b","Video"),E("c","Web"),E("d","Engine"),E("e","Image")];
            var pool=WallpaperRotationPolicy.Pool(settings,engineReady:false,exists:_=>true);
            Assert(pool.Select(e=>e.Id).SequenceEqual(new[]{"a","b","e"}),"The playlist took an unapproved web page or a scene without Wallpaper Engine.");
            settings.WallpaperProfiles=[new WallpaperAssignment{EntryId="c",NativeWebApproved=true}];
            Assert(WallpaperRotationPolicy.Pool(settings,true,_=>true).Count==5,"An approved web page or a ready scene was left out.");
            settings.WallpaperLibrary[1].Favorite=true;settings.WallpaperLibrary[4].Favorite=true;
            pool=WallpaperRotationPolicy.Pool(settings,false,_=>true);
            Assert(pool.Select(e=>e.Id).SequenceEqual(new[]{"b","e"}),"Favourites only did not narrow the playlist.");
            Assert(WallpaperRotationPolicy.Next(pool,"b",false,new Random(1))!.Id=="e"&&WallpaperRotationPolicy.Next(pool,"e",false,new Random(1))!.Id=="b","Order did not wrap around.");
            var random=new Random(7);
            for(int i=0;i<50;i++)Assert(WallpaperRotationPolicy.Next(pool,"e",true,random)!.Id!="e","Random order repeated the current wallpaper.");
            Assert(WallpaperRotationPolicy.Next([pool[0]],"b",true,random)==null,"A one-wallpaper playlist changed to itself.");
            var (placement,speed)=WallpaperRotationPolicy.Look(E("v","Video"),new WallpaperAssignment{Placement="Tile",Speed=1.5});
            Assert(placement=="Fill"&&speed==1.5,"A video took a placement videos cannot use.");
            Assert(WallpaperRotationPolicy.Look(E("i","Image"),new WallpaperAssignment{Placement="Tile",Speed=1.5})==("Tile",1),"An image kept a video speed.");
        });
        test("A wallpaper playlist plays its own list in order, forward and back",()=>
        {
            var settings=new Settings();
            // Normalize reads the kind from the file name, so the names carry real endings.
            WallpaperEntry E(string id,string file)=>new(){Id=id,Name=id,Path="C:\\"+file,Kind=WallpaperLibraryService.Kind(file)};
            settings.WallpaperLibrary=[E("a","a.png"),E("b","b.png"),E("c","c.png"),E("scene","scene.json")];settings.WallpaperLibrary[0].Favorite=true;
            settings.WallpaperPlaylists=[new(){Id="evening",Name=" Вечер ",EntryIds=["c","scene","gone","a","c"]},new(){Id="empty"},null!];
            settings.WallpaperPlaylist="evening";settings.WallpaperNight="b";settings.WallpaperDay="gone";settings.WallpaperRotateMode="?";settings.WallpaperNightHour=40;settings.Normalize();
            Assert(settings.WallpaperPlaylists.Count==2&&settings.WallpaperPlaylists[0].Name=="Вечер"&&settings.WallpaperPlaylists[0].EntryIds.SequenceEqual(new[]{"c","scene","a"}),"Repeated or removed wallpapers stayed in a playlist.");
            Assert(settings.WallpaperNight=="b"&&settings.WallpaperDay==""&&settings.WallpaperRotateMode=="Interval"&&settings.WallpaperNightHour==23,"Parts of the day were not repaired.");
            string Ids(bool scene)=>string.Join(",",WallpaperRotationPolicy.Pool(settings,false,_=>true,_=>scene).Select(e=>e.Id));
            Assert(Ids(false)=="c,a"&&Ids(true)=="c,scene,a","The playlist lost its order or a scene MayBi can play.");
            var pool=WallpaperRotationPolicy.Pool(settings,false,_=>true);
            var shown=new Stack<string>();shown.Push("c");shown.Push("b");
            Assert(WallpaperRotationPolicy.Previous(pool,"a",shown)!.Id=="c"&&shown.Count==0,"Stepping back did not return to the wallpaper shown before.");
            Assert(WallpaperRotationPolicy.Previous(pool,"c",shown)!.Id=="a","Stepping back from the first wallpaper did not wrap around.");
            settings.WallpaperPlaylist="empty";Assert(Ids(true)=="","An empty playlist played the library.");
            settings.WallpaperPlaylist="gone";settings.Normalize();Assert(settings.WallpaperPlaylist==""&&Ids(true)=="a","A removed playlist did not return to the library.");
        });
        test("Parts of the day change at their hours and go around midnight",()=>
        {
            var settings=new Settings{WallpaperMorning="m",WallpaperEvening="e",WallpaperNight="n"};
            string At(int hour)=>WallpaperRotationPolicy.DayPart(settings,new DateTime(2026,1,1,hour,59,0)).Part;
            Assert(At(5)=="Night"&&At(6)=="Morning"&&At(10)=="Morning"&&At(11)=="Day"&&At(18)=="Evening"&&At(22)=="Evening"&&At(23)=="Night"&&At(0)=="Night","A part of the day starts at the wrong hour.");
            Assert(WallpaperRotationPolicy.DayPart(settings,new DateTime(2026,1,1,20,0,0)).EntryId=="e","The wrong wallpaper was chosen.");
            settings.WallpaperNightHour=1;
            Assert(At(0)=="Evening"&&At(1)=="Night"&&At(5)=="Night"&&At(6)=="Morning","A night that starts after midnight was misread.");
        });
        test("Games pause live wallpapers on their own switch, only on the game's screen when asked",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("video.mp4"));
            var settings=new Settings{WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false,WallpaperPauseGames=true};settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(video,desktop.Displays,"Fill",0);
            Rectangle? game=null;manager.GameScreen=()=>game;
            bool[] Paused(){manager.Tick();return desktop.Videos.Select(v=>v.Paused).ToArray();}
            Assert(Paused().SequenceEqual(new[]{false,false}),"Wallpapers were paused without a game.");
            game=desktop.Displays[1].Bounds;Assert(Paused().SequenceEqual(new[]{false,true}),"The game did not pause exactly its own screen.");
            settings.WallpaperPausePerMonitor=false;Assert(Paused().SequenceEqual(new[]{true,true}),"One paused screen did not pause all.");
            settings.WallpaperPausePerMonitor=true;game=Rectangle.Empty;Assert(Paused().SequenceEqual(new[]{true,true}),"The Gaming mode left a wallpaper moving.");
            settings.WallpaperPauseGames=false;Assert(Paused().SequenceEqual(new[]{false,false}),"The switch did not let wallpapers move during games.");
            var old=JsonSerializer.Deserialize<Settings>("{\"WallpaperPauseFullscreen\":false}")!;old.Normalize();
            Assert(!old.WallpaperPauseGames,"An older profile that kept wallpapers moving in games now pauses them.");
            old.WallpaperPauseFullscreen=true;Assert(!old.WallpaperPauseGames,"The two pauses are still one switch.");
        });
        test("Wallpaper sound follows the common volume and makes room for other programs",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("video.mp4"));
            var settings=new Settings{WallpaperPauseFullscreen=false,WallpaperPauseMaximized=false,WallpaperPauseGames=false,WallpaperVolume=50};settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);manager.Clock=()=>now;
            manager.Apply(video,[desktop.Displays[0]],"Fill",.8);var surface=desktop.Videos.Single();surface.Opened=true;
            bool Near(double value)=>Math.Abs(surface.Volume-value)<1e-6;
            void Wait(int seconds){for(int i=0;i<seconds;i++){now=now.AddSeconds(1);manager.Tick();}}
            Assert(Near(.4),"The common volume was not applied.");
            desktop.Other=true;Wait(10);Assert(Near(.4),"Sound changed although nothing was asked for.");
            settings.WallpaperOtherAudio="Lower";Wait(2);Assert(Near(.4),"A short sound already lowered the wallpaper.");
            Wait(2);Assert(Near(.12),"The wallpaper did not get quieter.");
            settings.WallpaperOtherAudio="Mute";Wait(1);Assert(Near(0),"The wallpaper was not silenced.");
            desktop.Other=false;Wait(3);Assert(Near(0),"A pause between songs brought the sound back.");
            Wait(4);Assert(Near(.4),"The sound did not come back.");
            settings.WallpaperVolume=0;manager.SettingsChanged();Assert(Near(0),"The common volume at zero left sound on.");
            var parents=new Dictionary<int,int>{[20]=10,[21]=20,[30]=10,[31]=30};
            string Name(int pid)=>pid switch{10=>"MayBi",20 or 21 or 31=>"msedgewebview2",_=>"Teams"};
            Assert(OtherAudioSampler.Own(10,10,parents,Name)&&OtherAudioSampler.Own(21,10,parents,Name),"The wallpaper's own sound counted as another program.");
            Assert(!OtherAudioSampler.Own(30,10,parents,Name)&&!OtherAudioSampler.Own(31,10,parents,Name)&&!OtherAudioSampler.Own(99,10,parents,Name),"A program started from MayBi was not heard.");
        });
        test("The library reads size, orientation, tags, rating and abilities",()=>
        {
            using var files=new Fixture();
            string project="{\"type\":\"scene\",\"file\":\"scene.json\",\"title\":\"City\",\"contentrating\":\"mature\",\"tags\":[\"Cyberpunk\",\"Cyberpunk\",5],\"general\":{\"supportsaudioprocessing\":true,\"properties\":{\"tint\":{\"type\":\"color\",\"value\":\"1 1 1\"}}}}";
            var scene=WallpaperLibraryService.ReadProject(files.File("project.json",project));
            files.File("scene.json","{\"general\":{\"orthogonalprojection\":{\"width\":1080,\"height\":1920}}}");
            var info=WallpaperMetadata.Read(scene);
            Assert(info is {Width:1080,Height:1920,Orientation:"Portrait",Category:"Cyberpunk",Rating:"Mature",Sound:true,Colors:true}&&info.Tags.Count==1&&info.Bytes>0,"A scene was described wrongly: "+info);
            static byte[] Box(string type,params byte[][] parts)
            {
                var body=parts.SelectMany(part=>part).ToArray();var size=new byte[4];
                System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(size,body.Length+8);
                return [..size,..System.Text.Encoding.ASCII.GetBytes(type),..body];
            }
            static byte[] Header(int width,int height,bool turned)
            {
                var data=new byte[84];
                void Put(int at,int value)=>System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(data.AsSpan(at),value);
                if(turned){Put(44,65536);Put(52,-65536);}else{Put(40,65536);Put(56,65536);}
                Put(76,width<<16);Put(80,height<<16);return Box("tkhd",data);
            }
            byte[] Movie(bool turned)=>[..Box("ftyp",new byte[8]),..Box("mdat",new byte[100]),..Box("moov",Box("mvhd",new byte[100]),Box("trak",Header(0,0,false)),Box("trak",Header(3840,2160,turned)))];
            Assert(WallpaperMetadata.VideoSize(new MemoryStream(Movie(false)))==(3840,2160)&&WallpaperMetadata.VideoSize(new MemoryStream(Movie(true)))==(2160,3840),"The video size was misread.");
            Assert(WallpaperMetadata.VideoSize(new MemoryStream(new byte[5]))==(0,0)&&WallpaperMetadata.VideoSize(new MemoryStream(Movie(false)[..150]))==(0,0),"A damaged video got a size.");
            var plain=WallpaperMetadata.Read(new WallpaperEntry{Kind="Video",Path=files.File("broken.mp4")});
            Assert(plain is {Width:0,Orientation:"",Category:"",Rating:"",Sound:false,Colors:false}&&plain.Bytes>0,"A local file took the description of a neighbour.");
        });
        test("Busy computers freeze live wallpapers only after sustained load and resume with margin",()=>
        {
            var policy=new WallpaperBusyPolicy();var t=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
            Assert(!policy.Update(99,85,t)&&!policy.Update(99,85,t.AddSeconds(3)),"A short spike paused the wallpaper.");
            Assert(!policy.Update(40,85,t.AddSeconds(4))&&!policy.Update(99,85,t.AddSeconds(5))&&!policy.Update(99,85,t.AddSeconds(9)),"A dip did not restart the count.");
            Assert(policy.Update(99,85,t.AddSeconds(11)),"Sustained load did not pause.");
            Assert(policy.Update(80,85,t.AddSeconds(30))&&policy.Update(80,85,t.AddSeconds(60)),"Load just under the limit resumed playback.");
            Assert(policy.Update(50,85,t.AddSeconds(61))&&policy.Update(null,85,t.AddSeconds(70))&&!policy.Update(50,85,t.AddSeconds(73)),"Playback did not resume after the load stayed low.");
            policy.Update(99,85,t.AddSeconds(80));policy.Update(99,85,t.AddSeconds(90));
            Assert(!policy.Update(99,0,t.AddSeconds(91)),"Turning the limit off kept the pause.");
            var settings=new Settings{WallpaperPauseBusy=42};settings.NormalizeWallpapers();
            Assert(settings.WallpaperPauseBusy==0,"An unknown limit was kept.");
        });
        test("Clearing the wallpaper cache keeps copies written in the last minute",()=>
        {
            string folder=Path.Combine(Path.GetTempPath(),"maybi-cache-test-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string old=Path.Combine(folder,"old.png"),fresh=Path.Combine(folder,"fresh.png");
                File.WriteAllBytes(old,new byte[10]);File.WriteAllBytes(fresh,new byte[10]);
                File.SetLastWriteTimeUtc(old,DateTime.UtcNow.AddHours(-2));
                int removed=SettingsWindow.ClearWallpaperCache(folder,_=>{});
                Assert(removed==1&&!File.Exists(old)&&File.Exists(fresh),"The cache cleanup removed the wrong files.");
                Assert(SettingsWindow.ClearWallpaperCache(Path.Combine(folder,"missing"),_=>{})==0,"A missing cache folder was not treated as empty.");
            }
            finally{Directory.Delete(folder,true);}
        });
        test("Older wallpaper libraries load unchanged and keep favourites and dates once set",()=>
        {
            var old=System.Text.Json.JsonSerializer.Deserialize<Settings>("{\"WallpaperLibrary\":[{\"Id\":\"a\",\"Name\":\"Old\",\"Path\":\"C:\\\\w.png\",\"Kind\":\"Image\"}]}")!;
            var entry=old.WallpaperLibrary.Single();
            Assert(entry.Name=="Old"&&!entry.Favorite&&entry.AddedAt==null,"An older library entry did not read as before.");
            entry.Favorite=true;entry.AddedAt=new DateTime(2026,12,9,0,0,0,DateTimeKind.Utc);
            var again=System.Text.Json.JsonSerializer.Deserialize<Settings>(System.Text.Json.JsonSerializer.Serialize(old))!.WallpaperLibrary.Single();
            Assert(again.Favorite&&again.AddedAt==entry.AddedAt&&again.Path==entry.Path,"Favourite or date was lost on save.");
        });
        test("Wallpaper lock screen restores the last submitted still without rerendering or rewriting a matching image",()=>
        {
            using var files=new Fixture();
            byte[] image=Enumerable.Range(0,128).Select(i=>(byte)i).ToArray();
            byte[] current=[];
            int sets=0;
            var recovery=new WallpaperLockFrameRecovery(files.Directory,(png,_)=>
            {
                sets++;
                current=[..png,255]; // Windows may re-encode the cached image.
                return System.Threading.Tasks.Task.CompletedTask;
            },_=>System.Threading.Tasks.Task.FromResult(current));
            Assert(!recovery.RestoreAsync(default).GetAwaiter().GetResult(),"No previous selection should be a no-op.");
            recovery.InitializeSelectionAsync(image,default).GetAwaiter().GetResult();
            recovery.InitializeSelectionAsync([..image,123],default).GetAwaiter().GetResult();
            Assert(recovery.HasSelection&&sets==1,"Migration overwrote an already chosen Windows frame.");
            Assert(!recovery.RestoreAsync(default).GetAwaiter().GetResult()&&sets==1,"Matching Windows image was submitted again.");
            current=[1,2,3];
            Assert(recovery.RestoreAsync(default).GetAwaiter().GetResult()&&sets==2&&current.Take(image.Length).SequenceEqual(image),"Wake did not reuse the cached frame.");
            var path=Path.Combine(files.Directory,"lock-screen-frame.dat");
            var data=File.ReadAllBytes(path);data[^1]^=1;File.WriteAllBytes(path,data);current=[1,2,3];
            Assert(!recovery.RestoreAsync(default).GetAwaiter().GetResult()&&sets==2,"An incomplete frame was submitted to Windows.");
        });
        test("Wallpaper defaults and selection cannot change the desktop",()=>
        {
            var settings=new Settings();var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Start();Assert(!settings.WallpaperEnabled&&desktop.Calls.Count==0,"A default profile touched the desktop.");
            using var files=new Fixture();var image=WallpaperLibraryService.Import(files.File("image.png"));settings.WallpaperLibrary.Add(image);
            manager.Monitors();Assert(desktop.Images.Count==0&&desktop.Videos.Count==0,"Import or monitor enumeration applied a wallpaper.");
            manager.Apply(image,new[]{desktop.Displays[1]},"Fit",0);
            Assert(settings.WallpaperEnabled&&desktop.Images.Single()==(image.Path,"right","Fit"),"Apply did not target just the selected display.");
            manager.Remove(image);Assert(File.Exists(image.Path)&&settings.WallpaperLibrary.Count==0,"Removing a library reference deleted the original file.");
        });
        test("Wallpaper video pause rules target covered displays, battery and manual playback state",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("video.mp4"));var settings=new Settings();settings.WallpaperLibrary.Add(video);var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(video,desktop.Displays,"Fill",.25);Assert(desktop.Videos.Count==2&&desktop.Videos.All(v=>v.Volume==.25),"Each selected display needs a configured native video surface.");
            desktop.CoveredDisplays.Add("left");manager.Tick();Assert(desktop.Videos[0].Paused&&!desktop.Videos[1].Paused,"A covered display paused the wrong video.");
            settings.WallpaperPausePerMonitor=false;manager.Tick();Assert(desktop.Videos.All(v=>v.Paused),"Shared pause did not cover all MayBi videos.");
            desktop.CoveredDisplays.Clear();settings.WallpaperPauseBattery=true;desktop.OnBattery=true;manager.Tick();Assert(desktop.Videos.All(v=>v.Paused),"Battery pause did not apply.");
            desktop.OnBattery=false;manager.Tick();Assert(desktop.Videos.All(v=>!v.Paused),"Video did not resume after its pause reason cleared.");
            var now=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);manager.Clock=()=>now;
            settings.WallpaperPauseBusy=85;desktop.CurrentLoad=99;manager.Tick();now=now.AddSeconds(7);manager.Tick();
            Assert(desktop.Videos.All(v=>v.Paused),"A busy computer did not freeze the video.");
            desktop.CurrentLoad=10;manager.Tick();now=now.AddSeconds(13);manager.Tick();
            Assert(desktop.Videos.All(v=>!v.Paused),"The video did not resume once the computer was free.");
            settings.WallpaperPauseBusy=0;desktop.CurrentLoad=null;
            manager.TogglePause();Assert(desktop.Videos.All(v=>v.Paused),"Manual pause was not forwarded to playback.");
            manager.Apply(video,new[]{desktop.Displays[0]},"Fit",0);Assert(desktop.Videos.Last().Paused&&manager.Paused,"Applying a video unexpectedly cleared an explicit manual pause.");
            manager.Stop();Assert(desktop.Videos.All(v=>v.Disposed)&&!settings.WallpaperEnabled,"Stop left decoders running.");
        });
        test("Live lock screen starts only after real inactivity and never over videos, games or a locked session",()=>
        {
            var idle=TimeSpan.FromMinutes(6);
            Assert(LiveLockPolicy.ShouldStart(true,5,idle,false,false,false,false),"Idle time past the limit did not start the live lock screen.");
            Assert(!LiveLockPolicy.ShouldStart(false,5,idle,false,false,false,false),"A disabled live lock screen started.");
            Assert(!LiveLockPolicy.ShouldStart(true,0,TimeSpan.FromHours(5),false,false,false,false),"Manual-only mode started on inactivity.");
            Assert(!LiveLockPolicy.ShouldStart(true,5,TimeSpan.FromMinutes(4),false,false,false,false),"The live lock screen started too early.");
            Assert(!LiveLockPolicy.ShouldStart(true,5,idle,true,false,false,false),"A second live lock screen started.");
            Assert(!LiveLockPolicy.ShouldStart(true,5,idle,false,true,false,false),"The live lock screen started while Windows was locked.");
            Assert(!LiveLockPolicy.ShouldStart(true,5,idle,false,false,true,false),"The live lock screen interrupted a video that keeps the display on.");
            Assert(!LiveLockPolicy.ShouldStart(true,5,idle,false,false,false,true),"The live lock screen covered a full-screen app.");
            Assert(!LiveLockPolicy.PointerMovedEnough(new(100,100),new(108,110))&&LiveLockPolicy.PointerMovedEnough(new(100,100),new(130,100)),"Pointer jitter handling is wrong.");
            Assert(!LiveLockPolicy.MayUncover(false,false)&&!LiveLockPolicy.MayUncover(false,null)&&LiveLockPolicy.MayUncover(false,true),"A display change uncovered the desktop without locking Windows.");
            int asked=0,waits=0;bool AskLock(){asked++;return true;}
            Assert(LiveLockPolicy.LockBeforeExit(AskLock,()=>waits>=3,_=>waits++)&&asked==1&&waits==3,"MayBi closed its lock screen before Windows was locked.");
            Assert(LiveLockPolicy.LockBeforeExit(AskLock,()=>true,_=>waits++)&&asked==1&&waits==3,"An already locked Windows was locked again.");
            Assert(!LiveLockPolicy.LockBeforeExit(()=>false,()=>false,_=>waits++)&&waits==3,"MayBi waited although Windows refused to lock.");
            waits=0;Assert(!LiveLockPolicy.LockBeforeExit(AskLock,()=>null,_=>waits++)&&waits==60,"Quitting could hang when Windows never locks.");
            Assert(LiveLockPolicy.MayUncover(true,false),"A person was trapped behind the screen when Windows cannot lock.");
            var settings=new Settings{WallpaperLiveLockIdleMinutes=-3};settings.NormalizeWallpapers();Assert(settings.WallpaperLiveLockIdleMinutes==0,"Negative idle minutes were kept.");
            settings.WallpaperLiveLockIdleMinutes=100000;settings.NormalizeWallpapers();Assert(settings.WallpaperLiveLockIdleMinutes==LiveLockPolicy.MaximumIdleMinutes,"Idle minutes were not capped.");
            var clock=new Settings{WallpaperLiveLockClock="Neon",WallpaperLiveLockHint="?"};clock.NormalizeWallpapers();
            Assert(clock.WallpaperLiveLockClock=="Center"&&clock.WallpaperLiveLockHint=="Fade","An unknown lock clock was kept.");
            var at=new DateTimeOffset(2026,12,24,12,30,0,TimeSpan.Zero);
            WeatherSnapshot Cold(int later)=>new(){Temperature=-1,Code=3,Day=true,Updated=at,Hours=[new(){Stamp="2026-12-24T18:00",Code=later}]};
            var snow=LiveLockText.Weather(Cold(73),at);var same=LiveLockText.Weather(Cold(3),at);
            Assert(snow.Icon=="snow"&&snow.Text.StartsWith("\u22121°, ")&&same.Icon=="cloud"&&same.Text!=snow.Text,"The lock screen weather line is wrong.");
            Assert(LiveLockText.Weather(Cold(73),at.AddHours(7)).Text==""&&LiveLockText.Weather(null,at).Text=="","Old weather was shown on the lock screen.");
            var today=new DateTimeOffset(DateTime.Today.AddHours(9));
            CalendarEvent Meeting(double hours,string title)=>new(){Title=title,Start=today.AddHours(hours),End=today.AddHours(hours+1)};
            Assert(LiveLockText.Event([Meeting(9,"Later"),Meeting(-1,"Past"),Meeting(3,"Next"),Meeting(24,"Tomorrow")],today,true)=="12:00 Next"&&LiveLockText.Event([Meeting(24,"Tomorrow")],today,true)=="","The lock screen chose the wrong event.");
            Assert(!new Settings().WallpaperLiveLockEnabled&&new Settings().WallpaperLiveLockSyncFrame,"Live lock screen defaults changed.");
        });
        test("Library borrows one wallpaper drawing without opening a decoder or changing playback",()=>
        {
            using var files=new Fixture();var entry=WallpaperLibraryService.Import(files.File("shared.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){entry}};var desktop=new FakeDesktop();
            using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(entry,new[]{desktop.Displays[0]},"Fit",.35);
            var owner=desktop.Videos.Single();
            var drawing=new System.Windows.Media.DrawingImage(new System.Windows.Media.GeometryDrawing());owner.Shared=drawing;
            for(int i=0;i<100;i++)
            {
                var shared=manager.LibraryBackdrop(desktop.Displays[0].Bounds);
                Assert(shared is {} value&&ReferenceEquals(value.Image,drawing)&&value.Placement=="Fit","Library did not borrow the same drawing.");
            }
            Assert(desktop.Videos.Count==1&&owner.Volume==.35&&!owner.Paused&&!owner.Disposed,"Borrowing a drawing changed its playback owner or decoder count.");
            manager.TogglePause();Assert(owner.Paused&&manager.LibraryBackdrop(desktop.Displays[0].Bounds)!=null,"Manual pause discarded the shared frame.");
            manager.Stop();Assert(manager.LibraryBackdrop(desktop.Displays[0].Bounds)==null&&owner.Disposed,"Stopping wallpaper left a borrowed live decoder.");
        });
        test("The glass lens reads the playing wallpaper and leaves still pictures to Windows",()=>
        {
            using var files=new Fixture();var settings=new Settings();
            var video=WallpaperLibraryService.Import(files.File("lens.mp4"));var image=WallpaperLibraryService.Import(files.File("lens.png"));
            settings.WallpaperLibrary.Add(video);settings.WallpaperLibrary.Add(image);
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            var bounds=desktop.Displays[0].Bounds;
            Assert(manager.LensPicture(bounds)==null,"A desktop without a MayBi wallpaper has a live lens.");
            manager.Apply(video,new[]{desktop.Displays[0]},"Fit",0);var playing=desktop.Videos.Single();
            var drawing=new System.Windows.Media.DrawingImage(new System.Windows.Media.GeometryDrawing());playing.Shared=drawing;
            Assert(manager.LensPicture(bounds) is {Picture:null},"The lens used a video before its first frame.");
            playing.Opened=true;
            Assert(manager.LensPicture(bounds) is {} lens&&ReferenceEquals(lens.Picture,drawing)&&lens.Placement=="Fit","The lens did not follow the playing video.");
            manager.Apply(image,new[]{desktop.Displays[0]},"Fill",0);
            Assert(manager.LensPicture(bounds)==null,"The lens ignored the Windows picture.");
        });
        test("Live lens frames fill the display, average pixels and fade between frames",()=>
        {
            var red=System.Windows.Media.Imaging.BitmapSource.Create(1,1,96,96,System.Windows.Media.PixelFormats.Bgra32,null,new byte[]{0,0,200,255},4);
            var (pixels,width,height)=LiquidGlass.LiveFrame(red,"Fill",1,320,160);
            Assert(width==40&&height==20&&pixels[2]>=198&&pixels[^2]>=198&&pixels[0]==0,"A filled frame left part of the display empty.");
            var (dim,_,_)=LiquidGlass.LiveFrame(red,"Fill",.5,320,160);Assert(Math.Abs(dim[2]-100)<=2,"The lens ignored the wallpaper brightness.");
            var (fit,_,_)=LiquidGlass.LiveFrame(red,"Fit",1,320,160);Assert(fit[2]==0&&fit[(10*40+20)*4+2]>=198,"A fitted frame lost its black sides.");
            Assert(LiquidGlass.Halve([0,0,0,255,40,40,40,255,80,80,80,255,120,120,120,255],1,1).SequenceEqual(new byte[]{60,60,60,255}),"Pixels were not averaged.");
            Assert(LiquidGlass.Mix([0,100,200,255],[100,100,0,255]).SequenceEqual(new byte[]{50,100,100,255}),"Frames did not meet half way.");
            Assert(LiquidGlass.Difference([10,10,10,255],[10,10,10,255])==0&&LiquidGlass.Difference([0,0,0,255],[30,30,30,255])==30,"The difference of two frames is wrong.");
        });
        test("Wallpaper replacement, library removal and Explorer loss release video surfaces",()=>
        {
            using var files=new Fixture();var settings=new Settings();var video=WallpaperLibraryService.Import(files.File("video.mp4"));settings.WallpaperLibrary.Add(video);var image=WallpaperLibraryService.Import(files.File("image.png"));settings.WallpaperLibrary.Add(image);var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(video,new[]{desktop.Displays[0]},"Fit",0);var first=desktop.Videos[0];manager.Apply(video,new[]{desktop.Displays[0]},"Center",0);
            Assert(!first.Disposed&&first.Paused&&first.Volume==0,"The outgoing video was torn down before its replacement had a picture, or kept playing under it.");
            desktop.Videos[1].Opened=true;manager.Tick();Assert(first.Disposed,"Replacing a video leaked a media surface.");
            manager.Apply(image,new[]{desktop.Displays[0]},"Fill",0);Assert(desktop.Videos[1].Disposed&&!manager.HasVideos,"Switching to an image left the video decoding.");
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);desktop.Videos[2].Alive=false;manager.Tick();Assert(!manager.HasVideos&&desktop.Videos[2].Disposed&&manager.Recovering&&manager.Status==WallpaperController.RestoringStatus,"Explorer loss created a floating window or did not plan a recovery.");
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);manager.Remove(video);Assert(desktop.Videos.Last().Disposed&&File.Exists(video.Path),"Removing a playing video did not release it safely.");
        });
        test("Lost live wallpapers come back on their own a limited number of times",()=>
        {
            using var files=new Fixture();var settings=new Settings();var video=WallpaperLibraryService.Import(files.File("recover.mp4"));settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();var now=new DateTime(2026,12,12,0,0,0,DateTimeKind.Utc);
            using var manager=new WallpaperController(settings,_=>{},desktop){Clock=()=>now};
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",.4);
            for(int attempt=0;attempt<WallpaperController.RecoveryDelays.Length;attempt++)
            {
                int before=desktop.Videos.Count;desktop.Videos.Last().Alive=false;manager.Tick();
                Assert(manager.Recovering&&!manager.HasVideos&&desktop.Videos.Count==before,"Attempt "+attempt+": the lost wallpaper was not scheduled or was reopened at once.");
                now+=WallpaperController.RecoveryDelays[attempt]-TimeSpan.FromMilliseconds(1);manager.Tick();
                Assert(desktop.Videos.Count==before,"Attempt "+attempt+": recovery ran before its pause.");
                now+=TimeSpan.FromMilliseconds(1);manager.Tick();
                Assert(desktop.Videos.Count==before+1&&manager.HasVideos&&!manager.Recovering&&desktop.Videos.Last().Volume==.4,"Attempt "+attempt+": the wallpaper did not come back with its sound setting.");
            }
            desktop.Videos.Last().Alive=false;manager.Tick();
            Assert(!manager.Recovering&&!manager.HasVideos&&manager.Status.Contains("Explorer"),"Recovery kept retrying past its limit.");
            now+=WallpaperController.RecoveryWindow;manager.Apply(video,new[]{desktop.Displays[0]},"Fill",.4);
            desktop.Videos.Last().Alive=false;manager.Tick();
            Assert(manager.Recovering,"The recovery budget did not refill after a quiet period.");
            manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Suspend);int asleep=desktop.Videos.Count;
            now+=TimeSpan.FromMinutes(1);manager.Tick();
            Assert(desktop.Videos.Count==asleep&&manager.Recovering,"Recovery reopened a wallpaper while Windows was asleep.");
            manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);
            Assert(desktop.Videos.Count==asleep+1&&!manager.Recovering,"Recovery did not run after Windows woke up.");
            desktop.Videos.Last().Alive=false;manager.Tick();manager.Stop();
            now+=TimeSpan.FromMinutes(1);manager.Tick();
            Assert(!manager.Recovering&&!manager.HasVideos&&desktop.Videos.All(v=>v.Disposed),"Stop did not cancel a planned recovery.");
            settings.WallpaperEnabled=true;manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);
            var failing=desktop.Videos.Last();failing.Alive=false;manager.Tick();manager.Remove(video);
            now+=TimeSpan.FromMinutes(1);manager.Tick();
            Assert(!manager.Recovering&&desktop.Videos.Last()==failing,"A wallpaper removed from the library came back.");
        });
        test("A live wallpaper returns with its display, even when it was the last one playing",()=>
        {
            using var files=new Fixture();string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");
            var video=WallpaperLibraryService.Import(files.File("return.mp4"));
            var scene=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var settings=new Settings{WallpaperLibrary=new(){video,scene}};
            var desktop=new FakeDesktop();var now=new DateTime(2026,12,12,0,0,0,DateTimeKind.Utc);
            using(var manager=new WallpaperController(settings,_=>{},desktop){Clock=()=>now})
            {
                manager.Apply(video,new[]{desktop.Displays[0]},"Fit",.4);
                manager.ApplyNativeScene(scene,new[]{desktop.Displays[1]},"Fill",executable,"");
                // Only the second display goes away and comes back: the first one keeps playing untouched.
                desktop.Visible=1;manager.RefreshDisplays();
                Assert(desktop.Scenes.Single().Surface.Disposed&&!desktop.Videos.Single().Disposed,"A display that left kept its scene or took another wallpaper with it.");
                desktop.Visible=null;manager.RefreshDisplays();
                Assert(desktop.Scenes.Count==2&&!desktop.Scenes.Last().Surface.Disposed&&desktop.Videos.Count==1,"The scene did not return with its display.");
                // Every display goes away, and the first one returns with another resolution.
                desktop.Visible=0;manager.RefreshDisplays();
                Assert(!manager.HasVideos&&desktop.Videos.All(v=>v.Disposed)&&desktop.Scenes.All(s=>s.Surface.Disposed),"A wallpaper kept playing without a display.");
                manager.TogglePause();
                desktop.Displays[0]=desktop.Displays[0] with{Bounds=new Rectangle(0,0,1280,720)};desktop.Visible=1;manager.RefreshDisplays();
                Assert(desktop.Videos.Count==2&&desktop.Videos.Last().Volume==.4&&desktop.Videos.Last().Placement=="Fit"&&desktop.Videos.Last().Paused&&desktop.Scenes.Count==2,"The last wallpaper did not return with its look and pause.");
                manager.TogglePause();
                manager.Stop();desktop.Visible=null;manager.RefreshDisplays();
                Assert(desktop.Videos.Count==2&&desktop.Scenes.Count==2,"A stopped wallpaper came back with its display.");
            }
            // The PC starts with the display off, and Windows lists it a little after it is switched on.
            settings.WallpaperEnabled=true;settings.WallpaperAssignments.RemoveAll(a=>a.EntryId==scene.Id);
            var late=new FakeDesktop{Visible=0};
            using var started=new WallpaperController(settings,_=>{},late){Clock=()=>now};
            started.Start();Assert(late.Videos.Count==0,"A wallpaper opened without its display.");
            started.HandlePowerModeChange(Microsoft.Win32.PowerModes.Suspend);late.Visible=1;now+=TimeSpan.FromMinutes(5);started.Tick();
            Assert(late.Videos.Count==0,"A wallpaper opened while Windows was asleep.");
            started.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);now+=WallpaperController.RecoveryDelays[0];started.Tick();
            Assert(late.Videos.Count==1&&started.HasVideos,"A display that Windows listed late stayed without its wallpaper.");
            // Explorer restarts while the display is missing from the list: the recovery is not lost.
            late.Videos.Last().Alive=false;started.Tick();late.Visible=0;
            now+=WallpaperController.RecoveryDelays[0];started.Tick();Assert(!started.HasVideos,"Recovery opened a wallpaper without its display.");
            late.Visible=1;now+=WallpaperController.RecoveryDelays[0];started.Tick();
            Assert(late.Videos.Count==2&&started.HasVideos,"Recovery was dropped while the display was missing.");
            // A display that never returns is not asked about forever.
            late.Visible=0;started.RefreshDisplays();started.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);
            int before=late.Calls.Count;
            for(int i=0;i<20;i++){now+=TimeSpan.FromMinutes(2);started.Tick();}
            Assert(late.Calls.Count==before+WallpaperController.RecoveryDelays.Length,"The missing display was not looked for again.");
            int calls=late.Calls.Count;for(int i=0;i<20;i++){now+=TimeSpan.FromMinutes(2);started.Tick();}
            Assert(late.Calls.Count==calls,"MayBi kept asking Windows about a missing display.");
        });
        test("Closing MayBi keeps the lock screen choice; only the switch turns it off",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("lock.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){video},WallpaperLockModFeed=true};var desktop=new FakeDesktop();
            using(var manager=new WallpaperController(settings,_=>{},desktop))manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);
            Assert(desktop.LockSwitch.SequenceEqual(new[]{true}),"Closing MayBi turned the lock screen wallpaper off.");
            using var next=new WallpaperController(settings,_=>{},desktop);
            Assert(desktop.LockSwitch.All(on=>on),"A new start looked like turning the lock screen off and on.");
            settings.WallpaperLockModFeed=false;next.SettingsChanged();
            Assert(!desktop.LockSwitch.Last(),"The switch did not turn the lock screen wallpaper off.");
            Assert(Installer.Uninstaller.Contains(@"HKCU:\Software\MayBi\LockScreen' -Name Enabled -Value 0"),"Uninstalling leaves the lock screen wallpaper on.");
        });
        test("A frozen video wallpaper is reopened under its last picture",()=>
        {
            using var files=new Fixture();var settings=new Settings();var video=WallpaperLibraryService.Import(files.File("frozen.mp4"));settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();var now=new DateTime(2026,12,12,0,0,0,DateTimeKind.Utc);
            using var manager=new WallpaperController(settings,_=>{},desktop){Clock=()=>now};
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",.3);
            var frozen=desktop.Videos.Single();frozen.Opened=true;frozen.Duration=20;
            for(int i=0;i<8;i++){frozen.Position+=1;now+=TimeSpan.FromSeconds(4);manager.Tick();}
            Assert(desktop.Videos.Count==1,"A playing video was treated as frozen.");
            manager.TogglePause();now+=TimeSpan.FromMinutes(2);manager.Tick();manager.TogglePause();now+=TimeSpan.FromSeconds(1);manager.Tick();
            Assert(desktop.Videos.Count==1,"A manual pause was treated as a frozen video.");
            now+=WallpaperController.StallLimit;manager.Tick();
            Assert(desktop.Videos.Count==2&&!frozen.Disposed&&frozen.Paused&&frozen.Volume==0,"A frozen video was not reopened under its last picture.");
            desktop.Videos.Last().Opened=true;manager.Tick();
            Assert(frozen.Disposed&&manager.HasVideos&&desktop.Videos.Last().Volume==.3,"The frozen video was not released once its replacement played.");
        });
        test("Click-through overlays never count as covering the wallpaper",()=>
        {
            Assert(WallpaperDesktop.IsOverlay(0x80020)&&WallpaperDesktop.IsOverlay(0x80028|0x80000)&&!WallpaperDesktop.IsOverlay(0x80000)&&!WallpaperDesktop.IsOverlay(0x20)&&!WallpaperDesktop.IsOverlay(0),
                "Only layered click-through windows are overlays.");
        });
        test("Wallpaper lock remains paused through unrelated session events and engine pause stays separate",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("video.mp4"));var settings=new Settings{WallpaperEnginePath=files.File("wallpaper64.exe")};settings.WallpaperLibrary.Add(video);var desktop=new FakeDesktop();var launches=new List<ProcessStartInfo>();using var manager=new WallpaperController(settings,_=>{},desktop,new WallpaperEngineClient(launches.Add,_=>true));
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionLock);Assert(desktop.Videos[0].Paused,"Lock did not pause the decoder.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionRemoteControl);manager.Tick();Assert(desktop.Videos[0].Paused,"An unrelated session event resumed locked playback.");
            settings.WallpaperPauseLocked=false;manager.SettingsChanged();Assert(!desktop.Videos[0].Paused,"Disabling the lock rule did not resume playback.");
            settings.WallpaperPauseLocked=true;manager.SettingsChanged();Assert(desktop.Videos[0].Paused,"Restoring the lock rule did not pause the decoder again.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionUnlock);Assert(!desktop.Videos[0].Paused,"Unlock did not resume an otherwise visible video.");
            var scene=new WallpaperEntry{Kind="Engine"};manager.TogglePause(scene);manager.Tick();Assert(!desktop.Videos[0].Paused&&launches.Single().ArgumentList.Contains("pause"),"Engine pause leaked into MayBi video state.");
            manager.TogglePause(video);manager.TogglePause(scene);manager.Tick();Assert(desktop.Videos[0].Paused&&launches.Last().ArgumentList.Contains("play"),"Resuming the external engine resumed manually paused MayBi playback.");
        });
        test("Wallpaper disconnected sessions pause until a session connection is restored",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("disconnected.mp4"));
            var settings=new Settings{WallpaperPauseLocked=false};settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);var surface=desktop.Videos.Single();
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.RemoteDisconnect);
            Assert(surface.Paused,"A disconnected remote session kept rendering invisible wallpapers.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionUnlock);
            Assert(surface.Paused,"Unlock cleared the independent disconnected-session pause.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.ConsoleConnect);
            Assert(!surface.Paused,"Returning from remote access to the console did not resume playback.");
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect);
            Assert(surface.Paused,"A disconnected console kept rendering wallpapers.");
            manager.TogglePause();manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.RemoteConnect);
            Assert(surface.Paused,"Reconnect cleared the user's manual pause.");
            manager.TogglePause();Assert(!surface.Paused,"Playback did not resume after all connection gates cleared.");
        });
        test("Wallpaper suspend and resume preserve every independent pause policy",()=>
        {
            using var files=new Fixture();var video=WallpaperLibraryService.Import(files.File("power.mp4"));
            var settings=new Settings{WallpaperPauseBattery=true};settings.WallpaperLibrary.Add(video);
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);var surface=desktop.Videos.Single();
            manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Suspend);Assert(surface.Paused,"Suspend left the wallpaper running.");
            manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.StatusChange);Assert(surface.Paused,"A power status event cleared suspend.");
            desktop.OnBattery=true;manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);Assert(surface.Paused,"Resume cleared battery pause.");
            desktop.OnBattery=false;manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.StatusChange);Assert(!surface.Paused,"AC restoration did not resume the wallpaper.");
            manager.TogglePause();manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Suspend);manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);
            Assert(surface.Paused,"Resume cleared manual pause.");manager.TogglePause();
            manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionLock);manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Suspend);manager.HandlePowerModeChange(Microsoft.Win32.PowerModes.Resume);
            Assert(surface.Paused,"Resume cleared lock pause.");
            desktop.CoveredDisplays.Add("left");manager.HandleSessionChange(Microsoft.Win32.SessionSwitchReason.SessionUnlock);Assert(surface.Paused,"Unlock cleared coverage pause.");
            desktop.CoveredDisplays.Clear();manager.Tick();Assert(!surface.Paused,"Playback did not resume after all gates cleared.");
        });
        test("Wallpaper support writer coalesces blocked writes and drains final state without UI waits",()=>
        {
            using var entered=new System.Threading.ManualResetEventSlim();using var release=new System.Threading.ManualResetEventSlim();
            var published=new List<int>();var writer=new WallpaperRuntimeStatusWriter(snapshot=>
            {
                int value=(int)snapshot;if(value==1){entered.Set();if(!release.Wait(TimeSpan.FromSeconds(5)))throw new TimeoutException();}
                published.Add(value);
            });
            writer.Enqueue(1);Assert(entered.Wait(TimeSpan.FromSeconds(3)),"Background publication did not start.");
            try
            {
                var enqueue=System.Threading.Tasks.Task.Run(()=>{for(int value=2;value<=1000;value++)writer.Enqueue(value);writer.Complete();writer.Enqueue(1001);});
                Assert(enqueue.Wait(TimeSpan.FromSeconds(2)),"A blocked support-file write blocked enqueue or completion.");
            }
            finally{release.Set();}
            Assert(writer.Idle.Wait(TimeSpan.FromSeconds(3))&&published.SequenceEqual(new[]{1,1000}),"Queued writes were not coalesced or completion published a stale state.");
        });
        test("Wallpaper persisted library preserves user titles and sanitizes assignments",()=>
        {
            using var files=new Fixture();var entry=WallpaperLibraryService.Import(files.File("own.png"));entry.Name="Мой туман";var source=new Settings{WallpaperEnabled=true,WallpaperLibrary=new(){entry},WallpaperAssignments=new(){new(){EntryId=entry.Id,Monitor="left",Placement="invalid",Volume=2},new(){EntryId="missing",Monitor="right"}}};
            var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(source))!;copy.NormalizeWallpapers();Assert(copy.WallpaperLibrary.Single().Name=="Мой туман"&&copy.WallpaperAssignments.Count==1&&copy.WallpaperAssignments[0].Volume==1&&copy.WallpaperAssignments[0].Placement=="Fill","Wallpaper persistence or normalization changed personal content.");
            var desktop=new FakeDesktop();using var manager=new WallpaperController(copy,_=>{},desktop);manager.Start();Assert(desktop.Images.Count==0,"Startup reapplied persistent Windows images unnecessarily.");
        });
        test("Wallpaper invalid requests never reach an OS or external process",()=>
        {
            using var files=new Fixture();var image=WallpaperLibraryService.Import(files.File("image.png"));var desktop=new FakeDesktop();using var manager=new WallpaperController(new(),_=>{},desktop);
            foreach(var request in new Action[]{()=>manager.Apply(image,Array.Empty<WallpaperMonitor>(),"Fill",0),()=>manager.Apply(image,new[]{new WallpaperMonitor("disconnected","gone",99,new Rectangle(),false)},"Fill",0),()=>manager.Apply(image,desktop.Displays,"made up",0),()=>manager.Apply(new WallpaperEntry{Path=Path.Combine(files.Directory,"missing.png"),Kind="Image"},desktop.Displays,"Fill",0)})
            {bool rejected=false;try{request();}catch(Exception ex) when(ex is InvalidOperationException or ArgumentException or FileNotFoundException){rejected=true;}Assert(rejected,"Invalid request was accepted.");}
            Assert(desktop.Images.Count==0&&desktop.Videos.Count==0,"An invalid request changed the desktop.");
        });
        test("Wallpaper Steam discovery reads bounded downloaded projects without importing or writing them",()=>
        {
            using var files=new Fixture();string root=Path.Combine(files.Directory,"Steam");string other=Path.Combine(files.Directory,"Second Library");Directory.CreateDirectory(Path.Combine(root,"steamapps"));Directory.CreateDirectory(other);
            File.WriteAllText(Path.Combine(root,"steamapps","libraryfolders.vdf"),"\"libraryfolders\" { \"1\" { \"path\" \""+other.Replace("\\","\\\\")+"\" } }");
            string project=Path.Combine(other,"steamapps","workshop","content","431960","123456","project.json");Directory.CreateDirectory(Path.GetDirectoryName(project)!);File.WriteAllText(project,"{\"title\":\"Авторские обои\",\"type\":\"scene\",\"file\":\"scene.json\",\"preview\":\"../../escape.png\"}");
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(project)!,"scene.json"),"{}");
            string before=File.ReadAllText(project);
            Assert(WallpaperLibraryService.Discover(new[]{root}).Entries.Count==0,"Discovery accepted a folder without Steam installation metadata.");
            File.WriteAllText(Path.Combine(other,"steamapps","workshop","appworkshop_431960.acf"),"\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"123456\" { \"manifest\" \"42\" } } }");
            var found=WallpaperLibraryService.Discover(new[]{root});Assert(found.Entries.Count==1&&found.Entries[0].Name=="Авторские обои"&&found.Entries[0].WorkshopId=="123456"&&found.Entries[0].PreviewPath=="","Discovery lost a project or escaped its preview directory.");Assert(File.ReadAllText(project)==before,"Discovery modified the original project.");
            File.Delete(Path.Combine(other,"steamapps","workshop","appworkshop_431960.acf"));
            Assert(WallpaperLibraryService.FindDownloaded(new[]{root},"123456")==null,"Exact lookup accepted a folder without Steam installation metadata.");
            File.WriteAllText(Path.Combine(other,"steamapps","workshop","appworkshop_431960.acf"),"\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"123456\" { \"manifest\" \"42\" } } }");
            var exact=WallpaperLibraryService.FindDownloaded(new[]{root},"123456");
            Assert(exact?.Path==project&&WallpaperLibraryService.FindDownloaded(new[]{root},"123455")==null&&
                WallpaperLibraryService.FindDownloaded(new[]{root},"../123456")==null,"Exact search escaped the Workshop item or missed another Steam library.");
        });
        test("Wallpaper downloaded video and image projects play natively and preserve existing assignments",()=>
        {
            using var files=new Fixture();string video=files.File("workshop-video.mp4"),image=files.File("workshop-image.png");
            string project=files.File("project.json","{\"type\":\"video\",\"title\":\"Моё видео\",\"file\":\"workshop-video.mp4\"}");
            var imported=WallpaperLibraryService.Import(files.Directory);Assert(imported.Kind=="Video"&&imported.Path==video&&imported.Name=="Моё видео"&&imported.WorkshopSource=="ProjectMedia","A downloaded ordinary video still depended on an external engine.");
            var prior=new WallpaperEntry{Path=project,Name="Личное название",Kind="Engine"};var settings=new Settings{WallpaperLibrary=new(){prior},WallpaperAssignments=new(){new(){EntryId=prior.Id,Monitor="left"}}};settings.NormalizeWallpapers();
            Assert(prior.Path==video&&prior.Kind=="Video"&&prior.Name=="Личное название"&&settings.WallpaperAssignments.Single().EntryId==prior.Id,"Migration lost the person's title or display assignment.");
            File.WriteAllText(project,"{\"type\":\"image\",\"file\":\"workshop-image.png\"}");var still=WallpaperLibraryService.Import(project);Assert(still.Kind=="Image"&&still.Path==image,"An ordinary project image did not resolve natively.");
            foreach(string relative in new[]{"../escape.mp4","missing.mp4","workshop-image.png"})
            {
                File.WriteAllText(project,JsonSerializer.Serialize(new{type="video",file=relative}));bool rejected=false;try{WallpaperLibraryService.Import(project);}catch(InvalidDataException){rejected=true;}Assert(rejected,"A missing, escaped or wrong-type video project was accepted.");
            }
            File.WriteAllText(project,"{\"type\":\"scene\",\"file\":\"workshop-video.mp4\",\"preview\":\"workshop-image.png\"}");Assert(WallpaperLibraryService.Import(project).Kind=="Engine","An interactive scene was silently replaced by its media/preview.");
        });
        test("Wallpaper Workshop scene stays separate from the explicitly added cover and media",()=>
        {
            using var files=new Fixture();
            string image=files.File("cover.png"),package=files.File("scene.pkg"),video=files.File("asset.mp4");
            string project=files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.pkg\",\"preview\":\"cover.png\"}");
            var source=WallpaperLibraryService.Import(project);
            var cover=WallpaperLibraryService.AsCover(source);
            var asset=WallpaperLibraryService.AsNativeAsset(source,video,"SceneMedia");
            Assert(WallpaperLibraryService.PackagePath(source)==package&&source.Kind=="Engine"&&cover.Path==image&&cover.Kind=="Image"&&asset.Kind=="Video","A standalone asset replaced its original project or resolved to the wrong media.");
            var saved=new Settings{WallpaperLibrary=new(){source,cover,asset}};saved.NormalizeWallpapers();
            Assert(saved.WallpaperLibrary.Select(x=>x.WorkshopSource).SequenceEqual(new[]{"","Cover","SceneMedia"}),"Workshop provenance was lost after normalization.");
            File.WriteAllText(project,"{\"type\":\"scene\",\"file\":\"../scene.pkg\"}");
            Assert(WallpaperLibraryService.PackagePath(source)=="","An escaped scene file was resolved by the importer.");
            string loose=files.File("loose-scene.json","{\"objects\":[]}");
            File.WriteAllText(project,"{\"type\":\"scene\",\"file\":\"loose-scene.json\"}");
            Assert(WallpaperLibraryService.PackagePath(source)==loose,"A loose local scene cannot reach SceneHost.");
            string paired=files.File("loose-scene.pkg");
            Assert(WallpaperLibraryService.PackagePath(source)==paired,"The renderer should prefer a packaged scene if both layouts exist.");
            File.WriteAllText(project,"{\"type\":\"scene\",\"file\":\"../loose-scene.json\"}");
            Assert(WallpaperLibraryService.PackagePath(source)=="","An escaped loose scene was resolved by the importer.");
        });
        test("MayBi scene playback uses its own host and restores explicit assignments",()=>
        {
            using var files=new Fixture();
            string executable=files.File("MayBi.SceneHost.exe"),package=files.File("scene.pkg");
            var entry=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var settings=new Settings{WallpaperEnabled=true,WallpaperLibrary=new(){entry},WallpaperAssignments=new(){new(){Monitor="left",EntryId=entry.Id}}};
            var desktop=new FakeDesktop();
            var launches=new List<ProcessStartInfo>();
            using(var manager=new WallpaperController(settings,_=>{},desktop,new WallpaperEngineClient(launches.Add,_=>true)))
            {
                manager.Start();
                Assert(desktop.Scenes.Count==0,"An old Engine assignment started the MayBi scene host without approval.");
                manager.ApplyNativeScene(entry,new[]{desktop.Displays[0]},"Fit",executable,files.Directory);
                var scene=desktop.Scenes.Single();
                Assert(scene.Package==package&&scene.Executable==executable&&scene.Assets==files.Directory&&settings.WallpaperAssignments.Single().NativeSceneApproved,
                    "The selected scene package or renderer did not reach the local host.");
                manager.TogglePause(entry);
                Assert(scene.Surface.Paused,"The native scene did not join the existing pause policy.");
                manager.ApplySelectedProperties(entry,new[]{desktop.Displays[0]},new Dictionary<string,JsonElement>());
                Assert(scene.Surface.Disposed&&desktop.Scenes.Last().Surface.Paused&&launches.Count==0,"Native author controls lost the pause policy or forwarded an action to Wallpaper Engine.");
            }
            var persisted=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
            using var restored=new WallpaperController(persisted,_=>{},desktop,new WallpaperEngineClient(launches.Add,_=>true));
            restored.Start();
            Assert(desktop.Scenes.Count==3&&desktop.Scenes.Last().Package==package&&launches.Count==0,"Restoring an approved scene did not use the saved native renderer.");
            restored.Stop();
            Assert(desktop.Scenes.All(x=>x.Surface.Disposed),"A scene renderer was left open after Stop.");
        });
        test("MayBi scene companion resolves next to the app and keeps explicit overrides",()=>
        {
            using var deployed=new Fixture();using var custom=new Fixture();
            Assert(WallpaperSceneHost.Resolve("",deployed.Directory)=="","A missing companion was reported as available.");
            string flat=deployed.File(WallpaperSceneHost.Executable);
            Assert(WallpaperSceneHost.Resolve("",deployed.Directory)==flat,"A companion beside the app was not found.");
            string component=Path.Combine(deployed.Directory,WallpaperSceneHost.DirectoryName);
            System.IO.Directory.CreateDirectory(component);
            string installed=Path.Combine(component,WallpaperSceneHost.Executable);
            System.IO.File.WriteAllText(installed,"Synthetic companion");
            string alternate=custom.File(WallpaperSceneHost.Executable);
            Assert(WallpaperSceneHost.Resolve("",deployed.Directory)==installed&&
                WallpaperSceneHost.Resolve(custom.File("wrong.exe"),deployed.Directory)==installed&&
                WallpaperSceneHost.Resolve(alternate,deployed.Directory)==alternate,"The deployed companion or an explicitly configured host had the wrong priority.");
            File.Delete(alternate);File.Delete(installed);
            Assert(WallpaperSceneHost.Resolve(alternate,deployed.Directory)==flat,"A deleted custom host did not fall back to the flat installation.");
            File.Delete(flat);
            Assert(WallpaperSceneHost.Resolve(alternate,deployed.Directory)==""&&WallpaperSceneHost.Resolve("","")=="","A missing host fell back to a relative executable path.");
        });
        test("Wallpaper pending scene rechecks a removed SceneHost before restarting",()=>
        {
            using var files=new Fixture();
            string executable=files.File(WallpaperSceneHost.Executable);
            var entry=WallpaperLibraryService.Import(files.File("scene.pkg"));
            var settings=new Settings{WallpaperLibrary=[entry],WallpaperFps=30};
            var desktop=new FakeDesktop{SceneInitiallyOpened=false};
            var errors=new List<Exception>();
            using var manager=new WallpaperController(settings,errors.Add,desktop);
            manager.ApplyNativeScene(entry,[desktop.Displays[0]],"Fit",executable,files.Directory);
            var original=desktop.Scenes.Single().Surface;
            File.Delete(executable);
            settings.WallpaperFps=15;
            manager.SettingsChanged();
            Assert(original.Disposed,"The obsolete scene was still pending.");
            string fallback=WallpaperSceneHost.Resolve(executable,AppContext.BaseDirectory);
            Assert(fallback.Length==0?desktop.Scenes.Count==1&&errors.Any(error=>error is FileNotFoundException):
                desktop.Scenes.Count==2&&desktop.Scenes.Last().Executable==fallback,"The stale SceneHost path reached the desktop surface.");
        });
        test("A linked data folder is saved through its real location",()=>
        {
            using var files=new Fixture();
            string real=Path.Combine(files.Directory,"real"),link=Path.Combine(files.Directory,"link");
            System.IO.Directory.CreateDirectory(real);
            using(var make=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe",$"/c mklink /J \"{link}\" \"{real}\""){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true})!)make.WaitForExit();
            try
            {
                var store=new Store(link);
                store.Save("probe",new Settings());
                Assert(store.DirectoryPath==real&&System.IO.File.Exists(Path.Combine(real,"probe.json")),"The store kept writing through the link.");
            }
            finally{System.IO.Directory.Delete(link);}
        });
        test("MayBi scene companion rejects an installation nested in its package",()=>
        {
            using var package=new Fixture();
            string appDirectory=Path.Combine(package.Directory,"MayBi");
            try { WallpaperSceneHost.Install(package.Directory,appDirectory); }
            catch (IOException error)
            {
                Assert(error.Message.Contains("must be separate",StringComparison.Ordinal)&&!Directory.Exists(appDirectory),
                    "A nested installation reached package validation or created its destination.");
                return;
            }
            throw new InvalidOperationException("A nested installation was accepted.");
        });
        test("MayBi scene apply and restore find assets in the configured Wallpaper Engine installation",()=>
        {
            using var files=new Fixture();string renderer=files.File(WallpaperSceneHost.Executable);files.File("scene.pkg");
            var entry=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.pkg\"}"));
            string assets=Path.Combine(files.Directory,"assets");System.IO.Directory.CreateDirectory(assets);
            var settings=new Settings{WallpaperLibrary=new(){entry},WallpaperEnginePath=files.File("wallpaper64.exe")};
            var desktop=new FakeDesktop();
            using(var manager=new WallpaperController(settings,_=>{},desktop,new WallpaperEngineClient(_=>{},_=>false)))
            {
                manager.ApplyNativeScene(entry,new[]{desktop.Displays[0]},"Fit",renderer,"");
                Assert(desktop.Scenes.Single().Assets==assets&&settings.WallpaperSceneAssetsPath=="","Apply did not use the installed assets automatically or persisted their resolved path.");
                Assert(manager.ResolveSceneAssets(files.Directory)==files.Directory,"A chosen assets folder was replaced by the default.");
            }
            using var restored=new WallpaperController(settings,_=>{},desktop,new WallpaperEngineClient(_=>{},_=>false));
            restored.Start();
            Assert(desktop.Scenes.Count==2&&desktop.Scenes.Last().Assets==assets,"Restart did not resolve default assets with Wallpaper Engine stopped.");
        });
        test("Web wallpapers use the native host only after Apply, with validated project settings",()=>
        {
            using var files=new Fixture();
            string html=files.File("index.html","<p>Synthetic offline wallpaper</p>");
            string project=files.File("project.json","{\"type\":\"web\",\"file\":\"index.html\",\"general\":{\"properties\":{\"glow\":{\"type\":\"bool\",\"value\":false}}}}");
            var entry=WallpaperLibraryService.Import(project);
            var settings=new Settings{WallpaperEnabled=true,WallpaperLibrary=new(){entry},WallpaperAssignments=new(){new(){Monitor="left",EntryId=entry.Id}}};
            var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            Assert(entry.Kind=="Web"&&WallpaperLibraryService.WebEntryFile(entry.Path)==html,"Local web project did not resolve.");
            manager.Start();Assert(desktop.Web.Count==0,"Migrating an old assignment automatically executed local scripts.");
            manager.Apply(entry,new[]{desktop.Displays[0]},"Fill",.4);
            var running=desktop.Web.Single();Assert(settings.WallpaperAssignments.Single().NativeWebApproved&&running.Entry=="index.html"&&running.Properties["glow"].ValueKind==JsonValueKind.False,"The local host did not receive a relative entry and defaults after Apply.");
            manager.ApplySelectedProperties(entry,new[]{desktop.Displays[0]},new Dictionary<string,JsonElement>{{"glow",JsonSerializer.SerializeToElement(true)}});
            Assert(running.Properties["glow"].GetBoolean()&&settings.WallpaperAssignments.Single().Properties["glow"].GetBoolean(),"Runtime properties did not reach the web surface or survive Apply.");
            manager.TogglePause(entry);Assert(running.Paused,"Web wallpapers did not share native playback pause.");
            manager.Stop();Assert(running.Disposed,"Stopping left the web surface running.");
            File.WriteAllText(project,"{\"type\":\"web\",\"file\":\"../index.html\"}");
            Assert(WallpaperLibraryService.Import(project).Kind=="Engine"&&WallpaperLibraryService.WebEntryFile(project)=="","An escaped web entry became a native wallpaper.");
        });
        test("Wallpaper support status records pause evidence without source paths or window titles",()=>
        {
            using var files=new Fixture();string status=Path.Combine(files.Directory,"wallpaper-runtime.json");var video=WallpaperLibraryService.Import(files.File("private-title.mp4"));var settings=new Settings{WallpaperLibrary=new(){video}};var desktop=new FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop,runtimeStatusPath:status);
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",0);desktop.CoveredDisplays.Add("left");manager.Tick();manager.RuntimeStatusIdle.GetAwaiter().GetResult();
            using(var snapshot=JsonDocument.Parse(File.ReadAllText(status)))Assert(snapshot.RootElement.GetProperty("Videos")[0].GetProperty("PauseReason").GetString()=="CoveredWindow","Support status did not record the actual controller pause reason.");
            Assert(!File.ReadAllText(status).Contains("private-title")&&!File.ReadAllText(status).Contains(files.Directory),"Support status exposed a source path/title.");
            manager.Stop();manager.RuntimeStatusIdle.GetAwaiter().GetResult();using var stopped=JsonDocument.Parse(File.ReadAllText(status));Assert(stopped.RootElement.GetProperty("Videos").GetArrayLength()==0&&!stopped.RootElement.GetProperty("Enabled").GetBoolean(),"Support status falsely left a video active after Stop.");
            manager.Dispose();manager.RuntimeStatusIdle.GetAwaiter().GetResult();
        });
        test("Steam acquisition searches only official Workshop and waits for installed metadata",()=>
        {
            var search=SteamWorkshopAcquisition.SearchUri("space & snow/雪");
            Assert(search.Host=="steamcommunity.com"&&search.AbsolutePath=="/workshop/browse/"&&search.Query.Contains("appid=431960")&&search.Query.Contains("%26"),"Search did not encode the query on the official Workshop.");
            Assert(SteamWorkshopAcquisition.ItemWebUri("123456").AbsoluteUri=="https://steamcommunity.com/sharedfiles/filedetails/?id=123456","Wrong browser item page.");
            using var files=new Fixture();string root=Path.Combine(files.Directory,"Steam"),workshop=Path.Combine(root,"steamapps","workshop"),item=Path.Combine(workshop,"content","431960","123456");
            Directory.CreateDirectory(item);File.WriteAllText(Path.Combine(item,"project.json"),"{\"type\":\"scene\",\"title\":\"Steam test\",\"file\":\"scene.json\"}");
            File.WriteAllText(Path.Combine(item,"scene.json"),"{}");
            Assert(SteamWorkshopAcquisition.FindReady(new[]{root},"123456",default)==null,"A partial download without installed metadata was imported.");
            File.WriteAllText(Path.Combine(workshop,"appworkshop_431960.acf"),"\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"123456\" { \"manifest\" \"42\" } } }");
            Assert(SteamWorkshopAcquisition.FindReady(new[]{root},"123456",default)?.Entry.Name=="Steam test","A confirmed local installation was missed.");
            var snapshot=SteamWorkshopAcquisition.ReadInstallation(root)!;
            string metadata=Path.Combine(workshop,"appworkshop_431960.acf");
            File.SetLastWriteTimeUtc(metadata,File.GetLastWriteTimeUtc(metadata).AddSeconds(5));
            Assert(SteamWorkshopAcquisition.FindReady(snapshot,"123456",default)==null,"A changed installation snapshot was accepted.");
            string staging=Path.Combine(workshop,"downloads","431960","123456");Directory.CreateDirectory(staging);
            Assert(SteamWorkshopAcquisition.FindReady(new[]{root},"123456",default)==null,"An active download staging folder was ignored.");
            Assert(WallpaperLibraryService.FindDownloaded(new[]{root},"123456")==null,"Exact lookup bypassed the active Steam download check.");
            Assert(WallpaperLibraryService.Discover(new[]{root}).Entries.Count==0,"Discovery bypassed active Steam staging.");
            string own=Path.Combine(root,"steamapps","common","wallpaper_engine","projects","myprojects","own");Directory.CreateDirectory(own);File.WriteAllText(Path.Combine(own,"project.json"),"{\"type\":\"scene\",\"title\":\"Own project\"}");
            Assert(WallpaperLibraryService.Discover(new[]{root}).Entries.Single().Name=="Own project","Steam staging blocked myprojects discovery.");
            Assert(WallpaperLibraryService.Import(item).Name=="Steam test","Explicit folder import was unexpectedly blocked by Steam metadata.");
            Assert(SteamWorkshopAcquisition.FindReady(new[]{root},"../123456",default)==null,"Invalid ID escaped the Workshop folder.");
            using var stopped=new System.Threading.CancellationTokenSource();stopped.Cancel();
            bool canceled=false;try{SteamWorkshopAcquisition.WaitForDownload("123456",new[]{root},stopped.Token).GetAwaiter().GetResult();}catch(OperationCanceledException){canceled=true;}
            Assert(canceled,"Stopping acquisition did not cancel polling.");
        });
        test("Workshop acquisition skips partial and corrupt installations despite installed metadata",()=>
        {
            using var files=new Fixture();
            const string id="123456";
            string workshop=Path.Combine(files.Directory,"steamapps","workshop");
            string item=Path.Combine(workshop,"content","431960",id);
            Directory.CreateDirectory(item);
            File.WriteAllText(Path.Combine(workshop,"appworkshop_431960.acf"),"\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"123456\" { \"manifest\" \"42\" } } }");
            string project=Path.Combine(item,"project.json"),package=Path.Combine(item,"scene.pkg");
            File.WriteAllText(project,"""{"type":"scene","file":"scene.pkg"}""");
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)==null,"Missing scene package was accepted.");
            using(var writer=new BinaryWriter(File.Create(package)))
            {
                writer.Write(8);writer.Write("PKGV0023"u8);writer.Write(1);
                writer.Write(10);writer.Write("scene.json"u8);writer.Write(0u);writer.Write(2u);
            }
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)==null,"A truncated package was accepted.");
            using(var append=new FileStream(package,FileMode.Append))append.Write("{}"u8);
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)?.Path==project,"The completed package was not discovered.");
            File.WriteAllText(project,"""{"type":"scene","file":"scene.pkg","title":"\uD800"}""");
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)==null,"Damaged project metadata was not skipped.");
            File.WriteAllText(project,"""{"type":"web","file":"missing.html"}""");
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)==null,"A web project with no entry file was accepted.");
            File.WriteAllText(project,"""{"type":"video","file":"empty.mp4"}""");
            File.WriteAllBytes(Path.Combine(item,"empty.mp4"),[]);
            Assert(WallpaperLibraryService.FindDownloaded([files.Directory],id)==null,"An empty video file was accepted.");
        });
        test("Workshop acquisition observes cancellation during library enumeration and when no roots exist",()=>
        {
            using var stopped=new System.Threading.CancellationTokenSource();
            using var files=new Fixture();
            IEnumerable<string> Roots()
            {
                yield return files.Directory;
                stopped.Cancel();
                yield return files.Directory;
                throw new InvalidOperationException("Library enumeration continued after cancellation.");
            }
            bool canceled=false;
            try{WallpaperLibraryService.FindDownloaded(Roots(),"123456",stopped.Token);}
            catch(OperationCanceledException){canceled=true;}
            Assert(canceled,"Library enumeration ignored cancellation.");
            canceled=false;
            try{SteamWorkshopAcquisition.FindReady(Array.Empty<string>(),"123456",stopped.Token);}
            catch(OperationCanceledException){canceled=true;}
            Assert(canceled,"An empty library search returned a result after cancellation.");
        });
        test("Workshop paths reject traversal segments and require exact numeric IDs",()=>
        {
            using var files=new Fixture();
            string photo=files.File("sample.png");
            Directory.CreateDirectory(Path.Combine(files.Directory,"sub"));
            Assert(WallpaperLibraryService.ContainedFile(files.Directory,"sample.png")==photo,"A valid file was rejected.");
            foreach(string name in new[]{@"sub\..\sample.png","sub/../sample.png",@"sub\.. \sample.png",@"..\sample.png",photo,"sample.png:alternate"})
                Assert(WallpaperLibraryService.ContainedFile(files.Directory,name)=="","An unsafe project path was accepted: "+name);
            foreach(string id in new[]{"../123456","123456\n","123456/1","123456%2F1"})
            {
                bool rejected=false;
                try{WallpaperLibraryService.WorkshopUri(id);}catch(ArgumentException){rejected=true;}
                Assert(rejected,"An unsafe raw Workshop ID was accepted: "+id);
            }
        });
        test("Wallpaper Workshop links reject arbitrary URLs and open only a real item page",()=>
        {
            Assert(WallpaperLibraryService.WorkshopId("https://steamcommunity.com/sharedfiles/filedetails/?id=123456")=="123456"&&WallpaperLibraryService.WorkshopId("123456")=="123456","Valid Workshop item was rejected.");
            foreach(string value in new[]{"https://steamcommunity.com.evil.test/sharedfiles/filedetails/?id=123","file:///C:/secret","steam://run/123","https://example.com/?id=123","123 -control stop","https://steamcommunity.com/sharedfiles/filedetails/?id=x"})Assert(WallpaperLibraryService.WorkshopId(value)==null,"An arbitrary URL was accepted as a Workshop link.");
            Assert(WallpaperLibraryService.WorkshopUri("123456").AbsoluteUri=="steam://url/CommunityFilePage/123456","Wrong Steam deep link.");
        });
        test("Wallpaper Engine commands use documented controls and indivisible filename and JSON arguments",()=>
        {
            using var files=new Fixture();string executable=files.File("wallpaper64.exe");string project=files.File("project.json","{\"type\":\"scene\",\"title\":\"A & B\",\"general\":{\"properties\":{\"rate\":{\"type\":\"slider\",\"text\":\"Темп\",\"min\":0,\"max\":10,\"value\":5},\"sound\":{\"type\":\"bool\",\"value\":false}}}}");
            var launches=new List<ProcessStartInfo>();var engine=new WallpaperEngineClient(launches.Add,_=>true);engine.Open(executable,project,1);var properties=WallpaperEngineClient.ReadProperties(project);engine.ApplyProperties(executable,1,new Dictionary<string,JsonElement>{{"rate",JsonSerializer.SerializeToElement(8)}},properties);engine.Pause(executable,true);
            Assert(launches.Count==3&&launches.All(x=>!x.UseShellExecute&&x.CreateNoWindow),"Engine command launched through a shell.");
            Assert(launches[0].ArgumentList.SequenceEqual(new[]{"-control","openWallpaper","-file",project,"-monitor","1"}),"OpenWallpaper command has unexpected arguments.");
            Assert(launches[1].ArgumentList[3]=="RAW~({\"rate\":8})~END"&&properties[0].Caption=="Темп","Properties used the wrong delimiter or changed an author caption.");
            int count=launches.Count;bool rejected=false;try{engine.ApplyProperties(executable,1,new Dictionary<string,JsonElement>{{"rate",JsonSerializer.SerializeToElement(11)}},properties);}catch(InvalidDataException){rejected=true;}Assert(rejected&&launches.Count==count,"Invalid engine properties reached the process launcher.");
            var stopped=new WallpaperEngineClient(launches.Add,_=>false);try{stopped.Open(executable,project,0);}catch(InvalidOperationException){}Assert(launches.Count==count,"A non-running engine was silently started by a command.");
        });
        test("Wallpaper project properties reject unknown keys and malformed typed values",()=>
        {
            using var files=new Fixture();string project=files.File("project.json","{\"type\":\"web\",\"general\":{\"properties\":{\"sound\":{\"type\":\"bool\",\"value\":false},\"color\":{\"type\":\"color\",\"value\":\"1 1 1\"},\"mode\":{\"type\":\"combo\",\"value\":1,\"options\":[{\"label\":\"One\",\"value\":1}]}}}}");var available=WallpaperEngineClient.ReadProperties(project);
            foreach(var pair in new[]{("missing",JsonSerializer.SerializeToElement(1)),("sound",JsonSerializer.SerializeToElement("true")),("color",JsonSerializer.SerializeToElement("1 0 2")),("mode",JsonSerializer.SerializeToElement(2))})
            {bool rejected=false;try{WallpaperEngineClient.Validate(new Dictionary<string,JsonElement>{{pair.Item1,pair.Item2}},available);}catch(InvalidDataException){rejected=true;}Assert(rejected,"Malformed/unknown project property was accepted.");}
        });
    }

    internal sealed class FakeDesktop:IWallpaperDesktop
    {
        internal readonly WallpaperMonitor[] Displays={new("left","Synthetic primary · 1920 × 1080",0,new Rectangle(0,0,1920,1080),true),new("right","Synthetic second · 2560 × 1440",1,new Rectangle(1920,0,2560,1440),false)};
        internal readonly List<string> Calls=new();internal readonly List<(string Path,string Monitor,string Placement)> Images=new();internal readonly List<FakeVideo> Videos=new();internal readonly HashSet<string> CoveredDisplays=new();
        internal readonly List<FakeWeb> Web=new();
        internal readonly List<(string Executable,string Package,string Assets,FakeVideo Surface)> Scenes=new();
        internal readonly List<WallpaperRenderOptions> SceneOptions=new();
        internal bool FailSceneCreation;
        internal readonly List<string> Covers=new();
        public IDisposable ShowCover(string path,WallpaperMonitor monitor,string placement)
        {
            _=WallpaperPreviewFrames.Decode(File.ReadAllBytes(path),animate:false);
            Covers.Add(monitor.Id);return new MemoryStream();
        }
        internal bool SceneInitiallyOpened=true;
        public bool OnBattery {get;set;}
        public double? CurrentLoad;public double? Load()=>CurrentLoad;
        internal bool? Other;public bool? OtherAudio()=>Other;
        internal readonly List<bool> LockSwitch=new();public void SetLockScreenSwitch(bool enabled)=>LockSwitch.Add(enabled);
        internal int? Visible;public IReadOnlyList<WallpaperMonitor> Monitors(){Calls.Add("monitors");return Visible is int n?Displays[..n]:Displays;}
        public void ApplyImage(string path,WallpaperMonitor monitor,string placement){Calls.Add("image:"+monitor.Id);Images.Add((path,monitor.Id,placement));}
        public IVideoWallpaper CreateVideo(string path,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed){Calls.Add("video:"+monitor.Id);var video=new FakeVideo{Placement=placement,Volume=volume};Videos.Add(video);return video;}
        public IWebWallpaperSurface CreateWeb(string directory,string entry,string data,WallpaperMonitor monitor,double volume,IReadOnlyDictionary<string,JsonElement> properties,Action<Exception> failed)
        {var web=new FakeWeb{Entry=entry,Properties=properties};Web.Add(web);return web;}
        internal bool Network=true;public bool Online()=>Network;
        public IWebWallpaperSurface CreateLink(Uri link,string data,WallpaperMonitor monitor,string placement,double volume,Action<Exception> failed)
        {var web=new FakeWeb{Entry=link.AbsoluteUri,Volume=volume,Failed=failed};Web.Add(web);return web;}
        public IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed)
        {var surface=new FakeVideo{Placement=placement,Opened=SceneInitiallyOpened};Scenes.Add((executable,source,assets,surface));return surface;}
        public IVideoWallpaper CreateScene(string executable,string source,string assets,WallpaperMonitor monitor,string placement,Action<Exception> failed,WallpaperRenderOptions options,IReadOnlyDictionary<string,JsonElement>? properties=null)
        {if(FailSceneCreation)throw new InvalidOperationException("Synthetic scene startup failure.");SceneOptions.Add(options);return CreateScene(executable,source,assets,monitor,placement,failed);}
        internal readonly List<(string Path,string Monitor,string Placement,FakeVideo Surface)> Parallax=new();
        public IVideoWallpaper CreateParallax(string path,WallpaperMonitor monitor,string placement,ParallaxOptions options,Action<Exception> failed)
        {Calls.Add("parallax:"+monitor.Id);var surface=new FakeVideo{Placement=placement,Opened=true,Parallax=options};Parallax.Add((path,monitor.Id,placement,surface));return surface;}
        public bool Covered(WallpaperMonitor monitor,bool fullscreen,bool maximized)=> (fullscreen||maximized)&&CoveredDisplays.Contains(monitor.Id);
    }
    internal sealed class FakeWeb:IWebWallpaperSurface
    {
        internal string Entry="";
        internal IReadOnlyDictionary<string,JsonElement> Properties=new Dictionary<string,JsonElement>();
        internal bool Paused,Disposed,Opened;internal double Volume,Brightness=1,Blur;internal Action<Exception>? Failed;
        public bool Alive=>!Disposed;
        public bool IsOpened=>Opened;
        public void Configure(string placement,double volume)=>Volume=volume;
        public void ConfigureAppearance(double brightness,double blur,double speed=1){Brightness=brightness;Blur=blur;}
        public void SetPaused(bool paused)=>Paused=paused;
        public void SetProperties(IReadOnlyDictionary<string,JsonElement> properties)=>Properties=properties;
        public void Dispose()=>Disposed=true;
    }
    internal sealed class FakeVideo:ISceneWallpaperSurface
    {
        // Scene surfaces only: whether the fake renderer takes live property changes.
        internal bool LiveProperties;internal readonly List<IReadOnlyDictionary<string,JsonElement>> Updates=new();internal Action? Reload;
        public bool TryUpdateProperties(IReadOnlyDictionary<string,JsonElement> changed,Action reload)
        {if(!LiveProperties)return false;Updates.Add(changed);Reload=reload;return true;}
        internal SceneReactions Reactions;internal SceneSong? Song;
        public void React(SceneReactions reactions)=>Reactions=reactions;public void SetSong(SceneSong? song)=>Song=song;
        public bool Alive{get;set;}=true;internal bool Paused,Disposed,Opened;internal string Placement="";internal double Volume;
        internal System.Windows.Media.ImageSource? Shared;
        public Exception? Failure{get;set;}
        internal double Brightness=1,Blur,Speed=1;
        internal ParallaxOptions? Parallax;
        public void ConfigureParallax(ParallaxOptions options)=>Parallax=options;
        public void ConfigureAppearance(double brightness,double blur,double speed=1){Brightness=brightness;Blur=blur;Speed=speed;}
        public System.Windows.Media.ImageSource? SharedImage=>Disposed?null:Shared;
        internal double Position;internal double? Duration;
        public WallpaperVideoSnapshot Snapshot=>new(Alive,Opened,Paused,Position,Duration,0,0,0,0,"",false,0,0,0,0);
        public void SetPaused(bool paused)=>Paused=paused;public void Configure(string placement,double volume){Placement=placement;Volume=volume;}public void Dispose(){Disposed=true;Alive=false;}
    }
    internal sealed class Fixture:IDisposable
    {
        internal string Directory{get;}=Path.Combine(Path.GetTempPath(),"MayBi-wallpaper-tests-"+Guid.NewGuid().ToString("N"));
        internal Fixture()=>System.IO.Directory.CreateDirectory(Directory);
        internal string File(string name,string content="synthetic wallpaper test content"){string path=Path.Combine(Directory,name);System.IO.File.WriteAllText(path,content);return path;}
        public void Dispose(){string path=Path.GetFullPath(Directory);if(!path.StartsWith(Path.GetFullPath(Path.GetTempPath())+"MayBi-wallpaper-tests-",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected test directory.");
            // A closed wallpaper controller still finishes writing its last status in the background.
            for(int attempt=0;;attempt++)
                try{System.IO.Directory.Delete(path,true);return;}
                catch(Exception ex) when(attempt<40&&(ex is IOException or UnauthorizedAccessException)){System.Threading.Thread.Sleep(50);}
        }
    }
}
