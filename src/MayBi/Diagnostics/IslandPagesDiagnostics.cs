using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders every expanded island page with sample data to PNG files, from an isolated profile:
// --diagnostics <dir> --isolated-diagnostics --island-pages-only
internal static class IslandPagesDiagnostics
{
    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        var s=app.Settings;
        s.UiLanguage="ru";Localization.Configure(s);
        s.PanelNavigationStyle="Icons";s.Preset="Mac";s.HoverPeek=s.CompactLayout=true;s.TwoStageHover=false;s.StatusTabEnabled=true;s.ClipboardHistory=true;
        string[] ids={"media","clips","notes","tasks","files","calendar","weather","timer","stopwatch","clock","battery","shortcuts","tools","awake","links","power","voice"};
        foreach(var widget in s.Widgets)widget.Enabled=ids.Contains(widget.Id);
        app.ChangeSettings();
        var p=app.Productivity;
        // The sample history must never pick up what is really on the clipboard.
        p.SetClipboardEnabled(true);p.ClipboardPaused=true;p.Clips.Clear();
        var now=DateTimeOffset.UtcNow;
        void Clip(string text,int minutes,bool pinned=false)=>p.Clips.Add(new ClipItem{Text=text,Timestamp=now.AddMinutes(-minutes),Pinned=pinned});
        Clip("https://github.com/dimoniktopik229-web/MayBi/pull/16",3,true);
        Clip("Купить: кабель USB-C, термопасту и коврик 900×400",12);
        Clip("#7C5CFF",25);
        Clip("dotnet build ./MayBi.csproj -c Release",48);
        Clip("Привет! Скинь, пожалуйста, фото с выходных, хочу показать маме до вечера",90);
        Clip("https://www.youtube.com/watch?v=dQw4w9WgXcQ",130);
        // One sample picture: a wide gradient, so the preview can be judged.
        var gradient=new DrawingVisual();
        using(var draw=gradient.RenderOpen())
        {
            draw.DrawRectangle(new LinearGradientBrush(Color.FromRgb(44,83,150),Color.FromRgb(240,150,90),35),null,new Rect(0,0,1280,720));
            draw.DrawEllipse(UI.Brush("#F7E7B0"),null,new Point(920,230),110,110);
        }
        var sample=new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);sample.Render(gradient);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(sample));using(var memory=new MemoryStream()){png.Save(memory);p.ClipboardPaused=false;p.IngestImage(memory.ToArray());p.ClipboardPaused=true;}
        p.Note="Идеи для островка\n• страницы в новом стиле\n• быстрые действия при наведении";
        p.Tasks.Clear();p.Tasks.Add(new TaskItem{Text="Проверить трей"});p.Tasks.Add(new TaskItem{Text="Обновить установщик"});p.Tasks.Add(new TaskItem{Text="Выбрать эскиз",Done=true});
        overlay.Show();await Task.Delay(500);overlay.Reveal();await Task.Delay(500);
        int saved=0;
        foreach(string page in IslandPanelPresentation.Pages(IslandPanelPresentation.Widgets(s)))
        {
            // A page shown for the first time can render empty in a capture; the second visit does not.
            string file=Path.Combine(directory,"page-"+page+".png");
            overlay.Reveal();overlay.SelectPage(page,false);await Task.Delay(600);overlay.SelectPage(page=="media"?"clips":"media",false);await Task.Delay(300);
            overlay.Reveal();overlay.SelectPage(page,false);await Task.Delay(900);Save(overlay,file);saved++;
        }
        // Opening a row shows all of its quick actions and, for a picture, the large preview.
        foreach(string kind in new[]{"Image","Link"})
        {
            overlay.Reveal();overlay.SelectPage("clips",false);await Task.Delay(600);
            var row=Diagnostics.Descendants(overlay).OfType<Button>().FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="clipboard-view:"+kind);
            check("The clipboard has a "+kind.ToLowerInvariant()+" row to open",row!=null);if(row==null)continue;
            row.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));overlay.Reveal();await Task.Delay(900);Save(overlay,Path.Combine(directory,"clips-open-"+kind.ToLowerInvariant()+".png"));
            row=Diagnostics.Descendants(overlay).OfType<Button>().FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="clipboard-view:"+kind);
            row?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Task.Delay(300);
        }
        check("Every enabled island page was rendered",saved>8);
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
        var bitmap=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);bitmap.Render(visual);if(false){var direct=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);direct.Render(element);var raw=new PngBitmapEncoder();raw.Frames.Add(BitmapFrame.Create(direct));using var other=File.Create(path+".direct.png");raw.Save(other);}
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(path);encoder.Save(file);
    }
}
