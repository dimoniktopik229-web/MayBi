using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MayBi;

// Draws the MayFinder strip styles from their real windows for comparison with the approved prototype: diagnostics\strip.
internal static class MayFinderStripDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder is unavailable.");
        string folder=Path.Combine(directory,"strip");Directory.CreateDirectory(folder);
        var s=app.Settings;var kept=PreferenceReset.CloneOf(s);bool visible=island.IsVisible;
        SettingsWindow? settings=null;
        try
        {
            s.UiLanguage="ru";s.Preset="Mac";s.DockEdge="Top";s.Top=0;s.AlwaysTucked=false;s.StartMenuEnabled=true;s.StartPlace="Finder";s.StartMenuIconStyle="WindowsWhite";s.MayFinderStyle="Glass";
            Localization.Configure(s);app.StartMenu?.Collapse();island.Collapse();if(!island.IsVisible)island.Show();
            foreach(string layout in MayFinderLayout.Layouts.Skip(1))
            {
                s.MayFinderLayout=layout;finder.DiagnosticStripCovered=false;await Apply();
                check(layout+": both sides stand at the screen edges and meet at the middle of the island",Meets(finder,island));
                check(layout+": the items stay clear of the island and of each other",Clear(finder,island));
                MayFinderLayout.Edit(s).Transparency=0;await Apply();Scene("dark",new(.2,.03),0);
                foreach(var (name,behind) in new[]{("light",new StripBackdrop(.82,.04)),("motley",new StripBackdrop(.5,.2)),("night",new StripBackdrop(.2,.03))})
                    foreach(int clear in new[]{60,100})
                    {
                        MayFinderLayout.Edit(s).Transparency=clear;finder.DiagnosticBehind=behind;await Apply();Scene(name,behind,clear);
                        if(name=="light"&&clear==100)check(layout+": every item keeps the ink of the strip",new[]{finder.StripLeft!,finder.StripRight!}.All(side=>side.Chips.All(chip=>Diagnostics.Descendants(chip).OfType<TextBlock>().Where(t=>t.IsVisible).All(t=>ReferenceEquals(t.Foreground,side.Ink.Main)||ReferenceEquals(t.Foreground,side.Ink.Quiet)))));
                        if(name=="light"&&clear==100)check(layout+": the ink turns dark on a bright wallpaper",finder.StripLeft!.Ink.Dark&&finder.StripRight!.Ink.Dark);
                    }
                MayFinderLayout.Edit(s).Transparency=0;finder.DiagnosticBehind=null;await Apply();
                foreach(var (page,chip) in new[]{("widget-network","Network"),("control","Control"),("window",MayFinderLayout.App),("notifications","Notifications")})
                {
                    if((finder.StripLeft!.Chip(chip)??finder.StripRight!.Chip(chip)) is not {} source){check(layout+": the item "+chip+" is on the strip",false);continue;}
                    source.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Settle(450);
                    check($"{layout}: {chip} opens its panel under the strip",page=="notifications"?finder.NotificationWindow?.IsVisible==true:finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.Top>=finder.TrafficWindow.Top+20);
                    Scene("panel-"+chip,new(.2,.03),0);
                    source.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Settle(350);
                    check($"{layout}: a second click on {chip} closes it",!finder.FlyoutWindow.IsVisible&&finder.NotificationWindow?.IsVisible!=true);
                }
                if(layout==MayFinderLayout.Plates)
                {
                    finder.DiagnosticStripCovered=true;app.ChangeSettings();finder.DiagnosticPositionCapsules();await Settle(500);Scene("joined",new(.2,.03),0);
                    finder.DiagnosticStripCovered=false;await Apply();
                    var target=finder.ToolsWindow.PointToScreen(new Point(finder.ToolsWindow.ActualWidth-20,20));
                    finder.DiagnosticStripMove("Network",target);await Settle(400);
                    check("Plates: an item moved by hand stands on the other side",MayFinderLayout.SideOf(s.MayFinderStripOrder,false).Contains("Network")&&finder.StripRight!.Chip("Network")!=null);
                    Scene("moved",new(.2,.03),0);
                    finder.DiagnosticStripMove("Network",finder.TrafficWindow.PointToScreen(new Point(200,240)));await Settle(400);
                    check("Plates: an item pulled down leaves the strip",!MayFinderLayout.Shows(s,"Network"));
                    s.MayFinderStripItems=MayFinderLayout.DefaultItems;s.MayFinderStripOrder=MayFinderLayout.DefaultOrder;await Apply();
                }
                // The other monitors: the same items without an island, and a panel under the item that was pressed there.
                finder.DiagnosticSecondScreen=s.MayFinderAllScreens=true;await Apply();
                check(layout+": another monitor gets its own strip with the same items",finder.OtherScreens is [var other]&&other.Left.IsVisible&&other.Right.IsVisible&&
                    other.LeftSide!.Chips.Select(c=>c.Id).SequenceEqual(finder.StripLeft!.Chips.Select(c=>c.Id))&&other.RightSide!.Chips.Select(c=>c.Id).SequenceEqual(finder.StripRight!.Chips.Select(c=>c.Id)));
                if(finder.OtherScreens is [var second])
                {
                    Second("second-screen");second.Chip("Control")!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Settle(450);
                    check(layout+": its panel opens there, and only its own item is marked",finder.FlyoutWindow.IsVisible&&second.Chip("Control")!.Open&&!finder.StripRight!.Chip("Control")!.Open);Second("second-screen-panel");
                    second.Chip("Control")!.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Settle(350);
                    check(layout+": a second click there closes it",!finder.FlyoutWindow.IsVisible);
                }
                finder.DiagnosticSecondScreen=s.MayFinderAllScreens=false;await Apply();check(layout+": back on one monitor, the second strip is gone",finder.OtherScreens.Count==0);
                // The ideas: glass under a maximized window, its buttons, and the empty place.
                s.MayFinderWindowButtons=true;MayFinderLayout.Edit(s).Transparency=100;finder.DiagnosticStripCovered=true;app.ChangeSettings();finder.DiagnosticPositionCapsules();finder.DiagnosticEnvironment();await Settle(500);
                check(layout+": under a maximized window a clear strip is glass again, a clear line stays unseen",finder.StripClear()==(layout==MayFinderLayout.Line?1:0));
                var buttons=Diagnostics.Descendants(finder.TrafficWindow).Concat(Diagnostics.Descendants(finder.ToolsWindow)).OfType<Button>().Where(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("strip-window-",StringComparison.Ordinal)&&b.IsVisible).ToArray();
                check(layout+": the three window buttons stand beside the name",buttons.Length==3);Scene("window-buttons",new(.2,.03),0);
                s.MayFinderSmartClear=false;app.ChangeSettings();check(layout+": without the switch only an uncovered strip stays clear",(finder.StripClear()==1)==(layout!=MayFinderLayout.Wings));
                s.MayFinderSmartClear=true;s.MayFinderWindowButtons=false;MayFinderLayout.Edit(s).Transparency=0;finder.DiagnosticStripCovered=false;finder.DiagnosticEnvironment();await Apply();
                var pressed=new System.Collections.Generic.List<ushort[]>();var keys=finder.StripKeys;finder.StripKeys=pressed.Add;
                try
                {
                    check(layout+": a double click on an empty place shows the desktop, on an item it does not",finder.StripDoubleClick(finder.StripLeft!.Surface)&&!finder.StripDoubleClick(finder.StripRight!.Chip("Control"))&&pressed.Count==1&&pressed[0].SequenceEqual(new ushort[]{0x5B,0x44}));
                    check(layout+": the wheel turns one desktop at a time",finder.StripWheel(-120)&&finder.StripWheel(-120)&&pressed.Count==2&&pressed[1][^1]==0x27);
                    s.MayFinderGestures=false;check(layout+": switched off, the empty place does nothing",!finder.StripDoubleClick(finder.StripLeft.Surface)&&!finder.StripWheel(120));s.MayFinderGestures=true;await Settle(420);
                }
                finally{finder.StripKeys=keys;}
                s.MayFinderStyle="Light";await Apply();Scene("white-look",new(.2,.03),0);
                if(layout!=MayFinderLayout.Wings)check(layout+": every item is as wide as what it shows",new[]{finder.StripLeft!,finder.StripRight!}.All(side=>side.Chips.All(chip=>chip.Absent||Math.Abs(chip.Width-chip.Wanted(true))<.5)));
                s.MayFinderStyle="Dark";await Apply();Scene("black-look",new(.82,.04),0);s.MayFinderStyle="Glass";await Apply();
            }
            s.MayFinderLayout=MayFinderLayout.Capsules;s.MayFinderCapsuleTransparency=100;finder.DiagnosticBehind=new StripBackdrop(.82,.04);await Apply();
            check("Back to the capsules: both have their own content again",finder.StripLeft==null&&finder.TrafficWindow.Content is SurfaceBorder {Capsule:true}&&finder.ToolsWindow.Content is SurfaceBorder {Capsule:true});
            Scene("light",new(.82,.04),100);
            s.MayFinderCapsuleTransparency=0;finder.DiagnosticBehind=null;await Apply();

            settings=new SettingsWindow(app){Width=1230,Height=1000,ShowActivated=false,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.Manual,Left=-20000,Top=0};settings.Show();
            foreach(string layout in MayFinderLayout.Layouts)
            {
                settings.OpenCategory("MayFinder");await Settle(300);
                var tile=Diagnostics.Descendants(settings).OfType<Button>().FirstOrDefault(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="finder-layout-"+layout);
                check("The settings page offers "+layout,tile!=null);tile?.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));await Settle(500);
                bool strip=layout!=MayFinderLayout.Capsules;var names=Diagnostics.Descendants(settings).OfType<FrameworkElement>().Select(System.Windows.Automation.AutomationProperties.GetAutomationId).ToHashSet();
                check("The rows of the page follow "+layout,names.Contains("finder-item:Network")==strip&&names.Contains("finder-right-width")!=strip&&names.Contains("Join the plates into a line")==(layout==MayFinderLayout.Plates));
                for(int step=0;step<6;step++)
                {
                    if(Diagnostics.Descendants(settings).OfType<ScrollViewer>().OrderByDescending(v=>v.ScrollableHeight).FirstOrDefault() is {} scroll){scroll.ScrollToVerticalOffset(step*scroll.ViewportHeight*.85);await Settle(200);}
                    Save((FrameworkElement)settings.Content,Path.Combine(folder,$"settings-{layout}-{step}.png"));
                }
            }
            // The preview desktop is drawn with the unsaved choice.
        }
        finally
        {
            settings?.Close();finder.HidePanel();finder.DiagnosticBehind=null;finder.DiagnosticStripCovered=null;
            foreach(var property in typeof(Settings).GetProperties().Where(p=>p.CanRead&&p.CanWrite))property.SetValue(s,property.GetValue(kept));
            Localization.Configure(s);app.ChangeSettings();if(!visible)island.Hide();
        }

        void Second(string name)=>Draw(finder,island,Path.Combine(folder,$"{s.MayFinderLayout}-{name}.png"),new(.2,.03),finder.OtherScreens[0]);
        async Task Apply(){app.ChangeSettings();finder.DiagnosticPositionCapsules();await Settle(420);}
        async Task Settle(int ms){await Task.Delay(ms);await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);island.UpdateLayout();}
        void Scene(string name,StripBackdrop behind,int clear)=>Draw(finder,island,Path.Combine(folder,$"{s.MayFinderLayout}-{name}{(clear>0?"-"+clear:"")}.png"),behind);
    }

    private static Rect Physical(Window window){window.UpdateLayout();var scale=VisualTreeHelper.GetDpi(window);return new(window.PointToScreen(new Point()),new Size(window.ActualWidth*scale.DpiScaleX,window.ActualHeight*scale.DpiScaleY));}
    private static bool Meets(MayFinderWindow finder,OverlayWindow island)
    {
        var left=Physical(finder.TrafficWindow);var right=Physical(finder.ToolsWindow);var middle=island.PointToScreen(new Point(island.ActualWidth/2,0)).X;
        var screen=System.Windows.Forms.Screen.FromPoint(new((int)middle,1)).Bounds;
        return Math.Abs(left.X-screen.Left)<1.5&&Math.Abs(right.Right-screen.Right)<1.5&&Math.Abs(left.Right-middle)<1.5&&Math.Abs(right.X-middle)<1.5&&left.Y==screen.Top&&right.Y==screen.Top;
    }
    private static bool Clear(MayFinderWindow finder,OverlayWindow island)
    {
        double half=island.MayFinderAnchorWidth/2;
        bool Side(MayFinderStrip strip,bool left)
        {
            double span=strip.Surface.ActualWidth,last=double.NegativeInfinity;
            foreach(var chip in strip.Chips.Where(c=>!c.Absent))
            {
                if(chip.Place.X<last-.5)return false;last=chip.Place.X+chip.Width;
                if(left?last>span-half+IslandMockupStyle.Shoulder+1:chip.Place.X<half-IslandMockupStyle.Shoulder-1)return false;
                if(!strip.Surface.Contour.FillContains(new Point(chip.Place.X+chip.Width/2,chip.Place.Y+chip.Height/2)))return false;
            }
            return last<=span;
        }
        return Side(finder.StripLeft!,true)&&Side(finder.StripRight!,false);
    }
    // The windows as they stand on the screen, over a painted wallpaper of the given brightness.
    private static void Draw(MayFinderWindow finder,OverlayWindow island,string path,StripBackdrop behind,MayFinderWindow.ScreenStrip? other=null)
    {
        var middle=island.PointToScreen(new Point(island.ActualWidth/2,0));var screen=System.Windows.Forms.Screen.FromPoint(new((int)middle.X,1)).Bounds;
        const double height=460;var drawing=new DrawingVisual();
        using(var dc=drawing.RenderOpen())
        {
            var area=new Rect(0,0,screen.Width,height);
            if(behind.Spread>.1)dc.DrawImage(AssistantLookDiagnostics.Lake(screen.Width,(int)(screen.Width*.5625)),new Rect(0,-260,screen.Width,screen.Width*.5625));
            else dc.DrawRectangle(new LinearGradientBrush(Shade(behind.Light),Shade(behind.Light*.8),90),null,area);
            foreach(var window in other!=null?new Window?[]{other.Left,other.Right,finder.FlyoutWindow}:[finder.TrafficWindow,finder.ToolsWindow,island,finder.FlyoutWindow,finder.NotificationWindow])
            {
                if(window is not {IsVisible:true})continue;var at=Physical(window);at.Offset(-screen.Left,-screen.Top);
                // Drawn once into a picture of its own: a brush over a living window keeps the colors and places of an earlier picture.
                var picture=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth*2),(int)Math.Ceiling(window.ActualHeight*2),192,192,PixelFormats.Pbgra32);picture.Render(window);
                dc.DrawImage(picture,new Rect(at.X,at.Y,picture.PixelWidth/2d*at.Width/window.ActualWidth,picture.PixelHeight/2d*at.Height/window.ActualHeight));
            }
        }
        var bitmap=new RenderTargetBitmap(screen.Width,(int)height,96,96,PixelFormats.Pbgra32);bitmap.Render(drawing);Write(bitmap,path);
    }
    private static Color Shade(double light)=>Color.FromRgb((byte)(255*light*.92),(byte)(255*light*.97),(byte)(255*light));
    private static void Save(FrameworkElement element,string path){element.UpdateLayout();var image=new RenderTargetBitmap((int)Math.Max(1,element.ActualWidth),(int)Math.Max(1,element.ActualHeight),96,96,PixelFormats.Pbgra32);image.Render(element);Write(image,path);}
    private static void Write(BitmapSource image,string path){var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(path);png.Save(file);}
}
