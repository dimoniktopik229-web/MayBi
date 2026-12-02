using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void AddNotificationExternalEditors(Settings s,Dictionary<string,FrameworkElement> controls,Dictionary<string,FrameworkElement> supplements)
    {
        var status=NotificationStatus();
        var accessStatus=NotificationStatus();
        var apps=new NotificationAppList{MinWidth=124,MaxWidth=236,HorizontalAlignment=HorizontalAlignment.Left};
        var watcher=app.ExternalNotifications;
        string[] fromWindows=[];
        string[]? visibleApps=null;
        bool reading=false;

        string StatusMessage()
        {
            if(app.DiagnosticMode)return s.ExternalNotifications?"Sample notification sources are available.":"Reading notifications is off.";
            if(s.ExternalNotifications!=app.Settings.ExternalNotifications)return
                s.ExternalNotifications?"Reading will start after you apply the changes.":"Reading will stop after you apply the changes.";
            if(!s.ExternalNotifications)return "Reading notifications is off.";
            return watcher?.Status switch
            {
                "On"=>"New Windows alerts appear in the MayBi notification center.",
                "Blocked by Windows"=>"Windows is blocking access. Allow notification access in Windows settings.",
                "Unavailable"=>"Windows notifications could not be read. Try turning this off and on.",
                _=>"Starting…"
            };
        }

        void RefreshStatus()=>Accessibility.Announce(status,Localization.Text(StatusMessage()));

        void RefreshApps()
        {
            string[] names=app.DiagnosticMode
                ?["Sample mail","Sample team chat","Sample calendar"]
                :fromWindows.Concat(s.ExternalNotificationMuted)
                    .Concat(app.Notifications.History.Where(entry=>entry.Notice.Kind=="external").Select(entry=>entry.Notice.Source??""))
                    .Where(name=>name.Length>0).Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name=>name,StringComparer.CurrentCultureIgnoreCase).ToArray();
            if(visibleApps!=null && names.SequenceEqual(visibleApps,StringComparer.Ordinal))return;
            visibleApps=names;
            apps.Children.Clear();
            if(names.Length==0)
            {
                apps.Children.Add(UI.Caption("Apps appear here after they show a Windows notification.",11,UI.Muted));
                return;
            }
            foreach(string name in names)
            {
                string caption=app.DiagnosticMode?Localization.Text(name switch
                {
                    "Sample mail"=>"Mail",
                    "Sample team chat"=>"Team chat",
                    _=>"Calendar"
                }):name;
                var toggle=new CheckBox{Content=UI.Text(caption,12),IsChecked=ExternalNotificationPolicy.Allowed(s,name)};
                AutomationProperties.SetName(toggle,caption);
                AutomationProperties.SetAutomationId(toggle,"notification-app:"+name);
                void Stage()
                {
                    s.ExternalNotificationMuted.RemoveAll(item=>string.Equals(item,name,StringComparison.OrdinalIgnoreCase));
                    if(toggle.IsChecked!=true)s.ExternalNotificationMuted.Add(name);
                    Save();
                }
                toggle.Checked+=(_,_)=>Stage();
                toggle.Unchecked+=(_,_)=>Stage();
                apps.Children.Add(toggle);
            }
        }

        async void WatcherChanged()
        {
            RefreshStatus();
            if(app.DiagnosticMode || watcher?.Status!="On" || reading)return;
            reading=true;
            try
            {
                var names=await ExternalNotificationWatcher.CurrentAppsAsync();
                if(status.IsLoaded && watcher.Status=="On")fromWindows=names;
            }
            catch(Exception ex){app.Store.Log(ex);}
            finally
            {
                reading=false;
                if(status.IsLoaded)RefreshApps();
            }
        }

        void OpenAccess()
        {
            if(app.DiagnosticMode)
            {
                Accessibility.Announce(accessStatus,Localization.Text("Windows notification access uses a sample in this session."));
                ShowIllustratedPreview("permission");
                return;
            }
            try{ShortcutService.Open(new(){Target="ms-settings:privacy-notifications"});}
            catch(Exception ex)
            {
                app.Store.Log(ex);
                Accessibility.Announce(accessStatus,Localization.Text("Could not open Windows notification access."));
            }
        }

        status.Loaded+=(_,_) =>
        {
            if(watcher!=null)watcher.StatusChanged+=WatcherChanged;
            app.Notifications.Changed+=RefreshApps;
            WatcherChanged();
            RefreshApps();
        };
        status.Unloaded+=(_,_) =>
        {
            if(watcher!=null)watcher.StatusChanged-=WatcherChanged;
            app.Notifications.Changed-=RefreshApps;
        };
        RefreshStatus();
        RefreshApps();

        var enabled=GeneralSwitch(s.ExternalNotifications,value=>{s.ExternalNotifications=value;RefreshStatus();});
        controls["external"]=enabled;
        controls["permission"]=GeneralAction("Windows notification access","View Windows steps",()=>ShowIllustratedPreview("permission"));
        controls["externalPopup"]=GeneralSwitch(s.ExternalNotificationPopup,value=>s.ExternalNotificationPopup=value);
        controls["externalText"]=GeneralSwitch(s.ExternalNotificationText,value=>s.ExternalNotificationText=value);
        controls["externalQuiet"]=GeneralSwitch(s.ExternalNotificationQuietHours,value=>s.ExternalNotificationQuietHours=value);
        controls["merge"]=IllustratedChoice([(0,"No merging"),(5,"5 minutes"),(15,"15 minutes")],
            ExternalRepeatPolicy.Minutes(s.ExternalNotificationMergeMinutes),value=>s.ExternalNotificationMergeMinutes=value);
        controls["apps"]=apps;
        foreach(string id in new[]{"externalPopup","externalText","externalQuiet","merge","apps"})
            controls[id].SetBinding(IsEnabledProperty,new Binding(nameof(CheckBox.IsChecked)){Source=enabled});
        supplements["external"]=status;
        supplements["permission"]=new StackPanel
        {
            Children={GeneralAction("Open Windows notification access","Open Windows settings",OpenAccess),accessStatus}
        };
    }

    private sealed class NotificationAppList : StackPanel
    {
        protected override AutomationPeer OnCreateAutomationPeer()=>new NotificationAppListPeer(this);

        private sealed class NotificationAppListPeer(NotificationAppList owner) : FrameworkElementAutomationPeer(owner)
        {
            protected override string GetClassNameCore()=>nameof(NotificationAppList);
            protected override AutomationControlType GetAutomationControlTypeCore()=>AutomationControlType.Group;
            protected override bool IsControlElementCore()=>true;
        }
    }
}
