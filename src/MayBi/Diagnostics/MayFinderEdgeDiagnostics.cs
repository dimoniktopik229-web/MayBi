using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class MayFinderEdgeDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Edge fixtures require isolated synthetic diagnostics.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder was not initialized.");
        var rail=finder.EdgeMonitoring??throw new InvalidOperationException("Edge monitoring was not initialized.");
        var before=MayFinderEdgePolicy.Configured(app.Settings);
        check("Edge monitoring starts with every independent pin disabled",before==MayFinderEdgeDemand.None&&!rail.IsVisible);
        foreach(string style in new[]{"Glass","Dark","Light"})
        {
            app.Settings.MayFinderStyle=style;app.Settings.ReduceMotion=true;app.ChangeSettings();
            rail.DiagnosticShow(new Rect(80,80,1000,760),1,"TopLeft");await Task.Delay(100);rail.UpdateLayout();
            var buttons=Diagnostics.Descendants(rail).OfType<Button>().Where(b=>AutomationProperties.GetAutomationId(b).StartsWith("EdgePin:",StringComparison.Ordinal)).ToArray();
            check(style+" edge fixture shows five independently named real buttons",buttons.Length==5&&buttons.All(b=>!string.IsNullOrWhiteSpace(AutomationProperties.GetName(b))));
            var net=buttons.Single(b=>AutomationProperties.GetAutomationId(b)=="EdgePin:network");
            var networkTexts=Diagnostics.Descendants(net).OfType<TextBlock>().Select(t=>t.Text).ToArray();
            check(style+" edge network pin uses two numeric rates with units and no icon or fill",net.ActualWidth>=64&&
                networkTexts.Contains("↑ 1 "+Localization.Text("MB/s"),StringComparer.Ordinal)&&
                networkTexts.Contains("↓ 344 "+Localization.Text("KB/s"),StringComparer.Ordinal)&&
                networkTexts.Count(t=>t.StartsWith("↑",StringComparison.Ordinal)||t.StartsWith("↓",StringComparison.Ordinal))==2&&
                !Diagnostics.Descendants(net).OfType<System.Windows.Shapes.Path>().Any()&&
                !Diagnostics.Descendants(net).OfType<Border>().Any(b=>AutomationProperties.GetAutomationId(b).StartsWith("MonitoringFill:",StringComparison.Ordinal)));
            check(style+" edge shape passes gaps and rounded corners through to desktop",!rail.Contour.FillContains(new Point(1,1))&&!rail.Contour.FillContains(new Point(18,39))&&rail.Contour.FillContains(new Point(18,18)));
            check(style+" edge fixture shares the existing widget demand",finder.Widgets.EdgeDemand==(MayFinderEdgeDemand)31);
            StartVisualDiagnostics.Save(rail,Path.Combine(directory,"edge-monitoring-"+style.ToLowerInvariant()+".png"));
            if(style=="Glass")
            {
                foreach(string id in new[]{"cpu","ram","gpu","network","disk"})
                {
                    var button=buttons.Single(b=>AutomationProperties.GetAutomationId(b)=="EdgePin:"+id);
                    finder.ShowPanel("widget-"+id,button);await Task.Delay(80);finder.FlyoutWindow.UpdateLayout();
                    check("Edge "+id+" details reuse the existing bounded native flyout beside their pin",finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.ActualWidth<=450&&MayFinderWindow.ScreenBounds(finder.FlyoutWindow).IntersectsWith(MayFinderWindow.ScreenBounds(rail))==false);
                    StartVisualDiagnostics.Save(finder.FlyoutWindow,Path.Combine(directory,"edge-detail-"+id+".png"));finder.HidePanel();
                }
            }
        }
        check("Synthetic edge previews never turn on the person's stored pins",MayFinderEdgePolicy.Configured(app.Settings)==before);
        rail.Hide();finder.Widgets.RegisterEdgeDemand(MayFinderEdgeDemand.None);
    }
}
