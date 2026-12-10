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
        app.Settings.Preset="Mac";app.Settings.Width=445;app.Settings.Height=41;app.Settings.HoverPeek=app.Settings.CompactLayout=true;app.Settings.TwoStageHover=false;app.ChangeSettings();
        overlay.Show();await Task.Delay(600);
        var game=new ProgressOperation("steam:1",ProgressSource.Steam,"Cyberpunk 2077",.63,44_238_000_000,69_800_000_000,18_900_000,1350,"Downloading");
        var browser=new ProgressOperation("browser:a",ProgressSource.Browser,"setup.exe",.31,212_000_000,680_000_000,6_300_000,74,"Downloading",NotifyWhenDone:false);
        var copy=new ProgressOperation("copy:1:a",ProgressSource.Copy,"Отпуск 2026 — все фотографии и видео.zip",.41,3_500_000_000,8_600_000_000,212_000_000,24,"Copying");
        void Set(ProgressSource source,params ProgressOperation[] items)=>app.Progress!.Publish(source,items,false);
        async Task Hover(string file){overlay.PreviewActivity();await Task.Delay(1200);Save(overlay,Path.Combine(directory,file));overlay.Collapse();await Task.Delay(700);}
        Set(ProgressSource.Steam,game);await Task.Delay(700);
        check("Closed island shows the transfer progress",overlay.ProgressStripVisible&&overlay.ClosedProgressText=="Cyberpunk 2077 · 63%");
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
        overlay.DiagnosticBanners=true;
        app.Notifications.Post(new Settings{ExternalNotifications=true},new("external","Анна","Скинь, пожалуйста, фото с выходных, хочу показать маме до вечера",null,"Telegram"),false,_=>{},DateTimeOffset.UtcNow);
        overlay.RefreshNotice();await Task.Delay(1200);
        Save(overlay,Path.Combine(directory,"notice-short.png"));
        var card=(System.Windows.Controls.Border?)typeof(OverlayWindow).GetField("noticeCard",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.GetValue(overlay);
        check("An arriving notice shows a short banner",card!=null&&overlay.NoticeBannerOpen);
        card?.Child.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice,0){RoutedEvent=UIElement.MouseEnterEvent});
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
