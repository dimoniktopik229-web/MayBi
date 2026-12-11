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
        p.Note="Идеи для островка\n• страницы в новом стиле\n• быстрые действия при наведении";
        p.Tasks.Clear();p.Tasks.Add(new TaskItem{Text="Проверить трей"});p.Tasks.Add(new TaskItem{Text="Обновить установщик"});p.Tasks.Add(new TaskItem{Text="Выбрать эскиз",Done=true});
        overlay.Show();await Task.Delay(500);overlay.Reveal();await Task.Delay(500);
        int saved=0;
        foreach(string page in IslandPanelPresentation.Pages(IslandPanelPresentation.Widgets(s)))
        {
            if(page!="weather")overlay.Reveal();overlay.SelectPage(page,false);await Task.Delay(900);if(page=="weather"){var view=Diagnostics.Descendants(overlay).OfType<WeatherView>().First();var at=view.TranslatePoint(new Point(0,0),overlay);string chain="";for(DependencyObject? n=view;n!=null;n=VisualTreeHelper.GetParent(n))if(n is UIElement u&&(u.Opacity<1||u.Visibility!=Visibility.Visible||u.OpacityMask!=null||u.Effect!=null||u.Clip!=null))chain+=u.GetType().Name+":"+u.Opacity+"/"+u.Visibility+(u.Clip is {} c?" clip "+c.Bounds:"")+" ";var inner=string.Join(",",Diagnostics.Descendants(view).OfType<TextBlock>().Take(4).Select(t=>t.Text+"@"+(int)t.TranslatePoint(new Point(0,0),overlay).X+";"+(int)t.TranslatePoint(new Point(0,0),overlay).Y+" "+t.IsVisible+" "+t.Opacity));check("weather "+at+" window "+overlay.ActualWidth+" | "+chain+"| "+inner,true);}if(!overlay.IsExpanded){overlay.Reveal();await Task.Delay(900);}
            Save(overlay,Path.Combine(directory,"page-"+page+".png"));saved++;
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
        var bitmap=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);bitmap.Render(visual);if(path.EndsWith("weather.png")){var direct=new RenderTargetBitmap(width*2,height*2,192,192,PixelFormats.Pbgra32);direct.Render(element);var raw=new PngBitmapEncoder();raw.Frames.Add(BitmapFrame.Create(direct));using var other=File.Create(path+".direct.png");raw.Save(other);}
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(path);encoder.Save(file);
    }
}
