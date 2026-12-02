using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

internal static class DesktopContextMenuDiagnostics
{
    internal static async Task Run(App app,OverlayWindow overlay,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Desktop menu checks require isolated diagnostics.");
        string output=Path.GetFullPath(directory);
        Directory.CreateDirectory(output);
        bool oldHigh=app.Settings.AccessibilityHighContrast,overlayVisible=overlay.IsVisible;
        var screen=Forms.Screen.PrimaryScreen??Forms.Screen.AllScreens[0];
        var pixels=screen.WorkingArea;double scale=Native.Scale(screen);
        var area=new Rect(pixels.Left,pixels.Top,pixels.Width,pixels.Height);
        var fixture=new StableWindow
        {
            Title="MayBi synthetic desktop menu fixture",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,ShowActivated=false,Topmost=true,AllowsTransparency=false,
            Left=pixels.Left/scale,Top=pixels.Top/scale,Width=pixels.Width/scale,Height=pixels.Height/scale,
            Background=UI.Brush("#44535C"),Content=new TextBlock
            {
                Text="MayBi · synthetic desktop",Foreground=Brushes.White,FontSize=24,
                Margin=new Thickness(32),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top
            }
        };
        ContextMenu? menu=null;
        try
        {
            overlay.Hide();fixture.Show();await Flush(fixture);
            var negativeArea=new Rect(-1920,-1080,1920,1080);
            var negative=DesktopContextMenu.Place(new(-3,-4),negativeArea,new Size(290,360));
            var oversized=DesktopContextMenu.Place(new(-1800,-900),negativeArea,new Size(2400,1400));
            check("Desktop menu pure placement supports negative monitor origins and oversized menus",
                negativeArea.Contains(negative)&&negative.Right<=-3&&negative.Bottom<=-4&&oversized==negativeArea);

            var unavailable=DesktopContextMenu.Create(new Settings());
            var unavailableItems=Items(unavailable).ToArray();
            check("Desktop menu fixture omits unavailable shell actions and disables refresh",
                unavailableItems.Single(item=>Id(item)=="desktop-menu-refresh").IsEnabled==false&&
                !unavailableItems.Any(item=>Id(item) is "desktop-menu-view" or "desktop-menu-sort" or "desktop-menu-new" or "desktop-menu-native-options"));

            foreach(var variant in new[]{("Dark",false),("Light",false),("Glass",false),("Dark",true)})
            {
                var (style,high)=variant;string name=high?"HighContrast":style;
                app.Settings.AccessibilityHighContrast=high;Accessibility.Configure(app.Settings);
                var settings=new Settings{MayFinderStyle=style,GlassOpacity=.2,UiLanguage=app.Settings.UiLanguage};
                var called=new List<string>();int errors=0;
                var anchor=new Point(pixels.Right-5,pixels.Bottom-5);
                menu=DesktopContextMenu.Show(settings,anchor,
                    refresh:()=>called.Add("refresh"),nativeOptions:()=>called.Add("native-options"),reportError:_=>errors++,
                    createFolder:()=>called.Add("new-folder"),createText:()=>called.Add("new-text"),
                    setIconSize:value=>called.Add("size:"+value),sortBy:value=>called.Add("sort:"+value),
                    toggleDesktopIcons:()=>called.Add("toggle-icons"));
                await Flush(menu,180);
                check(name+" desktop menu opens a real native popup without invoking a command",
                    menu.IsOpen&&menu.IsVisible&&PresentationSource.FromVisual(menu) is HwndSource {Handle:var handle}&&handle!=IntPtr.Zero&&called.Count==0);
                check(name+" desktop menu keeps its opaque themed body and readable text",
                    menu.Background is SolidColorBrush {Color.A:255}&&Contrast(menu.Foreground,menu.Background)>=4.5&&
                    !ContextMenuMaterial.GetEnabled(menu)&&!ContextMenuMaterial.Active(menu));
                check(name+" desktop menu exposes accessible command names and unique IDs",
                    Items(menu).Where(item=>Id(item).StartsWith("desktop-menu-",StringComparison.Ordinal)).All(item=>AutomationProperties.GetName(item).Length>0)&&
                    Items(menu).Select(Id).Where(id=>id.Length>0).GroupBy(id=>id).All(group=>group.Count()==1));
                Rect? parentBounds=Bounds(menu);
                check(name+" desktop popup is clamped to the requested physical work area",
                    parentBounds is {} parent&&Contains(area,parent)&&Near(parent.Location,DesktopContextMenu.Place(anchor,area,parent.Size).Location));
                StartVisualDiagnostics.Save(menu,Path.Combine(output,"desktop-menu-"+name+".png"));

                foreach(string submenuId in new[]{"desktop-menu-view","desktop-menu-sort","desktop-menu-new"})
                {
                    var item=Find(menu,submenuId);item.IsSubmenuOpen=true;await Flush(item,150);
                    var popup=item.Template?.FindName("PART_Popup",item) as Popup;
                    var surface=popup?.Child as FrameworkElement;
                    Rect? childBounds=surface==null?null:Bounds(surface);
                    check(name+" "+submenuId+" uses a visible native submenu within the work area",
                        popup is {IsOpen:true}&&surface is {IsVisible:true}&&childBounds is {} child&&Contains(area,child));
                    if(surface!=null)StartVisualDiagnostics.Save(surface,Path.Combine(output,"desktop-menu-"+name+"-"+submenuId[13..]+".png"));
                    item.IsSubmenuOpen=false;await Flush(item);
                }

                string[] ids=
                [
                    "refresh","new-folder","new-text","native-options","view-large","view-medium","view-small",
                    "sort-name","sort-size","sort-type","sort-date-modified","toggle-desktop-icons"
                ];
                string[] expected=
                [
                    "refresh","new-folder","new-text","native-options","size:96","size:48","size:32",
                    "sort:Name","sort:Size","sort:Type","sort:DateModified","toggle-icons"
                ];
                for(int i=0;i<ids.Length;i++)
                {
                    menu.IsOpen=true;await Flush(menu);
                    var command=Find(menu,"desktop-menu-"+ids[i]);
                    // Only callback-injected commands are dispatched. Built-in
                    // Display settings/Personalization are deliberately untouched.
                    command.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent,command));
                    await Flush(menu);
                    check(name+" safe desktop callback "+ids[i]+" runs once after closing its popup",
                        command.IsEnabled&&!menu.IsOpen&&called.Count==i+1&&called[^1]==expected[i]&&errors==0);
                }
                check(name+" desktop menu contains real settings commands without executing them",
                    Find(menu,"desktop-menu-display-settings").IsEnabled&&Find(menu,"desktop-menu-personalization").IsEnabled&&called.SequenceEqual(expected));
                menu.IsOpen=false;await Flush(menu,160);menu=null;
            }
        }
        finally
        {
            if(menu!=null)menu.IsOpen=false;
            fixture.Close();app.Settings.AccessibilityHighContrast=oldHigh;Accessibility.Configure(app.Settings);
            if(overlayVisible)overlay.Show();
        }
    }

    private static async Task Flush(FrameworkElement element,int settleMs=45)
    {
        await element.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        await Task.Delay(settleMs);
        await element.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);
        element.UpdateLayout();
    }
    private static string Id(DependencyObject element)=>AutomationProperties.GetAutomationId(element);
    private static MenuItem Find(ItemsControl menu,string id)=>Items(menu).Single(item=>Id(item)==id);
    private static IEnumerable<MenuItem> Items(ItemsControl menu)
    {
        foreach(var item in menu.Items.OfType<MenuItem>())
        {
            yield return item;
            foreach(var child in Items(item))yield return child;
        }
    }
    private static Rect? Bounds(FrameworkElement element)
    {
        if(PresentationSource.FromVisual(element) is not HwndSource source||source.Handle==IntPtr.Zero||!GetWindowRect(source.Handle,out var rect))return null;
        return new Rect(rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
    }
    private static bool Contains(Rect area,Rect actual)=>actual.Left>=area.Left-2&&actual.Top>=area.Top-2&&actual.Right<=area.Right+2&&actual.Bottom<=area.Bottom+2;
    private static bool Near(Point a,Point b)=>Math.Abs(a.X-b.X)<=2&&Math.Abs(a.Y-b.Y)<=2;
    private static double Contrast(Brush a,Brush b)
    {
        static double L(Brush brush)
        {
            if(brush is not SolidColorBrush color)return 0;
            static double C(byte value){double n=value/255d;return n<=.04045?n/12.92:Math.Pow((n+.055)/1.055,2.4);}
            return .2126*C(color.Color.R)+.7152*C(color.Color.G)+.0722*C(color.Color.B);
        }
        double x=L(a),y=L(b);return(Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);
    }
    [StructLayout(LayoutKind.Sequential)]private struct WindowRect{internal int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr window,out WindowRect rectangle);
}
