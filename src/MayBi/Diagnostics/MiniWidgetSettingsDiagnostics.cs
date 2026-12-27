using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

internal static class MiniWidgetSettingsDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!app.DiagnosticMode||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))
            throw new InvalidOperationException("Mini-widget settings checks require an isolated profile.");

        var live=app.Settings;
        live.SettingsShowAll=true;
        live.MayFinderMonitoringDirection="Vertical";
        live.MayFinderMonitoringJoined=false;
        live.MayFinderStyle="Glass";
        app.ChangeSettings();
        SettingsWindow? window=null;
        try
        {
            window=await Open();
            var direction=Find<ComboBox>(window,"Mini-widget direction");
            var joined=Find<CheckBox>(window,"Shared glass background");
            check("Monitoring placement has the direction and glass controls with the original settings",direction.SelectedIndex==0&&joined.IsChecked==false);
            await Settle(window);
            VerifyPreview(window,false,false);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-vertical.png"));

            direction.SelectedIndex=1;
            joined.IsChecked=true;
            await Settle(window);
            check("Changing direction and shared glass writes only the draft before Apply",live.MayFinderMonitoringDirection=="Vertical"&&!live.MayFinderMonitoringJoined);
            VerifyPreview(window,true,true);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-horizontal-glass.png"));

            Click(window,"Apply changes");
            await Settle(window);
            var saved=app.Store.Load<Settings>("settings");
            check("Apply persists the horizontal row and its common glass background",live.MayFinderMonitoringDirection=="Horizontal"&&live.MayFinderMonitoringJoined&&
                saved.MayFinderMonitoringDirection=="Horizontal"&&saved.MayFinderMonitoringJoined);
            window.Close();
            window=await Open();
            direction=Find<ComboBox>(window,"Mini-widget direction");
            joined=Find<CheckBox>(window,"Shared glass background");
            check("Reopening Settings reloads the applied direction and glass choice",direction.SelectedIndex==1&&joined.IsChecked==true);

            direction.SelectedIndex=0;
            joined.IsChecked=false;
            Click(window,"Discard changes");
            await Settle(window);
            saved=app.Store.Load<Settings>("settings");
            check("Cancel keeps the last applied mini-widget choices",live.MayFinderMonitoringDirection=="Horizontal"&&live.MayFinderMonitoringJoined&&
                saved.MayFinderMonitoringDirection=="Horizontal"&&saved.MayFinderMonitoringJoined);
        }
        finally{window?.Close();}

        async Task<SettingsWindow> Open()
        {
            var settings=new SettingsWindow(app){Width=1310,Height=870,ShowActivated=false};
            settings.Show();
            settings.OpenCategory("MayFinder");
            await Settle(settings);
            var section=SettingsWindow.SettingTree(settings).OfType<Expander>().First(item=>UI.Identity(item)=="Rare MayFinder settings");
            section.IsExpanded=true;
            await Settle(settings);
            return settings;
        }

        void VerifyPreview(SettingsWindow settings,bool horizontal,bool shared)
        {
            var pins=Diagnostics.Descendants(settings).OfType<Button>().Where(item=>item.IsVisible&&
                AutomationProperties.GetAutomationId(item).StartsWith("MayFinderSampleEdgePin:",StringComparison.Ordinal)).ToArray();
            check("Live preview follows the selected layout axis",pins.Length>1&&
                (horizontal?pins.Select(Canvas.GetLeft).Distinct().Count()==pins.Length:pins.Select(Canvas.GetTop).Distinct().Count()==pins.Length));
            check("Live preview follows the draft shared glass setting",
                Diagnostics.Descendants(settings).OfType<Border>().Any(item=>AutomationProperties.GetAutomationId(item)=="finder-stage-backdrop")==shared);
        }
    }

    private static T Find<T>(SettingsWindow window,string id) where T:FrameworkElement=>
        SettingsWindow.SettingTree(window).OfType<T>().First(item=>UI.Identity(item)==id||AutomationProperties.GetAutomationId(item)==id);
    private static void Click(SettingsWindow window,string id)=>Find<Button>(window,id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static async Task Settle(SettingsWindow window){await Task.Delay(160);window.UpdateLayout();}
}
