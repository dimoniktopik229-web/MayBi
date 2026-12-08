using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private sealed class NetworkView
    {
        internal readonly ComboBox Adapters=MayFinderDevicePicker.Create("Network adapter","Name","Id");
        internal readonly TextBlock Name=NetworkText("Подключение",13),Upload=NetworkText("—",20,true),Download=NetworkText("—",20,true),Session=NetworkText("За сеанс MayBi",11),SessionUp=NetworkText("—",12,true),SessionDown=NetworkText("—",12,true),Status=NetworkText("",11);
        internal readonly StackPanel Apps=new();
        internal readonly Button Access=new(){Content=Localization.Text("Allow traffic counting"),Margin=new(0,9,0,0),Padding=new(10,6,10,6),HorizontalAlignment=HorizontalAlignment.Left};
        internal readonly TextBlock AccessStatus=NetworkText("",11);
        internal readonly Button AutomaticAction=new(){Margin=new(0,6,0,0),Padding=new(9,5,9,5),FontSize=11,MinHeight=0,HorizontalAlignment=HorizontalAlignment.Left};
        internal readonly TextBlock AutomaticStatus=NetworkText("",11);
        internal bool AutomaticBusy;
        internal string? AutomaticFailure;
        internal readonly Dictionary<int,(Grid Row,MayFinderNetworkIcon Icon,TextBlock Name,TextBlock Up,TextBlock Down)> Rows=new();
        internal string[] AdapterIds=[];
        internal Border? OverviewCard;
    }
    private string? selectedAdapter;
    internal static (bool ShowPermission,string? StatusOverride) NetworkAccessPresentation(bool denied,bool helperActive,bool serviceInstalled=false)=>
        (denied&&!helperActive&&!serviceInstalled,denied&&helperActive?"Ожидание доступных счётчиков TCP. Неизмеренные соединения показаны без скоростей; UDP, QUIC и IPv6 не учитываются.":null);
    private void RenderNetwork(StackPanel panel)
    {
        if(panel.Tag is not NetworkView view)
        {
            view=new();panel.Tag=view;panel.Children.Clear();
            var overview=new StackPanel();view.Name.FontWeight=FontWeights.SemiBold;view.Name.Margin=new(0,0,0,7);view.Name.TextWrapping=TextWrapping.NoWrap;view.Name.TextTrimming=TextTrimming.CharacterEllipsis;
            overview.Children.Add(view.Name);view.Adapters.Margin=new(0,0,0,8);overview.Children.Add(view.Adapters);
            var rates=new Grid();rates.ColumnDefinitions.Add(new());rates.ColumnDefinitions.Add(new(){Width=new GridLength(12)});rates.ColumnDefinitions.Add(new());
            var up=new StackPanel();up.Children.Add(NetworkText("↑ Отправка",11));up.Children.Add(view.Upload);rates.Children.Add(up);
            var down=new StackPanel();down.Children.Add(NetworkText("↓ Получение",11));down.Children.Add(view.Download);Grid.SetColumn(down,2);rates.Children.Add(down);
            overview.Children.Add(rates);view.Session.Margin=new(0,9,0,4);view.Session.Foreground=MayFinderAppearance.Muted;overview.Children.Add(view.Session);
            var session=new Grid();session.ColumnDefinitions.Add(new());session.ColumnDefinitions.Add(new(){Width=new GridLength(12)});session.ColumnDefinitions.Add(new());session.Children.Add(view.SessionUp);Grid.SetColumn(view.SessionDown,2);session.Children.Add(view.SessionDown);overview.Children.Add(session);
            var overviewCard=MayFinderAppearance.Card(overview,17);overviewCard.Padding=new(10);overviewCard.Tag="MayFinderNetworkReadingSurface";view.OverviewCard=overviewCard;UI.LocalizedName(overviewCard,"Network overview");panel.Children.Add(overviewCard);
            var usage=new StackPanel();var heading=new Grid{Margin=new(0,0,0,7)};heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var headingText=UI.Caption("Applications",12,MayFinderAppearance.Ink);headingText.FontWeight=FontWeights.SemiBold;heading.Children.Add(headingText);var units=NetworkText("↑ / ↓",10);units.Foreground=MayFinderAppearance.Muted;units.TextWrapping=TextWrapping.NoWrap;Grid.SetColumn(units,1);heading.Children.Add(units);usage.Children.Add(heading);
            usage.Children.Add(view.Apps);view.Status.Margin=new(0,8,0,0);view.Status.Foreground=MayFinderAppearance.Muted;usage.Children.Add(view.Status);
            UI.LocalizedName(view.Access,"Allow traffic counting");view.Access.ToolTip=Localization.Text("Windows asks permission to enable TCP counters. MayBi keeps running without administrator rights.");Motion.Button(view.Access);usage.Children.Add(view.Access);view.AccessStatus.Margin=new(0,7,0,0);view.AccessStatus.Foreground=MayFinderAppearance.Muted;usage.Children.Add(view.AccessStatus);
            var usageCard=Card(usage);usageCard.Background=MayFinderAppearance.Tile;panel.Children.Add(usageCard);
            var automaticBody=new StackPanel();view.AutomaticStatus.Foreground=MayFinderAppearance.Muted;automaticBody.Children.Add(view.AutomaticStatus);automaticBody.Children.Add(view.AutomaticAction);Motion.Button(view.AutomaticAction);var automaticCard=Card(automaticBody);automaticCard.Background=MayFinderAppearance.Tile;UI.LocalizedName(automaticCard,"Automatic traffic counting");panel.Children.Add(automaticCard);
            var saved=view;view.Adapters.SelectionChanged+=(_,_)=>{if(saved.Adapters.SelectedValue is string id){selectedAdapter=id;UpdateNetworkView(saved);}};
            view.Access.Click+=async(_,_)=>
            {
                var state=counterAccess.AutomaticState;if(diagnostics||disposed||!network.AccessDenied||state.ServiceInstalled||state.Starting||saved.AutomaticBusy)return;
                var request=counterAccess.Request();UpdateNetworkView(saved);await request;
                if(!disposed){UpdateNetworkView(saved);Refresh();}
            };
            view.AutomaticAction.Click+=async(_,_)=>
            {
                var state=counterAccess.AutomaticState;if(diagnostics||disposed||saved.AutomaticBusy||state.Starting||counterAccess.Starting||(!state.Installed&&!state.NeedsConsent))return;
                bool remove=state.ServiceInstalled&&!state.ServiceLaunchesOtherCopy,serviceChanged=false;saved.AutomaticBusy=true;saved.AutomaticFailure=null;
                try
                {
                    var request=remove?counterAccess.RequestRemove():counterAccess.RequestSetup();UpdateNetworkView(saved);var result=await request;
                    if(!disposed&&result.Success)
                    {
                        serviceChanged=true;app.Settings.NetworkCountersAutomatic=!remove;app.ChangeSettings();
                        if(!app.SettingsSaveSucceeded)saved.AutomaticFailure=NetworkServiceSaveFailure(remove);
                    }
                    else if(!disposed)saved.AutomaticFailure=result.Status;
                }
                catch(Exception error){app.Store.Log(error);saved.AutomaticFailure=serviceChanged?NetworkServiceSaveFailure(remove):"Could not confirm the MayBi service change. Check its status before trying again.";}
                finally{saved.AutomaticBusy=false;if(!disposed){UpdateNetworkView(saved);Refresh();}}
            };
        }
        if(view.OverviewCard is {} readingCard)readingCard.Background=!Accessibility.HighContrast&&App.Current?.Settings?.MayFinderStyle=="Glass"?GlassTransparency.Apply(UI.Brush("#AA102534"),app.Settings,.4):MayFinderAppearance.Tile;
        var adapters=priorNetworks.Values.ToArray();var ids=adapters.Select(a=>a.Id).ToArray();
        if(!view.AdapterIds.SequenceEqual(ids))
        {
            view.AdapterIds=ids;view.Adapters.ItemsSource=adapters;
            if(selectedAdapter==null || !ids.Contains(selectedAdapter))selectedAdapter=ids.FirstOrDefault();
            view.Adapters.SelectedValue=selectedAdapter;
        }
        view.Adapters.Visibility=adapters.Length>1?Visibility.Visible:Visibility.Collapsed;
        UpdateNetworkView(view);
    }
    private void UpdateNetworkView(NetworkView view)
    {
        var adapter=selectedAdapter!=null?priorNetworks.GetValueOrDefault(selectedAdapter):null;
        adapter??=priorNetworks.Values.FirstOrDefault();var rates=adapter!=null?adapterRates.GetValueOrDefault(adapter.Id):(Up:(double?)null,Down:(double?)null);
        Motion.Text(view.Name,adapter?.Name??"Нет активного подключения");view.Name.ToolTip=adapter?.Name;Motion.Text(view.Upload,NetworkRate(rates.Up));Motion.Text(view.Download,NetworkRate(rates.Down));
        Motion.Text(view.SessionUp,"↑ "+Bytes(sent));Motion.Text(view.SessionDown,"↓ "+Bytes(received));view.Session.ToolTip="Общий трафик внешних интерфейсов за сеанс MayBi. Туннель VPN не прибавляется повторно к физическому подключению.";
        var visible=VisibleNetworkApps(apps);var pids=visible.Select(a=>a.Pid).ToHashSet();
        foreach(int pid in view.Rows.Keys.Where(k=>!pids.Contains(k)).ToArray()){view.Apps.Children.Remove(view.Rows[pid].Row);view.Rows.Remove(pid);}
        foreach(var app in visible)
        {
            if(!view.Rows.TryGetValue(app.Pid,out var row))
            {
                var grid=new Grid{Height=30};grid.ColumnDefinitions.Add(new(){Width=new GridLength(16)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(8)});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=new GridLength(8)});grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
                var icon=new MayFinderNetworkIcon(app.Pid,diagnostics);grid.Children.Add(icon);var name=NetworkText("",11);name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;name.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(name,2);grid.Children.Add(name);
                var values=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};var up=NetworkText("",11,true);var down=NetworkText("",11,true);up.FontWeight=down.FontWeight=FontWeights.Medium;var separator=NetworkText(" · ",11);separator.Foreground=MayFinderAppearance.Muted;separator.TextWrapping=TextWrapping.NoWrap;values.Children.Add(up);values.Children.Add(separator);values.Children.Add(down);Grid.SetColumn(values,4);grid.Children.Add(values);
                UI.Named(grid,app.Name);System.Windows.Automation.AutomationProperties.SetAutomationId(grid,"NetworkApplication:"+app.Pid);row=(grid,icon,name,up,down);view.Rows.Add(app.Pid,row);
            }
            int position=Array.IndexOf(visible,app);if(view.Apps.Children.IndexOf(row.Row)!=position){view.Apps.Children.Remove(row.Row);view.Apps.Children.Insert(position,row.Row);}
            Motion.Text(row.Name,app.Name);UI.Named(row.Row,app.Name);string detail=app.Name+" · TCP IPv4 · "+app.Connections+" соединений\n↑ "+NetworkRate(app.Upload)+" · ↓ "+NetworkRate(app.Download)+(app.Partial?"\nЧастично: часть соединений пока не измерена. Неизвестные скорости не заменяются нулями.":"");row.Name.ToolTip=detail;row.Row.ToolTip=detail;row.Icon.Refresh(app.Pid);
            Motion.Text(row.Up,"↑ "+AppTrafficNumber(app.Upload));Motion.Text(row.Down,"↓ "+AppTrafficNumber(app.Download));
        }
        var automatic=counterAccess.AutomaticState;bool helperActive=counterAccess.Active;var presentation=NetworkAccessPresentation(network.AccessDenied,helperActive,automatic.ServiceInstalled);
        Motion.Text(view.Status,diagnostics?"Пример · синтетические данные":presentation.StatusOverride??NetworkTrafficFooter(network.Status,apps));view.Status.ToolTip=network.Status+"\nTCP IPv4 · без UDP, QUIC и IPv6. Скорость новых соединений доступна после второго замера.";
        view.Access.Visibility=presentation.ShowPermission?Visibility.Visible:Visibility.Collapsed;
        view.Access.IsEnabled=!diagnostics&&!counterAccess.Starting&&!counterAccess.Active&&!automatic.ServiceInstalled&&!automatic.Starting&&!view.AutomaticBusy;
        string accessStatus=!diagnostics&&!automatic.ServiceInstalled&&!helperActive&&(network.AccessDenied||counterAccess.Starting)?counterAccess.Status:"";
        Motion.Text(view.AccessStatus,Localization.Text(accessStatus));view.AccessStatus.Visibility=accessStatus.Length>0?Visibility.Visible:Visibility.Collapsed;
        string automaticCaption=NetworkServiceAction(automatic);
        view.AutomaticAction.Content=Localization.Text(automaticCaption);UI.LocalizedName(view.AutomaticAction,automaticCaption);view.AutomaticAction.ToolTip=Localization.Text(automatic.ServiceLaunchesOtherCopy?"Windows asks permission to point the MayBi service at this copy of MayBi.":automatic.ServiceInstalled?"Windows asks permission to remove the MayBi service. Manual counting remains available.":"Windows asks once to install the MayBi service for Windows startup. The MayBi interface keeps running without administrator rights.");
        view.AutomaticAction.IsEnabled=!diagnostics&&!view.AutomaticBusy&&!automatic.Starting&&!counterAccess.Starting&&(automatic.Installed||automatic.NeedsConsent);
        Motion.Text(view.AutomaticStatus,Localization.Text(view.AutomaticFailure??automatic.Status));
    }
    private static TextBlock NetworkText(string text,double size,bool numeric=false)
    {
        var label=Text(text,size);label.Margin=new(0);label.LineHeight=size*1.4;
        if(numeric){label.TextWrapping=TextWrapping.NoWrap;Typography.SetNumeralAlignment(label,FontNumeralAlignment.Tabular);Typography.SetNumeralStyle(label,FontNumeralStyle.Lining);}
        return label;
    }
    private static string NetworkRate(double? value)=>Rate(value);
    internal static string AppTrafficNumber(double? bytes)
    {
        return MayFinderRateText.Format(bytes);
    }
    internal static MayFinderNetworkApp[] VisibleNetworkApps(IEnumerable<MayFinderNetworkApp> source)=>source
        .OrderByDescending(app=>app.Upload.HasValue||app.Download.HasValue?(app.Upload??0)+(app.Download??0):double.NegativeInfinity)
        .ThenBy(app=>app.Name,StringComparer.CurrentCultureIgnoreCase).ThenBy(app=>app.Pid).Take(6).ToArray();
    internal static string NetworkTrafficFooter(string status,MayFinderNetworkApp[] rows)
    {
        if(status!="Скорости TCP IPv4 · без UDP, QUIC и IPv6 · новые соединения ожидают второй замер")return status;
        return rows.Length==0?"Нет активных соединений TCP IPv4.":rows.Any(row=>row.Upload.HasValue||row.Download.HasValue)?"Текущий трафик · TCP IPv4":"Ожидание второго замера TCP IPv4.";
    }
    internal static string NetworkServiceAction(NetworkCounterAutomaticState state)=>state.ServiceLaunchesOtherCopy?"Update MayBi service":state.ServiceInstalled?"Remove MayBi service":"Install MayBi service";
    private static string NetworkServiceSaveFailure(bool remove)=>remove?"The MayBi service was removed, but MayBi could not save its settings.":"The MayBi service was installed, but MayBi could not save its settings.";
}
