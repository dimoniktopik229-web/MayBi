using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

// Renders every monitoring panel and the left capsule to PNG files from an isolated profile,
// so a design can be compared with its mockup: --diagnostics <dir> --isolated-diagnostics --monitoring-panels-preview-only
internal static class MonitoringPanelPreviewDiagnostics
{
    internal static readonly string[] Panels=["widgets","widget-network","widget-ram","widget-cpu","widget-gpu","widget-disk-activity","widget-disk","tools-pc-health"];
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("Monitoring previews require an isolated synthetic profile.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder shell was not created.");
        Directory.CreateDirectory(directory);
        app.Settings.UiLanguage="ru";Localization.Configure(app.Settings);app.Settings.ReduceMotion=true;app.Settings.MayFinderTrafficEnabled=true;app.Settings.MayFinderLeftSlot="Network";
        string saved=app.Settings.MayFinderStyle;
        try
        {
            foreach(string style in new[]{"Dark","Light"})
            {
                app.Settings.MayFinderStyle=style;app.ChangeSettings();await Task.Delay(400);
                foreach(string id in Panels)
                {
                    finder.ShowPanel(id);await Task.Delay(450);
                    bool shown=finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.ActualHeight>40;
                    check("Monitoring preview "+id+" "+style+" renders",shown);
                    if(shown)Capture(finder.FlyoutWindow,directory,"panel-"+id.Replace(':','-')+"-"+style.ToLowerInvariant());
                }
                finder.HidePanel();await Task.Delay(200);
                Capture(finder.TrafficWindow,directory,"capsule-left-"+style.ToLowerInvariant());
            }
        }
        finally{app.Settings.MayFinderStyle=saved;app.ChangeSettings();finder.HidePanel();}
    }
    // Panels sit on a neutral backdrop at 2x so corners and text can be judged against the mockup.
    private static void Capture(Window window,string directory,string name)
    {
        window.UpdateLayout();const double scale=2;
        int width=(int)Math.Ceiling(window.ActualWidth*scale),height=(int)Math.Ceiling(window.ActualHeight*scale);
        if(width<2||height<2)return;
        var visual=new DrawingVisual();
        using(var drawing=visual.RenderOpen())
        {
            drawing.DrawRectangle(UI.Brush("#3B3550"),null,new Rect(0,0,window.ActualWidth,window.ActualHeight));
            drawing.DrawRectangle(new VisualBrush((Visual)window.Content){Stretch=Stretch.None,AlignmentX=AlignmentX.Left,AlignmentY=AlignmentY.Top},null,new Rect(0,0,window.ActualWidth,window.ActualHeight));
        }
        var image=new RenderTargetBitmap(width,height,96*scale,96*scale,PixelFormats.Pbgra32);image.Render(visual);
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);
    }
}
