using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace MayBi;

internal static class NotificationCenterDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        app.Settings.ReduceMotion=true;app.Settings.StartMenuEnabled=true;app.Settings.StartMenuPhonePanel=false;app.Settings.HideFullscreen=app.Settings.HideMaximized=false;app.Settings.ExternalNotifications=false;app.ChangeSettings();
        app.Notifications.Clear();app.Notifications.ClearHistory();
        island.OpenNotificationCenter();await Task.Delay(400);
        var panel=app.MayFinder?.NotificationWindow as StartCompanionPanel;
        check("Island history opens the separate MayFinder notifications panel",!island.NotificationCenterOpen&&panel is {IsVisible:true,NotificationsOnly:true,Selected:CompanionPage.Notifications});
        if(panel!=null)Diagnostics.Descendants(panel).OfType<TextBox>().Single(t=>UI.Identity(t)=="Search notifications").Text="Synthetic";
        var fixture=new Settings{NotificationDelivery="Notch",ExternalNotifications=true};
        app.Notifications.Post(fixture,new("external","Synthetic message","Synthetic body",null,"Synthetic app","Synthetic.App"),false,_=>{},DateTimeOffset.UtcNow);
        app.Notifications.Clear();await Task.Delay(300);
        check("Closing popup queue preserves notification history",app.Notifications.History.Count==1);
        check("New alerts retain the same MayFinder notification panel, search and history entry",panel is {IsVisible:true,NotificationsOnly:true,Selected:CompanionPage.Notifications}&&ReferenceEquals(panel,app.MayFinder?.NotificationWindow)&&Diagnostics.Descendants(panel).OfType<TextBlock>().Any(t=>t.Text=="Synthetic message")&&Diagnostics.Descendants(panel).OfType<TextBox>().Any(t=>UI.Identity(t)=="Search notifications"&&t.Text=="Synthetic"));
        // The independent CornerStart suite verifies the Start forwarding action;
        // here test the actual notification panel's reopen behavior.
        app.MayFinder?.HidePanel();await Task.Delay(100);app.OpenNotifications();await Task.Delay(400);
        check("Reopening the MayFinder center retains its history window",app.MayFinder?.NotificationWindow is StartCompanionPanel {IsVisible:true,NotificationsOnly:true,Selected:CompanionPage.Notifications}&&ReferenceEquals(panel,app.MayFinder.NotificationWindow));
        app.MayFinder?.HidePanel();app.StartMenu?.Collapse();island.Collapse();await Task.Delay(100);
        app.Notifications.Clear();app.Notifications.ClearHistory();island.DiagnosticBanners=true;
        app.Notifications.Post(fixture,new("external","Synthetic arrival","Synthetic banner text",null,"Synthetic sender","Synthetic.App"),false,_=>{},DateTimeOffset.UtcNow);await Task.Delay(500);
        check("Island still shows arriving message banners",island.NoticeBannerOpen&&!island.IsExpanded);
        var card=typeof(OverlayWindow).GetField("noticeCard",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(island) as Border;
        check("Arrival banner retains message text",card!=null&&Diagnostics.Descendants(card).OfType<TextBlock>().Any(t=>t.Text=="Synthetic arrival"));
        app.Notifications.Post(fixture,new("external","Synthetic successor","Second banner text",null,"Synthetic sender","Synthetic.App"),false,_=>{},DateTimeOffset.UtcNow);
        app.Notifications.Dismiss();await Task.Delay(400);
        var successor=typeof(OverlayWindow).GetField("noticeCard",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(island) as Border;
        check("Removing the first queued notice replaces its banner with the successor and detaches the obsolete card",island.NoticeBannerOpen&&successor!=null&&!ReferenceEquals(card,successor)&&card?.Parent==null&&Diagnostics.Descendants(successor).OfType<TextBlock>().Any(t=>t.Text=="Synthetic successor"));
        island.Collapse();app.Notifications.Clear();island.DiagnosticBanners=false;app.Notifications.ClearHistory();
    }
}
