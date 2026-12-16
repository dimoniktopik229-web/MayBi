using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MayBi;

public sealed partial class SettingsWindow
{
    // Installing or removing the MayBi service used to sit at the bottom of the Internet panel.
    private void NetworkServiceSettings()
    {
        var body=new StackPanel();
        body.Children.Add(UI.Caption("The MayBi service counts each app's traffic in the Internet panel from Windows startup, so Windows does not ask for permission every time.",11,UI.Muted));
        var status=UI.Caption("",11,UI.Muted);status.Margin=new(0,8,0,0);body.Children.Add(status);
        var action=new Button{Margin=new(0,8,0,0),Padding=new(12,6,12,6),HorizontalAlignment=HorizontalAlignment.Left};Motion.Button(action);body.Children.Add(action);
        void Update()
        {
            if(app.FinderWidgets is not {} widgets)
            {
                status.Text=Localization.Text("Turn on MayFinder to manage the MayBi service.");action.Visibility=Visibility.Collapsed;return;
            }
            var state=widgets.NetworkServiceState;string caption=MayFinderWidgets.NetworkServiceAction(state);
            action.Visibility=Visibility.Visible;action.Content=Localization.Text(caption);UI.LocalizedName(action,caption);
            action.ToolTip=Localization.Text(state.ServiceLaunchesOtherCopy?"Windows asks permission to point the MayBi service at this copy of MayBi.":state.ServiceInstalled?"Windows asks permission to remove the MayBi service. Manual counting remains available.":"Windows asks once to install the MayBi service for Windows startup. The MayBi interface keeps running without administrator rights.");
            action.IsEnabled=widgets.NetworkServiceActionEnabled;
            string text=Localization.Text(widgets.NetworkServiceFailure??state.Status);if(status.Text!=text)status.Text=text;
        }
        action.Click+=async(_,_)=>
        {
            if(app.FinderWidgets is not {} widgets)return;
            var change=widgets.ChangeNetworkService();Update();await change;
            // Keep unapplied edits from writing the old value back over the service change.
            Draft.NetworkCountersAutomatic=app.Settings.NetworkCountersAutomatic;Update();
        };
        // Windows reports the service state a moment later, and it can change outside MayBi.
        var poll=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};poll.Tick+=(_,_)=>Update();
        body.Loaded+=(_,_)=>{Update();poll.Start();};body.Unloaded+=(_,_)=>poll.Stop();
        Update();
        page.Children.Add(Section("Traffic counting by app",body));
    }
}
