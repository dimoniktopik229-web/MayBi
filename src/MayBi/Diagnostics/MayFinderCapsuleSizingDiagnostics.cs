using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
internal static class MayFinderCapsuleSizingDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Capsule size fixtures require an isolated profile.");
        var finder=app.MayFinder??throw new InvalidOperationException("MayFinder is unavailable.");
        app.Settings.ReduceMotion=true;app.Settings.MayFinderLeftSlot="Network";app.Settings.MayFinderTrafficEnabled=true;
        foreach(var size in new[]{(Name:"default",LeftWidth:0d,LeftHeight:0d,RightWidth:0d,RightHeight:0d),(Name:"compact",LeftWidth:108d,LeftHeight:32d,RightWidth:140d,RightHeight:32d),(Name:"large",LeftWidth:360d,LeftHeight:72d,RightWidth:400d,RightHeight:72d)})
        {
            app.Settings.MayFinderLeftCapsuleWidth=size.LeftWidth;app.Settings.MayFinderLeftCapsuleHeight=size.LeftHeight;app.Settings.MayFinderRightCapsuleWidth=size.RightWidth;app.Settings.MayFinderRightCapsuleHeight=size.RightHeight;app.ChangeSettings();
            await Task.Delay(140);finder.TrafficWindow.UpdateLayout();finder.ToolsWindow.UpdateLayout();
            finder.DiagnosticPositionCapsules();
            int placementCount=finder.DiagnosticPlacementComputations;
            var leftPosition=new Point(finder.TrafficWindow.Left,finder.TrafficWindow.Top);
            var rightPosition=new Point(finder.ToolsWindow.Left,finder.ToolsWindow.Top);
            for(int repeat=0;repeat<60;repeat++)finder.DiagnosticPositionCapsules();
            check("Unchanged capsule geometry reuses placement and does not move either window: "+size.Name,
                finder.DiagnosticPlacementComputations==placementCount&&leftPosition==new Point(finder.TrafficWindow.Left,finder.TrafficWindow.Top)&&rightPosition==new Point(finder.ToolsWindow.Left,finder.ToolsWindow.Top));
            foreach(var window in new[]{finder.TrafficWindow,finder.ToolsWindow})
            {
                var surface=(FrameworkElement)window.Content;
                check("Capsule size produces a readable non-empty surface: "+size.Name+" / "+window.Title,surface.ActualWidth>=108&&surface.ActualHeight>=31.5);
                StartVisualDiagnostics.Save(surface,Path.Combine(directory,"capsule-size-"+size.Name+"-"+(window==finder.TrafficWindow?"left":"right")+".png"));
            }
            if(size.Name!="default")
            {
                check("Left capsule applies requested dimensions: "+size.Name,Math.Abs(finder.TrafficWindow.ActualWidth-size.LeftWidth)<2&&Math.Abs(finder.TrafficWindow.ActualHeight-size.LeftHeight)<2);
                check("Right capsule applies requested dimensions: "+size.Name,Math.Abs(finder.ToolsWindow.ActualWidth-size.RightWidth)<2&&Math.Abs(finder.ToolsWindow.ActualHeight-size.RightHeight)<2);
            }
            foreach(var button in Diagnostics.Descendants(finder.ToolsWindow).OfType<Button>())
            {
                var bounds=button.TransformToAncestor((System.Windows.Media.Visual)finder.ToolsWindow.Content).TransformBounds(new Rect(button.RenderSize));
                check("Scaled capsule action keeps a usable target: "+size.Name+" / "+UI.Identity(button),bounds.Width>=24&&bounds.Height>=24);
            }
            var trend=Diagnostics.Descendants(finder.TrafficWindow).OfType<MayFinderWidgets.NetworkChart>().Single();
            var rates=Diagnostics.Descendants(finder.TrafficWindow).OfType<TextBlock>().Single(t=>new System.Windows.Documents.TextRange(t.ContentStart,t.ContentEnd).Text.Contains('↓'));
            check("Network trend sits beside the rates or yields space in compact capsules: "+size.Name,
                trend.IsVisible?trend.ActualWidth>=18&&rates.TranslatePoint(new Point(rates.ActualWidth,0),finder.TrafficWindow).X<=trend.TranslatePoint(new Point(),finder.TrafficWindow).X:size.Name!="large");
            MayFinderCapsuleDiagnostics.Run(finder,check);
        }
    }
}
