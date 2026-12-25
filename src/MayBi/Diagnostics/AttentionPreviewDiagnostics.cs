using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Pictures of the dock notification counts, the attention dot and hop, the camera and microphone dot,
// and a window kept on top, from synthetic windows and sample senders only. Nothing is read from the
// notification center or the registry: --diagnostics <dir> --isolated-diagnostics --attention-preview-only
internal static class AttentionPreviewDiagnostics
{
    private const string PinTag="MayBi.WindowPin.Owner";

    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Attention previews require isolated diagnostics.");
        Directory.CreateDirectory(directory);
        var s=app.Settings;
        s.UiLanguage="ru";Localization.Configure(s);
        s.MayDockEnabled=s.MayStageEnabled=true;s.MayDockVisibility=s.MayStageVisibility="Always";s.MayDockShowRunning=true;s.MayDockEdge="Bottom";s.MayStageEdge="Right";s.MayDockIconSize=46;s.MayStagePreviewSize=200;s.MayStageHideActive=false;
        s.MayDockPins=[new(){Name="Explorer",Target="explorer.exe"},new(){Name="Windows settings",Target="ms-settings:"}];s.ReduceMotion=true;app.ChangeSettings();
        // The watcher never runs in diagnostic mode; the switch only lets the dock count the sample senders.
        s.ExternalNotifications=true;s.DockNotificationBadges=true;s.DockAttentionBounce=true;
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];
        VisibilityCoordinator.For(app).DiagnosticPublish(new VisibilitySnapshot(1,Environment.TickCount64,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,Rect.Empty,Rect.Empty,screen.DeviceName,false,false));
        await StagePictures(app,screen,directory,check);
        using var manager=new MayDockCoordinator(app,true);
        var sources=new List<Window>();var entries=new List<DockWindow>();
        WindowPins? pins=null;
        try
        {
            foreach(var (name,color,path,left) in new[]{("Studio","#244D68",@"C:\Fixture\Studio.exe",80),("Browser","#435A42",@"C:\Fixture\Browser.exe",420),("Browser","#3A5240",@"C:\Fixture\Browser.exe",470),("Editor","#655170",@"C:\Fixture\Editor.exe",760),("Browser","#6B5A3A",@"C:\Fixture\Browser.exe",520)})
            {
                var content=new StackPanel{Margin=new(22)};content.Children.Add(UI.Text(name+" synthetic window",18,Brushes.White));
                var window=new Window{Title=name+" synthetic window",Width=300,Height=220,Left=screen.WorkingArea.Left+left,Top=screen.WorkingArea.Top+120,WindowStartupLocation=WindowStartupLocation.Manual,
                    ShowInTaskbar=false,ShowActivated=false,Background=UI.Brush(color),Content=content};
                sources.Add(window);window.Show();var handle=new WindowInteropHelper(window).Handle;
                entries.Add(new(handle,(uint)Environment.ProcessId,path,name,window.Title,screen.DeviceName,false,SourceWidth:300,SourceHeight:220));
            }
            manager.SetFixture(entries.ToArray());await Task.Delay(450);
            var dock=manager.Dock!;var stage=manager.Stage!;
            Capture(dock,directory,"dock-0-before-counts");
            // The stack of one app's windows, on both edges, as it looks on the screen (the compositor draws the pictures).
            foreach(string edge in new[]{"Left","Right"})
            {
                s.MayStageEdge=edge;stage.Configure();await Task.Delay(500);
                CaptureScreen(new WindowInteropHelper(stage).Handle,directory,"stage-0-stack-"+edge.ToLowerInvariant());
                check("A stack shows a picture of each window behind the front one ("+edge+")",stage.DiagnosticStackPictures==2&&stage.DiagnosticCornersFilled);
            }

            // 1. Counts: 3 for a single window, 120 for an app with two windows (shows 99+ beside the window count).
            var now=DateTimeOffset.UtcNow;uint id=1;
            var senders=Enumerable.Range(0,3).Select(_=>new DockSender(new(id++,"",now),"Studio"))
                .Concat(Enumerable.Range(0,120).Select(_=>new DockSender(new(id++,"",now),"Browser"))).ToArray();
            manager.CenterChanged(senders);await Task.Delay(300);
            var counts=manager.Counts(entries.GroupBy(e=>e.Path).Select(g=>new DockEntry(g.Key,new(){Name=g.First().Name,Target=g.Key},false,g.ToArray())).ToArray());
            check("Dock counts sample senders by app name (Studio 3, Browser 120)",counts.Values.OrderBy(v=>v).SequenceEqual([3,120]));
            Capture(dock,directory,"dock-1-counts");

            // 2. Attention: a still dot (reduced motion), then the hop mid-flight.
            manager.DiagnosticFlash(entries[3].Handle);await Task.Delay(250);
            check("Dock marks a flashing window with the attention dot",manager.Attention(entries[3]));
            Capture(dock,directory,"dock-2-attention-still");
            s.ReduceMotion=false;
            manager.DiagnosticFlash(entries[0].Handle);await Task.Delay(120);
            Capture(dock,directory,"dock-3-attention-hop");
            await Task.Delay(1200);
            Capture(dock,directory,"dock-4-attention-after-hop");
            s.ReduceMotion=true;

            // 3. Read: the notification center clears, counts leave.
            manager.CenterChanged([]);await Task.Delay(300);
            Capture(dock,directory,"dock-5-counts-cleared");

            // 4. Keep on top: the menu item, then a pin made the same way as Toggle, then its badge and outline.
            typeof(App).GetProperty(nameof(App.PinnedWindows),BindingFlags.Instance|BindingFlags.NonPublic)!.GetSetMethod(true)!.Invoke(app,[pins=new WindowPins(app)]);
            var item=WindowPins.Item(app,entries[1]);
            check("Dock menu item reads «"+item.Header+"», enabled "+item.IsEnabled+(item.ToolTip is string tip?" ("+tip+")":""),Equals(item.Header,"Поверх остальных окон"));
            var target=entries[1];
            var policy=(WindowPinPolicy)typeof(WindowPins).GetField("pins",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(pins)!;
            bool pinned=SetProp(target.Handle,PinTag,Environment.ProcessId)&&Native.SetWindowPos(target.Handle,-1,0,0,0,0,0x0013);
            if(pinned){policy.Add(new(target.Handle,target.Pid));typeof(WindowPins).GetMethod("Refresh",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(pins,null);}
            manager.RefreshPins();await Task.Delay(500);
            check("A pinned window is topmost and reported as pinned",pinned&&pins.Pinned(target));
            var again=WindowPins.Item(app,target);
            check("The menu item of a pinned window is checked",again.IsChecked);
            Capture(dock,directory,"dock-6-pinned-badge");
            Capture(stage,directory,"stage-6-pinned-badge");
            var marks=new StackPanel{Orientation=Orientation.Horizontal,Background=UI.Brush("#4B454D"),Width=460,Height=100};
            foreach(bool open in new[]{false,true}){var mark=new WindowPinMark();mark.Paint(System.Windows.Media.Color.FromRgb(0xF2,0xA0,0x7C));mark.SetOpen(open);marks.Children.Add(mark);}
            CaptureElement(marks,directory,"window-6-pin-closed-open");
            pins.Dispose();await Task.Delay(300);
            check("Ending the pin returns the window to normal order",(Native.GetWindowLong(target.Handle,-20)&8)==0);
            manager.RefreshPins();await Task.Delay(300);
            Capture(dock,directory,"dock-7-unpinned");
            // Now that no other window is on top.
            await PinPictures(directory,check);

            // 4b. Desktop toast identities: the shell names the program behind a Start menu shortcut.
            var probes=new List<string>{"Microsoft.Windows.Explorer","MSEdge","Chrome"};
            try
            {
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
                foreach(dynamic shellItem in shell.NameSpace("shell:AppsFolder").Items())
                {
                    string parsing=shellItem.Path;
                    if(probes.Count<25&&!parsing.Contains('!')&&AppIconCache.NotificationIdentity(parsing))probes.Add(parsing);
                }
            }
            catch(Exception ex){check("Apps folder could not be listed: "+ex.GetType().Name,true);}
            var targets=await ShellWorker.Run(()=>probes.Distinct().Select(p=>(Id:p,Path:DockWindowCatalog.AppTarget(p))).ToArray());
            File.WriteAllLines(Path.Combine(directory,"desktop-toast-identities.txt"),targets.Select(t=>t.Id+" -> "+(t.Path??"(none)")));
            foreach(var t in targets.Take(12))check("Desktop identity "+t.Id+" -> "+(t.Path??"(none)"),true);
            check("The shell names a program for at least one desktop identity",targets.Any(t=>t.Path!=null));

            // 5. Camera and microphone dot on the closed island, with its tooltip.
            overlay.UpdateLayout();
            CaptureIsland(overlay,directory,"island-0-no-devices");
            DeviceUser[] users=[new("Zoom",true,true,@"C:#Fixture#Zoom.exe"),new("Discord",false,true,@"C:#Fixture#Discord.exe")];
            var tooltip=overlay.DiagnosticDevices(users);await Task.Delay(300);
            CaptureIsland(overlay,directory,"island-1-camera-and-microphone");
            if(tooltip?.Content is FrameworkElement card)CaptureElement(card,directory,"island-2-devices-tooltip");
            check("The device dot has a tooltip with both apps",tooltip!=null);
            overlay.DiagnosticDevices([new("Discord",false,true,@"C:#Fixture#Discord.exe")]);await Task.Delay(200);
            CaptureIsland(overlay,directory,"island-3-microphone-only");
            overlay.DiagnosticDevices([]);await Task.Delay(200);
            CaptureIsland(overlay,directory,"island-4-cleared");

            // 6. Spark's screen: every example at the settings size and at the island's own size, then on the island.
            var pictures=new StackPanel();
            foreach(double size in new[]{118d,26d})
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(12,30,12,12)};
                foreach(var (id2,_) in SparkScreens.Examples){var picture=SparkScreens.Picture(id2,size,s);picture.Margin=new(18,0,18,0);row.Children.Add(picture);}
                pictures.Children.Add(row);
            }
            CaptureElement(pictures,directory,"spark-0-examples");
            foreach(var (id2,shown) in SparkScreens.Examples){overlay.DiagnosticSparkScreen(shown);CaptureIsland(overlay,directory,"spark-1-island-"+id2.ToLowerInvariant());}
            var skies=new StackPanel();
            foreach(double size in new[]{118d,26d})
            {
                var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(12,30,12,12)};
                foreach(var weather in SparkWeathers.Examples){var picture=SparkWeathers.Picture(weather,size,s);picture.Margin=new(18,0,18,0);row.Children.Add(picture);}
                skies.Children.Add(row);
            }
            CaptureElement(skies,directory,"spark-2-weather");
            foreach(var weather in SparkWeathers.Examples){overlay.DiagnosticSparkScreen(new(SparkFace.Calm,Weather:weather));CaptureIsland(overlay,directory,"spark-3-island-"+weather.ToString().ToLowerInvariant());}
            overlay.DiagnosticSparkScreen(default);

            // 7. Sensor tiles on the open Status page: as they come, then every way to show them.
            overlay.Reveal(false);await Task.Delay(900);
            overlay.DiagnosticSensors();await Task.Delay(700);
            CaptureIsland(overlay,directory,"sensors-0-status-page");
            overlay.Collapse();await Task.Delay(700);
            var tiles=new WrapPanel{Width=520,Margin=new(12)};int tone=0;
            foreach(string sensorId in MonitorSensors.Ids)foreach(string show in MonitorSensors.Shows(sensorId))
            {
                var look=new Settings();var sensor=MonitorSensors.Edit(look,sensorId);sensor.Show=show;if(show==MonitorSensors.Shows(sensorId)[^1])sensor.Color=MonitorSensors.Colors[tone++%MonitorSensors.Colors.Length];
                var tile=SensorTile.Preview(look,sensorId);tile.Margin=new(6);tiles.Children.Add(tile);
            }
            CaptureElement(tiles,directory,"sensors-1-every-look");
        }
        finally
        {
            pins?.Dispose();
            typeof(App).GetProperty(nameof(App.PinnedWindows),BindingFlags.Instance|BindingFlags.NonPublic)!.GetSetMethod(true)!.Invoke(app,[null]);
            foreach(var window in sources)window.Close();
        }
    }

    // The Stage of the approved mockup: three windows of one app in a stack, a chat and a photo, on both edges.
    private static async Task StagePictures(App app,System.Windows.Forms.Screen screen,string directory,Action<string,bool> check)
    {
        var s=app.Settings;var size=s.MayStagePreviewSize;s.MayStagePreviewSize=223;s.MayDockEnabled=false;app.ChangeSettings();
        var windows=new List<Window>();var entries=new List<DockWindow>();string system=Environment.GetFolderPath(Environment.SpecialFolder.System);
        const string chrome=@"C:\Program Files\Google\Chrome\Application\chrome.exe";
        try
        {
            var wall=SampleWindows.Backdrop();windows.Add(wall);wall.Show();
            void Add(Window window,string name,string path,double x)
            {
                windows.Add(window);window.Left=screen.WorkingArea.Left+x;window.Top=screen.WorkingArea.Top+60;window.Show();
                entries.Add(new(new WindowInteropHelper(window).Handle,(uint)Environment.ProcessId,path,name,window.Title,screen.DeviceName,false,SourceWidth:(int)window.Width,SourceHeight:(int)window.Height));
            }
            Add(SampleWindows.Browser("Фото природы",620,400,4,2,0),"Chrome",chrome,340);
            Add(SampleWindows.Browser("Куда поехать",620,400,2,1,8),"Chrome",chrome,340);
            Add(SampleWindows.Browser("Обзор камеры",620,400,3,2,4),"Chrome",chrome,340);
            Add(SampleWindows.Chat(620,400),"Блокнот",Path.Combine(system,"notepad.exe"),340);
            Add(SampleWindows.Rounded("Поле",620,400,new Image{Source=SampleWindows.Photo(2,1240,800),Stretch=Stretch.Fill},Brushes.Black),"Paint",Path.Combine(system,"mspaint.exe"),340);
            var front=SampleWindows.Browser("Фото с озера",640,460,4,3,0);windows.Add(front);front.Left=screen.WorkingArea.Left+340;front.Top=screen.WorkingArea.Top+60;front.Show();
            using var manager=new MayDockCoordinator(app,true);
            foreach(string edge in new[]{"Left","Right"})
            {
                front.Left=screen.WorkingArea.Left+(edge=="Left"?340:30);s.MayStageEdge=edge;manager.SetFixture(entries.ToArray());manager.Stage!.Configure();
                for(int i=0;i<30&&!(manager.Stage.DiagnosticStackPictures==2&&manager.Stage.DiagnosticCornersFilled);i++)await Task.Delay(100);
                await Task.Delay(500);
                check("Stage mockup: stills behind and in the corners ("+edge+")",manager.Stage.DiagnosticStackPictures==2&&manager.Stage.DiagnosticCornersFilled);
                CaptureScreen(new WindowInteropHelper(wall).Handle,directory,"stage-mockup-"+edge.ToLowerInvariant(),0);
            }
        }
        finally{foreach(var window in windows)window.Close();s.MayStagePreviewSize=size;s.MayDockEnabled=true;app.ChangeSettings();}
    }

    // The pin on a rounded window over a wallpaper, as in the mockup: closed, open under the pointer, and in the title bar
    // of a window without room above it.
    private static async Task PinPictures(string directory,Action<string,bool> check)
    {
        var area=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        var wall=SampleWindows.Backdrop();var window=SampleWindows.Browser("Фото природы",490,286,4,2,0);var badge=new WindowPinBadge(()=>{});
        var color=System.Windows.Media.Color.FromRgb(0xF2,0xA0,0x7C);GetCursorPos(out var before);
        try
        {
            wall.Show();window.Left=area.Left+90;window.Top=area.Top+150;window.Show();var handle=new WindowInteropHelper(window).Handle;
            async Task<bool> At(int x,int y,string name,bool open)
            {
                SetCursorPos(x,y);for(int i=0;i<8;i++){badge.Follow(handle,color,false);await Task.Delay(100);}
                CaptureScreen(handle,directory,name,70);return badge.Opened==open;
            }
            Native.GetWindowRect(handle,out var frame);
            check("The pin rests closed over the corner",await At(frame.Left+200,frame.Bottom+60,"window-6-pin-closed",false));
            check("The close button under the pin does not open it",await At(frame.Right-23,frame.Top+6,"window-6-pin-at-close",false));
            check("The pin opens under the pointer",await At(frame.Right-34,frame.Top-14,"window-6-pin-open",true));
            window.Top=area.Top;window.Left=area.Right-510;await Task.Delay(200);Native.GetWindowRect(handle,out frame);
            check("A window at the top keeps the pin in its title bar",await At(frame.Left+200,frame.Bottom+60,"window-6-pin-title-bar",false));
        }
        finally{SetCursorPos(before.X,before.Y);badge.Close();window.Close();wall.Close();}
    }
    [StructLayout(LayoutKind.Sequential)]private struct Spot{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out Spot point);
    [DllImport("user32.dll")]private static extern bool SetCursorPos(int x,int y);

    // Each surface sits on a neutral backdrop at 2x so badges and dots can be judged.
    private static void Capture(Window window,string directory,string name)
    {
        window.UpdateLayout();
        if(window.Content is FrameworkElement content)CaptureElement(content,directory,name,window.ActualWidth,window.ActualHeight);
    }
    private static void CaptureElement(FrameworkElement element,string directory,string name,double width=0,double height=0)
    {
        if(width<=0||height<=0)
        {
            if(!element.IsLoaded){element.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));element.Arrange(new Rect(element.DesiredSize));element.UpdateLayout();}
            width=Math.Max(element.ActualWidth,element.DesiredSize.Width);height=Math.Max(element.ActualHeight,element.DesiredSize.Height);
        }
        const double scale=2;
        int w=(int)Math.Ceiling(width*scale),h=(int)Math.Ceiling(height*scale);
        if(w<2||h<2)return;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(UI.Brush("#3B3550"),null,new Rect(0,0,width,height));
            drawing.DrawRectangle(new VisualBrush(element){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,width,height));
        }
        Save(visual,w,h,96*scale,directory,name);
    }
    private static void CaptureIsland(OverlayWindow overlay,string directory,string name)
    {
        overlay.UpdateLayout();
        int fullWidth=(int)Math.Ceiling(overlay.ActualWidth),fullHeight=(int)Math.Ceiling(overlay.ActualHeight);
        if(fullWidth<2||fullHeight<2)return;
        var full=new RenderTargetBitmap(fullWidth*2,fullHeight*2,192,192,PixelFormats.Pbgra32);full.Render(overlay);
        int width=Math.Min(full.PixelWidth,(int)Math.Ceiling(overlay.PaintedWidth*2)),height=Math.Min(full.PixelHeight,(int)Math.Ceiling(overlay.PaintedHeight*2));
        if(width<2||height<2)return;
        var cropped=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen()){drawing.DrawRectangle(UI.Brush("#3C4250"),null,new Rect(0,0,width+64,height+40));drawing.DrawImage(cropped,new Rect(32,0,width,height));}
        Save(visual,width+64,height+40,96,directory,name);
    }
    // The outline is its own window behind the target, so only the screen shows both together.
    private static void CaptureScreen(IntPtr target,string directory,string name,int pad=24)
    {
        if(!Native.GetWindowRect(target,out var r))return;
        int left=Math.Max(0,r.Left-pad),top=Math.Max(0,r.Top-pad),width=r.Right-r.Left+2*pad,height=r.Bottom-r.Top+2*pad;
        using var bitmap=new System.Drawing.Bitmap(width,height);
        using(var graphics=System.Drawing.Graphics.FromImage(bitmap))graphics.CopyFromScreen(left,top,0,0,new System.Drawing.Size(width,height));
        bitmap.Save(Path.Combine(directory,name+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
    private static void Save(Visual visual,int width,int height,double dpi,string directory,string name)
    {
        var image=new RenderTargetBitmap(width,height,dpi,dpi,PixelFormats.Pbgra32);image.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool SetProp(IntPtr h,string key,nint value);
}
