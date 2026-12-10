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
        var browser=new ProgressOperation("browser:a",ProgressSource.Browser,"setup.exe",null,212_000_000,null,6_300_000,null,"Downloading",NotifyWhenDone:false);
        app.Progress!.Publish(ProgressSource.Steam,new[]{game},false);await Task.Delay(700);
        check("Closed island shows the transfer progress",overlay.ProgressStripVisible&&overlay.ClosedProgressText=="Cyberpunk 2077 · 63%");
        Save(overlay,Path.Combine(directory,"island-closed.png"));
        app.Progress.Publish(ProgressSource.Browser,new[]{browser},false);await Task.Delay(300);
        overlay.PreviewActivity();await Task.Delay(1200);
        check("Hover shows only the transfers while they run",overlay.PeekPage=="progress"&&overlay.HoverDeckIds.Length==1);
        Save(overlay,Path.Combine(directory,"island-hover.png"));
        overlay.Collapse();await Task.Delay(600);
        // Crowded case: several copies, a paused and an installing game, long names.
        var copy=new ProgressOperation("copy:1:a",ProgressSource.Copy,"Отпуск 2026 — все фотографии и видео с телефона.zip",.41,3_500_000_000,8_600_000_000,212_000_000,24,"Copying");
        app.Progress.Publish(ProgressSource.Copy,new[]{copy,copy with{Id="copy:1:b",Name="Проект",Fraction=.08,Verb="Moving"}},false);
        app.Progress.Publish(ProgressSource.Steam,new[]{game with{Paused=true,BytesPerSecond=0},game with{Id="steam:2",Name="The Witcher 3: Wild Hunt — Complete Edition",Verb="Installing",BytesPerSecond=0,Fraction=.77}},false);
        await Task.Delay(300);Save(overlay,Path.Combine(directory,"island-closed-many.png"));
        overlay.PreviewActivity();await Task.Delay(1200);Save(overlay,Path.Combine(directory,"island-hover-many.png"));
        overlay.Collapse();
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
