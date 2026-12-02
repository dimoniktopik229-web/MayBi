using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;

namespace MayBi;
internal static class MayFinderReferenceDiagnostics
{
    internal static async Task Run(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        if(!finder.Diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Reference captures require isolated synthetic diagnostics.");
        directory=Path.Combine(directory,"reference-panels");Directory.CreateDirectory(directory);var inventory=new List<object>();
        var panels=(MayFinderPanels)typeof(MayFinderWindow).GetField("panels",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(finder)!;
        var system=(MayFinderSystem)typeof(MayFinderPanels).GetField("system",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(panels)!;int writes=panels.NativeWriteCount;
        string originalStyle=app.Settings.MayFinderStyle;bool originalMotion=app.Settings.ReduceMotion;
        async Task Settle(){finder.FlyoutWindow.UpdateLayout();await finder.FlyoutWindow.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ApplicationIdle);await Task.Delay(80);}
        Button Find(Window window,string name)=>Diagnostics.Descendants(window).OfType<Button>().First(button=>button.IsVisible&&UI.Identity(button)==name);
        void Click(Button button)=>button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        void Capture(Window window,string name)
        {
            window.UpdateLayout();foreach(double scale in new[]{1d,1.25,1.5,2d})
            {
                var image=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(window.ActualWidth*scale)),Math.Max(1,(int)Math.Ceiling(window.ActualHeight*scale)),96*scale,96*scale,PixelFormats.Pbgra32);image.Render(window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));using var file=File.Create(Path.Combine(directory,name+"-"+(int)(scale*100)+".png"));encoder.Save(file);
            }
            inventory.Add(new{name,style=app.Settings.MayFinderStyle,width=window.ActualWidth,height=window.ActualHeight,actualMonitorDpi=VisualTreeHelper.GetDpi(window).DpiScaleX,simulatedRasterScales=new[]{1,1.25,1.5,2},evidence="Isolated synthetic WPF foreground; native composition is verified by separate native fixtures."});
        }
        bool BlueDisc(string caption)
        {var button=Find(finder.FlyoutWindow,caption);return button.Content is Grid grid&&grid.Children.OfType<Border>().Any(border=>border.Width==27&&border.Background is SolidColorBrush brush&&brush.Color==Color.FromRgb(36,121,238));}
        void Radio(bool enabled){system.SetRadioFixture(RadioKind.WiFi,enabled);system.SetRadioFixture(RadioKind.Bluetooth,enabled);}
        void Notices(int count)
        {
            app.Notifications.Clear();app.Notifications.ClearHistory();for(int i=0;i<count;i++)app.Notifications.Post(new Settings{NotificationDelivery="Notch",QuietHours=false},new("test","Synthetic notice "+(i+1),"Synthetic notification body for compact layout.",null,"MayBi"),false,_=>{},DateTimeOffset.UtcNow.AddMinutes(-i));app.OpenNotifications();
        }
        try
        {
            app.Settings.ReduceMotion=true;app.ChangeSettings();bool stateColors=true,spacing=true;
            var cases=new[]{("control",""),("wifi",""),("wifi","Сети"),("bluetooth",""),("bluetooth","Устройства"),("display",""),("display","Экран"),("sound",""),("sound","Приложения"),("sound","Выходы"),("microphone",""),("language",""),("tray",""),("focus",""),("windows",""),("mirror",""),("widgets",""),("widget-cpu",""),("widget-ram",""),("widget-gpu",""),("widget-network","")};
            foreach(string style in new[]{"Glass","Dark","Light"})
            {
                app.Settings.MayFinderStyle=style;app.ChangeSettings();await Settle();Radio(true);finder.ShowPanel("control");await Settle();stateColors&=BlueDisc("Wi-Fi")&&BlueDisc("Bluetooth");
                var wifi=Find(finder.FlyoutWindow,"Wi-Fi");var bluetooth=Find(finder.FlyoutWindow,"Bluetooth");spacing&=bluetooth.PointToScreen(new Point()).Y-wifi.PointToScreen(new Point()).Y>=42;Capture(finder.FlyoutWindow,"control-radio-on-"+style);
                Radio(false);finder.ShowPanel("control");await Settle();stateColors&=!BlueDisc("Wi-Fi")&&!BlueDisc("Bluetooth");Capture(finder.FlyoutWindow,"control-radio-off-"+style);Radio(true);
                foreach(var (id,tab) in cases)
                {
                    finder.ShowPanel(id);await Settle();if(tab.Length>0){Click(Find(finder.FlyoutWindow,tab));await Settle();}
                    if(id=="bluetooth"&&tab=="Устройства"){Click(Find(finder.FlyoutWindow,"Поиск поблизости"));await Settle();}
                    Capture(finder.FlyoutWindow,id+(tab.Length>0?"-"+Array.IndexOf(cases,(id,tab)):"-overview")+"-"+style);
                }
                finder.ShowPanel("wifi");await Settle();Click(Find(finder.FlyoutWindow,"Другие сети"));await Settle();var fixtureAnchor=Find(finder.FlyoutWindow,"Guest");
                panels.WifiDetails(fixtureAnchor,new MayFinderWireless("Secure fixture","WPA3-Personal",4,"fixture-secure",false,"",true,null,"802.11ax","5 ГГц"),()=>{});await Settle();var fixtureNeighbour=Application.Current.Windows.OfType<Window>().Single(window=>window.Title=="MayFinder connection"&&window.IsVisible);Capture(fixtureNeighbour,"wifi-password-neighbour-"+style);finder.HidePanel();await Settle();
                finder.ShowPanel("wifi");await Settle();Click(Find(finder.FlyoutWindow,"Другие сети"));await Settle();fixtureAnchor=Find(finder.FlyoutWindow,"Guest");var promptBody=new StackPanel();using(var pairingPane=new MayFinderNeighbourPane(fixtureAnchor,"Pairing fixture",promptBody)){using var cancellation=new CancellationTokenSource();var prompt=panels.PairingPrompt(promptBody,pairingPane,new MayFinderPairingRequest("Synthetic device",DevicePairingKinds.ConfirmPinMatch,"123456",cancellation.Token));await Settle();Capture(pairingPane.Window,"bluetooth-pair-confirmation-"+style);cancellation.Cancel();await prompt;}
                Notices(3);await Settle();Capture(finder.NotificationWindow!,"notifications-three-"+style);finder.HidePanel();
            }
            check("Reference control radio discs distinguish true ON and OFF in all three themes",stateColors&&spacing);
            Radio(true);finder.ShowPanel("wifi");await Settle();var toggle=Diagnostics.Descendants(finder.FlyoutWindow).OfType<CheckBox>().First(value=>value.IsVisible);toggle.IsChecked=false;toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));await Settle();
            check("Wi-Fi OFF synchronizes both tab switches and removes stale connected rows without native writes",Diagnostics.Descendants(finder.FlyoutWindow).OfType<CheckBox>().All(value=>value.IsChecked==false)&&!Diagnostics.Descendants(finder.FlyoutWindow).OfType<Button>().Any(button=>button.IsVisible&&UI.Identity(button)=="Home Wi-Fi")&&panels.NativeWriteCount==writes);
            Click(Find(finder.FlyoutWindow,"Другие сети"));await Settle();Capture(finder.FlyoutWindow,"wifi-networks-off");toggle=Diagnostics.Descendants(finder.FlyoutWindow).OfType<CheckBox>().First(value=>value.IsVisible);toggle.IsChecked=true;toggle.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));await Settle();
            check("Wi-Fi ON restores actual fixture rows and uses compact switches instead of blue checkboxes",Diagnostics.Descendants(finder.FlyoutWindow).OfType<CheckBox>().All(value=>value.IsChecked==true&&value.Template.FindName("Track",value) is Border)&&Find(finder.FlyoutWindow,"Guest")!=null);
            var search=Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBox>().Single(input=>UI.Identity(input)=="Find network");var hint=Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Single(text=>text.IsVisible&&text.Text==Localization.Text("Find network"));
            var searchBounds=search.TransformToAncestor(finder.FlyoutWindow).TransformBounds(new Rect(search.RenderSize));var hintBounds=hint.TransformToAncestor(finder.FlyoutWindow).TransformBounds(new Rect(hint.RenderSize));bool searchCentered=Math.Abs(searchBounds.Y+searchBounds.Height/2-hintBounds.Y-hintBounds.Height/2)<=1&&search.VerticalContentAlignment==VerticalAlignment.Center;
            search.Text="Guest";await Settle();bool hintHidden=hint.Visibility==Visibility.Collapsed;search.Clear();await Settle();check("Network search hint is centered and yields to vertically centered typed input",searchCentered&&hintHidden&&hint.Visibility==Visibility.Visible);
            var source=Find(finder.FlyoutWindow,"Guest");panels.WifiDetails(source,new MayFinderWireless("Secure fixture","WPA3-Personal",4,"fixture-secure",false,"",true,null,"802.11ax","5 ГГц"),()=>{});await Settle();
            var neighbour=Application.Current.Windows.OfType<Window>().Single(window=>window.Title=="MayFinder connection"&&window.IsVisible);Capture(neighbour,"wifi-password-neighbour");
            var parentBounds=MayFinderWindow.ScreenBounds(finder.FlyoutWindow);var childBounds=MayFinderWindow.ScreenBounds(neighbour);
            check("Secure Wi-Fi opens an adjacent masked-password pane in the same popup family",Diagnostics.Descendants(neighbour).OfType<PasswordBox>().Count()==1&&Diagnostics.Descendants(neighbour).OfType<CheckBox>().Count()==1&&MayFinderNeighbourPane.ContainsScreenPoint(neighbour.PointToScreen(new Point(neighbour.ActualWidth/2,neighbour.ActualHeight/2)))&&!parentBounds.IsEmpty&&!childBounds.IsEmpty&&(childBounds.Left>=parentBounds.Right-1||childBounds.Right<=parentBounds.Left+1));
            neighbour.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(neighbour)!,Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});await Settle();check("Connection-pane Escape closes only the neighbour and keeps its source panel",!neighbour.IsVisible&&finder.FlyoutWindow.IsVisible);
            var pairingBody=new StackPanel();using(var pane=new MayFinderNeighbourPane(source,"Pairing fixture",pairingBody))
            {
                var body=pairingBody;bool cleaned=true;
                for(int i=0;i<2;i++){using var cancellation=new CancellationTokenSource();var pending=panels.PairingPrompt(body,pane,new MayFinderPairingRequest("Synthetic device",DevicePairingKinds.ConfirmPinMatch,"123456",cancellation.Token));await Settle();if(i==0)Capture(pane.Window,"bluetooth-pair-confirmation");cancellation.Cancel();var response=await pending;cleaned&=!response.Accepted&&body.Children.Count==0;}
                check("Pairing cancellation removes the prompt and repeated ceremonies do not accumulate controls",cleaned);
            }
            panels.WifiDetails(source,new MayFinderWireless("Cancel fixture","Открытая сеть",3,"fixture-cancel"),()=>{});await Settle();var cancelledNeighbour=Application.Current.Windows.OfType<Window>().Single(window=>window.Title=="MayFinder connection"&&window.IsVisible);finder.HidePanel();await Settle();check("Existing outside-close callback closes the parent and its connection family",!finder.FlyoutWindow.IsVisible&&!cancelledNeighbour.IsVisible);
            finder.ShowPanel("language");await Settle();var layouts=Diagnostics.Descendants(finder.FlyoutWindow).OfType<Button>().Where(button=>UI.Identity(button).StartsWith("KeyboardLayout:",StringComparison.Ordinal)).ToArray();check("Language lists only the two installed diagnostic layouts with one selected check",layouts.Length==2&&layouts.Count(button=>AutomationProperties.GetItemStatus(button)==Localization.Text("Selected"))==1&&layouts.Any(button=>AutomationProperties.GetName(button)=="RU Русский")&&layouts.Any(button=>AutomationProperties.GetName(button)=="EN English"));
            var heights=new Dictionary<int,double>();foreach(int count in new[]{0,1,3}){Notices(count);await Settle();heights[count]=finder.NotificationWindow!.ActualHeight;Capture(finder.NotificationWindow,"notifications-count-"+count);}
            check("Notifications fit zero one and three entries without the old empty fixed-height frame",heights[0]<300&&heights[1]<300&&heights[3]>heights[1]+80&&heights.Values.All(height=>height<=536));
            Click(Find(finder.NotificationWindow!,"Clear all"));await Settle();check("Notification clear preserves settings while emptying synthetic history",app.Notifications.History.Count==0&&Find(finder.NotificationWindow!,"Notification settings")!=null);
            finder.ShowPanel("sound");await Settle();Click(Find(finder.FlyoutWindow,"Приложения"));await Settle();check("Mixer translates only the canonical system-sounds session caption",Diagnostics.Descendants(finder.FlyoutWindow).OfType<TextBlock>().Any(text=>text.Text==Localization.Text("System sounds")));
            check("Reference views and synthetic radio pairing and notification actions perform zero native writes",panels.NativeWriteCount==writes);
        }
        finally
        {
            finder.HidePanel();system.SetRadioFixture(RadioKind.WiFi,null);system.SetRadioFixture(RadioKind.Bluetooth,null);app.Notifications.Clear();app.Notifications.ClearHistory();app.Settings.MayFinderStyle=originalStyle;app.Settings.ReduceMotion=originalMotion;app.ChangeSettings();Motion.Configure(app.Settings);await Settle();File.WriteAllText(Path.Combine(directory,"coverage.json"),JsonSerializer.Serialize(inventory,new JsonSerializerOptions{WriteIndented=true}));
        }
    }
}
