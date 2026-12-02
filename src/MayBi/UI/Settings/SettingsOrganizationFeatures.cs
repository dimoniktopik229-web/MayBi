using System.Windows.Controls;

namespace MayBi;

public sealed partial class SettingsWindow
{
    private void OrganizationFeaturesSettings()
    {
        var s=Draft;var activity=new StackPanel();
        activity.Children.Add(Check("Keep local activity history",s.LocalActivityHistory,value=>s.LocalActivityHistory=value));
        activity.Children.Add(Check("Keep local app usage totals",s.LocalAppUsageHistory,value=>s.LocalAppUsageHistory=value));
        activity.Children.Add(UI.Caption("Optional local daily totals use process names only. No window titles, file paths or page contents. Foreground time can include idle time; background apps are not counted.",11,UI.Muted));
        AddSlider(activity,"Activity history retention",s.LocalActivityRetentionDays,1,30,value=>s.LocalActivityRetentionDays=(int)value,"days",1);
        activity.Children.Add(UI.Caption("Only completed MayBi actions are recorded. File paths, note text, clipboard and recognized text are not included.",11,UI.Muted));
        activity.Children.Add(UI.CaptionButton("Open local activity history",()=>app.Tools.OpenPage("tools-history")));
        activity.Children.Add(UI.CaptionButton("Clear local activity history",()=>app.Tools.LocalJournal.Clear()));
        page.Children.Add(Section("Local activity history",activity));
        var notices=new StackPanel();notices.Children.Add(Check("Save notification history on this PC",s.PersistNotificationHistory,value=>s.PersistNotificationHistory=value));
        AddSlider(notices,"Notification history retention",s.NotificationHistoryRetentionDays,1,30,value=>s.NotificationHistoryRetentionDays=(int)value,"days",1);
        notices.Children.Add(UI.Caption("Optional local storage includes notification titles, messages and sources. Up to 50 entries; file action targets and app action identities are excluded. Turning this off erases the saved copy.",11,UI.Muted));
        notices.Children.Add(UI.CaptionButton("Open notifications",app.OpenNotifications));notices.Children.Add(UI.CaptionButton("Clear MayBi notification history",()=>app.Notifications.ClearHistory()));
        if(app.Notifications.PersistenceError.Length>0)notices.Children.Add(UI.Caption(app.Notifications.PersistenceError,11,UI.Muted));
        page.Children.Add(Section("Saved notification history",notices));
        page.Children.Add(Section("Downloads and PC status",UI.CaptionButton("Open download arrivals",()=>app.Tools.OpenPage("tools-downloads")),UI.CaptionButton("Open PC status",()=>app.Tools.OpenPage("tools-pc-health"))));
    }
}
