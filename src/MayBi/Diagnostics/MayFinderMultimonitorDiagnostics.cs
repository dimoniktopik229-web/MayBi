using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using FormsScreen=System.Windows.Forms.Screen;

namespace MayBi;

internal static class MayFinderMultimonitorDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");
        if(!finder.Diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Monitor checks require isolated synthetic diagnostics.");

        Directory.CreateDirectory(directory);
        string settingsBefore=JsonSerializer.Serialize(app.Settings);
        var observations=new List<object>();
        var screens=FormsScreen.AllScreens.OrderByDescending(screen=>screen.Primary).ThenBy(screen=>screen.DeviceName,StringComparer.Ordinal).ToArray();
        var capabilities=screens.Select(screen=>new{screen.DeviceName,screen.Primary,Bounds=Bounds(screen),Work=Work(screen),Scale=Native.Scale(screen)}).ToArray();
        var exercisedScreens=new HashSet<string>(StringComparer.Ordinal);
        bool completed=false;
        StableWindow? sourceHost=null;
        try
        {
            GeometryFixtures(observations,check);
            finder.HidePanel();app.StartMenu?.Collapse();await Task.Delay(220);

            // This is the application's existing toolbar button and its real routed handler.
            var control=Named(finder.ToolsWindow,"Control center");
            Click(control);await Settle(finder.FlyoutWindow);
            Assess("toolbar-control",control,finder.FlyoutWindow,observations,check);
            StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,"finder-monitor-toolbar-control.png"));
            Click(Named(finder.FlyoutWindow,"Wi-Fi"));await Settle(finder.FlyoutWindow);
            Assess("toolbar-wifi-child",control,finder.FlyoutWindow,observations,check);
            finder.HidePanel();await Task.Delay(220);

            var pinButton=new Button{Content="Synthetic monitoring pin"};
            var pin=new MayFinderFloatingPin(pinButton,()=>new RectangleGeometry(new Rect(0,0,100,36)));
            try
            {
                var pinWork=Work(screens[0]);
                pin.Place(new Rect(pinWork.Left+40,pinWork.Top+100,100,36),new Size(100,36));
                await Settle(pin);
                finder.ShowPanel("control",pinButton);
                await Settle(finder.FlyoutWindow);
                bool openedFromPin=finder.FlyoutWindow.IsVisible;
                finder.HideStartPanel();
                await Settle(finder.FlyoutWindow);
                check("Closing Start keeps the MayFinder panel opened by a separate floating pin",
                    openedFromPin&&finder.FlyoutWindow.IsVisible);
            }
            finally{finder.HidePanel();pin.Close();}

            // A movable source exercises the production source-HWND tracking without
            // changing the island's saved monitor or Windows display configuration.
            var invoke=new Button{Content="Синтетический источник MayFinder",Padding=new Thickness(8),FontSize=11};
            invoke.Click+=(_,_)=>finder.ShowPanel("control",invoke);
            var primary=screens[0];var initial=Work(primary);double initialScale=Native.Scale(primary);
            sourceHost=new StableWindow
            {
                Title="MayFinder isolated monitor anchor",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                ShowInTaskbar=false,ShowActivated=false,Topmost=true,Width=180,Height=44,
                Left=(initial.Left+12*initialScale)/initialScale,Top=(initial.Top+12*initialScale)/initialScale,
                Background=Brushes.DarkSlateGray,Content=invoke
            };
            sourceHost.Show();await Settle(sourceHost);
            for(int index=0;index<screens.Length;index++)
            {
                var screen=screens[index];
                foreach(string corner in new[]{"top-left","top-right","bottom-right","bottom-left"})
                {
                    await MoveSource(sourceHost,screen,corner);
                    Click(invoke);await Settle(finder.FlyoutWindow);
                    string name="connected-"+index+"-"+corner;
                    Assess(name,invoke,finder.FlyoutWindow,observations,check);
                    StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,"finder-monitor-"+name+".png"));

                    var before=WindowPixels(finder.FlyoutWindow);var sourceBefore=WindowPixels(sourceHost);int buildsBefore=finder.PanelBuildCount;
                    double step=corner.EndsWith("right",StringComparison.Ordinal)?-28:28;
                    Native.SetWindowPos(new WindowInteropHelper(sourceHost).Handle,IntPtr.Zero,(int)Math.Round(sourceBefore.X+step),(int)Math.Round(sourceBefore.Y),0,0,0x15);
                    await Settle(finder.FlyoutWindow);
                    var after=WindowPixels(finder.FlyoutWindow);
                    Assess(name+"-source-moved",invoke,finder.FlyoutWindow,observations,check);
                    // An edge-clamped popup may retain X until the anchor clears its edge.
                    // The expected geometry below determines whether this move must be visible.
                    var expectedBefore=Expected(sourceBefore,screen,finder.FlyoutWindow);
                    var expectedAfter=Expected(WindowPixels(sourceHost),screen,finder.FlyoutWindow);
                    bool mustMove=Math.Abs(expectedAfter.X-expectedBefore.X)>3||Math.Abs(expectedAfter.Y-expectedBefore.Y)>3;
                    check("MayFinder "+name+" follows a moved source HWND without rebuilding the panel",
                        finder.PanelBuildCount==buildsBefore&&(!mustMove||Math.Abs(after.X-before.X)>3||Math.Abs(after.Y-before.Y)>3));
                }
                Click(Named(finder.FlyoutWindow,"Wi-Fi"));await Settle(finder.FlyoutWindow);
                Assess("connected-"+index+"-wifi-retains-source",invoke,finder.FlyoutWindow,observations,check);
                exercisedScreens.Add(screen.DeviceName);
            }
            completed=true;
        }
        finally
        {
            finder.HidePanel();sourceHost?.Close();
            check("MayFinder monitor diagnostics preserve every application preference",settingsBefore==JsonSerializer.Serialize(app.Settings));
            File.WriteAllText(Path.Combine(directory,"finder-monitors.json"),JsonSerializer.Serialize(new
            {
                ConnectedScreens=capabilities,
                Completed=completed,
                ExercisedScreens=exercisedScreens,
                RealSecondMonitorExercised=exercisedScreens.Count>1,
                RealMixedDpiExercised=capabilities.Where(screen=>exercisedScreens.Contains(screen.DeviceName)).Select(screen=>screen.Scale).Distinct().Count()>1,
                Observations=observations,
                Limits=new[]{"Synthetic coordinate fixtures do not add a Windows monitor or exercise WM_DPICHANGED.",
                    "PNG files render only isolated application visuals; they are not desktop screenshots.",
                    "No display mode, monitor driver, shell registration, device control or real preference was changed.",
                    "Physical clicks, disconnect/reconnect, taskbar relocation and unavailable monitors are not covered."}
            },new JsonSerializerOptions{WriteIndented=true}));
            File.WriteAllText(Path.Combine(directory,"finder-monitors-scope.txt"),
                "Connected Windows screens: "+screens.Length+Environment.NewLine+
                "Completed connected-screen routes: "+exercisedScreens.Count+Environment.NewLine+
                "Real second-monitor placement: "+(exercisedScreens.Count>1?"exercised":"NOT EXERCISED")+Environment.NewLine+
                "Real mixed-DPI transition: "+(capabilities.Where(screen=>exercisedScreens.Contains(screen.DeviceName)).Select(screen=>screen.Scale).Distinct().Count()>1?"exercised":"NOT EXERCISED")+Environment.NewLine+
                "Synthetic fixtures cover negative origins, portrait and small work areas, mixed scale values, edge clamping, and monitoring-pin save/restore."+Environment.NewLine+
                "Actual flyout HWNDs are checked against the existing toolbar and a movable synthetic source; PNGs contain only isolated MayFinder visuals.");
        }
    }

    private static void GeometryFixtures(List<object> observations,Action<string,bool> check)
    {
        var monitors=new[]
        {
            (Name:"landscape",Work:new Rect(0,0,1920,1040),Scale:1d),
            (Name:"left-negative",Work:new Rect(-1920,0,1920,1040),Scale:1.25),
            (Name:"above-negative",Work:new Rect(0,-1440,2560,1400),Scale:1.5),
            (Name:"portrait-right",Work:new Rect(1920,-360,1080,1880),Scale:1.75),
            (Name:"small-negative",Work:new Rect(-1280,-720,1280,680),Scale:2d)
        };
        foreach(var monitor in monitors)
        {
            double scale=monitor.Scale;var work=InsetWork(monitor.Work,scale);bool popups=true,pins=true;
            foreach(bool right in new[]{false,true})foreach(bool bottom in new[]{false,true})
            {
                var source=new Rect(right?work.Right-38:work.Left+6,bottom?work.Bottom-38:work.Top+6,32,32);
                var popup=MayFinderPopupPlacement.Place(source,source,work,new Size(314,420),false);
                var owner=new Rect(right?work.Right-Math.Min(480,work.Width):work.Left,work.Top,Math.Min(480,work.Width),Math.Min(700,work.Height));
                var side=MayFinderPopupPlacement.Place(source,owner,work,new Size(314,420),true);
                var origin=MayFinderPopupPlacement.Origin(source,popup);
                bool above=bottom&&source.Top-8-popup.Height>=work.Top;
                bool aligned=Contains(work,popup)&&Contains(work,side)&&origin.X>=0&&origin.X<=1&&origin.Y>=0&&origin.Y<=1&&
                    (!above||Math.Abs(popup.Bottom-(source.Top-8))<.001)&&
                    (!right||Math.Abs(popup.Right-work.Right)<.001);
                popups&=aligned;

                var pin=MayFinderMonitoringPlacement.ClampAndSnap(monitor.Work,scale,new Size(90,36),
                    new Point(right?monitor.Work.Right+100:monitor.Work.Left-100,bottom?monitor.Work.Bottom+100:monitor.Work.Top-100),true,16);
                var saved=MayFinderMonitoringPlacement.Save(monitor.Name,monitor.Work,pin);
                var restored=MayFinderMonitoringPlacement.Restore(monitor.Work,scale,new Size(90,36),saved);
                bool retained=Contains(monitor.Work,pin)&&Near(pin,restored,.001)&&saved.Monitor==monitor.Name;
                pins&=retained;
                observations.Add(new{Kind="synthetic-coordinates",monitor.Name,monitor.Scale,WorkPixels=monitor.Work,SourceDips=source,
                    PopupDips=popup,SidePopupDips=side,PopupValid=aligned,PinPixels=pin,RestoredPinPixels=restored,PinValid=retained});
            }
            check("MayFinder synthetic "+monitor.Name+" source and owner popups remain bounded at scale "+scale,popups);
            check("MayFinder synthetic "+monitor.Name+" monitoring-pin edge clamp and save/restore retain the monitor",pins);
        }
    }

    private static void Assess(string name,FrameworkElement source,Window popup,List<object> observations,Action<string,bool> check)
    {
        var sourcePixels=MayFinderWindow.ScreenBounds(source);var actual=WindowPixels(popup);
        var screen=FormsScreen.FromPoint(new System.Drawing.Point((int)(sourcePixels.X+sourcePixels.Width/2),(int)(sourcePixels.Y+sourcePixels.Height/2)));
        var expected=Expected(sourcePixels,screen,popup);var work=Work(screen);
        bool valid=popup.IsVisible&&!sourcePixels.IsEmpty&&Near(actual,expected,3)&&Contains(work,actual,1);
        observations.Add(new{Kind="actual-hwnd",Name=name,screen.DeviceName,Scale=Native.Scale(screen),WorkPixels=work,SourcePixels=sourcePixels,
            PopupPixels=actual,ExpectedPixels=expected,Valid=valid});
        check("MayFinder "+name+" opens its actual bounded HWND at the invoking source",valid);
    }

    private static Rect Expected(Rect sourcePixels,FormsScreen screen,Window popup)
    {
        double scale=Native.Scale(screen);var source=Dips(sourcePixels,scale);
        var placed=MayFinderPopupPlacement.Place(source,source,InsetWork(Work(screen),scale),new Size(popup.ActualWidth,popup.ActualHeight),false);
        return new Rect(placed.X*scale,placed.Y*scale,placed.Width*scale,placed.Height*scale);
    }

    private static async Task MoveSource(Window source,FormsScreen screen,string corner)
    {
        var work=Work(screen);double inset=12*Native.Scale(screen);var handle=new WindowInteropHelper(source).Handle;
        // First enter the target display so WPF can observe its DPI before the final edge placement.
        Native.SetWindowPos(handle,IntPtr.Zero,(int)Math.Round(work.Left+inset),(int)Math.Round(work.Top+inset),0,0,0x15);
        await Settle(source);
        var bounds=WindowPixels(source);
        double x=corner.EndsWith("right",StringComparison.Ordinal)?work.Right-bounds.Width-inset:work.Left+inset;
        double y=corner.StartsWith("bottom",StringComparison.Ordinal)?work.Bottom-bounds.Height-inset:work.Top+inset;
        Native.SetWindowPos(handle,IntPtr.Zero,(int)Math.Round(x),(int)Math.Round(y),0,0,0x15);
        await Settle(source);
    }

    private static async Task Settle(Window window){await Task.Delay(220);window.UpdateLayout();}
    private static Button Named(Window window,string name)=>Diagnostics.Descendants(window).OfType<Button>().First(button=>button.IsVisible&&AutomationProperties.GetName(button)==Localization.Text(name));
    private static void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
    private static Rect WindowPixels(Window window)
    {
        if(!Native.GetWindowRect(new WindowInteropHelper(window).Handle,out var rect))return Rect.Empty;
        return new Rect(rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top);
    }
    private static Rect Bounds(FormsScreen screen)=>new(screen.Bounds.X,screen.Bounds.Y,screen.Bounds.Width,screen.Bounds.Height);
    private static Rect Work(FormsScreen screen)=>new(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
    private static Rect Dips(Rect rect,double scale)=>new(rect.X/scale,rect.Y/scale,rect.Width/scale,rect.Height/scale);
    private static Rect InsetWork(Rect pixels,double scale)=>new(pixels.X/scale+8,pixels.Y/scale+8,Math.Max(1,pixels.Width/scale-16),Math.Max(1,pixels.Height/scale-16));
    private static bool Contains(Rect outer,Rect inner,double tolerance=0)=>!inner.IsEmpty&&inner.Left>=outer.Left-tolerance&&inner.Top>=outer.Top-tolerance&&inner.Right<=outer.Right+tolerance&&inner.Bottom<=outer.Bottom+tolerance;
    private static bool Near(Rect left,Rect right,double tolerance)=>!left.IsEmpty&&!right.IsEmpty&&Math.Abs(left.X-right.X)<=tolerance&&Math.Abs(left.Y-right.Y)<=tolerance&&Math.Abs(left.Width-right.Width)<=tolerance&&Math.Abs(left.Height-right.Height)<=tolerance;
}
