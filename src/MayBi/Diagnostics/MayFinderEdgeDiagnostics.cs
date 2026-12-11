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
                var cpuAppearance=MonitoringWidgetAppearance.Edit(app.Settings,"cpu");
                string oldStyle=cpuAppearance.Style;
                cpuAppearance.Style="GlassFill";
                var menu=rail.DiagnosticOpenPinMenu("cpu");
                try
                {
                    await Task.Delay(140);
                    menu.UpdateLayout();
                    var entries=menu.Items.OfType<MenuItem>().ToArray();
                    check("Monitoring widget context menu gives each action an accessible caption and a glyph",
                        menu.IsOpen&&entries.Length>5&&entries.All(item=>item.Icon is FrameworkElement&&AutomationProperties.GetName(item).Length>0));
                    StartVisualDiagnostics.Save(menu,Path.Combine(directory,"widget-context-menu.png"));
                    var styleMenu=entries.Single(item=>UI.Identity(item)=="Monitoring tile style");
                    var selectedStyle=styleMenu.Items.OfType<MenuItem>().Single(item=>item.IsChecked);
                    styleMenu.IsSubmenuOpen=true;
                    await Task.Delay(120);
                    selectedStyle.ApplyTemplate();selectedStyle.UpdateLayout();
                    check("The active widget style keeps its illustration and trailing checkmark",
                        selectedStyle.Header is Grid&&selectedStyle.Template.FindName("Icon",selectedStyle) is FrameworkElement {Visibility:Visibility.Visible}&&
                        selectedStyle.Template.FindName("TrailingCheckMark",selectedStyle) is FrameworkElement {Visibility:Visibility.Visible});
                    styleMenu.IsSubmenuOpen=false;
                    var tints=entries.Single(item=>UI.Identity(item)=="Widget tint");
                    tints.IsSubmenuOpen=true;
                    await Task.Delay(120);
                    tints.UpdateLayout();
                    check("Monitoring tint choices provide distinct real color swatches",
                        tints.Items.OfType<MenuItem>().Select(item=>((Grid)item.Header).Children.OfType<Border>().Single().Background)
                            .OfType<SolidColorBrush>().Select(brush=>brush.Color).Distinct().Count()>=5);
                    if(tints.Template.FindName("PART_Popup",tints) is System.Windows.Controls.Primitives.Popup {Child:FrameworkElement panel})
                        StartVisualDiagnostics.Save(panel,Path.Combine(directory,"widget-context-tints.png"));
                    CheckMenuForeground(app,menu,tints,"Monitoring widget",check);
                }
                finally
                {
                    menu.IsOpen=false;
                    cpuAppearance.Style=oldStyle;
                }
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
        var custom=new CustomWidgetDefinition{Name="Проверка виджета",Blocks=["cpu","ram"],Enabled=true};
        var widget=new CustomWidgetWindow(app,custom);
        try
        {
            widget.Configure(custom);widget.Show();
            await Task.Delay(80);
            var anchor=(FrameworkElement)widget.Content;
            var menu=anchor.ContextMenu!;
            menu.PlacementTarget=anchor;menu.IsOpen=true;
            await Task.Delay(100);menu.UpdateLayout();
            var actions=menu.Items.OfType<MenuItem>().ToArray();
            check("Custom widget context menu offers illustrated categories",
                menu.IsOpen&&actions.Length>=5&&actions.All(item=>item.Icon is FrameworkElement));
            StartVisualDiagnostics.Save(menu,Path.Combine(directory,"custom-widget-context-menu.png"));
            var colors=actions.Single(item=>UI.Identity(item)=="Widget tint");
            colors.IsSubmenuOpen=true;
            await Task.Delay(100);
            var choices=colors.Items.OfType<MenuItem>().ToArray();
            check("Custom widget tint menu keeps its selected state and styled samples",
                choices.All(item=>item.Icon is FrameworkElement&&item.Header is FrameworkElement)&&choices.Count(item=>item.IsChecked)==1);
            if(colors.Template.FindName("PART_Popup",colors) is System.Windows.Controls.Primitives.Popup {Child:FrameworkElement panel})
                StartVisualDiagnostics.Save(panel,Path.Combine(directory,"custom-widget-context-tints.png"));
            CheckMenuForeground(app,menu,colors,"Custom widget",check);
            menu.IsOpen=false;
        }
        finally{widget.Close();}
    }

    private static void CheckMenuForeground(App app,ContextMenu menu,MenuItem submenu,string label,Action<string,bool> check)
    {
        var visibility=VisibilityCoordinator.For(app);
        var original=visibility.Current;
        try
        {
            if(submenu.Template.FindName("PART_Popup",submenu) is System.Windows.Controls.Primitives.Popup {Child:Visual child}&&
                PresentationSource.FromVisual(child) is System.Windows.Interop.HwndSource source)
            {
                visibility.DiagnosticPublish(original with{Foreground=source.Handle});
                check(label+" menu stays open while its submenu owns focus",menu.IsOpen&&submenu.IsSubmenuOpen);
            }
            visibility.DiagnosticPublish(original with{Foreground=new IntPtr(1)});
            check(label+" menu dismisses on unrelated foreground change",!menu.IsOpen);
        }
        finally{visibility.DiagnosticPublish(original);}
    }
}
