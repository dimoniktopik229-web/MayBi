using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;

internal static class AdaptiveIslandDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Adaptive checks require an isolated synthetic profile.");
        var s=app.Settings;s.CompactLayout=true;s.PanelAutoHeight=true;s.PanelWidth=806;s.PanelMaxHeight=442;s.PanelPadding=26;s.PanelScale=1.04;s.CategoryStyle="Dots";
        s.ReduceMotion=true;s.HideFullscreen=s.HideMaximized=s.AlwaysTucked=false;s.NotificationDelivery="Off";s.UiLanguage="ru";Localization.Configure(s);
        foreach(var widget in s.Widgets)widget.Enabled=true;s.QuickAccessTiles=QuickAccessCatalog.Defaults();app.Tools.SeedDiagnosticTools();app.ChangeSettings();island.Reveal(false);
        var screen=Native.ChooseScreen(s);double dpi=Native.Scale(screen),maxWidth=screen.WorkingArea.Width/dpi-24,maxHeight=screen.WorkingArea.Height/dpi-16;
        async Task Settle(){await Task.Delay(350);island.UpdateLayout();}
        void Check(string name,bool pass)=>check("Adaptive island: "+name,pass);
        void Contained(string name)=>Check(name+" remains inside monitor budget",island.PaintedWidth<=maxWidth+1 && island.PaintedHeight<=maxHeight+1);
        island.SelectPage("stopwatch",false);await Settle();double shortWidth=island.PaintedWidth,shortHeight=island.PaintedHeight;
        Check("short page shrinks below saved manual dimensions",shortWidth<700 && shortHeight<400);Contained("Stopwatch");Save("stopwatch");
        island.SelectPage(QuickAccessCatalog.PageId,false);await Settle();
        var host=island.InlineQuickAccess??throw new InvalidOperationException("Missing inline host.");
        host.Open("tools-record");await Settle();double formWidth=island.PaintedWidth,formHeight=island.PaintedHeight;
        Check("recording form grows wider and taller than short page",formWidth>shortWidth+100 && formHeight>shortHeight+100);
        Check("automatic height can exceed saved 442 px limit",formHeight>442 || maxHeight<=442);Contained("Recording");Save("recording");
        var viewport=Diagnostics.Descendants(host).OfType<ScrollViewer>().First(view=>view.Tag as string=="panel-content-scroll");
        var last=Diagnostics.Descendants(host).OfType<Button>().Last(button=>button.IsVisible);
        viewport.ScrollToBottom();last.BringIntoView();await Settle();var lastBounds=last.TransformToAncestor(viewport).TransformBounds(new Rect(last.RenderSize));
        Check("last recording action is fully reachable",lastBounds.Top>=-1 && lastBounds.Bottom<=viewport.ActualHeight+1);
        double widthBefore=island.PaintedWidth,heightBefore=island.PaintedHeight;await Settle();
        Check("settled content does not keep resizing",Math.Abs(widthBefore-island.PaintedWidth)<.5 && Math.Abs(heightBefore-island.PaintedHeight)<1);
        host.Back();await Settle();Check("Back releases the long form height",island.PaintedHeight<formHeight-30);
        host.Open("tools-note");await Settle();Check("note uses useful form width without manual 806 px blank space",island.PaintedWidth<700);Save("note");host.Back();
        foreach(string page in new[]{"media","focus","status","access","notes","tasks","files","calendar","links","awake","weather","power","voice","stopwatch"})
        {
            island.SelectPage(page,false);await Settle();Contained(page);Save(page);
            if(page=="voice")
            {
                var privacy=Diagnostics.Descendants(island).OfType<TextBlock>().Single(text=>text.IsVisible && AutomationProperties.GetAutomationId(text)=="voice-privacy");
                Check("voice capture status and microphone hint retain a real line break",privacy.Text.Contains('\n') && privacy.TextWrapping==TextWrapping.Wrap && privacy.ActualHeight>=privacy.FontSize*2);
            }
        }
        island.SelectPage("stopwatch",false);await Settle();Check("returning from all pages restores the compact height",Math.Abs(island.PaintedHeight-shortHeight)<2);
        var resize=Diagnostics.Descendants(island).OfType<Thumb>().Single(thumb=>AutomationProperties.GetName(thumb)=="Resize island from right");
        resize.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
        Check("pressing a resize grip preserves saved manual dimensions",s.PanelAutoHeight && s.PanelWidth==806 && s.PanelMaxHeight==442);
        resize.RaiseEvent(new DragCompletedEventArgs(0,0,true){RoutedEvent=Thumb.DragCompletedEvent});await Settle();
        double visibleWidth=island.PaintedWidth,visibleHeight=island.PaintedHeight;
        resize.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(island),Environment.TickCount,Key.Right){RoutedEvent=Keyboard.PreviewKeyDownEvent});await Settle();
        Check("horizontal keyboard resize enters manual mode from painted dimensions",!s.PanelAutoHeight && Math.Abs(s.PanelWidth-Math.Clamp(visibleWidth+2,300,960))<1 && Math.Abs(s.PanelMaxHeight-Math.Clamp(visibleHeight,240,1100))<1);
        s.PanelAutoHeight=false;s.PanelWidth=806;s.PanelMaxHeight=442;app.ChangeSettings();island.SelectPage("stopwatch",false);await Settle();
        Check("manual mode restores unchanged saved dimensions",Math.Abs(island.PaintedWidth-806)<1 && Math.Abs(island.PaintedHeight-442)<1 && s.PanelWidth==806 && s.PanelMaxHeight==442);Save("manual");
        s.PanelAutoHeight=true;s.CompactLayout=false;foreach(var widget in s.Widgets)widget.Enabled=widget.Id=="stopwatch";app.ChangeSettings();island.Reveal(false);await Settle();
        Check("classic layout also fits short content",island.PaintedHeight<442);Contained("Classic");Save("classic");
        foreach(double available in new[]{220d,320d,600d})
        {
            double width=AdaptiveIslandLayout.Width(500,32,1.25,available),height=AdaptiveIslandLayout.Height(1200,44,1.25,available,36);
            Check("finite scaled constraints "+available,width<=available && height<=available && width>0 && height>0);
            Check("specialized page minimum cannot exceed a narrow monitor "+available,AdaptiveIslandLayout.FitWidth(720,available)==available);
        }
        // The native host may stay wide after a larger page. Placement must
        // constrain the painted contour, including negative monitor origins.
        foreach(string edge in new[]{"Top","Bottom","Left","Right","Floating"})
        foreach(double scale in new[]{1d,1.5,2})
        foreach(double alignment in new[]{0d,50d,100d})
        {
            var bounds=new System.Drawing.Rectangle(-1200,-300,1200,900);
            var placement=new Settings{DockEdge=edge,Preset="iPhone",Horizontal=alignment,DockVertical=alignment,Top=700,DockInset=18};
            int painted=(int)(350*scale),hostWidth=(int)(806*scale),height=(int)(360*scale);
            var point=MonitorFollowPolicy.Place(placement,bounds,scale,hostWidth,height,false,painted);
            var contour=new System.Drawing.Rectangle(point.X+(hostWidth-painted)/2,point.Y,painted,height);
            Check("painted contour remains on screen after a wide page "+edge+"/"+scale+"/"+alignment,bounds.Contains(contour));
        }
        File.WriteAllText(Path.Combine(directory,"adaptive-island-notes.txt"),"Native WPF layout checks use isolated synthetic content and the actual selected monitor. Small monitor budgets are checked through the shared sizing policy; no physical monitor/DPI change is performed. Screenshots cover automatic page sizing, inline form navigation, manual mode and classic layout.");
        void Save(string name)
        {
            island.UpdateLayout();var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth),(int)Math.Ceiling(island.ActualHeight),96,96,PixelFormats.Pbgra32);full.Render(island);
            int width=Math.Min(full.PixelWidth,(int)Math.Ceiling(island.PaintedWidth)),height=Math.Min(full.PixelHeight,(int)Math.Ceiling(island.PaintedHeight));
            var crop=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-width)/2),0,width,height));var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));using var file=File.Create(Path.Combine(directory,"adaptive-island-"+name+".png"));png.Save(file);
        }
    }
}
