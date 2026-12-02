using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MayBi;
internal static class MayFinderControlDiagnostics
{
    internal static async Task Run(App app,MayFinderWindow finder,string directory,Action<string,bool> check)
    {
        // Refuse a live finder before exercising any native-action callbacks.
        var panels=typeof(MayFinderWindow).GetField("panels",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(finder) as MayFinderPanels;
        if(panels?.Diagnostics!=true)throw new InvalidOperationException("MayFinder control diagnostics require a synthetic diagnostic finder.");
        Directory.CreateDirectory(directory);var window=finder.FlyoutWindow;int initialWrites=panels.NativeWriteCount;
        finder.ShowPanel("control");await Settle(window);Capture(window,directory,"controls-control-overview");
        check("Control center has two connection rows and inline microphone",FindButton(window,"Wi-Fi")!=null && FindButton(window,"Bluetooth")!=null && Descendants(window).OfType<Button>().Any(b=>b.IsVisible && (b.ToolTip?.ToString()??"").Contains("Микрофон",StringComparison.Ordinal)));
        check("Control center has real slider fixtures",Visible<Slider>(window).Count()==2);
        var windowsIcon=FindButton(window,"Окна");var projectionIcon=FindButton(window,"Проекция");
        check("Control center windows and projection have distinct vector icons",windowsIcon!=null&&projectionIcon!=null&&Descendants(windowsIcon).OfType<System.Windows.Shapes.Path>().FirstOrDefault()?.Data.ToString()!=Descendants(projectionIcon).OfType<System.Windows.Shapes.Path>().FirstOrDefault()?.Data.ToString());
        var matrix=new[]{("wifi",new[]{"Обзор","Сети"}), ("bluetooth",new[]{"Обзор","Устройства"}), ("display",new[]{"Обзор","Экран","Расположение"}), ("microphone",new[]{"Обзор","Устройства"}), ("sound",new[]{"Обзор","Приложения","Выходы"})};
        foreach(var (panel,tabs) in matrix)
        {
            finder.ShowPanel(panel);await Settle(window);var fingerprints=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<tabs.Length;i++)
            {
                var tab=FindButton(window,tabs[i]);check(panel+" local tab exists: "+tabs[i],tab!=null);if(tab==null)continue;
                Click(tab);await Settle(window);var visibleText=string.Join("|",Visible<TextBlock>(window).Select(t=>t.Text));fingerprints.Add(visibleText);
                string name=$"controls-{panel}-tab-{i}";Capture(window,directory,name);
                check(panel+" tab content visible: "+tabs[i],Visible<Control>(window).Any() && visibleText.Length>12);
                check(panel+" tab interactive controls fit horizontally: "+tabs[i],Visible<Control>(window).Where(c=>c is Button or ComboBox or Slider).All(c=>Fits(window,c)));
                if(panel=="wifi" && i==1)check("Wi-Fi networks tab contains secured and open fixtures",visibleText.Contains("WPA2",StringComparison.Ordinal) && visibleText.Contains("Открытая сеть",StringComparison.Ordinal));
                if(panel=="bluetooth" && i==1)check("Bluetooth devices tab distinguishes connected and paired",visibleText.Contains("Подключено",StringComparison.Ordinal) && visibleText.Contains("Сопряжено",StringComparison.Ordinal));
                if(panel=="display" && i==0)
                {
                    var hdr=Visible<CheckBox>(window).FirstOrDefault(c=>UI.Identity(c)=="HDR");check("Display overview contains supported inline HDR and current scale",hdr!=null && visibleText.Contains("Масштаб интерфейса",StringComparison.Ordinal));
                    CheckDisclosure(window,"Тема Windows и ночной свет",()=>Visible<TextBlock>(window).Any(t=>t.Text.StartsWith("Переключение темы",StringComparison.Ordinal)),check);
                    if(hdr!=null){hdr.IsChecked=true;hdr.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,hdr));await Settle(window);}
                    check("Diagnostic HDR callback is blocked and reloads actual fixture state",Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение HDR отключено",StringComparison.Ordinal)) && Visible<CheckBox>(window).FirstOrDefault(c=>UI.Identity(c)=="HDR")?.IsChecked==false);
                }
                if(panel=="display" && i==1)
                {
                    check("Display tab enumerates fixture monitor modes and orientation",Visible<ComboBox>(window).Count()==3 && Visible<ComboBox>(window).All(c=>c.Items.Count>0));
                    CheckDisclosure(window,"Масштаб интерфейса",()=>Visible<TextBlock>(window).Any(t=>t.Text.StartsWith("Текущий масштаб показан",StringComparison.Ordinal)),check);
                    Click(FindButton(window,"Проверить режим на 15 секунд"));await Settle(window);
                    check("Diagnostic mode preview reports disabled instead of applying hardware",Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение режима отключено",StringComparison.Ordinal)) && FindButton(window,"Сохранить новый режим")==null);
                }
                if(panel=="display" && i==2)
                {
                    var monitor=Visible<ComboBox>(window).FirstOrDefault(c=>UI.Identity(c)=="Display monitor");if(monitor!=null)monitor.SelectedIndex=1;await Settle(window);
                    var placement=FindButton(window,"Проверить расположение на 15 секунд");check("Additional display has an inline relative placement preview",placement?.IsEnabled==true && Visible<ComboBox>(window).Count()==3);
                    Click(placement);await Settle(window);check("Diagnostic display placement is blocked without confirmation",Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение расположения отключено",StringComparison.Ordinal)) && FindButton(window,"Сохранить новый режим")==null);
                }
                if((panel=="sound" && i==2)||(panel=="microphone" && i==1))check(panel+" device tab distinguishes the real default fixture from the alternative endpoint",Visible<TextBlock>(window).Any(t=>t.Text=="По умолчанию")&&Visible<TextBlock>(window).Any(t=>t.Text=="Сделать основным"));
                if(panel=="sound" && i==1)check("Sound applications tab contains fixture application and level",visibleText.Contains("Музыка",StringComparison.Ordinal) && Visible<Slider>(window).Any());
                if((panel=="sound" || panel=="microphone") && i==0)
                {
                    CheckDisclosure(window,"Формат общего микшера",()=>Visible<TextBlock>(window).Any(t=>t.Text.Contains("48 000 Гц",StringComparison.Ordinal)),check);
                    CheckDisclosure(window,microphoneLabel(panel),()=>Visible<TextBlock>(window).Any(t=>t.Text.StartsWith(panel=="microphone"?"Доступ MayBi к микрофону разрешён":"Пространственный звук поддерживается",StringComparison.Ordinal)),check);
                    check(panel+" has discoverable audio format and capability headings",visibleText.Contains("Формат общего микшера",StringComparison.Ordinal) && visibleText.Contains(microphoneLabel(panel),StringComparison.Ordinal));
                    foreach(var disclosure in Visible<Expander>(window))disclosure.IsExpanded=true;
                    await Settle(window);Capture(window,directory,$"controls-{panel}-details-expanded");
                    check(panel+" expanded audio details reveal the truthful format and capability status",Visible<TextBlock>(window).Any(t=>t.Text.Contains("48 000 Гц",StringComparison.Ordinal)) && Visible<TextBlock>(window).Any(t=>t.Text.Contains(panel=="microphone"?"разрешён":"сейчас выключен",StringComparison.Ordinal)));
                    foreach(var disclosure in Visible<Expander>(window))disclosure.IsExpanded=false;
                    await Settle(window);
                    check(panel+" sliders have accessible role names",Visible<Slider>(window).All(s=>!string.IsNullOrWhiteSpace(UI.Identity(s)) && UI.Identity(s)!="Уровень"));
                    check(panel+" contains no Windows Settings redirect",FindButton(window,"Параметры звука")==null && FindButton(window,"Параметры пространственного звука")==null);
                }
            }
            check(panel+" local tabs produce distinct content",fingerprints.Count==tabs.Length);
        }
        finder.ShowPanel("bluetooth");await Settle(window);
        Click(FindButton(window,"Наушники"));await Task.Delay(180);
        var batteryWindow=app.Windows.OfType<Window>().FirstOrDefault(item=>item.IsVisible&&item.Title=="MayFinder connection");
        if(batteryWindow!=null)
        {
            await Settle(batteryWindow);
            var enabled=Visible<CheckBox>(batteryWindow).SingleOrDefault(c=>UI.Identity(c)=="Low battery reminder");
            check("Bluetooth details show the exact synthetic Windows battery level before enabling a reminder",enabled?.IsEnabled==true&&Visible<ProgressBar>(batteryWindow).Any(bar=>UI.Identity(bar)=="Current peripheral battery level"&&bar.Value==72));
            if(enabled!=null)enabled.IsChecked=true;
            batteryWindow.UpdateLayout();
            var threshold=Visible<Slider>(batteryWindow).SingleOrDefault(slider=>UI.Identity(slider)=="Battery reminder threshold");
            if(threshold!=null)threshold.Value=30;
            Click(FindButton(batteryWindow,"Save battery reminder"));
            check("Bluetooth threshold preview updates to the selected limit and saves only in isolated memory",threshold?.Value==30&&Visible<TextBlock>(batteryWindow).Any(label=>label.Text==Localization.Format("Alerts when charge drops to {0}%. Repeats after charge recovers to {1}%.",30,35))&&
                Visible<TextBlock>(batteryWindow).Any(label=>label.Text==Localization.Text("Battery reminder saved."))&&
                !File.Exists(Path.Combine(app.Store.DirectoryPath,"peripheral-battery.json"))&&panels.NativeWriteCount==initialWrites);
            Capture(batteryWindow,directory,"bluetooth-battery-reminder");
            Click(FindButton(batteryWindow,"Back"));await Task.Delay(180);
        }
        else check("Bluetooth synthetic neighbour has a native battery settings window",false);
        Click(FindButton(window,"Устройства"));await Settle(window);
        Click(FindButton(window,"Клавиатура"));await Task.Delay(180);
        var unknownWindow=app.Windows.OfType<Window>().FirstOrDefault(item=>item.IsVisible&&item.Title=="MayFinder connection");
        check("A device without a reported battery has a clear unavailable state and cannot enable a reminder",unknownWindow!=null&&
            Visible<TextBlock>(unknownWindow).Any(label=>label.Text==Localization.Text("Windows has no current battery reading for this device."))&&
            Visible<CheckBox>(unknownWindow).Any(c=>UI.Identity(c)=="Low battery reminder"&&!c.IsEnabled)&&!Visible<ProgressBar>(unknownWindow).Any());
        finder.ShowPanel("windows");await Settle(window);Capture(window,directory,"controls-windows-inline");
        var snap=Visible<CheckBox>(window).FirstOrDefault(c=>UI.Identity(c)=="Привязка окон");
        check("Windows panel exposes inline snap preference and explicit target title",snap!=null&&Visible<TextBlock>(window).Any(t=>t.Text=="Пример приложения")&&FindButton(window,"Открыть параметры Windows")==null);
        if(snap!=null){snap.IsChecked=false;snap.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,snap));}
        check("Diagnostic snap preference remains unchanged without OS writes",snap?.IsChecked==true&&Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение привязки отключено",StringComparison.Ordinal)));
        foreach(string action in new[]{"Левая половина","Правая половина","Развернуть","Восстановить"})
        {
            var button=FindButton(window,action);check("Inline window action is available: "+action,button?.IsEnabled==true);
            Click(button);check("Diagnostic window action is guarded: "+action,Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение окна отключено",StringComparison.Ordinal))&&panels.NativeWriteCount==initialWrites);
        }
        check("Windows interactive controls fit horizontally",Visible<Button>(window).All(button=>Fits(window,button)));
        finder.ShowPanel("mirror");await Settle(window);Capture(window,directory,"controls-projection-inline");
        check("Projection panel contains native modes without Settings redirect",FindButton(window,"Открыть параметры Windows")==null&&Visible<TextBlock>(window).Any(t=>t.Text.Contains("2 активных экрана",StringComparison.Ordinal)));
        foreach(string mode in new[]{"Только экран компьютера","Дублировать","Расширить","Только второй экран"})
        {
            var button=FindButton(window,mode);check("Inline projection mode is available: "+mode,button?.IsEnabled==true);
            Click(button);check("Diagnostic projection callback makes no display change: "+mode,Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменение проекции отключено",StringComparison.Ordinal))&&FindButton(window,"Сохранить проекцию")==null&&panels.NativeWriteCount==initialWrites);
        }
        check("Projection interactive controls fit horizontally",Visible<Button>(window).All(button=>Fits(window,button)));
        finder.ShowPanel("microphone");await Settle(window);var meter=Visible<ProgressBar>(window).SingleOrDefault();Click(FindButton(window,"Проверить уровень · 8 секунд"));await Task.Delay(60);
        check("Explicit diagnostic microphone meter shows fixture without opening hardware",meter?.Value==42);
        await Task.Delay(1550);check("Diagnostic microphone meter returns to baseline",meter?.Value==0 && Visible<TextBlock>(window).Any(t=>t.Text=="Проверка завершена"));
        var defaultButton=FindButton(window,"Использовать по умолчанию");Click(defaultButton);await Settle(window);
        check("Diagnostic default-device callback reports blocked native change",Visible<TextBlock>(window).Any(t=>t.Text.Contains("изменения отключены",StringComparison.Ordinal)));
        var slider=Visible<Slider>(window).FirstOrDefault();if(slider!=null){slider.Value=73;slider.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=UIElement.PreviewMouseLeftButtonUpEvent});}
        check("Diagnostic level callback does not write OS",panels.NativeWriteCount==initialWrites);
        if(slider!=null && PresentationSource.FromVisual(window) is {} source)
        {
            slider.Value=31;slider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,Key.PageDown){RoutedEvent=UIElement.PreviewKeyUpEvent});
            check("PageDown commits the diagnostic slider through its guarded callback",slider.Value==65 && panels.NativeWriteCount==initialWrites);
            slider.Value=79;slider.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,source,Environment.TickCount,Key.PageUp){RoutedEvent=UIElement.PreviewKeyUpEvent});
            check("PageUp commits the diagnostic slider through its guarded callback",slider.Value==65 && panels.NativeWriteCount==initialWrites);
        }
        var guarded=new MayFinderSystem(true);int spyCalls=0;bool accepted=guarded.Write(()=>spyCalls++);check("Diagnostic write gate refuses injected native writer",!accepted && spyCalls==0 && guarded.NativeWriteCount==0);
        check("All control construction, tabs and callbacks caused zero native writes",panels.NativeWriteCount==initialWrites);finder.HidePanel();
    }
    private static void CheckDisclosure(Window window,string caption,Func<bool> contentVisible,Action<string,bool> check)
    {
        var disclosure=Visible<Expander>(window).FirstOrDefault(e=>UI.Identity(e)==caption);
        check(caption+" is collapsed by default with hidden detail content",disclosure!=null && !disclosure.IsExpanded && !contentVisible());
        if(disclosure==null)return;
        var peer=UIElementAutomationPeer.CreatePeerForElement(disclosure);
        var provider=peer?.GetPattern(PatternInterface.ExpandCollapse) as IExpandCollapseProvider;
        check(caption+" exposes native accessible ExpandCollapse",provider?.ExpandCollapseState==ExpandCollapseState.Collapsed);
        disclosure.ApplyTemplate();var header=disclosure.Template.FindName("PART_Header",disclosure) as ToggleButton;
        // Exercise ToggleButton's actual click handler, including its binding,
        // rather than setting IsExpanded directly or raising an inert Click event.
        if(header!=null)typeof(ToggleButton).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(header,null);
        window.UpdateLayout();
        check(caption+" header click expands detail content",disclosure.IsExpanded && contentVisible() && provider?.ExpandCollapseState==ExpandCollapseState.Expanded);
        provider?.Collapse();window.UpdateLayout();
        check(caption+" accessible collapse hides detail content again",!disclosure.IsExpanded && !contentVisible());
    }
    private static string microphoneLabel(string panel)=>panel=="microphone"?"Доступ к микрофону":"Пространственный звук";
    private static async Task Settle(Window window)
    {
        window.UpdateLayout();for(int i=0;i<30;i++){await Task.Delay(50);window.UpdateLayout();if(!Visible<TextBlock>(window).Any(t=>t.Text.StartsWith("Загрузка устройств",StringComparison.Ordinal)||t.Text.StartsWith("Проверка монитора",StringComparison.Ordinal)||t.Text.StartsWith("Поиск сетей",StringComparison.Ordinal)||t.Text.StartsWith("Чтение формата",StringComparison.Ordinal)||t.Text.StartsWith("Чтение яркости",StringComparison.Ordinal)))break;}
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        yield return root;for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)foreach(var child in Descendants(VisualTreeHelper.GetChild(root,i)))yield return child;
    }
    private static IEnumerable<T> Visible<T>(DependencyObject root) where T:FrameworkElement=>Descendants(root).OfType<T>().Where(e=>e.IsVisible && e.ActualWidth>0 && e.ActualHeight>0);
    private static Button? FindButton(Window window,string caption)=>Visible<Button>(window).FirstOrDefault(b=>UI.Identity(b)==caption)??Visible<Button>(window).FirstOrDefault(b=>Descendants(b).OfType<TextBlock>().Any(t=>t.Text==caption));
    private static void Click(Button? button){button?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent,button));}
    private static bool Fits(Window window,FrameworkElement element)
    {
        var bounds=element.TransformToAncestor(window).TransformBounds(new Rect(0,0,element.ActualWidth,element.ActualHeight));return bounds.Left>=-4 && bounds.Right<=window.ActualWidth+4;
    }
    private static void Capture(Window window,string directory,string name)
    {
        window.UpdateLayout();var dpi=VisualTreeHelper.GetDpi(window);var bitmap=new RenderTargetBitmap(Math.Max(1,(int)Math.Ceiling(window.ActualWidth*dpi.DpiScaleX)),Math.Max(1,(int)Math.Ceiling(window.ActualHeight*dpi.DpiScaleY)),dpi.PixelsPerInchX,dpi.PixelsPerInchY,PixelFormats.Pbgra32);bitmap.Render(window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(Path.Combine(directory,name+".png"));encoder.Save(stream);
    }
}
