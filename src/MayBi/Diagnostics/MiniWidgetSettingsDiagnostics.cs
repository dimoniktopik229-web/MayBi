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
            check("Monitoring placement has the direction and glass controls with the original settings",Equals(direction.SelectedValue,"Vertical")&&joined.IsChecked==false);
            OpenPreview(window,"MayFinderMonitoringDirection");
            await Settle(window);
            VerifyPreview(window,false,false);
            StartVisualDiagnostics.Save(window,Path.Combine(directory,"settings-vertical.png"));

            direction.SelectedValue="Horizontal";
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
            check("Reopening Settings reloads the applied direction and glass choice",Equals(direction.SelectedValue,"Horizontal")&&joined.IsChecked==true);

            direction.SelectedValue="Vertical";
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
            var section=SettingsWindow.SettingTree(settings).OfType<Expander>().First(item=>UI.Identity(item)=="section:Monitoring placement");
            section.IsExpanded=true;
            await Settle(settings);
            return settings;
        }

        void VerifyPreview(SettingsWindow settings,bool horizontal,bool shared)
        {
            var tray=Diagnostics.Descendants(settings).OfType<Canvas>().FirstOrDefault(item=>
                AutomationProperties.GetAutomationId(item)=="MonitoringLayoutSample"&&item.IsVisible);
            if(tray==null){check("Live preview renders the native monitoring layout",false);return;}
            var pins=tray.Children.OfType<Button>().ToArray();
            check("Live preview follows the selected layout axis",pins.Length==4&&
                (horizontal?pins.Select(Canvas.GetLeft).Distinct().Count()==4:pins.Select(Canvas.GetTop).Distinct().Count()==4));
            check("Live preview follows the draft shared glass setting",
                tray.Children.OfType<Border>().Any(item=>AutomationProperties.GetAutomationId(item)=="MonitoringLayoutSampleBackdrop")==shared);
        }
    }

    private static T Find<T>(SettingsWindow window,string id) where T:FrameworkElement=>
        SettingsWindow.SettingTree(window).OfType<T>().First(item=>UI.Identity(item)==id||AutomationProperties.GetAutomationId(item)==id);
    private static void Click(SettingsWindow window,string id)=>Find<Button>(window,id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void OpenPreview(SettingsWindow window,string id)=>Click(window,"preview:"+id);
    private static async Task Settle(SettingsWindow window){await Task.Delay(160);window.UpdateLayout();}
}
