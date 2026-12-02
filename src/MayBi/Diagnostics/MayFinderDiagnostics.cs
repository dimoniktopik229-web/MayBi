using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MayBi;
internal static class MayFinderDiagnostics
{
 internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
 {
  if(!Array.Exists(Environment.GetCommandLineArgs(),a=>a=="--isolated-diagnostics"))throw new InvalidOperationException("MayFinder diagnostics require an isolated synthetic profile.");
  var finder=app.MayFinder??throw new InvalidOperationException("MayFinder shell was not created.");
  void Capture(Window window,string name,double dpi=1){window.UpdateLayout();if(window.ActualWidth<1||window.ActualHeight<1)throw new InvalidOperationException("Empty diagnostic surface: "+name);var image=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth*dpi),(int)Math.Ceiling(window.ActualHeight*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);image.Render(window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,name+".png"));encoder.Save(file);}
  await ClosedWaveformDiagnostics.Run(app,island,directory,check);
  app.Settings.Width=327;app.Settings.Height=36;app.Settings.ReduceMotion=true;app.ChangeSettings();island.Collapse();
  foreach(string style in new[]{"Glass","Dark","Light"})
  {
   app.Settings.MayFinderStyle=style;app.ChangeSettings();await Task.Delay(100);File.AppendAllText(Path.Combine(directory,"glass-composition.txt"),style+": "+MayFinderGlass.Status(finder.TrafficWindow)+Environment.NewLine);
   foreach(string id in new[]{"control","widget-network","widgets","tray"}){finder.ShowPanel(id);await Task.Delay(100);Capture(finder.FlyoutWindow,"panel-"+id+"-"+style.ToLowerInvariant());check(style+" "+id+" content has a visible bounded native window",finder.FlyoutWindow.IsVisible&&finder.FlyoutWindow.ActualWidth<=450&&finder.FlyoutWindow.ActualHeight>40);}
   finder.HidePanel();app.ShowSettings("MayFinder");await Task.Delay(100);if(app.ActiveSettingsWindow is SettingsWindow settingsWindow){Diagnostics.NavigateSettings(settingsWindow,"MayFinder");Capture(settingsWindow,"settings-mayfinder-"+style.ToLowerInvariant());settingsWindow.Hide();}
   Capture(finder.TrafficWindow,"traffic-"+style.ToLowerInvariant());Capture(finder.ToolsWindow,"capsule-"+style.ToLowerInvariant());
   finder.DiagnosticSmartHide(true);await Task.Delay(40);Capture(finder.ToolsWindow,"capsule-tucked-"+style.ToLowerInvariant());check(style+" smart-hide native hit contour leaves only a three-DIP edge",finder.SmartHideVisibleBounds.Height>0&&finder.SmartHideVisibleBounds.Height<=3.1);finder.DiagnosticSmartHide(false);check(style+" smart-hide reveal restores the capsule contour",finder.SmartHideVisibleBounds.Height>20);
   app.OpenStartMenu();app.StartMenu?.SetRecentFixture(new[]{new StartRecentItem("Synthetic document","C:\\Synthetic\\Document.txt","Recently opened",DateTime.Today)});await Task.Delay(100);if(app.StartMenu!=null)Capture(app.StartMenu,"start-"+style.ToLowerInvariant());if(app.StartMenu is CornerStartWindow powerStart){using var fakeTimer=new StartPowerTimer(_=>throw new InvalidOperationException("Diagnostic power execution is forbidden"),_=>{});powerStart.DiagnosticShowPower(fakeTimer);await Task.Delay(80);Capture(powerStart,"power-flyout-"+style.ToLowerInvariant());check(style+" power flyout uses shared material and stays interactive",powerStart.PowerFlyoutOpen&&powerStart.PowerFlyoutVisual?.IsVisible==true);if(powerStart.PowerFlyoutVisual is StartPowerFlyout powerSurface){File.AppendAllText(Path.Combine(directory,"glass-composition.txt"),style+" power: "+powerSurface.GlassStatus+Environment.NewLine);await StartPowerLayoutDiagnostics.Run(powerStart,powerSurface,style,check);}powerStart.HidePower(true);}app.StartMenu?.Collapse();
  }
  app.StartMenu?.Collapse();app.Notifications.Clear();app.Notifications.ClearHistory();var noticeSettings=new Settings{NotificationDelivery="Notch",QuietHours=false};app.Notifications.Post(noticeSettings,new("test","Проверка уведомлений","Синтетическое уведомление MayFinder",null,"MayBi"),false,_=>{},DateTimeOffset.UtcNow);app.OpenNotifications();await Task.Delay(100);
  check("MayFinder bell shows notification history directly without redundant single tabs",finder.NotificationWindow is StartCompanionPanel notificationPanel&&notificationPanel.NotificationsOnly
   &&!Diagnostics.Descendants(notificationPanel).OfType<System.Windows.Controls.Button>().Any(button=>button.IsVisible&&(UI.Identity(button)=="Notifications"||UI.Identity(button)=="Phone"))
   &&Diagnostics.Descendants(notificationPanel).OfType<System.Windows.Controls.TextBlock>().Any(text=>text.IsVisible&&text.Text==Localization.Text("Notifications"))
   &&Diagnostics.Descendants(notificationPanel).OfType<System.Windows.Controls.TextBlock>().Any(text=>text.IsVisible&&text.Text=="Проверка уведомлений")
   &&Diagnostics.Descendants(notificationPanel).OfType<System.Windows.Controls.Button>().Any(button=>button.IsVisible&&UI.Identity(button)=="Notification settings"));
  check("Notifications route to MayFinder without opening Start",finder.NotificationWindow?.IsVisible==true&&app.StartMenu?.IsOpen!=true);if(finder.NotificationWindow is Window notificationWindow)Capture(notificationWindow,"notifications-light");finder.HidePanel();app.OpenStartMenu();app.StartMenu?.SetPhoneFixture(new(true,"Синтетический телефон",IntPtr.Zero,Rect.Empty,"fixture"));await Task.Delay(100);check("Start companion keeps Phone only with no notification tab",app.StartMenu?.PhoneOnlyCompanion==true&&app.StartMenu.SelectedCompanion==CompanionPage.Phone);check("Start contains no notifications dock action",app.StartMenu!=null&&!Diagnostics.Descendants(app.StartMenu).OfType<System.Windows.Controls.Button>().Any(button=>System.Windows.Automation.AutomationProperties.GetName(button)==Localization.Text("Notifications")));app.StartMenu?.Collapse();app.StartMenu?.SetPhoneFixture(PhoneLinkState.Offline);app.Notifications.Clear();app.Notifications.ClearHistory();
  foreach(string id in new[]{"wifi","bluetooth","display","microphone","sound","focus","windows","mirror","language"}){finder.ShowPanel(id);await Task.Delay(60);Capture(finder.FlyoutWindow,"detail-"+id);}
  foreach(double dpi in new[]{1d,1.5,2})Capture(finder.FlyoutWindow,"detail-language-"+(int)(dpi*100),dpi);
  File.AppendAllText(Path.Combine(directory,"glass-composition.txt"),MayFinderGlass.Status(finder.FlyoutWindow)+Environment.NewLine);
  finder.HidePanel();check("Closing panels hides the native flyout",!finder.FlyoutWindow.IsVisible);
  var settings=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(app.Settings))!;check("Appearance and widget preferences survive a JSON round trip",settings.MayFinderStyle==app.Settings.MayFinderStyle&&settings.MayFinderNetworkEnabled==app.Settings.MayFinderNetworkEnabled);settings.MayFinderStyle="invalid";settings.Normalize();check("Invalid appearance normalizes to Glass",settings.MayFinderStyle=="Glass");
  await MayFinderTrayViewDiagnostics.Run(check,directory);
  MayFinderCapsuleDiagnostics.Run(finder,check);
  await MayFinderControlDiagnostics.Run(app,finder,directory,check);
  await MayFinderInteractionDiagnostics.Run(app,finder,directory,check);
  await MayFinderPlacementDiagnostics.Run(app,finder,directory,check);
  await MayFinderReferenceDiagnostics.Run(app,finder,directory,check);
  await MayFinderNotificationDiagnostics.Run(app,directory,check);
  var profile=new Store(Path.Combine(directory,"test-profile"));var original=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(app.Settings))!;profile.Save("settings",original);var before=JsonSerializer.SerializeToElement(profile.Load<Settings>("settings"));original.MayFinderStyle="Dark";profile.Save("settings",original);var loaded=profile.Load<Settings>("settings");var after=JsonSerializer.SerializeToElement(loaded);check("Theme persists through actual isolated Store Save/Load",loaded.MayFinderStyle=="Dark");check("Theme-only save preserves every other preference",before.EnumerateObject().Where(property=>property.Name!="MayFinderStyle").All(property=>after.GetProperty(property.Name).GetRawText()==property.Value.GetRawText()));
  File.WriteAllText(Path.Combine(directory,"integration-report.txt"),"Synthetic isolated WPF captures. DPI files are raster scale checks, not physical monitor changes. No system toggles, language selection, power actions or real network traffic were invoked. Live tray registrations, application actions and physical devices are not exercised by these synthetic diagnostics. Original closed island diagnostics were executed before the panel matrix.");
 }
}
