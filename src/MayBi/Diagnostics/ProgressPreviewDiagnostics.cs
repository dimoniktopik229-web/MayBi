using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using TextBlock=System.Windows.Controls.TextBlock;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders the island with synthetic transfers and the notification center with synthetic history
// to PNG files, from an isolated profile: --diagnostics <dir> --isolated-diagnostics --progress-preview-only
internal static class ProgressPreviewDiagnostics
{
    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);
        app.Settings.Preset="Mac";app.Settings.Width=445;app.Settings.Height=41;app.Settings.HoverPeek=app.Settings.CompactLayout=true;app.Settings.TwoStageHover=false;app.Settings.AmbientColorSource="Custom blend";app.Settings.AmbientCustomColor="#1C8296";app.Settings.AmbientSecondaryColor="#C89632";app.ChangeSettings();
        overlay.Show();await Task.Delay(600);
        var game=new ProgressOperation("steam:1",ProgressSource.Steam,"Cyberpunk 2077",.63,44_238_000_000,69_800_000_000,18_900_000,1350,"Downloading");
        var browser=new ProgressOperation("browser:a",ProgressSource.Browser,"setup.exe",.31,212_000_000,680_000_000,6_300_000,74,"Downloading",NotifyWhenDone:false);
        var copy=new ProgressOperation("copy:1:a",ProgressSource.Copy,"Отпуск 2026 — все фотографии и видео.zip",.41,3_500_000_000,8_600_000_000,212_000_000,24,"Copying");
        void Set(ProgressSource source,params ProgressOperation[] items)=>app.Progress!.Publish(source,items,false);
        async Task Hover(string file){overlay.PreviewActivity();await Task.Delay(1200);Save(overlay,Path.Combine(directory,file));overlay.Collapse();await Task.Delay(700);}
        Set(ProgressSource.Steam,game);await Task.Delay(700);
        check("Closed island shows the transfer progress: "+overlay.ProgressStripVisible+", "+overlay.ClosedProgressText,overlay.ProgressStripVisible&&overlay.ClosedProgressText.Replace('\u00a0',' ')=="63 % · Cyberpunk 2077");
        Save(overlay,Path.Combine(directory,"island-closed.png"));
        overlay.PreviewActivity();await Task.Delay(1200);
        check("Hover shows only the transfers while they run",overlay.PeekPage=="progress"&&overlay.HoverDeckIds.Length==1);
        Save(overlay,Path.Combine(directory,"island-hover-one.png"));overlay.Collapse();await Task.Delay(700);
        // The approved picture of page 25: one download with the files that arrived before it.
        Set(ProgressSource.Steam);var history=app.Tools!.RecentDownloads;history.Clear();var day=DateTime.Today;
        history.Add("Phone","Фото с отпуска.jpg",4_404_019,"",new(day.AddHours(-3)));history.Add("Browser","Договор.pdf",2_516_582,"",new(day.AddMinutes(1)));
        var archive=new ProgressOperation("browser:z",ProgressSource.Browser,"Обои_закат.zip",.34,39_845_888,117_440_512,3_700_000,20,"Downloading",NotifyWhenDone:false);
        Set(ProgressSource.Browser,archive);await Task.Delay(500);await Hover("island-hover-download.png");
        Set(ProgressSource.Browser,archive with{State=ProgressOperationState.Completed,Fraction=1});await Task.Delay(300);await Hover("island-hover-download-done.png");
        history.Clear();Set(ProgressSource.Browser);Set(ProgressSource.Steam,game);
        Set(ProgressSource.Browser,browser);Set(ProgressSource.Copy,copy);await Task.Delay(300);
        await Hover("island-hover-list.png");
        app.Settings.ProgressTiles=true;await Hover("island-hover-tiles.png");
        Set(ProgressSource.Steam,game with{Paused=true,BytesPerSecond=0});Set(ProgressSource.Browser,browser with{State=ProgressOperationState.Failed,BytesPerSecond=0});Set(ProgressSource.Copy,copy,copy with{Id="copy:1:b",Name="Проект",State=ProgressOperationState.Cancelled});
        await Task.Delay(500);Save(overlay,Path.Combine(directory,"island-closed-failed.png"));
        await Hover("island-hover-states-tiles.png");
        app.Settings.ProgressTiles=false;await Hover("island-hover-states-list.png");
        Set(ProgressSource.Steam);Set(ProgressSource.Browser);Set(ProgressSource.Copy);await Task.Delay(500);
        async Task Settled(double value,string name)
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(clock.ElapsedMilliseconds<1500&&(clock.ElapsedMilliseconds<600||Math.Abs(overlay.ProgressStripValue-value)>.005))await Task.Delay(50);
            check(FormattableString.Invariant($"The line of the {name} reaches {value} in {clock.ElapsedMilliseconds} ms, now {overlay.ProgressStripValue:0.###}"),Math.Abs(overlay.ProgressStripValue-value)<=.005);
        }
        overlay.DiagnosticFeedFeedback(false,62);await Task.Delay(600);
        check("Volume shows on the closed island itself",overlay.ProgressStripVisible&&(overlay.DiagnosticVolumeIndicators?.VisibleCount??0)<System.Windows.Forms.Screen.AllScreens.Length);
        Save(overlay,Path.Combine(directory,"island-volume.png"));
        overlay.DiagnosticFeedFeedback(false,62,true);await Settled(0,"muted sound");Save(overlay,Path.Combine(directory,"island-volume-muted.png"));
        overlay.DiagnosticFeedFeedback(true,70);await Settled(.7,"brightness");Save(overlay,Path.Combine(directory,"island-brightness.png"));await Task.Delay(2300);
        foreach(string look in new[]{IslandFeedbackLook.Middle,IslandFeedbackLook.Fill,IslandFeedbackLook.Ticks})
        {
            app.Settings.IslandVolumeLook=look;
            foreach(int level in new[]{62,100,0})
            {
                overlay.DiagnosticFeedFeedback(false,level,level==0);await Task.Delay(450);
                check($"The volume look {look} is drawn at {level}",overlay.FeedbackMeter.IsVisible&&overlay.FeedbackMeter.Look==look&&Math.Abs(overlay.FeedbackMeter.Shown-level/100d)<.01);
                Save(overlay,Path.Combine(directory,$"island-volume-{look.ToLowerInvariant()}-{level}.png"));
            }
            await Task.Delay(2300);check("The volume look "+look+" leaves nothing behind",!overlay.FeedbackMeter.IsVisible);
        }
        app.Settings.IslandVolumeLook=IslandFeedbackLook.Line;
        overlay.ShowDeviceFeedback("headphones","Наушники (Realtek(R) Audio)");await Task.Delay(450);
        check("A new output device shows its icon and name: "+overlay.FeedbackDeviceShown,overlay.FeedbackDeviceShown=="Наушники"&&!overlay.ProgressStripVisible);
        Save(overlay,Path.Combine(directory,"island-device.png"));await Task.Delay(2300);
        check("The device hint goes away",overlay.FeedbackDeviceShown=="");
        app.Settings.DeviceFeedback=false;overlay.ShowDeviceFeedback("headphones","Наушники");await Task.Delay(200);
        check("A switched off device hint does not appear",overlay.FeedbackDeviceShown=="");app.Settings.DeviceFeedback=true;
        await ActivityCapsule(app,overlay,directory,check);
        overlay.DiagnosticBanners=true;
        app.Notifications.Post(new Settings{ExternalNotifications=true},new("external","Анна","Скинь, пожалуйста, фото с выходных, хочу показать маме до вечера",null,"Telegram"),false,_=>{},DateTimeOffset.UtcNow);
        overlay.RefreshNotice();await Task.Delay(1200);
        Save(overlay,Path.Combine(directory,"notice-short.png"));
        var card=(System.Windows.Controls.Border?)typeof(OverlayWindow).GetField("noticeCard",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(overlay);
        check("An arriving notice shows a short banner",card!=null&&overlay.NoticeBannerOpen);
        card?.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
        await Task.Delay(900);Save(overlay,Path.Combine(directory,"notice-hover.png"));
        overlay.OpenNotice(true);await Task.Delay(900);Save(overlay,Path.Combine(directory,"notice-card.png"));
        await GifNotice(app,overlay,directory,check);
        overlay.Collapse();app.Notifications.Clear();overlay.DiagnosticBanners=false;app.Notifications.ClearHistory();
        var now=DateTimeOffset.UtcNow;var allow=new Settings{ExternalNotifications=true,NotificationDelivery="Off"};
        app.Notifications.Post(allow,new("external","Анна","Скинь, пожалуйста, фото с выходных",null,"Telegram"),false,_=>{},now.AddMinutes(-12));
        app.Notifications.Post(allow,new("downloads","Игра загружена","Steam · Cyberpunk 2077",null,"Steam"),false,_=>{},now);
        var panel=new StartCompanionPanel(app,_=>{},()=>{},()=>{},true);
        try
        {
            panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,panel.PreferredHeight(536),1);await Task.Delay(500);
            Save(panel,Path.Combine(directory,"notification-center.png"));
        }
        finally{panel.Close();}
        Capsules(app,directory);
        // The dashed line around a recorded area, at the size of the approved mockup.
        var recorded=new System.Windows.Controls.Border{Background=UI.Brush("#3F6F9F"),Padding=new(20),Child=new System.Windows.Controls.Grid{Width=535,Height=129,Children={RecordingFrame.Outline()}}};
        recorded.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));recorded.Arrange(new Rect(recorded.DesiredSize));
        Save(recorded,Path.Combine(directory,"recording-frame.png"));
    }
    // The same content in the capsule and then on the island.
    private static async Task Places(App app,OverlayWindow overlay,string directory,Action<string,bool> check,ActivityCapsuleSurface surface)
    {
        app.Tools.RemoveActivity("event-countdown");
        foreach(var (kind,icon,value,title) in new[]{("record","screen","00:18","Запись экрана"),("battery","battery:54","54\u00a0%","Батарея"),("headphones","headphones","80\u00a0%","Наушники"),("network","network-speed","3,4\u00a0МБ/с","Скорость сети"),("load","load:34:62","34\u00a0·\u00a062\u00a0%","Процессор и память"),("messages","chat","3\u00a0новых","Новые сообщения"),("lyrics","lyrics","Свет маяка вдали","Текст песни"),("weather","weather:2:1","22°","Погода"),("task","check","Отчёт","Ближайшая задача"),("mic","mic","Включён","Микрофон")})
        {
            // The suffix keeps the live readers of this kind away from the sample.
            string id="content-"+kind+":sample",before=ContentPlaces.Of(app.Settings,kind);
            ContentPlaces.Set(app.Settings,kind,ContentPlaces.Capsule);app.Tools.PublishActivity(id,title,icon,value,title,()=>{});await Task.Delay(300);
            check("The capsule shows "+kind,surface.FrontWindow.IsVisible);
            check("The whole text of "+kind+" fits",!Diagnostics.Descendants((FrameworkElement)surface.FrontWindow.Content).OfType<TextBlock>().Any(text=>text.IsVisible&&text.Text==value&&Trimmed(text)));
            Save((FrameworkElement)surface.FrontWindow.Content,Path.Combine(directory,"place-capsule-"+kind+".png"));
            if(!ContentPlaces.DrawnByIsland(kind))
            {
                ContentPlaces.Set(app.Settings,kind,ContentPlaces.Island);app.Tools.RaiseChanged();app.PublishUpdate(RuntimeChange.All);await Task.Delay(500);
                check("The island shows "+kind+" and the capsule leaves",overlay.ClosedRowActive&&!surface.FrontWindow.IsVisible);
                Save(overlay,Path.Combine(directory,"place-island-"+kind+".png"));
            }
            app.Tools.RemoveActivity(id);ContentPlaces.Set(app.Settings,kind,before);
        }
        await Recording(app,overlay,directory,check);
        app.Tools.PublishActivity("event-countdown","Встреча","timer","04:59","Встреча",()=>{},()=>{});await Task.Delay(300);
    }
    // "GIF copied" with the thumbnail of a drawn GIF, and the bar under a chosen area.
    private static async Task GifNotice(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        overlay.Collapse();app.Notifications.Clear();await Task.Delay(500);
        string file=Path.Combine(directory,"sample.gif");const int width=320,height=196;var pixels=new byte[width*height*4];
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){int at=(y*width+x)*4;pixels[at]=(byte)(60+y/2);pixels[at+1]=(byte)(90+x/6);pixels[at+2]=(byte)(200-y/2);pixels[at+3]=255;}
        try
        {
            using(var stream=File.Create(file))using(var gif=new GifWriter(stream,width,height))gif.Add(pixels,7);
            app.Notifications.Post(new Settings(),MayBiTools.GifNotice(file,true),false,_=>{},DateTimeOffset.UtcNow);overlay.RefreshNotice();await Task.Delay(1200);
            var root=(System.Windows.Controls.Border?)typeof(OverlayWindow).GetField("noticeCard",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(overlay);
            check("The finished GIF is announced with one button",root!=null&&overlay.NoticeBannerOpen&&Diagnostics.Descendants(root).OfType<System.Windows.Controls.Button>().Count(button=>button.IsVisible)==1);
            check("The words about the GIF are whole",root!=null&&!Diagnostics.Descendants(root).OfType<TextBlock>().Any(text=>text.IsVisible&&Trimmed(text)));
            Save(overlay,Path.Combine(directory,"notice-gif.png"));
        }
        finally{overlay.Collapse();app.Notifications.Clear();File.Delete(file);}
        foreach(string format in new[]{"Gif","Mp4"})
        {
            var bar=new RecordingAreaBar(new(){CaptureFormat=format},()=>{},()=>{},()=>{});bar.Show(1400,392);bar.Margin=new(30);
            var ground=new System.Windows.Controls.Border{Background=UI.Brush("#5A463C"),Child=bar};
            ground.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));ground.Arrange(new Rect(ground.DesiredSize));Save(ground,Path.Combine(directory,"recording-area-"+format.ToLowerInvariant()+".png"));
        }
    }
    // A sample recording with every state of its controls. Nothing is captured.
    private static async Task Recording(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        string before=ContentPlaces.Of(app.Settings,"record");ContentPlaces.Set(app.Settings,"record",ContentPlaces.Island);double width=app.Settings.Width;
        // Need() has just asked every part for its full width, tabular figures included.
        static bool Whole(RecordingBar bar){bar.Need();return bar.Children.OfType<FrameworkElement>().All(part=>part.ActualWidth+part.Margin.Left+part.Margin.Right+1>=part.DesiredSize.Width);}
        async Task Picture(string name,RecordingState state)
        {
            app.Tools.DiagnosticRecording(state);app.PublishUpdate(RuntimeChange.All);await Task.Delay(900);
            var bar=overlay.RecordingControls;
            check("The recording controls stand on the island: "+name,overlay.RecordingOnIsland&&bar is {IsVisible:true}&&bar.ActualWidth+1>=bar.Need()&&Whole(bar));
            Save(overlay,Path.Combine(directory,"recording-"+name+".png"));
        }
        await Picture("running",new("00:42",false,"1080p · 30",true,true));
        await Picture("paused",new("00:42",true,"1080p · 30",true,true));
        await Picture("muted",new("1:04:42",false,"1440p · 60",false,false));
        await Picture("no-sound",new("00:42",false,"720p · 24",null,null));
        await Picture("gif",new("00:08",false,MayBiTools.GifQuality(15),null,null,true));
        app.Settings.Width=228;app.ChangeSettings();await Picture("narrow",new("00:42",false,"1080p · 30",true,false));
        app.Settings.Width=width;app.Tools.DiagnosticRecording(null);ContentPlaces.Set(app.Settings,"record",before);app.ChangeSettings();app.PublishUpdate(RuntimeChange.All);await Task.Delay(900);
        check("The island is itself again after the recording",!overlay.RecordingOnIsland&&overlay.RecordingControls is {IsVisible:false}&&Math.Abs(overlay.PaintedWidth-width)<1);
    }
    private static bool Trimmed(TextBlock text)
    {
        var whole=new FormattedText(text.Text,System.Globalization.CultureInfo.CurrentUICulture,text.FlowDirection,new Typeface(text.FontFamily,text.FontStyle,text.FontWeight,text.FontStretch),text.FontSize,Brushes.White,VisualTreeHelper.GetDpi(text).PixelsPerDip);
        return whole.Width>text.ActualWidth+1;
    }
    // The activity capsule beside the closed island, and the round one after it was moved away.
    private static async Task ActivityCapsule(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(app.MayFinder?.Activities is not {} surface){check("The activity capsule is available",false);return;}
        app.Tools.PublishActivity("phone-transfer","Файл на телефон","downloads","62\u00a0%","Фото.zip",()=>{},()=>{},.62);
        app.ChangeSettings();await Task.Delay(700);
        check("The capsule beside the island takes its contour and height",surface.Joined&&surface.FrontWindow.IsVisible&&Math.Abs(surface.FrontWindow.Height-app.Settings.Height)<.01);
        Pair("capsule-joined.png");
        app.Tools.RemoveActivity("phone-transfer");app.Tools.PublishActivity("event-countdown","Встреча","timer","04:59","Встреча",()=>{},()=>{});await Task.Delay(300);Pair("capsule-joined-timer.png");
        await Places(app,overlay,directory,check,surface);
        app.Settings.CapsulePositions["activity"]=[.75,.02];app.ChangeSettings();await Task.Delay(400);
        var free=CapsuleForm.Free(app.Settings.CapsuleShape,app.Settings.Height);
        check("A moved capsule is round again",!surface.Joined&&Math.Abs(surface.FrontWindow.Height-free.Height)<.01);
        Save((FrameworkElement)surface.FrontWindow.Content,Path.Combine(directory,"capsule-moved.png"));
        app.Settings.CapsulePositions.Clear();app.Tools.RemoveActivity("event-countdown");app.ChangeSettings();await Task.Delay(300);
        await Shapes();
        // Every outline with a running timer and with a download, every look of the timer, and the open list under the capsule.
        async Task Shapes()
        {
            async Task Timer()
            {
                app.Tools.StartEvent("Чай",1200,DateTimeOffset.UtcNow.AddMinutes(-8));app.ChangeSettings();await Task.Delay(300);
            }
            foreach(string shape in CapsuleForm.Shapes)
            {
                app.Settings.CapsuleShape=shape;await Timer();
                var want=CapsuleForm.Beside(shape,app.Settings.Height);
                check("The capsule shape "+shape+" has its own geometry",surface.FrontWindow.IsVisible&&Math.Abs(surface.FrontWindow.Height-want.Height)<.01&&Math.Abs(surface.FrontWindow.Top-overlay.Top-want.Top)<1.01&&surface.FrontWindow.Width>=want.Minimum-.01&&surface.FrontWindow.Width<=want.Maximum+.01&&surface.Joined==want.Contour);
                double timer=surface.FrontWindow.Width;Pair("capsule-shape-"+shape.ToLowerInvariant()+"-timer.png");
                app.Tools.CancelEvent();app.Tools.PublishActivity("phone-transfer","Файл на телефон","downloads","62\u00a0%","Фото.zip",()=>{},()=>{},.62);await Task.Delay(300);
                check("Capsules of the shape "+shape+" are equally wide",Math.Abs(surface.FrontWindow.Width-timer)<=.01);
                Pair("capsule-shape-"+shape.ToLowerInvariant()+"-file.png");
                app.Settings.CapsulePositions["activity"]=[.75,.3];app.ChangeSettings();await Task.Delay(200);
                Save((FrameworkElement)surface.FrontWindow.Content,Path.Combine(directory,"capsule-shape-"+shape.ToLowerInvariant()+"-moved.png"));
                app.Settings.CapsulePositions.Clear();app.Tools.RemoveActivity("phone-transfer");
            }
            app.Settings.CapsuleShape="Island";
            foreach(string look in CapsuleTimerPaint.Looks)
            {
                app.Settings.TimerLook=look;await Timer();
                var parts=Diagnostics.Descendants(surface.FrontWindow).ToArray();
                check("The timer look "+look+" is drawn",parts.OfType<CapsuleRing>().Any()==(look=="Ring")&&parts.OfType<CapsuleWater>().Any(water=>water.IsVisible)==(look=="Drop"));
                Pair("capsule-timer-"+look.ToLowerInvariant()+".png");app.Tools.CancelEvent();
            }
            app.Settings.TimerLook="Ring";
            await Timer();
            var island=new Rect(overlay.Left+(overlay.ActualWidth-overlay.MayFinderAnchorWidth)/2,overlay.Top,overlay.MayFinderAnchorWidth,app.Settings.Height);
            foreach(string shape in CapsuleForm.Shapes)
            {
                app.Settings.CapsuleShape=shape;app.ChangeSettings();await Task.Delay(200);
                foreach(string kind in shape=="Island"?CapsuleMotion.Kinds.Take(7):CapsuleMotion.Kinds.Take(2))Moments(shape,kind,island);
            }
            app.Settings.CapsuleShape="Island";app.Tools.CancelEvent();app.ChangeSettings();await Task.Delay(500);
            bool reduced=app.Settings.ReduceMotion;app.Settings.ReduceMotion=false;app.Settings.CapsuleAppearMs=600;Motion.Configure(app.Settings);
            if(Motion.Enabled&&!Motion.SimplifyEffects)
            {
                await Timer();check("The capsule moves out when its first activity starts",surface.MotionActive&&surface.FrontWindow.IsVisible);
                await Task.Delay(900);check("After the movement only the capsule itself stays",!surface.MotionActive&&surface.FrontWindow.Opacity==1);
                app.Tools.CancelEvent();app.ChangeSettings();check("The capsule goes back when the last activity ends",surface.MotionActive&&!surface.FrontWindow.IsVisible);
                await Task.Delay(900);check("Nothing stays after the capsule left",!surface.MotionActive&&!surface.FrontWindow.IsVisible);
            }
            app.Settings.ReduceMotion=reduced;app.Settings.CapsuleAppearMs=CapsuleMotion.DefaultMs;Motion.Configure(app.Settings);app.ChangeSettings();
            app.Settings.CapsuleGap=30;await Timer();
            check("The distance from the island follows its setting",Math.Abs(surface.FrontWindow.Left-(overlay.Left+(overlay.ActualWidth+overlay.MayFinderAnchorWidth)/2)-CapsuleForm.Beside("Island",app.Settings.Height).Gap(30))<2);
            app.Settings.CapsuleGap=8;
            app.Tools.PublishActivity("phone-transfer","Файл на телефон","downloads","62\u00a0%","Фото.zip",()=>{},()=>{},.62);
            app.Tools.PublishActivity("workspace-restore","Рабочее место","windows","3\u00a0/\u00a05","Рабочее место",()=>{},()=>{});
            app.ChangeSettings();await Task.Delay(300);surface.OpenReel();await Task.Delay(300);
            check("The open list hangs under the capsule and does not repeat it",surface.ReelOpen&&surface.FrontWindow.IsVisible&&surface.VisibleCardBounds.Length==2&&surface.ReelWindow.Top>=surface.FrontWindow.Top+surface.FrontWindow.Height);
            Pair("capsule-list.png");surface.CloseReel();
            foreach(string id in new[]{"phone-transfer","workspace-restore"})app.Tools.RemoveActivity(id);
            app.Tools.CancelEvent();app.ChangeSettings();await Task.Delay(300);
        }
        // One picture with the moments of an entrance, on the real island and with the real capsule's text.
        void Moments(string shape,string kind,Rect island)
        {
            overlay.UpdateLayout();var front=surface.FrontWindow;front.UpdateLayout();var card=(SurfaceBorder)front.Content;
            var place=new Rect(front.Left,front.Top,front.Width,front.Height);
            double[] times=[0,.12,.25,.4,.55,.75,1];double row=app.Settings.Height+22,width=island.Width+place.Width*1.9+60;
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())
            {
                drawing.DrawRectangle(UI.Brush("#6E93BE"),null,new Rect(0,0,width,row*times.Length));
                for(int i=0;i<times.Length;i++)
                {
                    drawing.PushTransform(new TranslateTransform(20,i*row));drawing.PushClip(new RectangleGeometry(new Rect(-20,0,width,row-4)));
                    drawing.DrawRectangle(new VisualBrush((Visual)overlay.Content){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(island.Left-overlay.Left,0,island.Width,row)},null,new Rect(0,0,island.Width,row));
                    var view=new CapsuleMotionView{Kind=kind,Time=times[i],Paint=overlay.CapsulePaint,PaintOpacity=card.Opacity,Radius=overlay.CapsulePaint.Radius,Form=CapsuleForm.Beside(shape,app.Settings.Height),Wide=place.Width,IslandWidth=island.Width,Gap=place.Left-island.Right,
                        Edge=new(60,0),Content=CapsuleStage.Picture(card.Child as FrameworkElement,place.Width,place.Height)};
                    double stage=60+place.Width*1.9;view.Measure(new(stage,row));view.Arrange(new Rect(0,0,stage,row));view.UpdateLayout();
                    var frame=new RenderTargetBitmap((int)(stage*2),(int)(row*2),192,192,PixelFormats.Pbgra32);frame.Render(view);
                    drawing.DrawImage(frame,new Rect(island.Width-60,0,stage,row));drawing.Pop();drawing.Pop();
                }
            }
            var picture=new RenderTargetBitmap((int)(width*2),(int)(row*times.Length*2),192,192,PixelFormats.Pbgra32);picture.Render(visual);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(picture));using var file=File.Create(Path.Combine(directory,$"capsule-motion-{shape.ToLowerInvariant()}-{kind.ToLowerInvariant()}.png"));png.Save(file);
        }
        void Pair(string file)
        {
            var reel=surface.ReelWindow;reel.UpdateLayout();
            var front=surface.FrontWindow;overlay.UpdateLayout();front.UpdateLayout();
            double height=(reel.IsVisible?reel.Top+reel.Height-overlay.Top:app.Settings.Height)+14,left=overlay.Left+(overlay.ActualWidth-overlay.MayFinderAnchorWidth)/2-20,width=front.Left+front.ActualWidth+20-left;
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())
            {
                drawing.DrawRectangle(UI.Brush("#6E93BE"),null,new Rect(0,0,width,height));
                foreach(Window window in new Window[]{overlay,front,reel}.Where(window=>window.IsVisible))
                {
                    double x=window.Left-left,y=window.Top-overlay.Top;
                    drawing.DrawRectangle(new VisualBrush((Visual)window.Content){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,window.ActualWidth,window.ActualHeight)},null,new Rect(x,y,window.ActualWidth,window.ActualHeight));
                }
            }
            var bitmap=new RenderTargetBitmap((int)(width*2),(int)(height*2),192,192,PixelFormats.Pbgra32);bitmap.Render(visual);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var output=File.Create(Path.Combine(directory,file));encoder.Save(output);
        }
    }
    // Every left capsule source and the right capsule, side by side on one picture.
    private static void Capsules(App app,string directory)
    {
        var palette=MayFinderAppearance.For(app.Settings);
        var sheet=new System.Windows.Controls.WrapPanel{Width=520,Margin=new(10)};
        foreach(var (source,reading,level) in new (string,string,double?)[]{("Network","↓ 4,2 МБ/с\n↑ 820 КБ/с",null),("Volume","Громкость\n56%",.56),("Timer","Таймер\n04:59",.7),("Focus","Фокус\n18:42",.3),("Media","Сейчас играет\nNight Walk",null),("Battery","Батарея\n74%",.74),("Weather","22 °C\nМосква",null),("Reminder","пт 14:30\nСозвон с командой",null),("Clipboard","Буфер обмена\n3 сохранено",null)})
        {
            var (body,_)=MayFinderCapsuleVisual.Left(MayFinderCapsuleSizing.Content(MayFinderCapsuleSizing.Left(app.Settings,source),new Rect(0,0,1920,1080)),palette.Ink);
            MayFinderCapsuleVisual.Show(body,source,reading,level);
            var card=palette.Card(body,18,true);card.Margin=new(0,0,10,10);sheet.Children.Add(card);
        }
        var right=MayFinderCapsuleVisual.Right(app.Settings,palette.Ink);right.Language.Text="RU";
        if(right.Bell.Content is System.Windows.Controls.Grid face)face.Children[1].Visibility=Visibility.Visible;
        var rightCard=palette.Card(right.Body,18,true);rightCard.Margin=new(0,0,10,10);sheet.Children.Add(rightCard);
        const System.Reflection.BindingFlags any=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
        var type=typeof(ActivityCapsuleSurface).GetNestedType("CapsuleContent",System.Reflection.BindingFlags.NonPublic)!;
        foreach(bool running in new[]{true,false})
        {
            var content=Activator.CreateInstance(type,true)!;
            var timer=new MayBiActivity("timer","Чай","timer","04:59",running?"Чай":"Пауза",()=>{},()=>{},.6,1,new ActivityTimerControls(DateTimeOffset.UtcNow.AddMinutes(5),running,()=>{}));
            type.GetMethod("Update",any)!.Invoke(content,new object[]{timer,false});
            var layers=new System.Windows.Controls.Grid{Width=96,Height=36};
            layers.Children.Add((FrameworkElement)type.GetField("Body",any)!.GetValue(content)!);layers.Children.Add((FrameworkElement)type.GetField("ProgressLine",any)!.GetValue(content)!);
            var capsule=MayFinderAppearance.Card(layers,13,false);capsule.Background=MayFinderAppearance.Capsule;capsule.Margin=new(0,0,10,10);sheet.Children.Add(capsule);
        }
        var host=new System.Windows.Controls.Border{Child=sheet,Background=UI.Brush("#3C4250")};
        host.Measure(new Size(540,double.PositiveInfinity));host.Arrange(new Rect(host.DesiredSize));
        Save(host,Path.Combine(directory,"capsules.png"));
    }


    private static void Save(FrameworkElement element,string path)
    {
        element.UpdateLayout();
        int width=(int)Math.Ceiling(element.ActualWidth),height=(int)Math.Ceiling(element.ActualHeight);
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(UI.Brush("#3C4250"),null,new Rect(0,0,width,height));
            drawing.DrawRectangle(new VisualBrush(element){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(0,0,width,height)},null,new Rect(0,0,width,height));
        }
        var bitmap=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(path);encoder.Save(file);
    }
}
