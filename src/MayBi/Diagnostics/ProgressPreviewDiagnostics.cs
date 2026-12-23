using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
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
        app.Settings.CapsulePositions["activity"]=[.75,.02];app.ChangeSettings();await Task.Delay(400);
        check("A moved capsule is round again",!surface.Joined&&Math.Abs(surface.FrontWindow.Height-ActivityCapsuleSurface.CapsuleHeight)<.01);
        Save((FrameworkElement)surface.FrontWindow.Content,Path.Combine(directory,"capsule-moved.png"));
        app.Settings.CapsulePositions.Clear();app.Tools.RemoveActivity("event-countdown");app.ChangeSettings();await Task.Delay(300);
        void Pair(string file)
        {
            var front=surface.FrontWindow;overlay.UpdateLayout();front.UpdateLayout();
            double height=app.Settings.Height+14,left=overlay.Left+(overlay.ActualWidth-overlay.MayFinderAnchorWidth)/2-20,width=front.Left+front.ActualWidth+20-left;
            var visual=new DrawingVisual();
            using(var drawing=visual.RenderOpen())
            {
                drawing.DrawRectangle(UI.Brush("#6E93BE"),null,new Rect(0,0,width,height));
                foreach(Window window in new Window[]{overlay,front})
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
