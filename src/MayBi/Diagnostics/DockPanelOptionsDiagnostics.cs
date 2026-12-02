using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal static class DockPanelOptionsDiagnostics
{
    internal static async Task Run(App app,MayDockCoordinator manager,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!manager.Fixture)throw new InvalidOperationException();
        var s=app.Settings;var original=DockSavedLayoutPolicy.Capture(s);
        try
        {
            s.MayDockSegmented=true;s.MayDockRecentFilesEnabled=true;s.MayDockRecentAddonEdge="Dock";s.MayDockRecentDockSide="End";s.MayDockSeparatorSize=20;s.MayDockZonePercent=70;
            s.MayDockRunningSizePercent=85;s.MayDockPinnedSizePercent=75;s.MayDockUtilitySizePercent=80;
            s.MayDockDividers["utility:settings"]=MayDockDividerKind.LargeSpace;
            s.MayDockIndicatorStyle="Square";s.MayDockIndicatorThickness=4;s.MayDockIndicatorOpacity=65;
            foreach(string edge in DockPlacement.Edges)
            {
                s.MayDockEdge=edge;s.MayDockOffsetX=edge is "Top" or "Bottom"?120:18;s.MayDockOffsetY=edge is "Left" or "Right"?100:12;
                app.ChangeSettings();await Task.Delay(130);var dock=manager.Dock!;var state=dock.DiagnosticPanelOptions();
                check("Dock options orient and segment the "+edge+" edge without escaping the work area",state.Horizontal==DockPlacement.Horizontal(edge)&&state.Segments>=2&&state.Recent==1&&dock.WorkPixels.Contains(dock.DesiredPixels));
                check("Dock running section size and indicator opacity apply on "+edge,state.IconWidth<=s.MayDockIconSize*.86&&Math.Abs(state.IndicatorOpacity-.65)<.001&&state.IndicatorWidth==state.IndicatorHeight);
                var arrows=Diagnostics.Descendants(dock).OfType<Button>().Where(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files")).ToArray();
                var arrow=arrows.SingleOrDefault();
                check("Integrated Recent sits outside the scrollable app row and inside the Dock shape on "+edge,arrow!=null&&!HasAncestor<ScrollViewer>(arrow)&&MayFinderGlass.Contains(dock,arrow.TranslatePoint(new(arrow.ActualWidth/2,arrow.ActualHeight/2),dock)));
                check("Integrated Recent joins the rail continuously on "+edge,dock.DiagnosticRecentContinuity());
                dock.DiagnosticLook(true);StartVisualDiagnostics.Save(dock,Path.Combine(directory,"maydock-segmented-"+edge.ToLowerInvariant()+".png"));dock.DiagnosticLook(false);
            }
            s.MayDockEdge="Right";s.MayDockRecentDockSide="Start";s.MayDockZonePercent=20;
            s.MayDockPins.AddRange(Enumerable.Range(1,24).Select(index=>new Shortcut{Name=$"Overflow app {index}",Target=$@"C:\Fixture\Overflow{index}.exe"}));
            app.ChangeSettings();await Task.Delay(120);
            var narrowDock=manager.Dock!;
            var scroll=Diagnostics.Descendants(narrowDock).OfType<ScrollViewer>().Single();
            var startArrow=Diagnostics.Descendants(narrowDock).OfType<Button>().Single(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Recent files"));
            var startOrigin=startArrow.TranslatePoint(new(0,0),narrowDock);
            scroll.ScrollToEnd();await Task.Delay(80);var scrolledOrigin=startArrow.TranslatePoint(new(0,0),narrowDock);
            check("Leading Recent stays integrated and stationary while the app viewport overflows and scrolls",narrowDock.DiagnosticRecentContinuity()&&startOrigin==scrolledOrigin&&(scroll.ScrollableHeight>0||scroll.ScrollableWidth>0));
            startArrow.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var recentMenu=startArrow.ContextMenu;
            check("Recent button activation opens the menu toward the workspace",startArrow.Focusable&&recentMenu?.IsOpen==true&&recentMenu.Placement==RecentFilesEdgeAddon.Placement(s.MayDockEdge));
            if(recentMenu!=null)recentMenu.IsOpen=false;
            narrowDock.DiagnosticLook(true);StartVisualDiagnostics.Save(narrowDock,Path.Combine(directory,"maydock-segmented-leading-overflow.png"));narrowDock.DiagnosticLook(false);
            s.MayDockIndicatorStyle="None";app.ChangeSettings();await Task.Delay(80);
            check("Hidden running indicator style removes the indicator without hiding running tiles",manager.Dock!.DiagnosticPanelOptions().IndicatorOpacity==0&&manager.Dock.TileCount>0);
            s.MayDockIndicatorStyle="Count";app.ChangeSettings();await Task.Delay(80);
            var counter=manager.Dock!.DiagnosticRichIndicator();
            check("Count running indicator shows the exact group size at the edge without a duplicate badge",counter.Windows>0&&counter.Count==counter.Windows.ToString()&&!counter.TopBadge&&!counter.Halo);
            s.MayDockIndicatorStyle="Halo";app.ChangeSettings();await Task.Delay(80);
            check("Halo running indicator surrounds the running tile and leaves no duplicate line",manager.Dock!.DiagnosticRichIndicator().Halo&&manager.Dock.DiagnosticPanelOptions().IndicatorOpacity==0);
            string dockEdge=s.MayDockEdge;string addonEdge=dockEdge=="Top"?"Left":"Top";s.MayDockRecentAddonEdge=addonEdge;app.ChangeSettings();await Task.Delay(100);var addon=manager.Sessions[0].RecentAddon;
            check("Recent files arrow can live at a different display edge with the original dock orientation retained",addon!=null&&manager.Dock!.DiagnosticPanelOptions().Recent==0&&RecentFilesEdgeAddon.Placement(addonEdge)==(addonEdge=="Top"?System.Windows.Controls.Primitives.PlacementMode.Bottom:System.Windows.Controls.Primitives.PlacementMode.Right)&&s.MayDockEdge==dockEdge);
            if(addon!=null&&addon.IsVisible)StartVisualDiagnostics.Save(addon,Path.Combine(directory,"maydock-independent-recent-arrow.png"));
            s.MayDockRecentFilesEnabled=false;s.MayDockSegmented=false;app.ChangeSettings();await Task.Delay(80);
            var disabled=manager.Dock!.DiagnosticPanelOptions();check("Disabling dock addons releases the arrow and segmented geometry",disabled.Recent==0&&disabled.Segments==0&&manager.Sessions[0].RecentAddon==null);
        }
        finally{MayDockDisplayProfilePolicy.Copy(original,s);app.ChangeSettings();}
    }
    private static bool HasAncestor<T>(DependencyObject element) where T:DependencyObject
    {
        for(var parent=System.Windows.Media.VisualTreeHelper.GetParent(element);parent!=null;parent=System.Windows.Media.VisualTreeHelper.GetParent(parent))
            if(parent is T)return true;
        return false;
    }
}
