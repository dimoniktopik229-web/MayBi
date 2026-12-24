using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class WallpaperRenderTests
{
    // Synthetic 16x9 two-color GIF, two 120 ms frames and an infinite loop.
    // WPF's GIF encoder drops the frame-delay metadata on this Windows build.
    internal static byte[] AnimatedPreviewFixture()=>Convert.FromBase64String(
        "R0lGODlhEAAJAIEAAB48KAAAAAAAAAAAACH/C05FVFNDQVBFMi4wAwEAAAAh+QQIDAAAACwAAAAAEAAJAAAIFgABCBxIsKDBgwgTKlzIsKHDhxARBgQAIfkECAwAAAAsAAAAABAACQCB3DwoAAAAAAAAAAAACBYAAQgcSLCgwYMIEypcyLChw4cQEQYEADs=");
    internal static void Run(Action<string,Action> test)
    {
        static void Assert(bool value,string reason){if(!value)throw new Exception(reason);}
        test("Scene EOF preserves compiler diagnostics, shows a still once and stops after three attempts",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");
            File.WriteAllBytes(files.File("preview.gif"),AnimatedPreviewFixture());
            var entry=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\",\"preview\":\"preview.gif\"}"));
            var desktop=new WallpaperTests.FakeDesktop{SceneInitiallyOpened=false};
            var settings=new Settings{WallpaperLibrary=[entry]};
            var errors=new System.Collections.Generic.List<Exception>();
            using var manager=new WallpaperController(settings,errors.Add,desktop);
            var now=DateTime.UtcNow;manager.Clock=()=>now;
            void Apply()=>manager.ApplyNativeScene(entry,[desktop.Displays[1]],"Fit",executable,"");
            const string shader="glslang(parse): ERROR: ww:1530: 'macro expansion' : unexpected '#' mix";
            errors.Clear(); // Only count failures after requesting the scene.
            Apply();
            for(int attempt=1;attempt<=3;attempt++)
            {
                Assert(desktop.Scenes.Count==attempt,"Unexpected number of renderer launches.");
                var surface=desktop.Scenes.Last().Surface;
                try{WorkshopSceneFrames.ReadFrameAsync(new MemoryStream([1]),new byte[4],
                    System.Threading.Tasks.Task.FromResult(shader+"\nMayBi live: renderer reported initialization errors"),TimeSpan.FromSeconds(1),default).GetAwaiter().GetResult();}
                catch(InvalidDataException error){surface.Failure=error;}
                surface.Alive=false;manager.Tick();
                Assert(manager.Status.Contains(shader)&&manager.Status==manager.SceneStatus(entry,[desktop.Displays[1]])&&
                    manager.Status!=WallpaperController.RestoringStatus,"The shader diagnostic was lost.");
                now+=TimeSpan.FromMinutes(1);manager.Tick();
            }
            Apply();
            Assert(desktop.Scenes.Count==3&&!manager.Recovering&&errors.Single().ToString().Contains("renderer reported initialization errors")&&
                desktop.Covers.Single()=="right"&&settings.WallpaperAssignments.Count==0,"Fallback changed assignments, retried or logged repeatedly.");
            File.SetLastWriteTimeUtc(executable,now);Apply();
            Assert(desktop.Scenes.Count==4,"Updating the renderer did not unblock the scene.");
        });
        test("Scene without a usable preview freezes the previous frame or exposes Windows",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");files.File("broken.png");
            var entry=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\",\"preview\":\"broken.png\"}"));
            var video=WallpaperLibraryService.Import(files.File("previous.mp4"));
            var desktop=new WallpaperTests.FakeDesktop{SceneInitiallyOpened=false};
            using var manager=new WallpaperController(new Settings{WallpaperLibrary=[entry,video]},_=>{},desktop);
            manager.Apply(video,[desktop.Displays[0]],"Fill",0);
            var previous=desktop.Videos.Single();previous.Opened=true;
            manager.ApplyNativeScene(entry,desktop.Displays,"Fit",executable,"");
            foreach(var scene in desktop.Scenes)scene.Surface.Alive=false;
            manager.Tick();manager.Tick();
            Assert(previous.Paused&&!previous.Disposed&&desktop.Images.Count==0&&desktop.Covers.Count==0&&
                manager.SceneStatus(entry,[desktop.Displays[0]])!=manager.SceneStatus(entry,[desktop.Displays[1]]),
                "A broken cover lost the previous frame or changed the Windows background.");
            manager.Apply(video,desktop.Displays,"Fill",0);
            Assert(!manager.Recovering&&manager.SceneStatus(entry,desktop.Displays)==null,"Changing wallpaper retained a scene retry.");
        });
        test("Wallpaper preview frames preserve GIF motion, timing, bounded memory and cancellation",()=>
        {
            byte[] bytes=AnimatedPreviewFixture();
            Assert(WallpaperPreviewFrames.Decode(bytes,animate:false).Frames.Length==1,"Reduced-motion preview decoded an animation.");
            var decoded=WallpaperPreviewFrames.Decode(bytes);
            Assert(decoded.Frames.Length==2&&decoded.Delays.All(delay=>delay==TimeSpan.FromMilliseconds(120)),"The preview lost GIF frames or author timing.");
            var first=new byte[16*9*4];var second=new byte[first.Length];
            decoded.Frames[0].CopyPixels(first,16*4,0);decoded.Frames[1].CopyPixels(second,16*4,0);
            Assert(!first.SequenceEqual(second)&&decoded.Frames.All(frame=>frame.IsFrozen),"Animation frames are identical or dispatcher-bound.");
            using var cancelled=new System.Threading.CancellationTokenSource();cancelled.Cancel();
            bool stopped=false;try{WallpaperPreviewFrames.Decode(bytes,cancelled.Token);}catch(OperationCanceledException){stopped=true;}
            Assert(stopped,"A cancelled preview decoded all frames.");
            bool bounded=false;try{WallpaperPreviewFrames.Decode(new byte[WallpaperPreviewFrames.MaximumBytes+1]);}catch(InvalidDataException){bounded=true;}
            Assert(bounded,"An oversized encoded preview was accepted.");
        });
        test("Wallpaper rendering keeps older profile defaults and normalizes malformed controls",()=>
        {
            var old=JsonSerializer.Deserialize<Settings>("{}")!;
            Assert(old.WallpaperQuality=="Balanced"&&old.WallpaperFps==30,"Older profiles changed the native scene budget.");
            Assert(old.WallpaperPauseLocked&&old.WallpaperShowTypeBadges&&old.WallpaperRememberManagerTab&&old.WallpaperManagerHomeTab=="collection","Older profiles changed lock or collection defaults.");
            var entry=new WallpaperEntry{Path="synthetic.mp4"};
            old.WallpaperLibrary.Add(entry);
            old.WallpaperAssignments.Add(new(){Monitor="left",EntryId=entry.Id,Brightness=double.NaN,Blur=double.PositiveInfinity});
            old.WallpaperQuality="unknown";old.WallpaperFps=123;old.NormalizeWallpapers();
            Assert(old.WallpaperQuality=="Balanced"&&old.WallpaperFps==30&&old.WallpaperAssignments.Single().Brightness==1&&old.WallpaperAssignments.Single().Blur==0,"Malformed renderer values survived normalization.");
            var assignment=JsonSerializer.Deserialize<WallpaperAssignment>("{}")!;
            Assert(assignment.Brightness==1&&assignment.Blur==0,"Older assignments became dim or blurred.");
        });
        test("Wallpaper scene budget bounds landscape portrait and ultrawide frames",()=>
        {
            foreach(var size in new[]{(3840,2160),(1080,1920),(5120,1440),(480,320)})
            foreach(string quality in new[]{"Low","Balanced","High"})
            {
                var options=WallpaperRenderOptions.Create(quality,60,size.Item1,size.Item2);
                int longSide=quality=="Low"?640:quality=="High"?1920:960;
                int shortSide=quality=="Low"?360:quality=="High"?1080:540;
                int maxWidth=size.Item1>=size.Item2?longSide:shortSide;
                int maxHeight=size.Item1>=size.Item2?shortSide:longSide;
                Assert(options.Width<=maxWidth&&options.Height<=maxHeight&&options.Width<=size.Item1&&options.Height<=size.Item2&&options.Fps==60,"Scene frame exceeded its quality cap or upscaled a display.");
                Assert(Math.Abs(options.Width/(double)options.Height-size.Item1/(double)size.Item2)<.03,"Scene budget distorted the monitor aspect ratio.");
            }
            Assert(WallpaperRenderOptions.Create("High",30,3840,2160,"720")==new WallpaperRenderOptions(1280,720,30),"The resolution cap exceeded 720p.");
            Assert(WallpaperRenderOptions.Create("Low",30,3840,2160,"720")==new WallpaperRenderOptions(1280,720,30),"An explicit 720p resolution did not override the legacy quality budget.");
            Assert(WallpaperRenderOptions.Create("Balanced",60,2560,1440,"Display")==new WallpaperRenderOptions(2560,1440,60),"Display mode did not use the physical 1440p monitor size.");
            Assert(WallpaperRenderOptions.Create("Low",60,2560,1440,"1080")==new WallpaperRenderOptions(1920,1080,60),"The explicit 1080p cap depended on the quality preset.");
            Assert(WallpaperRenderOptions.Create("High",60,1440,2560,"720")==new WallpaperRenderOptions(720,1280,60),"The 720p cap was not rotated for a portrait display.");
            Assert(WallpaperRenderOptions.Create("Balanced",30,1365,767,"Display")==new WallpaperRenderOptions(1365,767,30),"Display mode changed supported odd native dimensions.");
            Assert(WallpaperRenderOptions.Create("Balanced",60,3840,2160)==new WallpaperRenderOptions(960,540,60),"The legacy quality default changed its balanced budget.");
            foreach(var size in new[]{(5120,1440),(7680,4320),(2160,3840)})
            {
                var options=WallpaperRenderOptions.Create("High",60,size.Item1,size.Item2,"Display");
                Assert(WallpaperRenderOptions.IsSupportedFrame(options.Width,options.Height)&&options.Width<=size.Item1&&options.Height<=size.Item2,"Display mode exceeded the transport limits or upscaled.");
                Assert(Math.Abs(options.Width/(double)options.Height-size.Item1/(double)size.Item2)<.01,"Display transport cap distorted aspect ratio.");
            }
        });
        test("Wallpaper global rendering refresh recreates scenes and preserves pause without restarting video",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");
            var scene=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var video=WallpaperLibraryService.Import(files.File("video.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){scene,video},WallpaperQuality="Balanced",WallpaperFps=60,WallpaperSceneResolution="Display"};
            var desktop=new WallpaperTests.FakeDesktop();using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.ApplyNativeScene(scene,new[]{desktop.Displays[1]},"Fit",executable,"");
            manager.Apply(video,new[]{desktop.Displays[0]},"Fill",.2,brightness:.6,blur:3,speed:1.25);
            Assert(desktop.SceneOptions.Last()==new WallpaperRenderOptions(2560,1440,60),"The 1440p display was not passed to the scene factory at its native resolution.");
            manager.TogglePause();var firstScene=desktop.Scenes.Single().Surface;var firstVideo=desktop.Videos.Single();
            settings.WallpaperSceneResolution="1080";manager.SettingsChanged();
            Assert(firstScene.Disposed&&desktop.Scenes.Count==2&&desktop.Scenes.Last().Surface.Paused,"A scene budget change lost pause state or leaked its previous renderer.");
            Assert(ReferenceEquals(firstVideo,desktop.Videos.Single())&&!firstVideo.Disposed&&firstVideo.Paused,"Global scene budget restarted the ordinary video decoder.");
            Assert(firstVideo.Brightness==.6&&firstVideo.Blur==3&&firstVideo.Speed==1.25,"Appearance or playback speed did not reach the existing video surface.");
            Assert(desktop.SceneOptions.Last()==new WallpaperRenderOptions(1920,1080,60),"The 1080p limit and FPS did not reach the scene factory.");
            settings.WallpaperSceneResolution="720";manager.SettingsChanged();
            Assert(desktop.Scenes.Count==3&&desktop.SceneOptions.Last()==new WallpaperRenderOptions(1280,720,60)&&desktop.Scenes.Last().Surface.Paused,
                "The resolution limit did not replace the renderer at the selected budget and preserve pause.");
            settings.WallpaperSceneResolution="Display";manager.SettingsChanged();
            Assert(desktop.Scenes.Count==4&&desktop.SceneOptions.Last()==new WallpaperRenderOptions(2560,1440,60)&&desktop.Scenes.Last().Surface.Paused,
                "Returning to Display did not restore native 1440p while preserving pause.");
            desktop.Displays[0]=desktop.Displays[0] with {Bounds=new(0,0,2560,1440)};
            desktop.Displays[1]=desktop.Displays[1] with {Bounds=new(2560,0,1600,900)};
            manager.RefreshDisplays();
            Assert(desktop.Scenes.Count==5&&desktop.SceneOptions.Last()==new WallpaperRenderOptions(1600,900,60)&&desktop.Videos.Count==2&&desktop.Scenes.Last().Surface.Paused&&
                desktop.Videos.Last().Paused,"Display refresh lost the new physical size or manual pause policy.");
            var saved=settings.WallpaperAssignments.Single(a=>a.EntryId==video.Id);
            Assert(saved.Brightness==.6&&saved.Blur==3&&saved.Speed==1.25,"Applying native visual adjustments did not persist them.");
        });
        test("Wallpaper preferences follow each entry and first selected monitor without reusing approvals",()=>
        {
            using var files=new WallpaperTests.Fixture();
            var first=WallpaperLibraryService.Import(files.File("first.mp4"));var second=WallpaperLibraryService.Import(files.File("second.mp4"));
            var settings=new Settings{WallpaperLibrary=new(){first,second}};var desktop=new WallpaperTests.FakeDesktop();
            using var manager=new WallpaperController(settings,_=>{},desktop);
            manager.Apply(first,new[]{desktop.Displays[0]},"Fit",.3,brightness:.5,blur:2,speed:.75);
            manager.Apply(first,new[]{desktop.Displays[1]},"Center",.7,brightness:.8,blur:4,speed:1.5);
            manager.Apply(second,new[]{desktop.Displays[0]},"Fill",0);
            var left=manager.FindPreferences(first,new[]{desktop.Displays[0]})!;
            var right=manager.FindPreferences(first,new[]{desktop.Displays[1],desktop.Displays[0]})!;
            Assert(left.Placement=="Fit"&&left.Brightness==.5&&left.Speed==.75&&right.Placement=="Center"&&right.Volume==.7,"Swapping wallpapers lost display-specific controls or used the wrong selected display.");
            left.Brightness=0;
            Assert(manager.FindPreferences(first,new[]{desktop.Displays[0]})!.Brightness==.5,"Reading preferences exposed mutable live settings.");
            Assert(settings.WallpaperProfiles.All(p=>!p.NativeSceneApproved&&!p.NativeWebApproved),"History granted renderer startup permission.");
            var old=new Settings{WallpaperLibrary=new(){first,second},WallpaperAssignments=new(){new(){Monitor="left",EntryId=first.Id,Placement="Fit",Brightness=.4}}};
            using var oldManager=new WallpaperController(old,_=>{},new WallpaperTests.FakeDesktop());
            oldManager.Apply(second,new[]{desktop.Displays[0]},"Fill",0);
            Assert(oldManager.FindPreferences(first,new[]{desktop.Displays[0]})?.Brightness==.4,"The first switch discarded an older active assignment.");
            var restored=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
            Assert(restored.WallpaperProfiles.Any(p=>p.EntryId==first.Id&&p.Monitor=="left"&&p.Speed==.75),"Preferences did not persist independently of active assignments.");
            manager.Remove(first);
            Assert(settings.WallpaperProfiles.All(p=>p.EntryId!=first.Id)&&File.Exists(first.Path),"Removing an entry retained its history or deleted its source.");
        });
        test("Wallpaper renderer creation failures preserve the previous paused scene and its saved controls",()=>
        {
            using var files=new WallpaperTests.Fixture();string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");
            var scene=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var settings=new Settings{WallpaperLibrary=new(){scene}};var desktop=new WallpaperTests.FakeDesktop();int failures=0;
            using var manager=new WallpaperController(settings,_=>failures++,desktop);
            manager.ApplyNativeScene(scene,new[]{desktop.Displays[0]},"Fit",executable,"",brightness:.7,blur:2);
            manager.TogglePause();var previous=desktop.Scenes.Single().Surface;
            desktop.FailSceneCreation=true;settings.WallpaperFps=60;manager.SettingsChanged();
            Assert(failures==1&&!previous.Disposed&&previous.Paused&&manager.HasVideos,"A failed replacement destroyed the previous scene or cleared its pause.");
            Assert(settings.WallpaperAssignments.Single().Brightness==.7,"Renderer failure changed the saved appearance.");
            manager.Stop();Assert(previous.Disposed,"Stopping after a failed replacement leaked the previous surface.");
        });
        test("Wallpaper scene commits only the latest ready replacement and preserves it on failed startup or save",()=>
        {
            using var files=new WallpaperTests.Fixture();
            string executable=files.File("MayBi.SceneHost.exe");files.File("scene.pkg");
            var scene=WallpaperLibraryService.Import(files.File("project.json","{\"type\":\"scene\",\"file\":\"scene.json\"}"));
            var settings=new Settings{WallpaperLibrary=new(){scene}};
            var desktop=new WallpaperTests.FakeDesktop{SceneInitiallyOpened=false};
            int saves=0,failures=0;
            bool failSave=false;
            using var manager=new WallpaperController(settings,_=>failures++,desktop,persistSceneSettings:()=>
            {
                if(failSave)throw new IOException("Synthetic preference save failure.");
                saves++;
            });
            void Request(double brightness)=>manager.ApplyNativeScene(scene,new[]{desktop.Displays[0]},"Fit",executable,"",brightness:brightness);

            Request(.7);
            manager.SettingsChanged();
            var previous=desktop.Scenes.Single().Surface;
            Assert(!previous.Disposed&&manager.HasVideos&&!settings.WallpaperEnabled&&settings.WallpaperAssignments.Count==0&&saves==0,
                "A pending first scene was lost on settings refresh or saved before its first frame.");
            previous.Opened=true;manager.Tick();manager.TogglePause();
            Assert(previous.Paused&&settings.WallpaperEnabled&&saves==1,"First-frame promotion lost pause policy or failed to persist the scene.");

            Request(.4);var superseded=desktop.Scenes.Last().Surface;
            Request(.5);var broken=desktop.Scenes.Last().Surface;
            Assert(superseded.Disposed&&!previous.Disposed&&broken.Paused&&settings.WallpaperAssignments.Single().Brightness==.7,
                "Superseding a pending scene disposed the active scene, changed saved controls or lost pause.");
            broken.Alive=false;manager.Tick();
            Assert(broken.Disposed&&!previous.Disposed&&settings.WallpaperAssignments.Single().Brightness==.7&&saves==1&&failures==1,
                "Failure before the first frame replaced the running scene or changed saved controls.");

            failSave=true;Request(.6);var unsaved=desktop.Scenes.Last().Surface;
            unsaved.Opened=true;manager.Tick();
            Assert(unsaved.Disposed&&!previous.Disposed&&settings.WallpaperAssignments.Single().Brightness==.7&&saves==1&&failures==2,
                "A failed preference write replaced the active scene or changed saved controls.");

            failSave=false;Request(.8);var ready=desktop.Scenes.Last().Surface;
            ready.Opened=true;manager.Tick();
            Assert(previous.Disposed&&!ready.Disposed&&ready.Paused&&settings.WallpaperAssignments.Single().Brightness==.8&&saves==2,
                "A ready scene failed to replace the previous renderer and persist its controls.");
            Request(.9);var cancelled=desktop.Scenes.Last().Surface;
            manager.Stop();cancelled.Opened=true;manager.Tick();
            Assert(ready.Disposed&&cancelled.Disposed&&!manager.HasVideos&&!settings.WallpaperEnabled&&saves==2,
                "Stopping did not cancel pending activation or allowed it to persist afterwards.");
        });
        test("Full screen means one thing everywhere: a bare window over the whole display",()=>
        {
            var display=new FullscreenForeground.Bounds{Left=0,Top=0,Right=1920,Bottom=1080};
            var browser=new FullscreenForeground.Bounds{Left=-8,Top=-8,Right=1928,Bottom=1088};
            Assert(FullscreenForeground.Covers("UnityWndClass",display,display,false),"A game over the display is full screen.");
            Assert(!FullscreenForeground.Covers("Chrome_WidgetWin_1",browser,display,true),"A maximized window with a title bar is not.");
            Assert(!FullscreenForeground.Covers("WorkerW",display,display,false)&&!FullscreenForeground.Covers("Shell_TrayWnd",display,display,false),"The desktop is not.");
            Assert(!FullscreenForeground.Covers("XamlExplorerHostIslandWindow",display,display,false)&&FullscreenForeground.Covers("ApplicationFrameWindow",display,display,false),"Task View is not, a store app is.");
            Assert(!FullscreenForeground.Covers("Notepad",new(){Left=0,Top=0,Right=1920,Bottom=1040},display,false),"A window above the taskbar is not.");
        });
        test("A video wallpaper names the codec Windows is missing",()=>
        {
            static byte[] Box(string type,params byte[][] parts)
            {
                byte[] body=parts.SelectMany(part=>part).ToArray();int size=body.Length+8;
                return new[]{(byte)(size>>24),(byte)(size>>16),(byte)(size>>8),(byte)size}.Concat(System.Text.Encoding.ASCII.GetBytes(type)).Concat(body).ToArray();
            }
            static byte[] Track(string format)=>Box("trak",Box("stsd",new byte[8],Box(format,new byte[20])));
            static string? Name(byte[] file)=>VideoCodecHint.Extension(new MemoryStream(file))?.Name;
            byte[] type=Box("ftyp",new byte[16]),picture=Box("mdat",new byte[5000]);
            Assert(Name(type.Concat(picture).Concat(Box("moov",Track("mp4a"),Track("hvc1"))).ToArray())=="HEVC Video Extensions","H.265 at the end of the file was missed.");
            Assert(Name(type.Concat(Box("moov",Track("av01"))).Concat(picture).ToArray())=="AV1 Video Extension","AV1 was missed.");
            Assert(Name(type.Concat(Box("moov",Track("avc1"),Track("mp4a"))).Concat(picture).ToArray())==null,"H.264 needs nothing.");
            byte[] web=new byte[]{0x1A,0x45,0xDF,0xA3}.Concat(new byte[60]).Concat(System.Text.Encoding.ASCII.GetBytes("V_VP9")).ToArray();
            Assert(Name(web)=="VP9 Video Extensions"&&Name(new byte[5])==null&&Name(new byte[400])==null&&VideoCodecHint.Extension(@"Z:\missing.mp4")==null,"WebM or a damaged file was read wrong.");
            // With the codec in place the real error stays, whatever it is.
            var broken=new InvalidOperationException("broken");string clip=Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(clip,web);
                Assert(ReferenceEquals(VideoCodecHint.Failure(clip,broken,_=>true),broken)&&VideoCodecHint.Failure(clip,broken,_=>false).InnerException==broken,"An installed codec was suggested again.");
            }
            finally{File.Delete(clip);}
        });
        test("Wallpaper static corrections use a cached bounded image and preserve the original bytes",()=>
        {
            using var files=new WallpaperTests.Fixture();string source=Path.Combine(files.Directory,"white.png"),cache=Path.Combine(files.Directory,"cache");
            byte[] pixels=Enumerable.Repeat((byte)255,8*6*4).ToArray();
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(8,6,96,96,PixelFormats.Bgra32,null,pixels,8*4)));
            using(var stream=File.Create(source))encoder.Save(stream);
            byte[] original=SHA256.HashData(File.ReadAllBytes(source));
            Assert(WallpaperAppearance.AdjustImage(source,1,0,cache)==source&&!Directory.Exists(cache),"Default image settings created a derivative.");
            string corrected=WallpaperAppearance.AdjustImage(source,.5,0,cache);
            Assert(corrected!=source&&File.Exists(corrected)&&WallpaperAppearance.AdjustImage(source,.5,0,cache)==corrected,"Corrections did not use a reusable MayBi cache.");
            using(var stream=File.OpenRead(corrected))
            {
                var frame=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                var converted=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0);byte[] result=new byte[converted.PixelWidth*converted.PixelHeight*4];converted.CopyPixels(result,converted.PixelWidth*4,0);
                Assert(frame.PixelWidth==8&&frame.PixelHeight==6&&result[0] is >=120 and <=135,"Correction upscaled the image or did not reduce brightness.");
            }
            Assert(original.SequenceEqual(SHA256.HashData(File.ReadAllBytes(source))),"Static correction modified the selected original.");
        });
    }
}
