using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Path=System.Windows.Shapes.Path;

namespace MayBi;

internal static class DiskActivityRepairDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Disk activity repair fixtures require isolated diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");var pins=finder.EdgeMonitoring??throw new InvalidOperationException("Monitoring was not initialized.");
        bool startEnabled=app.Settings.MayFinderDiskActivityEnabled,edgeEnabled=app.Settings.MayFinderEdgeDiskActivityEnabled;
        var measurements=new System.Collections.Generic.List<object>();
        var cases=new[]{("zero",new DiskActivitySample("C:",0,0,0)),("idle",new DiskActivitySample("C:",.075,0,64000)),("busy",new DiskActivitySample("C:",67,18*1024*1024,3*1024*1024)),("full",new DiskActivitySample("C:",100,32*1024*1024,16*1024*1024)),("unavailable",new DiskActivitySample("C:",null,null,null))};
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=style;app.Settings.ReduceMotion=true;app.Settings.MayFinderMonitoringMoveEnabled=false;app.ChangeSettings();
            pins.DiagnosticShow(new Rect(80,80,1000,760),1,"TopLeft",[],MayFinderEdgeDemand.DiskActivity);
            foreach(var scenario in cases)
            {
                finder.Widgets.SetDiskFixture([new("C:",120L*1024*1024*1024,512L*1024*1024*1024)],[scenario.Item2]);await Task.Delay(40);pins.UpdateLayout();
                var button=Diagnostics.Descendants(pins).OfType<Button>().Single(item=>AutomationProperties.GetAutomationId(item)=="EdgePin:disk-activity");
                string expected=DiskActivityText.Percent(scenario.Item2.ActivePercent);
                var icon=Diagnostics.Descendants(button).OfType<Path>().Single();
                var fill=Diagnostics.Descendants(button).OfType<Border>().Single(item=>AutomationProperties.GetAutomationId(item)=="MonitoringFill:disk-activity");
                var iconBounds=icon.TransformToAncestor(button).TransformBounds(new Rect(0,0,icon.ActualWidth,icon.ActualHeight));
                // Uniform stretching preserves the non-square waveform inside its 19 DIP slot.
                double expectedFill=36*(scenario.Item2.ActivePercent??0)/100;
                measurements.Add(new{style,scenario=scenario.Item1,buttonWidth=button.ActualWidth,buttonHeight=button.ActualHeight,iconSlotWidth=icon.Width,iconSlotHeight=icon.Height,renderedIconWidth=icon.ActualWidth,renderedIconHeight=icon.ActualHeight,iconCenterX=iconBounds.X+iconBounds.Width/2,iconCenterY=iconBounds.Y+iconBounds.Height/2,actualFill=fill.Height,expectedFill,labelCount=Diagnostics.Descendants(button).OfType<TextBlock>().Count()});
                check("Disk activity "+style+" "+scenario.Item1+" pin uses the same centered icon and proportional fill as other sensors [button="+button.ActualWidth+"x"+button.ActualHeight+", icon="+icon.ActualWidth+"x"+icon.ActualHeight+", bounds="+iconBounds+", fill="+fill.Height+"/"+expectedFill+", labels="+Diagnostics.Descendants(button).OfType<TextBlock>().Count()+"]",button.ActualWidth==36&&button.ActualHeight==36&&icon.Width==19&&icon.Height==19&&icon.ActualWidth==19&&icon.ActualHeight>0&&icon.ActualHeight<=19&&Math.Abs(iconBounds.X+iconBounds.Width/2-18)<1&&Math.Abs(iconBounds.Y+iconBounds.Height/2-18)<1&&Math.Abs(fill.Height-expectedFill)<.001&&!Diagnostics.Descendants(button).OfType<TextBlock>().Any());
                check("Disk activity "+style+" "+scenario.Item1+" tooltip retains actual percentage and availability",AutomationProperties.GetName(button).Contains(scenario.Item2.ActivePercent.HasValue?expected:Localization.Text("No data"),StringComparison.Ordinal));
                StartVisualDiagnostics.Save(pins,System.IO.Path.Combine(directory,"disk-activity-pin-"+style.ToLowerInvariant()+"-"+scenario.Item1+".png"),backdrop:UI.Brush("#27343D"));
                finder.ShowPanel("widget-disk-activity",button);await Task.Delay(40);finder.FlyoutWindow.UpdateLayout();
                var texts=Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Select(item=>item.Text).ToArray();
                check("Disk activity "+style+" "+scenario.Item1+" detail shows matching active time and honest availability",scenario.Item2.ActivePercent.HasValue?texts.Contains(expected):texts.Count(item=>item==Localization.Text("No data"))>=3);
                StartVisualDiagnostics.Save(finder.FlyoutWindow,System.IO.Path.Combine(directory,"disk-activity-detail-"+style.ToLowerInvariant()+"-"+scenario.Item1+".png"));finder.HidePanel();
            }
        }
        check("Disk activity diagnostic leaves independent Start and edge switches unchanged",app.Settings.MayFinderDiskActivityEnabled==startEnabled&&app.Settings.MayFinderEdgeDiskActivityEnabled==edgeEnabled);
        File.WriteAllText(System.IO.Path.Combine(directory,"disk-activity-pin-measurements.json"),System.Text.Json.JsonSerializer.Serialize(measurements,new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        pins.Hide();finder.Widgets.RegisterEdgeDemand(MayFinderEdgeDemand.None);
    }
}
