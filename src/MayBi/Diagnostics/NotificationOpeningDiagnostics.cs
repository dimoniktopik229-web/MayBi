using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace MayBi;

internal static class NotificationOpeningDiagnostics
{
    private sealed record Sample(string Phase,int Message,bool Visible,int X,int Y,int Width,int Height);
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Notification opening checks require isolated diagnostics.");
        var samples=new List<Sample>();string phase="first";HwndSource? source=null;int shows=0,hides=0;
        var panel=new StartCompanionPanel(app,_=>{},()=>{},()=>{},true);
        IntPtr Observe(IntPtr window,int message,IntPtr wp,IntPtr lp,ref bool handled)
        {
            if(message is 0x18 or 0x47 && Native.GetWindowRect(window,out var rect))
                samples.Add(new(phase,message,Native.IsWindowVisible(window),rect.Left,rect.Top,rect.Right-rect.Left,rect.Bottom-rect.Top));
            if(message==0x18){if(wp!=IntPtr.Zero)shows++;else hides++;}
            return IntPtr.Zero;
        }
        panel.SourceInitialized+=(_,_)=>{source=HwndSource.FromHwnd(new WindowInteropHelper(panel).Handle);source?.AddHook(Observe);};
        try
        {
            panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,panel.PreferredHeight(536),1);await Task.Delay(160);
            CheckFirst("first",80,80);
            int renders=panel.NotificationRenderCount,showCount=shows;
            panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(80,80,1,panel.PreferredHeight(536),1);await Task.Delay(80);
            check("Notifications repeated mode/selection/placement retains one content tree and one native show",panel.NotificationRenderCount==renders&&shows==showCount);
            panel.Hide();phase="reopen-moved";
            panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(760,160,1,panel.PreferredHeight(536),1);await Task.Delay(160);
            CheckFirst("reopen-moved",760,160);
            int reopenRenders=panel.NotificationRenderCount;
            panel.Hide();phase="reopen-same";panel.UseNotificationsOnly();panel.Select(CompanionPage.Notifications);panel.Place(760,160,1,panel.PreferredHeight(536),1);await Task.Delay(160);
            check("Notifications reopening unchanged history retains its existing content",panel.NotificationRenderCount==reopenRenders);
            check("Notifications three explicit opens produce exactly three native shows",shows==3&&hides==2);
            panel.Hide();app.Notifications.Post(new Settings{ExternalNotifications=true,NotificationDelivery="Off"},new("external","Synthetic notification","Synthetic detail",null,"Synthetic application"),false,_=>throw new InvalidOperationException("Synthetic notification must not be forwarded."),DateTimeOffset.UtcNow);
            phase="changed-history";panel.UseNotificationsOnly();panel.Place(760,160,1,panel.PreferredHeight(536),1);await Task.Delay(80);
            check("Notifications reopening changed history rebuilds once with the new item",panel.NotificationRenderCount==reopenRenders+1&&Diagnostics.Descendants(panel).OfType<Expander>().Count()==1);
            CheckFirst("changed-history",760,160);
            panel.Hide();phase="rapid-discarded";panel.Place(80,80,1,panel.PreferredHeight(536),1);panel.Hide();
            phase="rapid-final";panel.Place(760,160,1,panel.PreferredHeight(536),1);await Task.Delay(180);
            CheckFirst("rapid-final",760,160);
            check("Notifications rapid hide and reopen leaves the final native surface visible",panel.IsVisible&&Native.IsWindowVisible(new WindowInteropHelper(panel).Handle));
            File.WriteAllText(Path.Combine(directory,"notification-opening.json"),JsonSerializer.Serialize(new{fixture="Synthetic notification history; native window geometry and visibility only, no message contents.",notificationContentBuilds=panel.NotificationRenderCount,shows,hides,samples},new JsonSerializerOptions{WriteIndented=true}));
            panel.Hide();app.Notifications.Clear();app.Notifications.ClearHistory();
            // The actual notification host subscribes to history changes. Closed
            // centers neither queue nor scan hidden content; the synchronous
            // open path revalidates against the current history instead.
            var finder=app.MayFinder??throw new InvalidOperationException("MayFinder fixture is required.");
            finder.HidePanel();
            await finder.FlyoutWindow.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            void PostFixture(string title)=>app.Notifications.Post(new Settings{ExternalNotifications=true,NotificationDelivery="Off"},new("external",title,"Synthetic detail",null,"Synthetic application"),false,_=>throw new InvalidOperationException("Synthetic notification must not be forwarded."),DateTimeOffset.UtcNow);
            PostFixture("Closed history fixture");
            check("Closed MayFinder notification center queues no background history work",!finder.NotificationHistoryQueued);
            finder.ShowPanel("notifications");
            var host=(StartCompanionPanel)finder.NotificationWindow!;
            check("Opening MayFinder reads the latest hidden history",Diagnostics.Descendants(host).OfType<Expander>().Count()==1);
            int beforeChange=host.NotificationRenderCount;
            PostFixture("Open history fixture");
            check("Open MayFinder notification center still queues a history refresh",finder.NotificationHistoryQueued);
            finder.HidePanel();
            await host.Dispatcher.InvokeAsync(()=>{},System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            check("Queued history work is skipped if MayFinder closes first",!finder.NotificationHistoryQueued&&host.NotificationRenderCount==beforeChange);
            finder.ShowPanel("notifications");
            check("Reopening after the skipped queue shows both notifications exactly once",host.NotificationRenderCount==beforeChange+1&&Diagnostics.Descendants(host).OfType<Expander>().Count()==2);
            finder.HidePanel();app.Notifications.Clear();app.Notifications.ClearHistory();
            await MayFinderNotificationDiagnostics.Run(app,directory,check);
        }
        finally{source?.RemoveHook(Observe);panel.Close();}
        void CheckFirst(string name,int x,int y)
        {
            var first=samples.FirstOrDefault(sample=>sample.Phase==name&&sample.Visible);var final=samples.LastOrDefault(sample=>sample.Phase==name&&sample.Visible);
            check($"Notifications {name} first visible native position equals its final anchor",first!=null&&final!=null&&first.X==x&&first.Y==y&&first.X==final.X&&first.Y==final.Y&&first.Width==final.Width&&first.Height==final.Height);
        }
    }
}
