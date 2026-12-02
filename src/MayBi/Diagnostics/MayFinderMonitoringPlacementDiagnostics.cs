using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class MayFinderMonitoringPlacementDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Placement fixtures require isolated synthetic diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");var rail=finder.EdgeMonitoring??throw new InvalidOperationException("Monitoring was not initialized.");
        app.Settings.ReduceMotion=true;app.Settings.MayFinderMonitoringMoveEnabled=true;app.Settings.MayFinderMonitoringSnapToGrid=true;app.Settings.MayFinderMonitoringGridSize=16;
        finder.Widgets.SetDiskFixture([new("C:",120L*1024*1024*1024,512L*1024*1024*1024),new("D:",600L*1024*1024*1024,1024L*1024*1024*1024)],
            [new("C:",32,18*1024*1024,3*1024*1024),new("D:",7,2*1024*1024,512*1024)]);
        app.ChangeSettings();
        var screen=System.Windows.Forms.Screen.PrimaryScreen??System.Windows.Forms.Screen.AllScreens[0];double scale=Native.Scale(screen);
        var work=new Rect(screen.WorkingArea.X,screen.WorkingArea.Y,screen.WorkingArea.Width,screen.WorkingArea.Height);
        rail.DiagnosticShow(work,scale,"TopLeft",["C:","D:"],(MayFinderEdgeDemand)63,true);await Task.Delay(80);rail.UpdateLayout();
        var capacityButtons=Diagnostics.Descendants(rail).OfType<Button>().Where(button=>AutomationProperties.GetAutomationId(button) is "EdgePin:disk" or "EdgePin:disk:D:").ToArray();
        check("Monitoring placement keeps both drive labels inside the capacity pin's rounded contour",
            capacityButtons.Length==2&&capacityButtons.All(button=>
            {
                var label=Diagnostics.Descendants(button).OfType<TextBlock>().Single(text=>text.Text is "C" or "D");
                var shape=new RectangleGeometry(new Rect(0,0,button.ActualWidth,button.ActualHeight),12,12);
                return shape.FillContains(label.TranslatePoint(new Point(label.ActualWidth,label.ActualHeight),button));
            }));
        check("Monitoring placement subthreshold pointer gesture keeps normal click behavior and leaves positions untouched",!rail.DiagnosticDrag("cpu",new Vector(1,1))&&!app.Settings.MayFinderMonitoringPositions.ContainsKey("cpu"));
        check("Monitoring placement routed mouse drag creates a tiny preview and persists CPU with snap enabled",rail.DiagnosticDrag("cpu",new Vector(187*scale,113*scale)));
        await Task.Delay(80);
        var cpu=app.Settings.MayFinderMonitoringPositions["cpu"];var cpuWindow=rail.FloatingWindows.Single();var cpuBounds=MayFinderWindow.ScreenBounds(cpuWindow);
        check("Monitoring placement moved CPU gets a bounded shaped window on its saved monitor",cpu.Monitor==screen.DeviceName&&work.Contains(cpuBounds)&&cpuWindow.ActualWidth<=37&&cpuWindow.ActualHeight<=37&&MayFinderGlass.Inspect(cpuWindow).Valid);
        check("Monitoring placement snap lands on monitor-relative grid",Math.Abs((cpuBounds.X-work.X)/(16*scale)-Math.Round((cpuBounds.X-work.X)/(16*scale)))<.05&&Math.Abs((cpuBounds.Y-work.Y)/(16*scale)-Math.Round((cpuBounds.Y-work.Y)/(16*scale)))<.05);
        app.Settings.MayFinderMonitoringSnapToGrid=false;app.ChangeSettings();await Task.Delay(40);
        check("Monitoring placement routed drag also persists the wider network pin with snapping disabled",rail.DiagnosticDrag("network",new Vector(313*scale,129*scale)));
        await Task.Delay(80);
        check("Monitoring placement moved network retains the existing two numeric rate lines",rail.FloatingWindows.SelectMany(window=>Diagnostics.Descendants(window).OfType<TextBlock>()).Count(text=>text.Text.StartsWith("↑",StringComparison.Ordinal)||text.Text.StartsWith("↓",StringComparison.Ordinal))==2);
        var stablePins=rail.FloatingWindows.ToArray();
        var stableBounds=stablePins.Select(MayFinderWindow.ScreenBounds).ToArray();
        int stableShapes=stablePins.Sum(MayFinderGlass.ShapeUpdateCount);
        for(int i=0;i<20;i++)
        {
            app.PublishUpdate(RuntimeChange.Clock);
            foreach(var window in stablePins)MayFinderGlass.Shape(window);
        }
        check("Settled floating monitoring pins retain native shapes across repeated refreshes",
            stablePins.SequenceEqual(rail.FloatingWindows)&&stableBounds.SequenceEqual(stablePins.Select(MayFinderWindow.ScreenBounds))&&stableShapes==stablePins.Sum(MayFinderGlass.ShapeUpdateCount));
        var activity=Diagnostics.Descendants(rail).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)=="EdgePin:disk-activity");
        check("Monitoring placement exposes real disk activity as a distinct pin with active time and I O tooltip",AutomationProperties.GetName(activity).Contains("32%",StringComparison.Ordinal));
        activity.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(60);
        check("Monitoring placement normal pin click still opens the native detail popup",finder.FlyoutWindow.IsVisible&&Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Any(text=>text.Text=="32%"));finder.HidePanel();
        rail.DiagnosticSetTucked("gpu",true);
        check("Monitoring placement auto-hidden GPU stops its shared sampling demand",(finder.Widgets.EdgeDemand&MayFinderEdgeDemand.Gpu)==0&&(finder.Widgets.EdgeDemand&MayFinderEdgeDemand.Network)!=0);
        rail.DiagnosticSetTucked("disk-activity",true);
        check("Monitoring placement auto-hidden disk activity releases its distinct PDH demand while capacity remains available",(finder.Widgets.EdgeDemand&MayFinderEdgeDemand.DiskActivity)==0&&(finder.Widgets.EdgeDemand&MayFinderEdgeDemand.Disk)!=0);
        rail.DiagnosticSetTucked("gpu",false);rail.DiagnosticSetTucked("disk-activity",false);
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=style;app.ChangeSettings();await Task.Delay(60);
            StartVisualDiagnostics.Save(rail,Path.Combine(directory,"monitoring-placement-rail-"+style.ToLowerInvariant()+".png"));
            int index=0;foreach(var window in rail.FloatingWindows)StartVisualDiagnostics.Save(window,Path.Combine(directory,"monitoring-placement-free-"+style.ToLowerInvariant()+"-"+index+++".png"));
        }
        app.Settings.MayFinderMonitoringPositions.Clear();app.ChangeSettings();await Task.Delay(60);
        check("Monitoring placement explicit reset returns floating pins to the shaped default rail",rail.FloatingWindows.Count==0&&Diagnostics.Descendants(rail).OfType<Button>().Count(button=>AutomationProperties.GetAutomationId(button).StartsWith("EdgePin:",StringComparison.Ordinal))==7);
        rail.Hide();finder.Widgets.RegisterEdgeDemand(MayFinderEdgeDemand.None);
    }
}
