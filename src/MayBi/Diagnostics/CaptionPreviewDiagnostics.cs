using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Pictures of the pages whose small captions are easy to cut: the island pages in Russian at the usual and at a narrow
// width, the mixer, the lyrics, the hover views, the small windows and the voice setup.
// --diagnostics <dir> --isolated-diagnostics --caption-preview-only
internal static class CaptionPreviewDiagnostics
{
    private const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;

    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Caption previews need an isolated profile.");
        var s=app.Settings;s.ReduceMotion=true;
        s.WeatherCity="Ташкент";s.WeatherLatitude=41.31;s.WeatherLongitude=69.28;s.WeatherUnits="Celsius";
        await app.Weather.Get(s,true,CancellationToken.None);
        var today=DateTime.Today;
        app.Calendar.Add("Созвон по макетам и сборке",new DateTimeOffset(today.AddHours(23)),new DateTimeOffset(today.AddHours(23.5)),"https://example.com/meeting");
        app.Calendar.Add("Забрать посылку",new DateTimeOffset(today.AddDays(1).AddHours(12)),new DateTimeOffset(today.AddDays(1).AddHours(13)),"");
        string files=Path.Combine(directory,"files");Directory.CreateDirectory(files);
        foreach(string name in new[]{"Отчёт за декабрь.docx","Смета на ремонт кухни, последняя.xlsx"})File.WriteAllText(Path.Combine(files,name),"sample");
        app.Productivity.AddFiles(Directory.GetFiles(files));
        overlay.MixerSample=new MixerSnapshot(
            [new(new(MixerScope.Outputs,"speakers"),"Динамики (Realtek High Definition Audio)","Динамики",.65,false),new(new(MixerScope.Outputs,"headphones"),"Наушники","Наушники",.4,true)],
            [new(new(MixerScope.Apps,"speakers","player"),"Музыка","Динамики (Realtek High Definition Audio)",.8,false),new(new(MixerScope.Apps,"headphones","call"),"Discord","Наушники",.55,true)],[]);
        await IslandPagesDiagnostics.Run(app,overlay,directory,check);

        async Task Page(string name,Action open)
        {
            overlay.Reveal();open();await Task.Delay(700);overlay.Reveal();open();await Task.Delay(900);
            check("Caption preview "+name+" is open",overlay.IsVisible&&overlay.PaintedHeight>60);Save(overlay,directory,name);
        }
        void Select(string page)=>overlay.SelectPage(page,false);
        void Month(bool open){typeof(OverlayWindow).GetField("calendarMonthExpanded",Hidden)!.SetValue(overlay,open);typeof(OverlayWindow).GetMethod("RefreshTools",Hidden,Type.EmptyTypes)!.Invoke(overlay,null);}
        async Task Lyrics(string name)
        {
            overlay.Reveal();Select("media");await Task.Delay(500);
            if(typeof(OverlayWindow).GetField("mediaLyrics",Hidden)!.GetValue(overlay) is not LyricsView view){check("The media page holds lyrics",false);return;}
            view.SetFixture(new LyricResult([new(0,"Огни большого города"),new(4,"горят над тихой рекой"),new(8,"и ждут, когда мы придём")],"Синхронный текст · пример"),5.6,12);
            view.Visibility=Visibility.Visible;typeof(OverlayWindow).GetMethod("ResizeToolPanel",Hidden)!.Invoke(overlay,null);await Task.Delay(400);Save(overlay,directory,name);
        }
        double width=s.PanelWidth;
        foreach(bool narrow in new[]{false,true})
        {
            string end=narrow?"-narrow":"";s.PanelWidth=narrow?360:width;app.ChangeSettings();await Task.Delay(400);
            await Page("calendar-month"+end,()=>{Select("calendar");Month(true);});Month(false);
            await Page("mixer-apps"+end,overlay.OpenMixer);
            await Page("mixer-outputs"+end,()=>{overlay.OpenMixer();typeof(OverlayWindow).GetMethod("ChooseMixerScope",Hidden)!.Invoke(overlay,[MixerScope.Outputs]);});
            typeof(OverlayWindow).GetMethod("ChooseMixerScope",Hidden)!.Invoke(overlay,[MixerScope.Apps]);
            await Lyrics("lyrics"+end);
            if(narrow)foreach(string page in new[]{"clips","weather","calendar","files","tasks","links","voice","media","status"})await Page("page-"+page+end,()=>Select(page));
            await Page("commands"+end,()=>overlay.ShowCommands(false));
            typeof(OverlayWindow).GetMethod("CloseCommands",Hidden)!.Invoke(overlay,null);
        }
        s.PanelWidth=width;app.ChangeSettings();overlay.Collapse();await Task.Delay(400);
        await Popup(app,directory,check);
        foreach(string kind in new[]{"calendar","files","notes","system"})
        {
            using var small=new DetachedPreviewView(app,kind,()=>{});
            var host=Host(small.Content,340,430);small.SetVisible(true);await Task.Delay(400);Save(host,directory,"window-"+kind);host.Close();
        }
        await Voice(app,directory,check);
        // The light theme: every page and window that was drawn dark, beside the same window in the dark theme.
        string style=s.MayFinderStyle;
        try
        {
            foreach(string theme in new[]{"Dark","Light"})
            {
                s.MayFinderStyle=theme;app.ChangeSettings();await Task.Delay(500);string start=theme.ToLowerInvariant()+"-";
                if(theme=="Light")
                {
                    foreach(string page in new[]{"clips","weather","calendar","files","tasks","links","voice","media","status"})await Page(start+"page-"+page,()=>Select(page));
                    await Page(start+"mixer",overlay.OpenMixer);await Lyrics(start+"lyrics");await Page(start+"commands",()=>overlay.ShowCommands(false));
                    typeof(OverlayWindow).GetMethod("CloseCommands",Hidden)!.Invoke(overlay,null);overlay.Collapse();await Task.Delay(300);
                }
                await ThemeWindows(app,directory,start,theme=="Light",check);
            }
        }
        finally{s.MayFinderStyle=style;app.ChangeSettings();}
    }

    private static async Task ThemeWindows(App app,string directory,string start,bool light,Action<string,bool> check)
    {
        string photo=Path.Combine(directory,"files","photo.png");
        if(!File.Exists(photo))
        {
            var visual=new DrawingVisual();using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new LinearGradientBrush(Color.FromRgb(0x3A,0x6E,0xA5),Color.FromRgb(0xE8,0xB0,0x7A),45),null,new Rect(0,0,640,400));
            var bitmap=new RenderTargetBitmap(640,400,96,96,PixelFormats.Pbgra32);bitmap.Render(visual);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(photo);encoder.Save(file);
        }
        var picture=new BitmapImage(new Uri(photo));picture.Freeze();
        var windows=new (string Name,Func<Window> Open)[]
        {
            ("calendar",()=>new DetachedPreviewWindow(app,"calendar",()=>{})),("files",()=>new DetachedPreviewWindow(app,"files",()=>{})),
            ("notes",()=>new DetachedPreviewWindow(app,"notes",()=>{})),("system",()=>new DetachedPreviewWindow(app,"system",()=>{})),
            ("timer",()=>new DetachedPreviewWindow(app,"timer",()=>{})),("music",()=>new DetachedPreviewWindow(app,"media",()=>{})),
            ("lyrics-search",()=>new LyricsSearchWindow(app)),("welcome",()=>new WelcomeWindow(app)),
            ("qr",()=>new CaptureQrWindow()),("qr-result",()=>new CaptureQrResultWindow("https://example.com/meeting")),
            ("screenshot",()=>new ScreenshotEditorWindow(picture)),("photo",()=>new LocalPhotoViewerWindow(photo,app.Settings)),
            ("media",()=>new MediaWorkspaceWindow(app.Settings,directory)),("timeline",()=>new MediaTimelineWindow(null)),
            ("providers",()=>new AssistantProvidersWindow(app))
        };
        foreach(var (name,open) in windows)
        {
            Window? window=null;
            try
            {
                window=open();window.ShowActivated=false;window.WindowStartupLocation=WindowStartupLocation.Manual;window.Left=window.Top=20;window.Show();await Task.Delay(500);
                if(window.Content is FrameworkElement content)Save(content,directory,start+"window-"+name,window.Background);
                check((light?"Light":"Dark")+" window "+name+" opens",window.IsVisible);
            }
            catch(Exception error){check((light?"Light":"Dark")+" window "+name+" opens: "+error.GetType().Name+" "+error.Message,false);}
            finally{window?.Close();}
        }
    }

    private static async Task Popup(App app,string directory,Action<string,bool> check)
    {
        var view=new LyricsView(app);view.SetFixture(new LyricResult([],Localization.Text("No synced lyrics for this track.")),0,180);
        var host=Host(view,300,250);await Task.Delay(300);Save(host,directory,"lyrics-empty");
        try
        {
            var control=Diagnostics.Descendants(view).OfType<LyricsSourcesControl>().First();
            var popup=(Popup)typeof(LyricsSourcesControl).GetField("popup",Hidden)!.GetValue(control)!;
            Diagnostics.Descendants(control).OfType<Button>().First().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));await Task.Delay(400);
            check("The lyrics sources open",popup.IsOpen);
            if(popup.IsOpen&&popup.Child is FrameworkElement child)Save(child,directory,"lyrics-sources");
            popup.IsOpen=false;
        }
        finally{host.Close();}
    }

    // Every setup page is drawn at its whole height with all of its sections open.
    private static async Task Voice(App app,string directory,Action<string,bool> check)
    {
        var editor=new AssistantProviderSettings(app,false);
        var host=Host(new ScrollViewer{Content=editor,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden},600,740);
        try
        {
            var section=typeof(AssistantProviderSettings).GetMethod("SelectSetupSection",Hidden)!;
            var voice=(Action<string>)typeof(AssistantProviderSettings).GetField("selectVoicePage",Hidden)!.GetValue(editor)!;
            foreach(string page in new[]{"Setup","Wake","Models","Audio","Hermes"})
            {
                if(page=="Hermes")section.Invoke(editor,["Hermes"]);else{section.Invoke(editor,["Voice"]);voice(page);}
                foreach(var expander in Diagnostics.LogicalDescendants(editor).OfType<Expander>().ToArray())expander.IsExpanded=true;
                await Task.Delay(500);host.UpdateLayout();check("Voice setup page "+page+" is drawn",editor.ActualHeight>200);
                Save(editor,directory,"voice-"+page.ToLowerInvariant());
            }
        }
        finally{editor.ClearSecrets();host.Close();}
    }

    private static Window Host(FrameworkElement content,double width,double height)
    {
        var window=new Window{Width=width,Height=height,WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Background=UI.Brush("#151618"),Content=content};
        window.Show();return window;
    }

    private static void Save(FrameworkElement element,string directory,string name,Brush? behind=null)
    {
        element.UpdateLayout();double width=Math.Ceiling(element.ActualWidth),height=Math.Min(6000,Math.Ceiling(element.ActualHeight));if(width<2||height<2)return;
        var area=new Rect(0,0,width,height);var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(UI.Brush("#1C1E22"),null,area);if(behind!=null)drawing.DrawRectangle(behind,null,area);
            drawing.DrawRectangle(new VisualBrush(element){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=area},null,area);
        }
        double scale=height>1500?1:2;
        var bitmap=new RenderTargetBitmap((int)(width*scale),(int)(height*scale),96*scale,96*scale,PixelFormats.Pbgra32);bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
    }
}
