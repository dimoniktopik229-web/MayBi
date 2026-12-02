using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

internal static class MayFinderNotificationDiagnostics
{
    internal static async Task Run(App app,string directory,Action<string,bool> check)
    {
        if(!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Notification fixtures require an isolated synthetic profile.");
        app.Notifications.Clear();app.Notifications.ClearHistory();
        // Read an installed sender's logo metadata only. The fixture message and its
        // identity remain synthetic; Windows notifications and app activation are unused.
        await ExternalAppIcons.LoadByIdAsync("Windows.Defender.SecurityCenter");
        ImageSource icon=ExternalAppIcons.Get("Windows.Defender.SecurityCenter")??StartVisualDiagnostics.SyntheticIcon();
        bool registered=ExternalAppIcons.Get("Windows.Defender.SecurityCenter")!=null;
        check("Windows Security logo resolves from registered sender metadata when installed",!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"WindowsSecurityIcon.png"))||registered);
        ExternalAppIcons.DiagnosticIcon("Synthetic.NotificationPreview",icon);
        string caption="Синтетическая проверка длинного уведомления",message=string.Join(Environment.NewLine,Enumerable.Range(1,120).Select(i=>$"Абзац {i}. Полный синтетический текст уведомления остаётся в этом меню и переносится по ширине панели."))+Environment.NewLine+"КОНЕЦ СИНТЕТИЧЕСКОГО СООБЩЕНИЯ";
        var settings=new Settings{NotificationDelivery="Notch",ExternalNotifications=true};
        app.Notifications.Post(settings,new("external",caption,message,null,"Синтетическое приложение","Synthetic.NotificationPreview"),false,_=>throw new InvalidOperationException("Fixture notification cannot be forwarded."),DateTimeOffset.UtcNow);
        var panel=new StartCompanionPanel(app,_=>throw new InvalidOperationException("Fixture cannot open a phone."),()=>{},()=>{},true);panel.UseNotificationsOnly();
        try
        {
            void Geometry(string state)
            {
                var scroller=Diagnostics.Descendants(panel).OfType<ScrollViewer>().FirstOrDefault(s=>UI.Identity(s)=="Notification list");
                File.AppendAllText(Path.Combine(directory,"notification-preview-geometry.txt"),$"{state}: Height={panel.Height:0.###}, ActualHeight={panel.ActualHeight:0.###}, Desired={((FrameworkElement)panel.Content).DesiredSize}, Extent={scroller?.ExtentHeight:0.###}, Viewport={scroller?.ViewportHeight:0.###}, Offset={scroller?.VerticalOffset:0.###}{Environment.NewLine}");
            }
            panel.Place(80,80,1,panel.PreferredHeight(536),1);await Task.Delay(80);panel.UpdateLayout();
            Geometry("collapsed initial");
            var disclosure=Diagnostics.Descendants(panel).OfType<Expander>().Single();
            check("Notification starts closed with its app logo and a two-line preview",!disclosure.IsExpanded&&Diagnostics.Descendants(disclosure).OfType<Image>().Any(i=>ReferenceEquals(i.Source,icon))&&Diagnostics.Descendants((DependencyObject)disclosure.Header).OfType<TextBlock>().Any(t=>t.Text==message&&t.MaxHeight==32*Accessibility.TextScale&&t.TextWrapping==TextWrapping.Wrap));
            double compactHeight=panel.Height;StartVisualDiagnostics.Save(panel,Path.Combine(directory,"notification-preview-collapsed.png"));
            var peer=UIElementAutomationPeer.CreatePeerForElement(disclosure)??new ExpanderAutomationPeer(disclosure);var expand=(IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse);expand.Expand();await Task.Delay(80);panel.UpdateLayout();
            Geometry("expanded");
            var full=Diagnostics.Descendants((DependencyObject)disclosure.Content).OfType<TextBlock>().Single(t=>t.Text==message);
            check("Expanding a notification reveals the entire message in the same bounded window",disclosure.IsExpanded&&full.IsVisible&&double.IsPositiveInfinity(full.MaxHeight)&&full.TextWrapping==TextWrapping.Wrap&&panel.Height<=536&&panel.Height>compactHeight+100&&Window.GetWindow(full)==panel);
            var card=(Border)disclosure.Template.FindName("Card",disclosure);var outline=(Border)disclosure.Template.FindName("Outline",disclosure);var hover=(Border)disclosure.Template.FindName("Hover",disclosure);
            var header=(FrameworkElement)disclosure.Template.FindName("PART_Header",disclosure);
            check("The expanded notification outline encloses the header and full message",outline.IsVisible&&Math.Abs(outline.ActualHeight-card.ActualHeight)<1&&Math.Abs(outline.ActualWidth-card.ActualWidth)<1&&outline.ActualHeight>header.ActualHeight+full.ActualHeight-1);
            check("Whole-card hover and outline never intercept notification controls",!outline.IsHitTestVisible&&!hover.IsHitTestVisible&&Math.Abs(hover.ActualHeight-card.ActualHeight)<1);
            check("Mirrored notifications offer the original app without inventing reply inputs",Diagnostics.Descendants((DependencyObject)disclosure.Content).OfType<Button>().Any()&&!Diagnostics.Descendants((DependencyObject)disclosure.Content).OfType<TextBox>().Any());
            StartVisualDiagnostics.Save(panel,Path.Combine(directory,"notification-preview-expanded.png"));
            var scroll=Diagnostics.Descendants(panel).OfType<ScrollViewer>().Single(s=>UI.Identity(s)=="Notification list");scroll.ScrollToEnd();await Task.Delay(60);panel.UpdateLayout();
            Geometry("expanded bottom");
            var bounds=full.TransformToAncestor(scroll).TransformBounds(new Rect(full.RenderSize));
            check("The last paragraph of a long expanded notification is reachable by the existing scrollbar",scroll.ScrollableHeight>0&&bounds.Bottom<=scroll.ActualHeight+1&&bounds.Bottom>0);
            StartVisualDiagnostics.Save(panel,Path.Combine(directory,"notification-preview-expanded-bottom.png"));
            expand.Collapse();await Task.Delay(60);Geometry("collapsed again");check("Collapsing restores the compact notification window",!disclosure.IsExpanded&&Math.Abs(panel.Height-compactHeight)<1);
            expand.Expand();
            var remove=Diagnostics.Descendants((DependencyObject)disclosure.Content).OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="Remove from MayBi history"&&b.Visibility==Visibility.Visible);
            remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("A synthetic historical notification can be explicitly removed from MayBi only",app.Notifications.History.Count==0);
            var fixtureIdentity=new ExternalNotificationIdentity(42,"Synthetic.NotificationPreview",DateTimeOffset.UtcNow);
            app.Notifications.Post(settings,new("external",caption,"Синтетическая проверка закрытия уведомления",null,"Синтетическое приложение","Synthetic.NotificationPreview",fixtureIdentity),false,_=>throw new InvalidOperationException("Fixture notification cannot be forwarded."),fixtureIdentity.CreatedAt);
            panel.RefreshNotifications();panel.UpdateLayout();
            var nativeDisclosure=Diagnostics.Descendants(panel).OfType<Expander>().Single();nativeDisclosure.IsExpanded=true;
            var nativeButton=Diagnostics.Descendants((DependencyObject)nativeDisclosure.Content).OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="Dismiss in Windows");
            nativeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("A synthetic Windows-dismiss click never calls Windows or silently removes history",app.Notifications.History.Count==1&&nativeButton.Visibility==Visibility.Collapsed);
            var localButton=Diagnostics.Descendants((DependencyObject)nativeDisclosure.Content).OfType<Button>().Single(b=>System.Windows.Automation.AutomationProperties.GetAutomationId(b)=="Remove from MayBi history"&&b.Visibility==Visibility.Visible);
            localButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check("A no-longer-current alert needs a separate explicit MayBi-history removal",app.Notifications.History.Count==0);

            var at=DateTimeOffset.UtcNow;
            var first=new ExternalNotificationIdentity(50,"Synthetic.NotificationPreview",at);
            var second=new ExternalNotificationIdentity(51,"Synthetic.NotificationPreview",at.AddMilliseconds(150));
            var repeat=new InternalNotice("external","Synthetic repeat","Same synthetic body",null,"Synthetic source",first.AppId,first);
            app.Notifications.Post(settings,repeat,false,_=>{},at);
            app.Notifications.Post(settings,repeat with{ExternalIdentity=second},false,_=>{},second.CreatedAt);
            panel.RefreshNotifications();panel.UpdateLayout();
            var merged=Diagnostics.Descendants(panel).OfType<Expander>().Single();
            check("Identical external alerts appear as one MayFinder card carrying the repeat count",Diagnostics.Descendants((DependencyObject)merged.Header).OfType<TextBlock>().Any(t=>t.Text.StartsWith("×2",StringComparison.Ordinal))&&app.Notifications.Count==1);
            merged.IsExpanded=true;
            var remind=Diagnostics.Descendants((DependencyObject)merged.Content).OfType<Button>().Single(b=>Equals(b.Content,Localization.Format("Remind in {0} min",15)));
            remind.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));panel.UpdateLayout();
            check("Snooze action moves just that card into the deferred MayFinder section",app.Notifications.History.Single().SnoozedUntil is {}&&app.Notifications.Count==0&&Diagnostics.Descendants(panel).OfType<TextBlock>().Any(t=>t.Text==Localization.Text("Deferred notifications")));
            app.Notifications.Heartbeat(settings,at.AddMinutes(16),()=>false);
            check("Deferred MayFinder card returns once at its deadline with the original arrival time",app.Notifications.History.Single().At==at&&app.Notifications.History.Single().SnoozedUntil==null&&app.Notifications.Count==1);
        }
        finally{panel.Close();app.Notifications.Clear();app.Notifications.ClearHistory();}
    }
}
