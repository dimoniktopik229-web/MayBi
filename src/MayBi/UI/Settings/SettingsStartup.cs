using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddStartupControls(Dictionary<string,Control> controls,Dictionary<string,FrameworkElement> supplements)
    {
        controls["autostart"]=GeneralSwitch(Draft.AutoStart,value=>Draft.AutoStart=value);
        var mode=StartupModeChoice();
        controls["startupMode"]=mode;
        var details=new StackPanel();
        var serviceStatus=UI.Caption("",11,SettingsTheme.Quiet);
        AutomationProperties.SetAutomationId(serviceStatus,"startup-service-status");
        Accessibility.Live(serviceStatus);
        details.Children.Add(serviceStatus);
        Button? prepare=null,refresh=null;
        void Update()
        {
            bool selected=Draft.StartupMode=="Service";
            serviceStatus.Visibility=selected?Visibility.Visible:Visibility.Collapsed;
            if(prepare!=null)prepare.Visibility=serviceStatus.Visibility;
            if(refresh!=null)refresh.Visibility=serviceStatus.Visibility;
            if(selected)Accessibility.Announce(serviceStatus,Localization.Text(app.DiagnosticMode?
                "Service installation and Windows startup changes are disabled in diagnostics.":
                StartupServiceAvailability.Message(WindowsStartupRegistration.ReadServiceState())));
        }
        prepare=GeneralAction("MayBi startup service setup","Prepare setup files",()=>
        {
            if(app.DiagnosticMode)return;
            try
            {
                string folder=StartupServiceSetup.Prepare();
                ShortcutService.Open(new(){Target=folder});
                SetSaveFeedback("Service setup files are ready. Review the instructions before an administrator installs the service. Your settings draft is still available.");
            }
            catch(Exception error){app.Store.Log(error);SetSaveFeedback("Could not prepare service setup files. Install a complete MayBi build and try again.",true);}
        });
        AutomationProperties.SetAutomationId(prepare,"startup-service-prepare");
        prepare.IsEnabled=!app.DiagnosticMode&&StartupServiceSetup.Available;
        details.Children.Add(prepare);
        refresh=GeneralAction("Refresh startup service status","Refresh status",Update);
        AutomationProperties.SetAutomationId(refresh,"startup-service-refresh");
        details.Children.Add(refresh);
        mode.SelectionChanged+=(_,_)=>Update();
        serviceStatus.Loaded+=(_,_)=>{app.SettingsChanged+=Update;Update();};
        serviceStatus.Unloaded+=(_,_)=>app.SettingsChanged-=Update;
        supplements["startupMode"]=details;
        Update();
    }
}
