using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;

namespace MayBi;

internal static class MayFinderPlacementDiagnostics
{
    internal static async Task Run(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        if(!finder.Diagnostics || !Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Placement checks require isolated synthetic diagnostics.");
        var positions=new List<object>();
        static Rect Pixels(FrameworkElement source)=>new(source.PointToScreen(new Point()),source.PointToScreen(new Point(source.ActualWidth,source.ActualHeight)));
        static Rect WindowPixels(Window window){Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var r);return new Rect(r.Left,r.Top,r.Right-r.Left,r.Bottom-r.Top);}
        static Button Named(Window window,string name)=>Diagnostics.Descendants(window).OfType<Button>().First(b=>b.IsVisible && AutomationProperties.GetName(b)==Localization.Text(name));
        static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,button));
        static async Task Settle(Window window){await Task.Delay(90);window.UpdateLayout();}
        bool Aligned(string name,FrameworkElement source,Window popup,bool beside=false,Window? owner=null)
        {
            var sourceRect=Pixels(source);var actual=WindowPixels(popup);var ownerRect=owner==null?sourceRect:WindowPixels(owner);
            var screen=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)(sourceRect.X+sourceRect.Width/2),(int)(sourceRect.Y+sourceRect.Height/2)));double scale=Native.Scale(screen);var area=screen.WorkingArea;
            var work=new Rect(area.X/scale+8,area.Y/scale+8,area.Width/scale-16,area.Height/scale-16);
            static Rect Dips(Rect r,double scale)=>new(r.X/scale,r.Y/scale,r.Width/scale,r.Height/scale);
            var expected=MayFinderPopupPlacement.Place(Dips(sourceRect,scale),Dips(ownerRect,scale),work,new Size(actual.Width/scale,actual.Height/scale),beside);
            bool aligned=popup.IsVisible && Math.Abs(actual.X-expected.X*scale)<=3 && Math.Abs(actual.Y-expected.Y*scale)<=3 && area.Contains(new System.Drawing.Rectangle((int)actual.X,(int)actual.Y,(int)actual.Width,(int)actual.Height));
            positions.Add(new{name,source=sourceRect,owner=ownerRect,popup=actual,expected,scale,aligned});return aligned;
        }
        try
        {
            finder.HidePanel();app.StartMenu?.Collapse();
            foreach(var capsule in new[]{finder.TrafficWindow,finder.ToolsWindow})
            {
                capsule.UpdateLayout();MayFinderGlass.Shape(capsule);var frame=WindowPixels(capsule);
                var monitor=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(capsule).Handle);
                var surface=(SurfaceBorder)capsule.Content;var body=(FrameworkElement)surface.Child;
                double minimum=ReferenceEquals(capsule,finder.TrafficWindow)?96:96+Named(capsule,"Keyboard language").ActualWidth;
                bool captionsInside=Diagnostics.Descendants(surface).OfType<TextBlock>().Where(text=>text.IsVisible).All(text=>
                {
                    var rect=text.TransformToAncestor(surface).TransformBounds(new Rect(0,0,text.ActualWidth,text.ActualHeight));
                    return new[]{rect.TopLeft,rect.TopRight,rect.BottomLeft,rect.BottomRight}.All(point=>surface.Contour.FillContains(point,.05,System.Windows.Media.ToleranceType.Absolute));
                });
                bool glued=Math.Abs(frame.Top-monitor.Bounds.Top)<=1;
                positions.Add(new{name=capsule.Title+"-frame",native=frame,monitorTop=monitor.Bounds.Top,bodyWidth=body.ActualWidth,minimum,captionsInside,glued});
                check(capsule.Title+" attaches its native HWND to the monitor top without compressing content",glued&&body.ActualWidth>=minimum-.1&&captionsInside);
            }
            var language=Named(finder.ToolsWindow,"Keyboard language");Click(language);await Settle(finder.FlyoutWindow);bool languageAligned=Aligned("language-button",language,finder.FlyoutWindow);
            var traffic=(FrameworkElement)((Border)finder.TrafficWindow.Content).Child;
            traffic.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonDownEvent,Source=traffic});
            traffic.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent,Source=traffic});await Settle(finder.FlyoutWindow);
            check("MayFinder routed language and traffic clicks anchor to their own real source rectangles",languageAligned && Aligned("traffic-click",traffic,finder.FlyoutWindow));
            var control=Named(finder.ToolsWindow,"Control center");Click(control);await Settle(finder.FlyoutWindow);bool controlAligned=Aligned("control-button",control,finder.FlyoutWindow);
            Click(Named(finder.FlyoutWindow,"Wi-Fi"));await Settle(finder.FlyoutWindow);
            check("MayFinder real control submenu click retains its initiating control button anchor",controlAligned && Aligned("control-wifi-child",control,finder.FlyoutWindow));
            var bell=Named(finder.ToolsWindow,"Notifications");Click(bell);await Task.Delay(90);
            check("MayFinder real bell click places the notification HWND beside its own source",finder.NotificationWindow is Window notices && Aligned("notification-button",bell,notices));finder.HidePanel();
            app.OpenStartMenu();var start=app.StartMenu??throw new InvalidOperationException("Diagnostic Start was not created.");await Settle(start);
            var cpu=Diagnostics.Descendants(start).OfType<Button>().First(b=>b.IsVisible && Diagnostics.Descendants(b).OfType<TextBlock>().Any(t=>t.Text=="CPU"));Click(cpu);await Settle(finder.FlyoutWindow);
            var first=WindowPixels(finder.FlyoutWindow);var original=WindowPixels(start);
            check("MayFinder real Start CPU tile click opens its detail beside Start and preserves the menu",start.IsOpen && Aligned("start-cpu-tile",cpu,finder.FlyoutWindow,true,start) && finder.ContainsScreenPoint(new Point(first.X+first.Width/2,first.Y+first.Height/2)));
            try
            {
                // Move only this process's synthetic source HWND; no input or real shell UI.
                var screen=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(start).Handle);int step=original.X+original.Width/2>screen.WorkingArea.Left+screen.WorkingArea.Width/2?-12:12;
                Native.SetWindowPos(new WindowInteropHelper(start).Handle,IntPtr.Zero,(int)original.X+step,(int)original.Y,0,0,0x15);await Settle(finder.FlyoutWindow);var moved=WindowPixels(finder.FlyoutWindow);
                check("MayFinder child placement follows the actual source HWND moving",Aligned("start-source-moved",cpu,finder.FlyoutWindow,true,start) && Math.Abs(moved.X-first.X)>3);
            }
            finally{Native.SetWindowPos(new WindowInteropHelper(start).Handle,IntPtr.Zero,(int)original.X,(int)original.Y,0,0,0x15);}
            start.Collapse();await Task.Delay(190);check("MayFinder closing Start closes its anchored child HWND",!finder.FlyoutWindow.IsVisible && !start.IsOpen);
        }
        finally{finder.HidePanel();app.StartMenu?.Collapse();File.WriteAllText(Path.Combine(directory,"placement-wiring.json"),JsonSerializer.Serialize(positions,new JsonSerializerOptions{WriteIndented=true}));}
    }
}
