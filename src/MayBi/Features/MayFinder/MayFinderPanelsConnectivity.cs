using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Panel=System.Windows.Controls.Panel;

namespace MayBi;

internal sealed partial class MayFinderPanels
{
    private static Button DeviceRow(string icon,string name,string detail,bool selected,Action<Button> click)
    {
        Button? button=null;button=Button("",()=>click(button!));UI.Named(button,name);button.Background=selected?MayFinderAppearance.Tile:Brushes.Transparent;button.Padding=new(8,7,8,7);button.Margin=new(0,1,0,2);button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var row=new Grid();row.ColumnDefinitions.Add(new(){Width=new GridLength(20)});row.ColumnDefinitions.Add(new(){Width=new GridLength(9)});row.ColumnDefinitions.Add(new());row.ColumnDefinitions.Add(new(){Width=new GridLength(17)});
        row.Children.Add(Symbol(icon,17));var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var title=Text(name,12);title.Margin=new(0);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.FontWeight=FontWeights.Medium;labels.Children.Add(title);
        if(detail.Length>0){var subtitle=Text(detail,11,true);subtitle.Margin=new(0,3,0,0);subtitle.TextWrapping=TextWrapping.NoWrap;subtitle.TextTrimming=TextTrimming.CharacterEllipsis;labels.Children.Add(subtitle);}Grid.SetColumn(labels,2);row.Children.Add(labels);var arrow=Symbol(selected?"check":"chevron-right",13);Grid.SetColumn(arrow,3);row.Children.Add(arrow);button.Content=row;button.ToolTip=name+(detail.Length>0?"\n"+detail:"");return button;
    }
    private static (Grid View,TextBox Input) SearchField(string caption)
    {
        var input=UI.Input(caption,"");input.Padding=new(28,7,8,7);input.Margin=new(0);input.MinHeight=32;input.Background=MayFinderAppearance.Tile;input.VerticalContentAlignment=VerticalAlignment.Center;
        var view=new Grid();view.Children.Add(input);var icon=Symbol("search",14);icon.Margin=new(9,0,0,0);icon.HorizontalAlignment=HorizontalAlignment.Left;icon.IsHitTestVisible=false;view.Children.Add(icon);
        var hint=Text(Localization.Text(caption),11,true);hint.Margin=new(29,0,4,0);hint.VerticalAlignment=VerticalAlignment.Center;hint.IsHitTestVisible=false;view.Children.Add(hint);input.TextChanged+=(_,_)=>hint.Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Collapsed;return(view,input);
    }
    private void OpenNeighbour(FrameworkElement anchor,string title,FrameworkElement body){neighbour?.Dispose();neighbour=new(anchor,title,body);}
    private void RadioLines(RadioKind kind,TextBlock status,Action<MayFinderRadio> observed,params Panel[] roots)
    {
        string name=kind==RadioKind.WiFi?"Wi-Fi":"Bluetooth";var toggles=new System.Collections.Generic.List<CheckBox>();
        void Apply(MayFinderRadio state){foreach(var toggle in toggles){toggle.IsChecked=state.Enabled;toggle.IsEnabled=state.Available&&(state.CanChange||system.Diagnostics);}observed(state);if(!state.Available)status.Text=state.Status;}
        void Change(bool enabled)
        {
            foreach(var toggle in toggles)toggle.IsEnabled=false;
            Run(async()=>{var result=await system.SetRadio(kind,enabled);var actual=await system.RadioInfo(kind);return(result,actual);},value=>{Apply(value.actual);if(!value.result.Success)status.Text=value.result.Message;},status);
        }
        foreach(var root in roots){var toggle=CompactToggle(name,false,Change);toggle.IsEnabled=false;toggles.Add(toggle);root.Children.Add(ToggleLine(name,toggle));}
        Run(()=>system.RadioInfo(kind),Apply,status);
    }
    private void Wifi(Panel p)
    {
        var overview=new StackPanel();var networksPage=new StackPanel();var wired=new StackPanel();var current=new StackPanel();var list=new StackPanel();var status=Text("",11,true);MayFinderWireless[] items=[];bool scanned=false,radioEnabled=false;
        var toolbar=new Grid{Margin=new(0,0,0,5)};toolbar.ColumnDefinitions.Add(new());toolbar.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var search=SearchField("Find network");toolbar.Children.Add(search.View);
        Button? refresh=null;refresh=Icons.Button("reset","Refresh networks",()=>Refresh(),false,30);refresh.Margin=new(5,0,0,0);refresh.Background=Brushes.Transparent;refresh.Content=Symbol("reset",15);Grid.SetColumn(refresh,1);toolbar.Children.Add(refresh);
        Action<bool>? select=null;
        void Rows()
        {
            list.Children.Clear();foreach(var item in items.Where(value=>value.Name.Contains(search.Input.Text,StringComparison.CurrentCultureIgnoreCase)))
            {var saved=item;list.Children.Add(DeviceRow("wifi",item.Name,string.Join(" · ",new[]{item.Band,item.Security,item.Connected?"подключено":""}.Where(value=>value.Length>0)),item.Connected,anchor=>WifiDetails(anchor,saved,Refresh)));}
            if(list.Children.Count==0)list.Children.Add(Text(!radioEnabled?"Wi-Fi выключен":scanned?"Сети не найдены":"Поиск сетей…",11,true));
        }
        void Current()
        {
            current.Children.Clear();var connected=items.FirstOrDefault(item=>item.Connected);
            if(connected==null){current.Children.Add(Text(radioEnabled?"Wi-Fi не подключён":"Wi-Fi выключен",11,true));return;}
            var card=new StackPanel();card.Children.Add(DeviceRow("wifi",connected.Name,"Подключено"+(connected.Band.Length>0?" · "+connected.Band:""),true,anchor=>WifiDetails(anchor,connected,Refresh)));
            var signal=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(5,3,4,3)};signal.Children.Add(Symbol("wifi",12));var strength=Text(connected.Bars>=4?"Сильный сигнал":connected.Bars>=2?"Средний сигнал":"Слабый сигнал",11,true);strength.Margin=new(5,0,8,0);signal.Children.Add(strength);signal.Children.Add(Symbol("lock",12));var security=Text(connected.Security,11,true);security.Margin=new(5,0,0,0);signal.Children.Add(security);card.Children.Add(signal);
            var details=InlineAction("info","Детали сети",()=>{});details.Click+=(_,_)=>WifiDetails(details,connected,Refresh);card.Children.Add(details);current.Children.Add(Card(card));
        }
        void Refresh()
        {
            if(refresh is not Button button)return;if(!radioEnabled){status.Text="Wi-Fi выключен";return;}scanned=true;button.IsEnabled=false;status.Text="Поиск сетей…";var cancellation=lifetime.Token;
            Run(async()=>{try{return await system.Wifi(cancellation);}finally{if(!cancellation.IsCancellationRequested)button.IsEnabled=radioEnabled;}},values=>{if(!radioEnabled)return;items=values;int n=values.Length,d=n%10,h=n%100;status.Text=n+(d==1&&h!=11?" сеть":d is >=2 and <=4&&(h<12||h>14)?" сети":" сетей")+" поблизости";Rows();Current();},status);
        }
        select=LocalTabs(p,"Сети",overview,networksPage,()=>{if(!scanned)Refresh();});overview.Children.Add(wired);networksPage.Children.Add(toolbar);
        RadioLines(RadioKind.WiFi,status,state=>{radioEnabled=state.Available&&state.Enabled;if(refresh!=null)refresh.IsEnabled=radioEnabled;if(!radioEnabled){scanned=false;items=[];Rows();Current();status.Text=state.Status;}else if(!scanned)Refresh();},overview,networksPage);overview.Children.Add(current);
        overview.Children.Add(IconRow("mixer","Другие сети",null,()=>select?.Invoke(true)));networksPage.Children.Add(list);p.Children.Add(status);search.Input.TextChanged+=(_,_)=>Rows();
        Run(()=>Task.Run(system.Networks),connections=>
        {
            wired.Children.Clear();foreach(var connection in connections.Where(value=>value.Kind!="Wi-Fi"))
            {
                var body=new StackPanel();var heading=new Grid{Margin=new(1,1,1,5)};heading.ColumnDefinitions.Add(new(){Width=new GridLength(21)});heading.ColumnDefinitions.Add(new());heading.Children.Add(Symbol("ethernet",15));var labels=new StackPanel();var name=Text(connection.Name,12);name.FontWeight=FontWeights.SemiBold;name.Margin=new(0);labels.Children.Add(name);var state=Text("Подключён",11,true);state.Margin=new(0,3,0,0);labels.Children.Add(state);Grid.SetColumn(labels,1);heading.Children.Add(labels);body.Children.Add(heading);
                var ip=new Grid();ip.ColumnDefinitions.Add(new());ip.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var address=Text(connection.Address,11,true);address.FontFamily=new FontFamily("Consolas");address.Margin=new(3,0,0,0);address.VerticalAlignment=VerticalAlignment.Center;ip.Children.Add(address);
                var copy=InlineAction("copy","Копировать IP",()=>{if(system.Diagnostics){status.Text="Диагностика: копирование отключено";return;}try{system.Write(()=>Clipboard.SetText(connection.Address));status.Text="IP-адрес скопирован";}catch(Exception error){status.Text=error.Message;}});Grid.SetColumn(copy,1);ip.Children.Add(copy);body.Children.Add(ip);wired.Children.Add(Card(body));
            }
        },status);
    }
    internal void WifiDetails(FrameworkElement anchor,MayFinderWireless item,Action refresh)
    {
        var body=new StackPanel();body.Children.Add(Text(item.Connected?"Подключено":"Доступно для подключения",11,true));body.Children.Add(Text(string.Join(" · ",new[]{item.Band,item.Security,item.Protocol}.Where(value=>value.Length>0)),11,true));
        if(item.Ipv4.Length>0)body.Children.Add(Text("IPv4 · "+item.Ipv4,11));var status=Text("",11,true);
        PasswordBox? password=null;CheckBox? automatic=null;
        if(!item.Connected&&item.RequiresPassword)
        {
            body.Children.Add(Text("Пароль сети",11,true));password=new PasswordBox{Height=34,Padding=new(8,5,8,5),Margin=new(0,3,0,7),Background=MayFinderAppearance.Tile,Foreground=MayFinderAppearance.Ink,BorderBrush=MayFinderAppearance.Line};UI.Named(password,"Пароль сети");body.Children.Add(password);
        }
        if(!item.Connected){automatic=CompactToggle("Подключаться автоматически",item.AutoConnect??true,_=>{});body.Children.Add(ToggleLine("Подключаться автоматически",automatic));}
        var action=BorderedAction(item.Connected?"disconnect":"wifi",item.Connected?"Отключиться":"Подключиться",()=>{});action.IsEnabled=item.Connected||item.CanConnect;
        action.Click+=async(_,_)=>
        {
            var pane=neighbour;if(pane==null||pane.IsClosed)return;action.IsEnabled=false;status.Text=item.Connected?"Отключение…":"Подключение…";var cancellation=lifetime.Token;
            try{var result=item.Connected?await system.DisconnectWifi(item.Id,cancellation):await system.ConnectWifi(item.Id,password?.Password,automatic?.IsChecked==true,cancellation);
            if(cancellation.IsCancellationRequested||pane.IsClosed)return;status.Text=result.Message;if(result.Success){pane.Dispose();refresh();}}
            catch(OperationCanceledException){}catch(Exception){if(!cancellation.IsCancellationRequested&&!pane.IsClosed)status.Text=Localization.Text("Could not change the Wi-Fi connection.");}
            finally{password?.Clear();if(!cancellation.IsCancellationRequested&&!pane.IsClosed)action.IsEnabled=true;}
        };
        body.Children.Add(action);if(!item.Connected&&!item.CanConnect)body.Children.Add(Text("Для этой сети нужен профиль проверки подлинности Windows.",11,true));body.Children.Add(status);OpenNeighbour(anchor,item.Name,body);
    }
    private void Bluetooth(Panel p)
    {
        var overview=new StackPanel();var devicesPage=new StackPanel();var overviewList=new StackPanel();var saved=new StackPanel();var nearby=new StackPanel();var status=Text("",11,true);var count=Text("",11,true);bool looking=false,radioEnabled=false,readDevices=false,loading=false;
        void Detail(FrameworkElement anchor,MayFinderBluetooth item)
        {
            var body=new StackPanel();var stateText=Text(item.State,12);body.Children.Add(stateText);var resultText=Text("",11,true);bool stillPresent=true;
            var batteryPane=new ContentControl{HorizontalContentAlignment=HorizontalAlignment.Stretch};
            var action=BorderedAction(item.Connected?"disconnect":"bluetooth",item.Connected?"Отключить":item.Paired?"Подключить":"Сопряжение",()=>{});action.IsEnabled=item.Connected?item.CanDisconnect:item.Paired?item.CanConnect:item.CanPair;
            var help=Text("",11,true);body.Children.Add(help);
            void PaintAction()
            {
                string caption=item.Connected?"Отключить":item.Paired?"Подключить":"Сопряжение";var painted=BorderedAction(item.Connected?"disconnect":"bluetooth",caption,()=>{});var content=painted.Content;painted.Content=null;action.Content=content;UI.Named(action,caption);
                action.IsEnabled=stillPresent&&(item.Connected?item.CanDisconnect:item.Paired?item.CanConnect:item.CanPair);stateText.Text=item.State;
                help.Text=action.IsEnabled?"":!stillPresent?"Устройство больше недоступно. Повтори поиск.":item.Connected?"Драйвер этого устройства не предоставляет отключение из приложения.":"Подключение управляется самим устройством или его приложением.";help.Visibility=help.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
                batteryPane.Content=item.Paired&&stillPresent?PeripheralBatteryEditor(item):null;
            }
            PaintAction();
            action.Click+=async(_,_)=>
            {
                var pane=neighbour;if(pane==null||pane.IsClosed)return;action.IsEnabled=false;var cancellation=lifetime.Token;bool pairing=!item.Connected&&!item.Paired;if(pairing)pairingOperations++;resultText.Text=item.Connected?"Отключение…":item.Paired?"Подключение…":"Сопряжение…";
                try{var result=item.Connected?await system.DisconnectBluetooth(item.Id,cancellation):item.Paired?await system.ConnectBluetooth(item.Id,cancellation):await system.PairBluetooth(item.Id,request=>PairingPrompt(body,pane,request),cancellation);
                if(cancellation.IsCancellationRequested||pane.IsClosed)return;resultText.Text=result.Message;
                var fresh=await system.Bluetooth(false,cancellation);if(cancellation.IsCancellationRequested||pane.IsClosed)return;Render(fresh);var updated=fresh.FirstOrDefault(value=>value.Id==item.Id);stillPresent=updated!=null;if(updated!=null)item=updated;}
                catch(OperationCanceledException){}catch(Exception error){if(!cancellation.IsCancellationRequested&&!pane.IsClosed)resultText.Text="Не удалось изменить подключение: "+error.Message;}
                finally{if(pairing)pairingOperations--;if(!cancellation.IsCancellationRequested&&!pane.IsClosed)PaintAction();}
            };body.Children.Add(action);body.Children.Add(resultText);body.Children.Add(batteryPane);OpenNeighbour(anchor,item.Name,body);
        }
        void Render(MayFinderBluetooth[] values)
        {
            saved.Children.Clear();nearby.Children.Clear();overviewList.Children.Clear();count.Text=values.Count(value=>value.Paired).ToString();
            foreach(var item in values)
            {
                string icon=item.Kind is "Phone"?"phone":item.Kind is "Audio"?"headphones":item.Kind is "Peripheral"?"keyboard":"bluetooth";string subtitle=item.State+(item.Battery is int battery?" · "+battery+"%":"");
                (item.Paired?saved:nearby).Children.Add(DeviceRow(icon,item.Name,subtitle,item.Connected,anchor=>Detail(anchor,item)));if(item.Connected)overviewList.Children.Add(DeviceRow(icon,item.Name,subtitle,true,anchor=>Detail(anchor,item)));
            }
            if(saved.Children.Count==0)saved.Children.Add(Text("Сопряжённых устройств нет",11,true));if(overviewList.Children.Count==0)overviewList.Children.Add(Text("Подключённых устройств нет",11,true));if(looking&&nearby.Children.Count==0)nearby.Children.Add(Text("Устройства поблизости не найдены",11,true));
        }
        void Refresh(bool search){if(!radioEnabled){status.Text="Bluetooth выключен";return;}if(loading)return;loading=true;looking|=search;status.Text=search?"Поиск устройств…":"Загрузка устройств…";Run(async()=>{try{return await system.Bluetooth(search,lifetime.Token);}finally{loading=false;}},values=>{if(!radioEnabled)return;Render(values);status.Text=search?"Поиск завершён":"";},status);}
        LocalTabs(p,"Устройства",overview,devicesPage);RadioLines(RadioKind.Bluetooth,status,state=>{radioEnabled=state.Available&&state.Enabled;if(!radioEnabled){readDevices=false;saved.Children.Clear();nearby.Children.Clear();overviewList.Children.Clear();overviewList.Children.Add(Text(state.Status,11,true));count.Text="0";status.Text=state.Status;}else if(!readDevices){readDevices=true;Refresh(false);}},overview,devicesPage);overview.Children.Add(Card(overviewList));
        var savedHeading=new DockPanel{Margin=new(1,0,1,5)};DockPanel.SetDock(count,Dock.Right);savedHeading.Children.Add(count);savedHeading.Children.Add(Text("Сохранённые",11,true));Add(devicesPage,savedHeading,saved);
        devicesPage.Children.Add(new Border{Height=.7,Background=MayFinderAppearance.Line,Margin=new(0,9,0,8)});devicesPage.Children.Add(IconRow("reset","Поиск поблизости",null,()=>Refresh(true)));devicesPage.Children.Add(nearby);p.Children.Add(status);
    }
    internal async Task<MayFinderPairingResponse> PairingPrompt(Panel body,MayFinderNeighbourPane pane,MayFinderPairingRequest request)
    {
        if(pane.IsClosed||request.Cancellation.IsCancellationRequested)return new(false);
        var prompt=new StackPanel();prompt.Children.Add(Text(request.Kind==DevicePairingKinds.ConfirmPinMatch?"Код на обоих устройствах должен совпадать.":request.Kind==DevicePairingKinds.DisplayPin?"Введите этот код на подключаемом устройстве.":"Подтвердите сопряжение с устройством.",11));if(request.Pin.Length>0)prompt.Children.Add(Text(request.Pin,20));
        TextBox? pin=null;if(request.Kind==DevicePairingKinds.ProvidePin){pin=UI.Input("Pairing code","");prompt.Children.Add(pin);}
        var completion=new TaskCompletionSource<MayFinderPairingResponse>(TaskCreationOptions.RunContinuationsAsynchronously);void Cancel()=>completion.TrySetResult(new(false));pane.Closed+=Cancel;
        var accept=BorderedAction("check","Подтвердить",()=>completion.TrySetResult(new(true,pin?.Text??"")));if(pin!=null){accept.IsEnabled=false;pin.TextChanged+=(_,_)=>accept.IsEnabled=!string.IsNullOrWhiteSpace(pin.Text);}prompt.Children.Add(accept);prompt.Children.Add(Button("Отмена",Cancel));body.Children.Add(prompt);
        using var cancelled=request.Cancellation.Register(Cancel);try{return await completion.Task;}finally{pane.Closed-=Cancel;body.Children.Remove(prompt);}
    }
}
