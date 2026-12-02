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
    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Wallpaper checks require isolated diagnostics.");
        Directory.CreateDirectory(directory);overlay.Hide();app.Settings.SettingsMaterial="Solid";app.Settings.ReduceMotion=true;
        var originalLibrary=app.Settings.WallpaperLibrary;var originalAssignments=app.Settings.WallpaperAssignments;bool enabled=app.Settings.WallpaperEnabled;string enginePath=app.Settings.WallpaperEnginePath;
        string image=Path.Combine(directory,"synthetic-wallpaper.png");SyntheticImage(image);string video=Path.Combine(directory,"synthetic-wallpaper.avi");SyntheticVideo(video);
        string project=Path.Combine(directory,"project.json");File.WriteAllText(project,"{\"type\":\"scene\",\"title\":\"Синтетическая сцена\",\"preview\":\"synthetic-wallpaper.png\",\"general\":{\"properties\":{\"speed\":{\"text\":\"Темп сцены\",\"type\":\"slider\",\"min\":0,\"max\":2,\"value\":1},\"color\":{\"text\":\"Цвет сцены\",\"type\":\"color\",\"value\":\"0.3 0.5 0.7\"},\"sound\":{\"text\":\"Звук сцены\",\"type\":\"bool\",\"value\":false}}}}");
        string executable=Path.Combine(directory,"wallpaper64.exe");File.WriteAllText(executable,"Synthetic diagnostic sentinel. Never executed.");
        var imageEntry=WallpaperLibraryService.Import(image);imageEntry.Name="Синтетический туман";var videoEntry=WallpaperLibraryService.Import(video);videoEntry.Name="Синтетическое видео";var scene=WallpaperLibraryService.Import(project);
        app.Settings.WallpaperLibrary=new(){imageEntry,videoEntry,scene};app.Settings.WallpaperAssignments=new();app.Settings.WallpaperEnabled=false;app.Settings.WallpaperEnginePath=executable;
        var desktop=new WallpaperTests.FakeDesktop();var launches=new List<System.Diagnostics.ProcessStartInfo>();using var manager=new WallpaperController(app.Settings,app.Store.Log,desktop,new WallpaperEngineClient(launches.Add,_=>true));
        var lockRequests=new List<WallpaperLockScreenSource>();
        var window=new SettingsWindow(app){Width=1000,Height=750};window.UseWallpaperDiagnostics(manager);
        window.UseWallpaperLockScreenDiagnostics((source,_)=>{lockRequests.Add(source);return Task.CompletedTask;});
        window.OpenCategory("Wallpapers");window.Show();
        try
        {
            await Task.Delay(350);window.UpdateLayout();check("Wallpaper diagnostics use synthetic monitors and never call a real wallpaper API",desktop.Images.Count==0&&desktop.Videos.Count==0&&launches.Count==0);
            Save(window,Path.Combine(directory,"wallpapers-1000.png"));
            ListBox Library()=>Diagnostics.Descendants(window).OfType<ListBox>().Single(x=>UI.Identity(x)=="Wallpaper library");
            Button ActionButton(string id)=>Diagnostics.Descendants(window).OfType<Button>().Single(x=>UI.Identity(x)==id);
            var list=Library();
            bool ItemReadable(int index,bool selected)
            {
                var container=list.ItemContainerGenerator.ContainerFromIndex(index) as ListBoxItem;if(container==null||container.IsSelected!=selected)return false;
                var text=Diagnostics.Descendants(container).OfType<TextBlock>().FirstOrDefault(t=>!string.IsNullOrEmpty(t.Text));var frame=container.Template.FindName("WallpaperLibraryFrame",container) as Border;
                Brush? background=frame?.Background;if(background is SolidColorBrush transparent&&transparent.Color.A==0)background=list.Background;
                return text!=null&&text.Text==((WallpaperEntry)list.Items[index]).Name&&Contrast(text.Foreground,background)>=4.5;
            }
            check("Wallpaper selected and normal library captions have at least 4.5:1 computed contrast",ItemReadable(0,true)&&ItemReadable(1,false));
            var details=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>UI.Identity(x)=="section:Selected wallpaper");
            details.IsExpanded=true;window.UpdateLayout();
            var lockScreen=ActionButton("Set lock screen background");
            lockScreen.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Lock screen applies only the selected still image to the isolated backend",lockScreen.IsEnabled&&lockRequests.SequenceEqual(new[]{new WallpaperLockScreenSource(image,WallpaperLockScreenSourceKind.Image)})&&desktop.Images.Count==0);
            var apply=ActionButton("Apply wallpaper");apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);
            apply=ActionButton("Apply wallpaper");
            var primaryText=Diagnostics.Descendants(apply).OfType<TextBlock>().FirstOrDefault(t=>!string.IsNullOrWhiteSpace(t.Text));
            check("Wallpaper primary action caption remains readable after Settings chrome styling",primaryText!=null&&Contrast(primaryText.Foreground,apply.Background)>=4.5&&apply.IsEnabled);
            check("Wallpaper Apply button targets only the selected synthetic display",desktop.Images.Count==1&&desktop.Images[0].Monitor=="left"&&File.Exists(image));
            Library().SelectedItem=scene;await Task.Delay(250);
            var cover=ActionButton("Add still cover to library");
            check("A downloaded scene offers its standalone cover without applying it",cover.IsVisible&&cover.IsEnabled&&desktop.Images.Count==1);
            bool VolumeRowVisible()=>Diagnostics.Descendants(window).OfType<Button>().Any(x=>
                System.Windows.Automation.AutomationProperties.GetAutomationId(x)=="preview:Wallpaper volume"&&x.IsVisible);
            check("A scene hides the entire decorated video volume row",!VolumeRowVisible());
            var expander=Diagnostics.Descendants(window).OfType<Expander>().Single(x=>x.Header?.ToString()==Localization.Text("Properties exposed by this wallpaper"));expander.IsExpanded=true;window.UpdateLayout();
            apply=ActionButton("Apply wallpaper");apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(250);
            check("Wallpaper settings preserve the selected scene after saving",(Library().SelectedItem as WallpaperEntry)?.Id==scene.Id);
            var applyProperties=ActionButton("Apply wallpaper properties");applyProperties.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);
            check("Wallpaper scene and author properties reach only the fake engine launcher",launches.Count==2&&launches[0].ArgumentList.Contains("openWallpaper")&&launches[1].ArgumentList.Contains("applyProperties"));
            var page=(FrameworkElement)typeof(SettingsWindow).GetField("page",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(window)!;page.UpdateLayout();Save(page,Path.Combine(directory,"wallpapers-full-form.png"));
            Library().SelectedItem=videoEntry;await Task.Delay(150);
            check("Selecting a video shows the decorated volume row again",VolumeRowVisible());
            ActionButton("Set lock screen background").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Lock screen requests a still frame for a selected video",lockRequests.Count==2&&lockRequests[1]==new WallpaperLockScreenSource(video,WallpaperLockScreenSourceKind.VideoFrame));
            ActionButton("Apply wallpaper").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(150);check("Wallpaper native video requests use an isolated fake surface",desktop.Videos.Count==1);
            foreach(var width in new[]{640d,480d})
            {
                window.Width=width;window.Height=700;await Task.Delay(120);window.UpdateLayout();Save(window,Path.Combine(directory,$"wallpapers-{width:0}.png"));
                var form=Diagnostics.Descendants(window).OfType<ScrollViewer>().Single(x=>UI.Identity(x)=="Settings form viewport");
                check($"Wallpaper controls fit a {width:0}px settings window",page.ActualWidth<=form.ViewportWidth+1&&page.ActualWidth>0);
            }
            manager.Stop();check("Wallpaper Stop releases all isolated video surfaces",desktop.Videos.All(x=>x.Disposed));
            await ProbeNativeVideo(video,directory,check);
            await ProbeLayeredHost(video,check);
            try
            {
                using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
                using var frame=await WallpaperLockScreen.VideoFrameAsync(video,timeout.Token);
                var still=new PngBitmapDecoder(frame,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                check("Lock screen prepares a non-empty still PNG from the synthetic video",still.Frames.Count==1&&still.Frames[0].PixelWidth>0);
            }
            catch(Exception error)
            {
                File.WriteAllText(Path.Combine(directory,"lock-screen-frame-error.txt"),error.ToString());
                check("Lock screen prepares a non-empty still PNG from the synthetic video",false);
            }
            File.WriteAllText(Path.Combine(directory,"wallpaper-evidence.json"),JsonSerializer.Serialize(new{RealWallpaperChanges=0,SyntheticImageRequests=desktop.Images.Count,SyntheticVideoRequests=desktop.Videos.Count,FakeEngineLaunches=launches.Count,OriginalImagePreserved=File.Exists(image),OriginalVideoPreserved=File.Exists(video),OriginalProjectPreserved=File.Exists(project)},new JsonSerializerOptions{WriteIndented=true}));
        }
        finally{window.Close();app.Settings.WallpaperLibrary=originalLibrary;app.Settings.WallpaperAssignments=originalAssignments;app.Settings.WallpaperEnabled=enabled;app.Settings.WallpaperEnginePath=enginePath;}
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
    private static void SyntheticVideo(string path)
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
