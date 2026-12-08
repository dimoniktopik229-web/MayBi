using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GlyphPath = System.Windows.Shapes.Path;

namespace MayBi;

internal static class DockPanelOptionsDiagnostics
{
    internal static async Task Run(App app,MayDockCoordinator manager,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!manager.Fixture)throw new InvalidOperationException();
        var s=app.Settings;var original=DockSavedLayoutPolicy.Capture(s);
        try
        {
            s.MayDockSegmented=true;s.MayDockSeparatorSize=20;s.MayDockZonePercent=70;
            s.MayDockRunningSizePercent=85;s.MayDockPinnedSizePercent=75;s.MayDockUtilitySizePercent=80;
            s.MayDockIndicatorStyle="Square";s.MayDockIndicatorThickness=4;s.MayDockIndicatorOpacity=65;
            s.MayDockEdge="Bottom";s.MayDockSeparateRunning=true;
            app.ChangeSettings();await Task.Delay(130);
            var joinedDock=manager.Dock!;
            check("Automatic pinned and running divider leaves one continuous Dock surface",
                joinedDock.TileCount>1&&joinedDock.DiagnosticPanelOptions().Segments==1);
            joinedDock.DiagnosticLook(true);StartVisualDiagnostics.Save(joinedDock,Path.Combine(directory,"maydock-continuous-running.png"));joinedDock.DiagnosticLook(false);
            s.MayDockDividers["utility:settings"]=MayDockDividerKind.LargeSpace;
            foreach(string edge in DockPlacement.Edges)
            {
                s.MayDockEdge=edge;s.MayDockOffsetX=edge is "Top" or "Bottom"?120:18;s.MayDockOffsetY=edge is "Left" or "Right"?100:12;
                app.ChangeSettings();await Task.Delay(130);var dock=manager.Dock!;var state=dock.DiagnosticPanelOptions();
                check("Dock options orient and segment the "+edge+" edge without escaping the work area",state.Horizontal==DockPlacement.Horizontal(edge)&&state.Segments>=2&&dock.WorkPixels.Contains(dock.DesiredPixels));
                check("Dock running section size and indicator opacity apply on "+edge,state.IconWidth<=s.MayDockIconSize*.86&&Math.Abs(state.IndicatorOpacity-.65)<.001&&state.IndicatorWidth==state.IndicatorHeight);
                dock.DiagnosticLook(true);StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-segmented-"+edge.ToLowerInvariant()+".png"));dock.DiagnosticLook(false);
            }
            s.MayDockEdge="Right";s.MayDockZonePercent=20;
            s.MayDockPins.AddRange(Enumerable.Range(1,24).Select(index=>new Shortcut{Name=$"Overflow app {index}",Target=$@"C:\Fixture\Overflow{index}.exe"}));
            app.ChangeSettings();await Task.Delay(120);
            var narrowDock=manager.Dock!;
            var scroll=Diagnostics.Descendants(narrowDock).OfType<ScrollViewer>().Single();
            scroll.ScrollToEnd();await Task.Delay(80);
            check("The app viewport overflows and scrolls inside a narrow dock zone",scroll.ScrollableHeight>0||scroll.ScrollableWidth>0);
            s.MayDockIndicatorStyle="None";app.ChangeSettings();await Task.Delay(80);
            check("Hidden running indicator style removes the indicator without hiding running tiles",manager.Dock!.DiagnosticPanelOptions().IndicatorOpacity==0&&manager.Dock.TileCount>0);
            s.MayDockIndicatorStyle="Count";app.ChangeSettings();await Task.Delay(80);
            var counter=manager.Dock!.DiagnosticRichIndicator();
            check("Count running indicator shows the exact group size at the edge without a duplicate badge",counter.Windows>0&&counter.Count==counter.Windows.ToString()&&!counter.TopBadge&&!counter.Halo);
            s.MayDockIndicatorStyle="Halo";app.ChangeSettings();await Task.Delay(80);
            check("Halo running indicator surrounds the running tile and leaves no duplicate line",manager.Dock!.DiagnosticRichIndicator().Halo&&manager.Dock.DiagnosticPanelOptions().IndicatorOpacity==0);
            s.MayDockSegmented=false;app.ChangeSettings();await Task.Delay(80);
            var disabled=manager.Dock!.DiagnosticPanelOptions();check("Disabling segments releases the segmented geometry",disabled.Segments==0);
        }
        finally{MayDockDisplayProfilePolicy.Copy(original,s);app.ChangeSettings();}
    }
}
