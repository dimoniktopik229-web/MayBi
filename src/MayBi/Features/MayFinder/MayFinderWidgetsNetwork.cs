using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private sealed class NetworkView
    {
        internal readonly TextBlock Upload=NetworkText("—",19,true),Download=NetworkText("—",19,true);
        internal readonly NetworkChart Chart=new(){Height=68,Margin=new(0,0,0,5),ClipToBounds=true};
        internal readonly TextBlock ChartStart=NetworkText(Localization.Text("1 min ago"),10),ChartEnd=NetworkText(Localization.Text("now"),10);
        internal readonly StackPanel Connections=new();
        internal readonly TextBlock ConnectionsHeading=NetworkText(Localization.Text("Network connections"),12);
        internal Border? ConnectionsCard;
        internal readonly Dictionary<string,(Grid Row,Border Glyph,TextBlock Name,TextBlock Kind,TextBlock Down,TextBlock Up)> ConnectionRows=new(StringComparer.OrdinalIgnoreCase);
        internal readonly TextBlock Name=NetworkText("",11),SessionDown=NetworkText("—",13,true),SessionUp=NetworkText("—",13,true),BadgeText=NetworkText("",11);
        internal readonly Border Badge=new(){CornerRadius=new(10),Padding=new(8,3,9,3),VerticalAlignment=VerticalAlignment.Center};
        internal readonly Ellipse BadgeDot=new(){Width=6,Height=6,Margin=new(0,0,5,0),VerticalAlignment=VerticalAlignment.Center};
        internal readonly StackPanel Apps=new(),IdleApps=new(){Visibility=Visibility.Collapsed};
        internal readonly Button IdleToggle=new(){HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new(0),Margin=new(0,2,0,0),MinHeight=0,Background=Brushes.Transparent,BorderThickness=new(0),Cursor=System.Windows.Input.Cursors.Hand};
        internal readonly TextBlock IdleCaption=NetworkText("",11);
        internal readonly RotateTransform IdleChevron=new(0);
        internal bool ShowIdle;
        internal readonly TextBlock Status=NetworkText("",10);
        internal readonly Button Access=new(){Content=Localization.Text("Allow traffic counting"),Margin=new(0,9,0,0),Padding=new(10,6,10,6),HorizontalAlignment=HorizontalAlignment.Left};
        internal readonly TextBlock AccessStatus=NetworkText("",11);
        internal readonly Dictionary<int,(Grid Row,MayFinderNetworkIcon Icon,TextBlock Name,TextBlock Up,TextBlock Down,ShareTrack Track)> Rows=new();
    }
    internal static (bool ShowPermission,string? StatusOverride) NetworkAccessPresentation(bool denied,bool helperActive,bool serviceInstalled=false)=>
        (denied&&!helperActive&&!serviceInstalled,denied&&helperActive?"Ожидание доступных счётчиков TCP. Неизмеренные соединения показаны без скоростей; UDP, QUIC и IPv6 не учитываются.":null);

    // Download is teal, upload is peach and a live connection is green, in every panel and in the capsule.
    internal static Brush NetworkTone(string tone)
    {
        if(Accessibility.HighContrast)return tone=="good"?SystemColors.HighlightBrush:MayFinderAppearance.Ink;
        bool light=MayFinderAppearance.Light;
        return UI.Brush(tone switch
        {
            "down"=>light?"#178A9C":"#6ED6E2",
            "up"=>light?"#C2612F":"#F6A880",
            "good"=>light?"#2B8F4C":"#80D696",
            "ram"=>light?"#6255C9":"#A096F6",
            "cpu"=>light?"#2F6FCF":"#78AAF6",
            "gpu"=>light?"#2B8F4C":"#80D696",
            "disk"=>light?"#A8780E":"#ECC460",
            _=>light?"#178A9C":"#6ED6E2"
        });
    }
    internal static Brush Faded(Brush brush,double opacity)
    {
        var faded=brush.CloneCurrentValue();faded.Opacity=opacity;faded.Freeze();return faded;
    }

    private void RenderNetwork(StackPanel panel)
    {
        if(panel.Tag is not NetworkView view)
        {
            view=new();panel.Tag=view;panel.Children.Clear();
            var saved=view;

            var overview=new Grid();
            overview.ColumnDefinitions.Add(new());
            overview.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
            overview.ColumnDefinitions.Add(new());
            var rates=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            view.Download.FontWeight=view.Upload.FontWeight=FontWeights.SemiBold;
            rates.Children.Add(RateLabel("↓",Localization.Text("Download speed"),"down"));
            rates.Children.Add(FitReading(view.Download));
            var upload=RateLabel("↑",Localization.Text("Upload"),"up");upload.Margin=new(0,5,0,0);
            rates.Children.Add(upload);rates.Children.Add(FitReading(view.Upload));
            overview.Children.Add(rates);
            var plot=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            plot.Children.Add(view.Chart);
            var axis=new DockPanel();
            view.ChartStart.Foreground=view.ChartEnd.Foreground=MayFinderAppearance.Muted;
            view.ChartStart.TextWrapping=view.ChartEnd.TextWrapping=TextWrapping.NoWrap;
            DockPanel.SetDock(view.ChartEnd,Dock.Right);axis.Children.Add(view.ChartEnd);
            view.ChartStart.Margin=new(0,0,3,0);axis.Children.Add(FitReading(view.ChartStart));
            plot.Children.Add(axis);Grid.SetColumn(plot,2);overview.Children.Add(plot);
            var overviewCard=MonitoringCard(overview,first:true);overviewCard.Tag="MayFinderNetworkReadingSurface";
            UI.LocalizedName(overviewCard,"Network overview");panel.Children.Add(overviewCard);

            // Session total, as one pill: connection · за сеанс, both totals and whether it is online.
            var pill=new Grid();pill.ColumnDefinitions.Add(new());pill.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var pillText=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
            view.Name.Foreground=MayFinderAppearance.Muted;view.Name.TextWrapping=TextWrapping.NoWrap;view.Name.TextTrimming=TextTrimming.CharacterEllipsis;pillText.Children.Add(view.Name);
            var totals=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,1,0,0)};
            totals.Children.Add(Arrow("↓","down",13));view.SessionDown.FontWeight=FontWeights.SemiBold;totals.Children.Add(view.SessionDown);
            var gap=Arrow("↑","up",13);gap.Margin=new(12,0,0,0);totals.Children.Add(gap);view.SessionUp.FontWeight=FontWeights.SemiBold;totals.Children.Add(view.SessionUp);
            pillText.Children.Add(FitReading(totals));pill.Children.Add(pillText);
            var badge=new StackPanel{Orientation=Orientation.Horizontal};badge.Children.Add(view.BadgeDot);view.BadgeText.FontWeight=FontWeights.SemiBold;view.BadgeText.TextWrapping=TextWrapping.NoWrap;badge.Children.Add(view.BadgeText);
            MayFinderAppearance.Preserve(view.Badge);view.Badge.Child=badge;view.Badge.Margin=new(8,0,0,0);Grid.SetColumn(view.Badge,1);pill.Children.Add(view.Badge);
            var sessionPill=MonitoringCard(pill);UI.LocalizedName(sessionPill,"Session traffic");
            sessionPill.ToolTip=Localization.Text("External traffic during this MayBi session. VPN traffic is counted only once.");
            panel.Children.Add(sessionPill);

            // Every active connection with its own speed: two cables, or a cable and Wi-Fi.
            var connections=new StackPanel();view.ConnectionsHeading.FontWeight=FontWeights.SemiBold;view.ConnectionsHeading.Margin=new(0,0,0,4);connections.Children.Add(view.ConnectionsHeading);connections.Children.Add(view.Connections);
            var connectionsCard=MonitoringCard(connections);UI.LocalizedName(connectionsCard,"Network connections");view.ConnectionsCard=connectionsCard;panel.Children.Add(connectionsCard);

            // Applications: busy ones first, background services without traffic folded away.
            var usage=new StackPanel();var heading=new Grid{Margin=new(0,0,0,5)};heading.ColumnDefinitions.Add(new());heading.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            var headingText=UI.Caption("Applications",12,MayFinderAppearance.Ink);headingText.FontWeight=FontWeights.SemiBold;heading.Children.Add(headingText);
            var units=NetworkText(Localization.Text("now")+" · ↓ / ↑",10);units.Foreground=MayFinderAppearance.Muted;units.TextWrapping=TextWrapping.NoWrap;units.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(units,1);heading.Children.Add(units);usage.Children.Add(heading);
            usage.Children.Add(view.Apps);
            var toggle=new Grid{Height=28};toggle.ColumnDefinitions.Add(new());toggle.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            view.IdleCaption.TextTrimming=TextTrimming.CharacterEllipsis;view.IdleCaption.Foreground=MayFinderAppearance.Muted;view.IdleCaption.TextWrapping=TextWrapping.NoWrap;view.IdleCaption.VerticalAlignment=VerticalAlignment.Center;toggle.Children.Add(view.IdleCaption);
            var chevron=Icons.Create("chevron",10,MayFinderAppearance.Muted);chevron.RenderTransformOrigin=new(.5,.5);chevron.RenderTransform=view.IdleChevron;chevron.VerticalAlignment=VerticalAlignment.Center;Grid.SetColumn(chevron,1);toggle.Children.Add(chevron);
            view.IdleToggle.Content=toggle;UI.LocalizedName(view.IdleToggle,"Background apps without traffic");usage.Children.Add(view.IdleToggle);usage.Children.Add(view.IdleApps);
            view.IdleToggle.Click+=(_,_)=>{saved.ShowIdle=!saved.ShowIdle;UpdateNetworkView(saved);};
            view.Status.Margin=new(4,8,4,0);view.Status.Foreground=MayFinderAppearance.Muted;
            UI.LocalizedName(view.Access,"Allow traffic counting");view.Access.ToolTip=Localization.Text("Windows asks permission to enable TCP counters. MayBi keeps running without administrator rights.");Motion.Button(view.Access);usage.Children.Add(view.Access);view.AccessStatus.Margin=new(0,7,0,0);view.AccessStatus.Foreground=MayFinderAppearance.Muted;usage.Children.Add(view.AccessStatus);
            panel.Children.Add(MonitoringCard(usage));panel.Children.Add(view.Status);

            view.Access.Click+=async(_,_)=>
            {
                var state=counterAccess.AutomaticState;if(diagnostics||disposed||!network.AccessDenied||state.ServiceInstalled||state.Starting||NetworkServiceBusy)return;
                var request=counterAccess.Request();UpdateNetworkView(saved);await request;
                if(!disposed){UpdateNetworkView(saved);Refresh();}
            };
        }
        UpdateNetworkView(view);
    }

    private void UpdateNetworkView(NetworkView view)
    {
        Motion.Text(view.Download,NetworkRate(NetworkRates.Download));Motion.Text(view.Upload,NetworkRate(NetworkRates.Upload));
        view.Chart.Show(samples.NetworkHistory,NetworkTone("down"),NetworkTone("up"),MayFinderAppearance.Line);

        var connections=priorNetworks.Values.ToArray();var counted=samples.AggregateIds;
        bool Counted(string id)=>counted.Contains(id,StringComparer.OrdinalIgnoreCase);
        var main=connections.Where(c=>Counted(c.Id)).ToArray();
        string connectionName=main.Length==1?main[0].Name:main.Length>1?Localization.Text("All connections"):
            connections.Length>0?connections[0].Name:Localization.Text("No connection");
        Motion.Text(view.Name,Localization.Format("{0} · this session",connectionName));view.Name.ToolTip=view.Name.Text;
        Motion.Text(view.SessionDown," "+Bytes(received));Motion.Text(view.SessionUp," "+Bytes(sent));
        bool online=connections.Length>0;var good=online?NetworkTone("good"):MayFinderAppearance.Muted;
        Motion.Text(view.BadgeText,Localization.Text(online?"online":"offline"));view.BadgeText.Foreground=good;view.BadgeDot.Fill=good;view.Badge.Background=Faded(good,.16);

        view.ConnectionsCard!.Visibility=connections.Length>1?Visibility.Visible:Visibility.Collapsed;
        Motion.Text(view.ConnectionsHeading,Localization.Text("Network connections")+" · "+connections.Length);
        var ids=connections.Select(c=>c.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(string id in view.ConnectionRows.Keys.Where(k=>!ids.Contains(k)).ToArray()){view.Connections.Children.Remove(view.ConnectionRows[id].Row);view.ConnectionRows.Remove(id);}
        for(int index=0;index<connections.Length;index++)
        {
            var connection=connections[index];string kind=NetworkKind(connection);bool countedHere=Counted(connection.Id);
            if(!view.ConnectionRows.TryGetValue(connection.Id,out var row))
            {
                var grid=ProcessGrid();
                var glyph=new Border{Width=40,Height=40,CornerRadius=new(12),Background=Faded(MayFinderAppearance.Ink,.07),VerticalAlignment=VerticalAlignment.Center};grid.Children.Add(glyph);
                var text=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var name=NetworkText("",11.5);name.FontWeight=FontWeights.SemiBold;name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
                var caption=NetworkText("",10);caption.Foreground=MayFinderAppearance.Muted;caption.TextWrapping=TextWrapping.NoWrap;caption.TextTrimming=TextTrimming.CharacterEllipsis;text.Children.Add(name);text.Children.Add(caption);Grid.SetColumn(text,2);grid.Children.Add(text);
                var values=new StackPanel{VerticalAlignment=VerticalAlignment.Center};var downValue=NetworkText("",11,true);downValue.FontWeight=FontWeights.SemiBold;downValue.HorizontalAlignment=HorizontalAlignment.Right;
                var upValue=NetworkText("",10,true);upValue.Foreground=MayFinderAppearance.Muted;upValue.HorizontalAlignment=HorizontalAlignment.Right;values.Children.Add(FitReading(downValue,true));values.Children.Add(FitReading(upValue,true));Grid.SetColumn(values,4);grid.Children.Add(values);
                System.Windows.Automation.AutomationProperties.SetAutomationId(grid,"NetworkConnection:"+connection.Id);
                row=(grid,glyph,name,caption,downValue,upValue);view.ConnectionRows.Add(connection.Id,row);
            }
            if(view.Connections.Children.IndexOf(row.Row)!=index){view.Connections.Children.Remove(row.Row);view.Connections.Children.Insert(Math.Min(index,view.Connections.Children.Count),row.Row);}
            string look=kind+(countedHere?"":":extra");if(!Equals(row.Glyph.Tag,look)){row.Glyph.Tag=look;row.Glyph.Child=ConnectionGlyph(kind,countedHere?NetworkTone("down"):MayFinderAppearance.Muted);}
            var rate=adapterRates.GetValueOrDefault(connection.Id);
            Motion.Text(row.Name,connection.Name);UI.Named(row.Row,connection.Name);
            Motion.Text(row.Kind,NetworkKindCaption(kind)+(countedHere?"":" · "+Localization.Text("already included in total")));
            Motion.Text(row.Down,"↓ "+NetworkRate(rate.Down));Motion.Text(row.Up,"↑ "+NetworkRate(rate.Up));
            var total=samples.AdapterSession.GetValueOrDefault(connection.Id);
            row.Row.ToolTip=connection.Name+" · "+NetworkKindCaption(kind)+"\n"+
                Localization.Format("This session · ↓ {0} · ↑ {1}",Bytes(total.Received),Bytes(total.Sent))+
                (countedHere?"":"\n"+Localization.Text("This connection already uses the main adapter and is excluded from the total."));
        }
        UpdateNetworkApps(view);

        var automatic=counterAccess.AutomaticState;bool helperActive=counterAccess.Active;var presentation=NetworkAccessPresentation(network.AccessDenied,helperActive,automatic.ServiceInstalled);
        Motion.Text(view.Status,diagnostics?Localization.Text("Synthetic measurements"):presentation.StatusOverride??NetworkTrafficFooter(network.Status,apps));
        view.Status.ToolTip=network.Status+"\n"+Localization.Text("App traffic covers TCP IPv4 only. UDP, QUIC and IPv6 are excluded.")+" "+Localization.Text("New connections need a second sample.");
        view.Access.Visibility=presentation.ShowPermission?Visibility.Visible:Visibility.Collapsed;
        view.Access.IsEnabled=!diagnostics&&!counterAccess.Starting&&!counterAccess.Active&&!automatic.ServiceInstalled&&!automatic.Starting&&!NetworkServiceBusy;
        string accessStatus=!diagnostics&&!automatic.ServiceInstalled&&!helperActive&&(network.AccessDenied||counterAccess.Starting)?counterAccess.Status:"";
        Motion.Text(view.AccessStatus,Localization.Text(accessStatus));view.AccessStatus.Visibility=accessStatus.Length>0?Visibility.Visible:Visibility.Collapsed;
    }

    private void UpdateNetworkApps(NetworkView view)
    {
        var split=SplitNetworkApps(apps);var shown=split.Active.Concat(view.ShowIdle?split.Idle:[]).ToArray();var pids=shown.Select(a=>a.Pid).ToHashSet();
        foreach(int pid in view.Rows.Keys.Where(k=>!pids.Contains(k)).ToArray()){var gone=view.Rows[pid].Row;(gone.Parent as Panel)?.Children.Remove(gone);view.Rows.Remove(pid);}
        double busiest=split.Active.Select(a=>(a.Download??0)+(a.Upload??0)).DefaultIfEmpty(0).Max();
        Place(view.Apps,split.Active,true);if(view.ShowIdle)Place(view.IdleApps,split.Idle,false);
        view.IdleToggle.Visibility=split.Idle.Length>0?Visibility.Visible:Visibility.Collapsed;view.IdleApps.Visibility=view.ShowIdle&&split.Idle.Length>0?Visibility.Visible:Visibility.Collapsed;
        Motion.Text(view.IdleCaption,Localization.Text("Background apps without traffic")+" · "+split.Idle.Length);view.IdleChevron.Angle=view.ShowIdle?0:-90;

        void Place(StackPanel target,MayFinderNetworkApp[] list,bool active)
        {
            for(int position=0;position<list.Length;position++)
            {
                var item=list[position];
                if(!view.Rows.TryGetValue(item.Pid,out var row)){row=AppRow(item);view.Rows.Add(item.Pid,row);}
                if(row.Row.Parent!=target){(row.Row.Parent as Panel)?.Children.Remove(row.Row);target.Children.Insert(Math.Min(position,target.Children.Count),row.Row);}
                else if(target.Children.IndexOf(row.Row)!=position){target.Children.Remove(row.Row);target.Children.Insert(Math.Min(position,target.Children.Count),row.Row);}
                Motion.Text(row.Name,item.Name);UI.Named(row.Row,item.Name);
                string detail=item.Name+" · "+Localization.Format("TCP IPv4 · {0} connections",item.Connections)+
                    "\n↓ "+NetworkRate(item.Download)+" · ↑ "+NetworkRate(item.Upload);
                if(item.Partial)detail+="\n"+Localization.Text("Partial data. Some connections have not been measured yet. Unknown rates are not treated as zero.");
                row.Name.ToolTip=detail;row.Row.ToolTip=detail;row.Icon.Refresh(item.Pid);
                Motion.Text(row.Down,"↓ "+AppTrafficNumber(item.Download));Motion.Text(row.Up,"↑ "+AppTrafficNumber(item.Upload));
                double share=active&&busiest>0?Math.Clamp(((item.Download??0)+(item.Upload??0))/busiest,0,1):0;
                row.Track.SetFraction(share);
            }
        }
    }
    private (Grid Row,MayFinderNetworkIcon Icon,TextBlock Name,TextBlock Up,TextBlock Down,ShareTrack Track) AppRow(MayFinderNetworkApp item)
    {
        var grid=ProcessGrid();
        var icon=new MayFinderNetworkIcon(item.Pid,diagnostics);grid.Children.Add(icon);
        var (name,track)=ProcessLabel(grid,"down");
        var values=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var down=NetworkText("",12,true);down.FontWeight=FontWeights.SemiBold;
        var up=NetworkText("",11,true);up.Foreground=MayFinderAppearance.Muted;up.Margin=new(0,2,0,0);
        values.Children.Add(FitReading(down,true));values.Children.Add(FitReading(up,true));
        Grid.SetColumn(values,4);grid.Children.Add(values);
        UI.Named(grid,item.Name);System.Windows.Automation.AutomationProperties.SetAutomationId(grid,"NetworkApplication:"+item.Pid);
        return(grid,icon,name,up,down,track);
    }

    private static TextBlock RateLabel(string arrow,string caption,string tone)
    {
        var label=NetworkText("",11);MayFinderAppearance.Preserve(label);label.Foreground=MayFinderAppearance.Muted;label.TextWrapping=TextWrapping.NoWrap;
        label.Inlines.Add(new Run(arrow+" "){Foreground=NetworkTone(tone),FontWeight=FontWeights.SemiBold});label.Inlines.Add(new Run(caption));return label;
    }
    private static TextBlock Arrow(string arrow,string tone,double size)
    {
        var text=NetworkText(arrow,size);MayFinderAppearance.Preserve(text);text.Foreground=NetworkTone(tone);text.FontWeight=FontWeights.SemiBold;text.TextWrapping=TextWrapping.NoWrap;return text;
    }
    internal static string NetworkKind(MonitorNetwork connection)=>connection.Type switch
    {
        71=>"wifi",
        243 or 244=>"mobile",
        6 when connection.Hardware=>"ethernet",
        _ when !connection.Hardware||connection.Type is 53 or 131=>"vpn",
        _=>"other"
    };
    private static string NetworkKindCaption(string kind)=>kind switch{"wifi"=>"Wi‑Fi","ethernet"=>"Ethernet","mobile"=>Localization.Text("Mobile network"),"vpn"=>Localization.Text("VPN or virtual adapter"),_=>Localization.Text("Connection")};
    private static FrameworkElement ConnectionGlyph(string kind,Brush brush)
    {
        string data=kind switch
        {
            "wifi"=>"M2,9 Q12,0 22,9 M5.5,12.5 Q12,6.5 18.5,12.5 M9,16 Q12,13.5 15,16 M12,19.5 L12,19.6",
            "vpn"=>"M12,3 L19,6 V11 C19,15.5 16,19 12,21 C8,19 5,15.5 5,11 V6 Z M9,12 L11,14 15,10",
            "mobile"=>"M5,19 V16 M10,19 V12 M15,19 V8 M20,19 V4",
            _=>"M4,5 H20 V16 H15 V20 H9 V16 H4 Z M8,9 V12 M12,9 V12 M16,9 V12"
        };
        return new Path{Data=Geometry.Parse(data),Stroke=brush,StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,Width=22,Height=22,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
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
    internal static MayFinderNetworkApp[] VisibleNetworkApps(IEnumerable<MayFinderNetworkApp> source)=>MayFinderNetwork.OrderApps(source).Take(6).ToArray();
    // An app is idle once both of its directions are measured and nothing moves; unknown rates stay visible.
    internal static bool IdleNetworkApp(MayFinderNetworkApp item)=>item.Upload.HasValue&&item.Download.HasValue&&item.Upload.Value+item.Download.Value<1;
    internal static (MayFinderNetworkApp[] Active,MayFinderNetworkApp[] Idle) SplitNetworkApps(IEnumerable<MayFinderNetworkApp> source)
    {
        var ordered=MayFinderNetwork.OrderApps(source);
        return(ordered.Where(a=>!IdleNetworkApp(a)).Take(6).ToArray(),ordered.Where(IdleNetworkApp).Take(12).ToArray());
    }
    internal static string NetworkTrafficFooter(string status,MayFinderNetworkApp[] rows)
    {
        if(status!="Скорости TCP IPv4 · без UDP, QUIC и IPv6 · новые соединения ожидают второй замер")return status;
        return rows.Length==0?"Нет активных соединений TCP IPv4.":rows.Any(row=>row.Upload.HasValue||row.Download.HasValue)?"Текущий трафик · TCP IPv4":"Ожидание второго замера TCP IPv4.";
    }
    internal static string NetworkServiceAction(NetworkCounterAutomaticState state)=>state.ServiceLaunchesOtherCopy?"Update MayBi service":state.ServiceInstalled?"Remove MayBi service":"Install MayBi service";
    private static string NetworkServiceSaveFailure(bool remove)=>remove?"The MayBi service was removed, but MayBi could not save its settings.":"The MayBi service was installed, but MayBi could not save its settings.";

    // The MayBi service lives in Settings now; the panel only reads traffic.
    internal NetworkCounterAutomaticState NetworkServiceState=>counterAccess.AutomaticState;
    internal bool NetworkServiceBusy {get;private set;}
    internal string? NetworkServiceFailure {get;private set;}
    internal bool NetworkServiceActionEnabled
    {
        get{var state=counterAccess.AutomaticState;return !diagnostics&&!disposed&&!NetworkServiceBusy&&!state.Starting&&!counterAccess.Starting&&(state.Installed||state.NeedsConsent);}
    }
    internal async Task ChangeNetworkService()
    {
        var state=counterAccess.AutomaticState;if(diagnostics||disposed||NetworkServiceBusy||state.Starting||counterAccess.Starting||(!state.Installed&&!state.NeedsConsent))return;
        bool remove=state.ServiceInstalled&&!state.ServiceLaunchesOtherCopy,serviceChanged=false;NetworkServiceBusy=true;NetworkServiceFailure=null;
        try
        {
            var result=await (remove?counterAccess.RequestRemove():counterAccess.RequestSetup());
            if(!disposed&&result.Success)
            {
                serviceChanged=true;app.Settings.NetworkCountersAutomatic=!remove;app.ChangeSettings();
                if(!app.SettingsSaveSucceeded)NetworkServiceFailure=NetworkServiceSaveFailure(remove);
            }
            else if(!disposed)NetworkServiceFailure=result.Status;
        }
        catch(Exception error){app.Store.Log(error);NetworkServiceFailure=serviceChanged?NetworkServiceSaveFailure(remove):"Could not confirm the MayBi service change. Check its status before trying again.";}
        finally{NetworkServiceBusy=false;if(!disposed)Refresh();}
    }

    // Combined download as a soft filled area and upload as a line, on one scale.
    internal sealed class NetworkChart : FrameworkElement
    {
        private NetworkHistoryPoint[] points=[];
        private Brush down=Brushes.Transparent,up=Brushes.Transparent,line=Brushes.Transparent;
        internal int PointCount=>points.Length;
        internal void Show(IReadOnlyList<NetworkHistoryPoint> history,Brush downBrush,Brush upBrush,Brush lineBrush)
        {
            if(points.Length==history.Count&&(points.Length==0||points[^1]==history[^1])&&ReferenceEquals(down,downBrush)
                &&ReferenceEquals(up,upBrush)&&ReferenceEquals(line,lineBrush))return;
            points=history.ToArray();down=downBrush;up=upBrush;line=lineBrush;InvalidateVisual();
        }
        protected override void OnRender(DrawingContext context)
        {
            double width=ActualWidth,height=ActualHeight;if(width<4||height<4)return;
            context.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,width,height));
            context.DrawLine(new Pen(line,1),new Point(0,height-.5),new Point(width,height-.5));
            if(points.Length<2)return;
            double top=Math.Max(1024,points.Max(p=>Math.Max(p.Down,p.Up)))*1.15;
            Point At(int index,double value)=>new(width*(1-(points[^1].At-points[index].At)/(double)MonitoringSampleCache.HistoryWindowMs),height-1-Math.Clamp(value/top,0,1)*(height-3));
            var fill=new StreamGeometry();
            using(var g=fill.Open())
            {
                g.BeginFigure(new Point(At(0,0).X,height),true,true);
                for(int i=0;i<points.Length;i++)g.LineTo(At(i,points[i].Down),true,true);
                g.LineTo(new Point(width,height),false,false);
            }
            fill.Freeze();context.DrawGeometry(Faded(down,.22),null,fill);
            context.DrawGeometry(null,new Pen(down,1.9){LineJoin=PenLineJoin.Round},Polyline(i=>points[i].Down));
            context.DrawGeometry(null,new Pen(up,1.6){LineJoin=PenLineJoin.Round},Polyline(i=>points[i].Up));
            StreamGeometry Polyline(Func<int,double> value)
            {
                var geometry=new StreamGeometry();
                using(var g=geometry.Open()){g.BeginFigure(At(0,value(0)),false,false);for(int i=1;i<points.Length;i++)g.LineTo(At(i,value(i)),true,true);}
                geometry.Freeze();return geometry;
            }
        }
    }
    internal sealed class ShareTrack : Grid
    {
        internal readonly string Tone;
        internal ShareTrack(string tone,double height=4)
        {
            Tone=tone;
            Height=height;
            ColumnDefinitions.Add(new());ColumnDefinitions.Add(new());
            var track=new Border{CornerRadius=new(height/2),Background=GaugeTrack};
            SetColumnSpan(track,2);Children.Add(track);
            Children.Add(new Border{CornerRadius=new(height/2),Background=NetworkTone(tone)});
            MayFinderAppearance.Preserve(this);
        }
        internal void SetFraction(double value)
        {
            double fraction=double.IsFinite(value)?Math.Clamp(value,0,1):0;
            ColumnDefinitions[0].Width=new(fraction,GridUnitType.Star);
            ColumnDefinitions[1].Width=new(1-fraction,GridUnitType.Star);
        }
    }

    private static Border MonitoringCard(UIElement content,bool first=false)
    {
        var card=MayFinderAppearance.Card(content);
        card.Background=MayFinderAppearance.Tile;card.Padding=new(12,10,12,10);
        card.Margin=new(0,first?0:8,0,0);
        card.Tag="MonitoringCard";
        return card;
    }

    private static Viewbox FitReading(UIElement child,bool right=false)=>new()
    {
        Child=child,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,
        HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left,
        VerticalAlignment=VerticalAlignment.Center
    };

    // Equal star columns keep all name tracks aligned, independent of the rate or unit.
    private static Grid ProcessGrid()
    {
        var grid=new Grid{Height=64};
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(40)});
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(10)});
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new(){Width=new GridLength(8)});
        grid.ColumnDefinitions.Add(new(){MaxWidth=94});
        return grid;
    }

    private static (TextBlock Name,ShareTrack Track) ProcessLabel(Grid grid,string tone)
    {
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var name=NetworkText("",12);name.FontWeight=FontWeights.SemiBold;
        name.TextWrapping=TextWrapping.NoWrap;name.TextTrimming=TextTrimming.CharacterEllipsis;
        var track=new ShareTrack(tone){Margin=new(0,6,0,0)};
        body.Children.Add(name);body.Children.Add(track);Grid.SetColumn(body,2);grid.Children.Add(body);
        return(name,track);
    }

    private static Brush GaugeTrack=>Accessibility.HighContrast?SystemColors.GrayTextBrush:MayFinderAppearance.Line;
}
