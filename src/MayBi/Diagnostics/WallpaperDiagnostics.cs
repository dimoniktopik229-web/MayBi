using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class WallpaperDiagnostics
{
    internal static WallpaperController CreateSettingsPreviewFixture(App app,string directory)
    {
        string image=Path.Combine(directory,"audit-wallpaper.png");
        SyntheticImage(image);
        var entry=WallpaperLibraryService.Import(image);
        entry.Name="Синтетические обои";
        app.Settings.WallpaperLibrary=[entry];
        app.Settings.WallpaperAssignments=[];
        app.Settings.WallpaperEnabled=false;
        return new WallpaperController(app.Settings,app.Store.Log,new WallpaperTests.FakeDesktop(),
            new WallpaperEngineClient(_=>{},_=>false));
    }

    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Wallpaper checks require isolated diagnostics.");
        directory=Path.GetFullPath(directory);
        Directory.CreateDirectory(directory);overlay.Hide();app.Settings.SettingsMaterial="Solid";app.Settings.ReduceMotion=true;
        // The page itself is walked through together with its pictures: --settings-shots --settings-pages=Wallpapers.
        string video=Path.Combine(directory,"synthetic-wallpaper.avi");SyntheticVideo(video);
        await ProbeNativeVideo(video,directory,check);
        await ProbeLayeredHost(video,check);
        try
        {
            using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var frame=new MemoryStream(await WallpaperLockScreen.PrepareAsync(new(video,WallpaperLockScreenSourceKind.VideoFrame),.5,timeout.Token),writable:false);
            var still=new PngBitmapDecoder(frame,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            check("Lock screen prepares a non-empty still PNG from the synthetic video",still.Frames.Count==1&&still.Frames[0].PixelWidth>0);
        }
        catch(Exception error)
        {
            File.WriteAllText(Path.Combine(directory,"lock-screen-frame-error.txt"),error.ToString());
            check("Lock screen prepares a non-empty still PNG from the synthetic video",false);
        }
        string Argument(string key)
        {
            string[] args=Environment.GetCommandLineArgs();
            int index=Array.IndexOf(args,key);
            return index>=0&&index+1<args.Length?args[index+1]:"";
        }
        string workshop=Argument("--wallpaper-workshop-project");
        if(workshop.Length>0)
            await ShowWorkshopProperties(app,directory,workshop,Argument("--wallpaper-workshop-host"),Argument("--wallpaper-workshop-assets"),check);
    }
    private static async Task ShowWorkshopProperties(App app,string directory,string project,string host,string assets,Action<string,bool> check)
    {
        var settings=app.Settings;
        var entry=WallpaperLibraryService.Import(project);
        var previous=(settings.WallpaperLibrary,settings.WallpaperAssignments,settings.WallpaperProfiles,
            settings.WallpaperEnabled,settings.WallpaperEnginePath,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,settings.WallpaperLockProfiles);
        settings.WallpaperLibrary=[entry];settings.WallpaperAssignments=[];settings.WallpaperProfiles=[];
        settings.WallpaperLockProfiles=[];
        settings.WallpaperEnabled=false;settings.WallpaperEnginePath="";
        settings.WallpaperSceneResolution="Display";
        bool bundled=WallpaperSceneHost.Resolve("",AppContext.BaseDirectory).Length>0;
        settings.WallpaperSceneHostPath=bundled?"":host;
        settings.WallpaperSceneAssetsPath=assets;
        var desktop=new WallpaperTests.FakeDesktop();
        desktop.Displays[0]=desktop.Displays[0] with {Bounds=new(0,0,2560,1440)};
        using var manager=new WallpaperController(settings,app.Store.Log,desktop,new WallpaperEngineClient(_=>{},_=>false));
        var window=new SettingsWindow(app){Width=1260,Height=1000};
        try
        {
            window.UseWallpaperDiagnostics(manager);
            byte[]? submitted=null;
            window.UseWallpaperLockScreenDiagnostics((source,png,_)=>{submitted=png;return Task.CompletedTask;},previewScene:true);
            window.OpenCategory("Wallpapers");window.Show();
            await Task.Delay(500);
            var author=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Wallpaper author settings"));
            author.IsExpanded=true;
            window.UpdateLayout();
            var controls=SettingsWindow.SettingTree(author).OfType<FrameworkElement>()
                .Count(x=>UI.Identity(x).StartsWith("wallpaper-author:",StringComparison.Ordinal));
            var play=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Play scene in MayBi");
            check("The actual Workshop project exposes typed author controls and MayBi playback with no external engine",
                controls>20&&play.IsEnabled&&!manager.EngineReady);
            Save(window,Path.Combine(directory,"wallpapers-workshop-real-properties.png"));
            play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Scene Apply starts the local renderer without using a saved helper path",
                bundled&&settings.WallpaperSceneHostPath==""&&desktop.Scenes.Count==1&&
                settings.WallpaperAssignments.Single().NativeSceneApproved);
            foreach(var group in SettingsWindow.SettingTree(author).OfType<Expander>())
                if(group.Header?.ToString()=="Environement")group.IsExpanded=true;
            window.UpdateLayout();
            var viewport=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(x=>UI.Identity(x)=="Settings form viewport");
            double authorOffset=author.TranslatePoint(new Point(0,0),viewport).Y+viewport.VerticalOffset;
            viewport.ScrollToVerticalOffset(Math.Max(0,authorOffset-16));
            await Task.Delay(180);
            window.UpdateLayout();
            Save(window,Path.Combine(directory,"wallpapers-workshop-author-controls.png"));
            var preview=Diagnostics.Descendants(window).OfType<Image>().Single(x=>UI.Identity(x)=="wallpaper-preview:image");
            for(int attempt=0;attempt<240&&preview.Source is not BitmapSource{PixelWidth:2560};attempt++)await Task.Delay(50);
            check("Lost Landscape uses a 2560×1440 desktop preview from SceneHost",
                preview.Source is BitmapSource{PixelWidth:2560,PixelHeight:1440});
            viewport.ScrollToTop();
            window.UpdateLayout();
            Save(window,Path.Combine(directory,"wallpapers-workshop-sharp-preview.png"));
            var destination=Diagnostics.Descendants(window).OfType<ComboBox>().Single(x=>UI.Identity(x)=="Wallpaper destination");
            destination.SelectedValue=true;
            var applyLock=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Set lock screen background");
            for(int attempt=0;attempt<240&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            window.UpdateLayout();
            preview=Diagnostics.Descendants(window).OfType<Image>().Single(x=>UI.Identity(x)=="wallpaper-preview:image");
            var lockAuthor=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Wallpaper author settings"));
            var lockBitmap=preview.Source as BitmapSource;
            int lockFields=SettingsWindow.SettingTree(lockAuthor).OfType<FrameworkElement>()
                .Count(x=>UI.Identity(x).StartsWith("wallpaper-author:",StringComparison.Ordinal));
            File.WriteAllText(Path.Combine(directory,"lock-screen-lost-landscape-preview.json"),JsonSerializer.Serialize(new
            {
                FrameWidth=lockBitmap?.PixelWidth,FrameHeight=lockBitmap?.PixelHeight,
                AuthorControls=lockFields,AuthorVisible=lockAuthor.IsVisible,ApplyEnabled=applyLock.IsEnabled
            }));
            check("Lost Landscape lock screen previews a 2560×1440 SceneHost frame and exposes author settings",
                applyLock.IsEnabled&&lockAuthor.IsVisible&&lockFields>20&&lockBitmap is {PixelWidth:2560,PixelHeight:1440});
            Save(window,Path.Combine(directory,"lock-screen-lost-landscape.png"));
            var previewMotion=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Preview scene animation");
            previewMotion.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&preview.Source is not WriteableBitmap;attempt++)await Task.Delay(50);
            string FrameHash(WriteableBitmap bitmap)
            {
                int stride=bitmap.PixelWidth*4;
                byte[] sample=new byte[stride*bitmap.PixelHeight];
                bitmap.CopyPixels(sample,stride,0);
                return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sample));
            }
            string? first=preview.Source is WriteableBitmap start?FrameHash(start):null;
            bool advancing=false;
            for(int i=0;i<12&&first!=null&&!advancing;i++)
            {
                await Task.Delay(140);
                advancing=preview.Source is WriteableBitmap next&&FrameHash(next)!=first;
            }
            check("Lost Landscape animation renders changing frames inside the lock screen preview",advancing&&submitted==null);
            if(advancing)Save(window,Path.Combine(directory,"lock-screen-scene-animation.png"));
            if(UI.Identity(previewMotion)=="Stop scene preview")previewMotion.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Stopping scene motion restores the Windows still preview",preview.Source==lockBitmap&&applyLock.IsEnabled);
            var hideClock=Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)=="Hide the scene clock");
            bool couldHide=hideClock.IsVisible&&hideClock.IsEnabled;
            hideClock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            window.UpdateLayout();
            check("Lost Landscape can hide the scene clock and date for the Windows clock",
                couldHide&&!hideClock.IsEnabled&&applyLock.IsEnabled);
            Save(window,Path.Combine(directory,"lock-screen-lost-landscape-windows-clock.png"));
            if(applyLock.IsEnabled)applyLock.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for(int attempt=0;attempt<240&&submitted==null&&!applyLock.IsEnabled;attempt++)await Task.Delay(50);
            check("Lost Landscape delivers the same native-size frame to the isolated lock screen backend",
                submitted!=null&&WallpaperLockScreen.DecodePreview(submitted) is {PixelWidth:2560,PixelHeight:1440}&&
                settings.WallpaperLockProfiles.SingleOrDefault(profile=>profile.EntryId==entry.Id) is {} profile&&
                profile.Properties["day"].GetString()=="2"&&profile.Properties["clock"].GetString()=="2");
            if(submitted!=null)File.WriteAllBytes(Path.Combine(directory,"lock-screen-lost-landscape-frame.png"),submitted);
        }
        finally
        {
            window.Close();
            (settings.WallpaperLibrary,settings.WallpaperAssignments,settings.WallpaperProfiles,
                settings.WallpaperEnabled,settings.WallpaperEnginePath,settings.WallpaperSceneHostPath,settings.WallpaperSceneAssetsPath,settings.WallpaperLockProfiles)=previous;
        }
    }
    private static double Contrast(Brush? foreground,Brush? background)
    {
        if(foreground is not SolidColorBrush ink||background is not SolidColorBrush fill)return 0;
        static double Luminance(Color c){static double Linear(byte value){double v=value/255d;return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);}return .2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
        double a=Luminance(ink.Color),b=Luminance(fill.Color);return (Math.Max(a,b)+.05)/(Math.Min(a,b)+.05);
    }
    private static async Task ProbeNativeVideo(string video,string directory,Action<string,bool> check)
    {
        // Same WPF/Windows decoding component as the desktop renderer, in an ordinary
        // isolated test window: no WorkerW request, no SetParent and no desktop changes.
        var media=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Manual,Volume=0,IsMuted=true,Stretch=Stretch.Uniform};var result=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        media.MediaOpened+=(_,_)=>result.TrySetResult(media.NaturalVideoWidth==32&&media.NaturalVideoHeight==32);media.MediaFailed+=(_,args)=>{File.WriteAllText(Path.Combine(directory,"native-video-error.txt"),args.ErrorException?.ToString()??"Unknown decoder failure");result.TrySetResult(false);};
        var stage=new Window{Title="MayBi isolated video decoder check",Width=320,Height=200,ShowActivated=false,ShowInTaskbar=false,Content=media,Background=Brushes.Black};
        try
        {
            stage.Show();media.Source=new Uri(video,UriKind.Absolute);media.Play();var finished=await Task.WhenAny(result.Task,Task.Delay(5000));bool opened=finished==result.Task&&await result.Task;
            await Task.Delay(350);TimeSpan position=media.Position;check("Wallpaper Windows video decoder opens and advances a synthetic local video",opened&&position>TimeSpan.Zero);media.Pause();TimeSpan before=media.Position;await Task.Delay(200);check("Wallpaper paused WPF video stops advancing",!opened||Math.Abs((media.Position-before).TotalMilliseconds)<100);
        }
        finally{media.Stop();media.Close();media.Source=null;stage.Close();}
    }
    private static async Task ProbeLayeredHost(string video,Action<string,bool> check)
    {
        // Exercise the real host/renderer code under an owned synthetic HWND. This
        // never discovers Progman, sends its protocol message or touches Explorer.
        var stage=new Window{Title="MayBi isolated layered host check",Width=320,Height=200,Left=0,Top=0,WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Background=Brushes.Black};
        DesktopVideoWindow? surface=null;long handle=0;Exception? failure=null;
        try
        {
            stage.Show();var parent=new System.Windows.Interop.WindowInteropHelper(stage).Handle;
            surface=DesktopVideoWindow.CreateIsolated(video,new WallpaperMonitor("synthetic-owned-parent","Synthetic native host",0,new System.Drawing.Rectangle(0,0,320,200),true),parent,ex=>failure=ex);
            handle=surface.Snapshot.WindowHandle;
            check("Wallpaper opaque layered host owns a live WPF child renderer",surface.LayeredChildRenderer&&surface.Alive&&surface.Snapshot.ParentHandle==parent.ToInt64()&&!surface.Snapshot.AttachedToDesktop);
            for(int i=0;i<40&&!surface.Snapshot.Opened&&failure==null;i++)await Task.Delay(100);
            await Task.Delay(250);check("Wallpaper layered child renderer opens and advances synthetic video",failure==null&&surface.Snapshot.Opened&&surface.Snapshot.PositionSeconds>0);
            surface.SetPaused(true);double paused=surface.Snapshot.PositionSeconds;await Task.Delay(200);check("Wallpaper layered child renderer holds video position on pause",surface.Snapshot.Paused&&Math.Abs(surface.Snapshot.PositionSeconds-paused)<.1);
        }
        finally
        {
            surface?.Dispose();check("Wallpaper native host disposal destroys its owned HWND",handle!=0&&!DesktopVideoWindow.IsHandleAlive(handle));stage.Close();
        }
    }
    private static void Save(FrameworkElement element,string path)
    {
        element.UpdateLayout();int width=(int)Math.Ceiling(element.ActualWidth),height=(int)Math.Ceiling(element.ActualHeight);if(width<1||height<1)return;
        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render(element);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(path);encoder.Save(output);
    }
    private static void SyntheticImage(string path)
    {
        var drawing=new DrawingVisual();using(var context=drawing.RenderOpen())
        {
            context.DrawRectangle(new LinearGradientBrush(Color.FromRgb(32,65,78),Color.FromRgb(150,183,174),90),null,new Rect(0,0,640,360));
            context.DrawGeometry(new SolidColorBrush(Color.FromArgb(80,210,226,218)),null,Geometry.Parse("M0,260 C180,180 300,330 640,210 L640,360 L0,360Z"));
        }
        var bitmap=new RenderTargetBitmap(640,360,96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(path);encoder.Save(stream);
    }
    internal static void SyntheticVideo(string path)
    {
        // Tiny uncompressed AVI, generated here instead of using a real user's clip.
        const int size=32,frames=30,fps=15,frameBytes=size*size*3;
        using var stream=File.Create(path);using var writer=new BinaryWriter(stream);
        void Four(string value)=>writer.Write(System.Text.Encoding.ASCII.GetBytes(value));
        long Chunk(string id){Four(id);long length=stream.Position;writer.Write(0);return length;}
        void End(long position){long end=stream.Position;stream.Position=position;writer.Write((int)(end-position-4));stream.Position=end;if((stream.Position&1)!=0)writer.Write((byte)0);}
        Four("RIFF");long riff=stream.Position;writer.Write(0);Four("AVI ");long header=Chunk("LIST");Four("hdrl");long avih=Chunk("avih");
        foreach(int n in new[]{1000000/fps,frameBytes*fps,0,0x10,frames,0,1,frameBytes,size,size,0,0,0,0})writer.Write(n);End(avih);
        long strl=Chunk("LIST");Four("strl");long strh=Chunk("strh");Four("vids");Four("DIB ");writer.Write(0);writer.Write((short)0);writer.Write((short)0);foreach(int n in new[]{0,1,fps,0,frames,frameBytes,-1,0})writer.Write(n);foreach(short n in new short[]{0,0,size,size})writer.Write(n);End(strh);
        long format=Chunk("strf");writer.Write(40);writer.Write(size);writer.Write(size);writer.Write((short)1);writer.Write((short)24);foreach(int n in new[]{0,frameBytes,0,0,0,0})writer.Write(n);End(format);End(strl);End(header);
        long movi=Chunk("LIST");Four("movi");long moviOrigin=stream.Position-4;var offsets=new List<int>();
        for(int frame=0;frame<frames;frame++){offsets.Add((int)(stream.Position-moviOrigin));long chunk=Chunk("00db");for(int y=0;y<size;y++)for(int x=0;x<size;x++){writer.Write((byte)(frame*6));writer.Write((byte)(y*7));writer.Write((byte)(x*7));}End(chunk);}End(movi);
        long index=Chunk("idx1");foreach(int offset in offsets){Four("00db");writer.Write(0x10);writer.Write(offset);writer.Write(frameBytes);}End(index);End(riff);
    }
}
