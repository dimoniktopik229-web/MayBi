using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class MayFinderDiskDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Disk fixtures require isolated synthetic diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");
        var rail=finder.EdgeMonitoring??throw new InvalidOperationException("Edge monitoring was not initialized.");
        finder.Widgets.SetDiskFixture([new("C:",120L*1024*1024*1024,512L*1024*1024*1024),new("D:",600L*1024*1024*1024,1024L*1024*1024*1024)],
            [new("C:",32,18*1024*1024,3*1024*1024),new("D:",7,2*1024*1024,512*1024),new("E:",null,null,null)]);
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=style;app.Settings.ReduceMotion=true;app.ChangeSettings();
            rail.DiagnosticShow(new Rect(80,80,1000,760),1,"TopLeft",["C:","D:","E:"],MayFinderEdgeDemand.Disk);
            await Task.Delay(80);rail.UpdateLayout();
            var buttons=Diagnostics.Descendants(rail).OfType<Button>().Where(b=>AutomationProperties.GetAutomationId(b).StartsWith("EdgePin:",StringComparison.Ordinal)).ToArray();
            check(style+" disk capacities appear together in one horizontal row",buttons.Length==3&&buttons.All(button=>button.Margin.Top==0)&&rail.ActualWidth==122&&rail.ActualHeight==36);
            check(style+" disk gaps preserve click through hit testing",rail.Contour.FillContains(new Point(18,18))&&!rail.Contour.FillContains(new Point(39,18))&&rail.Contour.FillContains(new Point(61,18)));
            check(style+" disk capacities share exactly one disk stream and no GPU or network demand",finder.Widgets.EdgeDemand==MayFinderEdgeDemand.Disk);
            var missing=buttons.Single(button=>AutomationProperties.GetAutomationId(button)=="EdgePin:disk:E:");
            check(style+" unavailable disk capacity is named as no data",AutomationProperties.GetName(missing).Contains(Localization.Text("No data"),StringComparison.Ordinal));
            StartVisualDiagnostics.Save(rail,Path.Combine(directory,"disk-pins-"+style.ToLowerInvariant()+".png"));
            var d=buttons.Single(button=>AutomationProperties.GetAutomationId(button)=="EdgePin:disk:D:");
            finder.ShowPanel(MayFinderDrivePins.Panel("D:"),d);await Task.Delay(80);finder.FlyoutWindow.UpdateLayout();
            string captions=string.Join(" | ",Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Select(text=>text.Text));
            check(style+" D capacity detail uses D totals instead of C",captions.Contains("D:",StringComparison.Ordinal)&&captions.Contains("600",StringComparison.Ordinal)&&!captions.Contains("512",StringComparison.Ordinal));
            check(style+" D capacity ring uses the selected drive",Diagnostics.Descendants(finder.FlyoutWindow).OfType<MayFinderWidgets.UsageRing>().SingleOrDefault()?.Percent is >41 and <42);
            StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,"disk-d-capacity-"+style.ToLowerInvariant()+".png"));finder.HidePanel();
            finder.ShowPanel("widget-disk-activity",d);await Task.Delay(80);finder.FlyoutWindow.UpdateLayout();
            var text=Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Select(block=>block.Text).ToArray();
            check(style+" disk activity separately shows active percentage read and write rates",text.Contains("32%")&&text.Contains("7%")&&text.Any(value=>value.Contains("18",StringComparison.Ordinal)&&value.Contains("/с",StringComparison.Ordinal)));
            var rings=Diagnostics.Descendants(finder.FlyoutWindow).OfType<MayFinderWidgets.UsageRing>().ToArray();
            check(style+" activity rings keep missing data distinct from zero",rings.Select(r=>r.Percent).SequenceEqual(new double?[]{32,7,null}));
            StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,"disk-activity-"+style.ToLowerInvariant()+".png"));finder.HidePanel();
        }
        rail.Hide();finder.Widgets.RegisterEdgeDemand(MayFinderEdgeDemand.None);
    }
}
