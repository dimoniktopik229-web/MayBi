using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class MonitoringPerformanceDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Monitoring fixtures require isolated diagnostics.");
        MonitoringPerformanceTests.Run((name,test)=>{try{test();check(name,true);}catch{check(name,false);}});
        var renderer=System.Windows.Media.RenderOptions.ProcessRenderMode;
        var window=new SettingsWindow(app){Width=1000,Height=750};window.Show();
        try
        {
            window.OpenCategory("MayFinder");await Task.Delay(150);
            Diagnostics.ExpandSettingsAncestors(Diagnostics.LogicalDescendants(window).OfType<ComboBox>().Single(c=>AutomationProperties.GetAutomationId(c)=="Global interval"));
            await Task.Delay(60);window.UpdateLayout();
            var controls=Diagnostics.Descendants(window).OfType<ComboBox>().ToArray();
            check("Monitoring has a global interval and five independent override controls",new[]{"Global interval","CPU interval","RAM interval","GPU interval","Network interval","Disk interval"}.All(name=>controls.Any(c=>AutomationProperties.GetAutomationId(c)==name||AutomationProperties.GetName(c)==Localization.Text(name))));
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-monitoring.png"));
            var intervals=Diagnostics.Descendants(window).OfType<Border>().Single(b=>b.Tag as string=="Refresh frequency");
            intervals.BringIntoView();await Task.Delay(120);window.UpdateLayout();
            await window.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.Render);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"monitoring-intervals-visible.png"));
            window.OpenCategory("Performance");await Task.Delay(100);window.UpdateLayout();
            var rendering=Diagnostics.LogicalDescendants(window).OfType<ComboBox>().Single(c=>UI.Identity(c)=="illustrated-control:render");
            Diagnostics.ExpandSettingsAncestors(rendering);
            rendering.SelectedValue="SoftwareOnly";
            check("Rendering selection stays in the draft until Apply",app.Settings.InterfaceRenderMode!="SoftwareOnly"&&
                app.Store.Load<Settings>("settings").InterfaceRenderMode!="SoftwareOnly"&&renderer==System.Windows.Media.RenderOptions.ProcessRenderMode);
            Diagnostics.Descendants(window).OfType<Button>().Single(c=>UI.Identity(c)=="Apply changes").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("Rendering selection persists while the live diagnostic renderer stays unchanged",app.Settings.InterfaceRenderMode=="SoftwareOnly"&&renderer==System.Windows.Media.RenderOptions.ProcessRenderMode);
            app.Settings.EcoMode=true;app.ChangeSettings();
            check("Economy mode removes active motion and Settings native blur",!Motion.Enabled&&Motion.SimplifyEffects&&SettingsBackdrop.Requested(app.Settings)=="Solid");
            window.OpenCategory("Performance");window.UpdateLayout();
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-performance.png"));
        }
        finally{window.Close();app.Settings.InterfaceRenderMode="Automatic";app.Settings.EcoMode=false;app.ChangeSettings();}
    }
}
