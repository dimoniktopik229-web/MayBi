using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace MayBi;
internal sealed partial class MayFinderWidgets : IDisposable
{
    private readonly App app;private readonly bool diagnostics;private readonly Action<string,FrameworkElement?> navigate;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    private readonly List<(WeakReference<StackPanel> Panel,string Id)> views=new();
    private readonly MayFinderNetwork network;private readonly NetworkCounterAccess counterAccess;private readonly NetworkCounterBackgroundDemand backgroundCounters;private MayFinderNetworkApp[] apps=[];
    private readonly MonitoringSampleCache samples=new();
    private MonitorSnapshot? snapshot {get=>samples.Snapshot;set=>samples.Snapshot=value;}
    private MonitorSnapshot? previous {get=>samples.Previous;set=>samples.Previous=value;}
    private MonitorHardware? hardware;private HardwareCpu[] cpuModels=[];private string[] modules=[];
    private Dictionary<string,MonitorNetwork> priorNetworks=>samples.PriorNetworks;private Dictionary<string,(double? Up,double? Down)> adapterRates=>samples.AdapterRates;
    private double sent {get=>samples.Sent;set=>samples.Sent=value;}
    private double received {get=>samples.Received;set=>samples.Received=value;}
    private bool disposed,pollErrorLogged;private long lastCpuDetails,lastRamDetails;
    private MonitoringStream observedDemand,invalidatedDemand;
    private bool observedActivityWanted,observedNetworkDetails,observedRamDetails,observedCpuDetails,resetNetworkDetails,refreshPending;
    private HardwareReadDetail observedHardwareDetails;
    private int activityGeneration,networkDetailsGeneration;
    private readonly MonitoringWorkGate work;
    internal bool GamePaused=>work.Paused;
    internal void SetGamePaused(bool paused)
    {
        if(disposed||!work.SetPaused(paused))return;
        if(paused){timer.Stop();diskActivityWarmup.Reset();diskActivitySamples=[];observedActivityWanted=false;activityGeneration++;if(!diagnostics){observedNetworkDetails=false;networkDetailsGeneration++;apps=[];}}
        else{if(!diagnostics){samples.ResetCpuObservation();samples.ResetNetworkObservation();}schedule.Request(MonitoringStream.All);refreshPending|=work.Busy;timer.Start();Refresh();}
    }
    private readonly MonitoringSchedule schedule=new();
    private readonly MayFinderDiskActivity diskActivity=new();
    private readonly DiskActivityWarmup diskActivityWarmup=new();
    private DiskActivitySample[] diskActivitySamples=[];
    internal event Action? Updated;
    internal MonitorSnapshot? LatestMonitoringSnapshot=>samples.Snapshot;
    internal (double? Upload,double? Download) NetworkRates {get=>samples.NetworkRates;private set=>samples.NetworkRates=value;}
    internal MayFinderWidgets(App app,bool diagnostics,Action<string,FrameworkElement?> navigate)
    {this.app=app;this.diagnostics=diagnostics;this.navigate=navigate;work=new(diskActivity.Suspend);counterAccess=new(diagnostics,automaticEnabled:()=>app.Settings.NetworkCountersAutomatic);backgroundCounters=new(diagnostics,()=>app.Settings.NetworkCountersAutomatic,counterAccess.Demand);network=new(counterAccess.Demand);timer.Tick+=(_,_)=>Refresh();
        if(diagnostics)
        {
            snapshot=new(1,null,null,9869839892,32867236577,TimeSpan.FromHours(4),145,1800,false,
                new[]{new MonitorNetwork("example","Ethernet · пример",0,0)},[],new[]{new MonitorProcess("Приложение · пример",1,2240000000),new MonitorProcess("Браузер · пример",2,940000000)},[]);
            modules=["#1 · DDR5 · 16 ГБ · 6000 МГц · пример","#2 · DDR5 · 16 ГБ · 6000 МГц · пример"];
            apps=[new("OBS Studio",1,3,820*1024,16*1024),new("Firefox",2,2,112*1024,220*1024),new("Discord",3,2,64*1024,84*1024),new("Система",4,2,28*1024,24*1024)];
            NetworkRates=(1024*1024,344*1024);sent=160*1024*1024;received=2.4*1024*1024*1024;
            priorNetworks["example"]=new("example","Ethernet",0,0,6);adapterRates["example"]=(NetworkRates.Upload,NetworkRates.Download);samples.AggregateIds=["example"];
            SyntheticHistory(1024*1024,344*1024);
        }
        app.SettingsChanged+=RepaintSettings;backgroundCounters.Refresh();timer.Start();if(app.GameForegroundPaused)SetGamePaused(true);}
    private void RepaintSettings()
    {
        if(disposed)return;views.RemoveAll(v=>!v.Panel.TryGetTarget(out _));
        foreach(var view in views.ToArray())if(view.Panel.TryGetTarget(out var panel)){if(view.Id is "start" or "widgets"||panel.Tag is MetricDetailView||panel.Tag is NetworkView)panel.Tag=null;Render(panel,view.Id);}
        Updated?.Invoke();Refresh();
    }
    internal FrameworkElement Build(string id)
    {if(id==SafeRemovalPage)return BuildSafeRemoval();var panel=new StackPanel();views.Add((new(panel),id));panel.Loaded+=(_,_)=>Refresh();panel.IsVisibleChanged+=(_,_)=>{Refresh();if(panel.IsVisible&&!diagnostics&&!disposed&&id=="widget-network")RenderNetwork(panel);};Render(panel,id);return panel;}
    internal FrameworkElement BuildStartWidgets()=>Build("start");
    internal void SetNetworkFixture(MayFinderAdapter[] adapters,MayFinderNetworkApp[] applications)
    {
        if(!diagnostics)throw new InvalidOperationException("Synthetic network fixtures require isolated diagnostics.");
        var selected=MayFinderAdapters.Select(adapters);var totals=MayFinderAdapters.AggregateIds(selected).ToHashSet(StringComparer.OrdinalIgnoreCase);
        priorNetworks.Clear();adapterRates.Clear();foreach(var n in selected){priorNetworks[n.Id]=new(n.Id,n.Name,n.Received,n.Sent,n.Type,n.Hardware);adapterRates[n.Id]=(n.Sent,n.Received);}
        NetworkRates=(selected.Where(n=>totals.Contains(n.Id)).Sum(n=>(double)n.Sent),selected.Where(n=>totals.Contains(n.Id)).Sum(n=>(double)n.Received));apps=applications;
        samples.AggregateIds=totals.ToArray();SyntheticHistory(NetworkRates.Download??0,NetworkRates.Upload??0);
        foreach(var view in views)if(view.Id=="widget-network"&&view.Panel.TryGetTarget(out var panel))RenderNetwork(panel);Updated?.Invoke();
    }
    // Diagnostics draw a believable minute of traffic so the chart and capsule trend can be checked.
    private void SyntheticHistory(double down,double up)
    {
        samples.NetworkHistory.Clear();long now=Environment.TickCount64;
        for(int i=0;i<MonitoringSampleCache.HistoryLength;i++){double wave=.55+.35*Math.Sin(i*.45)+.1*Math.Cos(i*1.7);samples.AddHistory(now-(MonitoringSampleCache.HistoryLength-1-i)*1500L,down*wave,up*(.5+.3*Math.Cos(i*.6)));}
    }
    internal IReadOnlyList<NetworkHistoryPoint> NetworkHistory=>samples.NetworkHistory;
    private bool Enabled(string id)=>Enabled(app.Settings,id);
    private static bool Enabled(Settings settings,string id)=>id switch{"cpu"=>settings.MayFinderCpuEnabled,"ram"=>settings.MayFinderRamEnabled,"gpu"=>settings.MayFinderGpuEnabled,"disk-activity"=>settings.MayFinderDiskActivityEnabled,_=>settings.MayFinderNetworkEnabled};
    internal static MonitoringStream StreamsForView(Settings settings,string id)=>id=="start"&&!settings.StartShowMonitoring?default:id=="start"?
        (settings.MayFinderCpuEnabled?MonitoringStream.Cpu:0)|(settings.MayFinderRamEnabled?MonitoringStream.Ram:0)|
        (settings.MayFinderGpuEnabled?MonitoringStream.Gpu:0)|(settings.MayFinderNetworkEnabled?MonitoringStream.Network:0)|
        (settings.MayFinderDiskActivityEnabled?MonitoringStream.Disk:0):
        id switch{"pc-health"=>MonitoringStream.Cpu|MonitoringStream.Ram|MonitoringStream.Disk|MonitoringStream.Gpu,"widget-cpu"=>MonitoringStream.Cpu,"widget-ram"=>MonitoringStream.Ram,"widget-gpu"=>MonitoringStream.Gpu,"widget-network"=>MonitoringStream.Network,"widget-disk" or "widget-disk-activity"=>MonitoringStream.Disk,_ when MayFinderDrivePins.FromPanel(id)!=null=>MonitoringStream.Disk,_=>MonitoringStream.None};
    // Compact tiles/pins show GPU utilization only. Video-memory, model and sensor
    // providers are needed solely by the views that actually display those fields.
    internal static HardwareReadDetail HardwareDetailsForView(string id)=>id switch
    {
        "widget-gpu"=>HardwareReadDetail.Models|HardwareReadDetail.VideoMemory|HardwareReadDetail.Sensors,
        "pc-health"=>HardwareReadDetail.Sensors,
        _=>HardwareReadDetail.Usage
    };
    private (WeakReference<StackPanel> Panel,string Id)[] VisibleViews()=>views.Where(v=>v.Panel.TryGetTarget(out var p)&&p.IsVisible&&(v.Id!="start"||app.StartMenu?.IsOpen==true)).ToArray();
    private async void Refresh()
    {
        if(disposed||work.Paused)return;backgroundCounters.Refresh();
        if(diagnostics)return;views.RemoveAll(v=>!v.Panel.TryGetTarget(out _));
        var visible=VisibleViews();
        var demand=app.Settings.SmartRamWarnings?MonitoringStream.Ram:MonitoringStream.None;
        var pinnedDemand=edgeDemand|customWidgetDemand|libraryWidgetDemand;
        if((pinnedDemand&MayFinderEdgeDemand.Cpu)!=0)demand|=MonitoringStream.Cpu;
        if((pinnedDemand&MayFinderEdgeDemand.Ram)!=0)demand|=MonitoringStream.Ram;
        if((pinnedDemand&MayFinderEdgeDemand.Gpu)!=0)demand|=MonitoringStream.Gpu;
        if((pinnedDemand&MayFinderEdgeDemand.Network)!=0)demand|=MonitoringStream.Network;
        if((pinnedDemand&(MayFinderEdgeDemand.Disk|MayFinderEdgeDemand.DiskActivity))!=0)demand|=MonitoringStream.Disk;
        foreach(var view in visible)demand|=StreamsForView(app.Settings,view.Id);
        // The monitoring hub shows a live reading beside every entry.
        bool hubWanted=visible.Any(v=>v.Id=="widgets");if(hubWanted)demand|=MonitoringStream.Cpu|MonitoringStream.Ram|MonitoringStream.Gpu|MonitoringStream.Network|MonitoringStream.Disk;
        if(MayFinderLayout.Strip(app.Settings)?MayFinderLayout.Shows(app.Settings,"Network"):MayFinderSlotSettings.ActiveSource(app.Settings)=="Network")demand|=MonitoringStream.Network;
        bool activityWanted=(pinnedDemand&MayFinderEdgeDemand.DiskActivity)!=0||hubWanted||visible.Any(v=>v.Id=="widget-disk-activity"||v.Id=="start"&&app.Settings.StartShowMonitoring&&app.Settings.MayFinderDiskActivityEnabled);
        bool networkDetailsWanted=visible.Any(v=>v.Id=="widget-network");
        bool ramDetailsWanted=visible.Any(v=>v.Id=="widget-ram"),cpuDetailsWanted=visible.Any(v=>v.Id=="widget-cpu");
        HardwareReadDetail hardwareDetails=HardwareReadDetail.Usage;foreach(var view in visible)hardwareDetails|=HardwareDetailsForView(view.Id);
        // Observe demand changes even while the worker is busy. Never publish
        // a baseline from a stream whose last consumer disappeared mid-poll.
        var dropped=observedDemand&~demand;
        bool demandChanged=observedDemand!=demand||observedActivityWanted!=activityWanted||observedNetworkDetails!=networkDetailsWanted||observedRamDetails!=ramDetailsWanted||observedCpuDetails!=cpuDetailsWanted||observedHardwareDetails!=hardwareDetails;
        // Details newly opened need their first reading even when a compact tile has just sampled.
        if(ramDetailsWanted&&!observedRamDetails)schedule.Request(MonitoringStream.Ram);
        if(cpuDetailsWanted&&!observedCpuDetails)schedule.Request(MonitoringStream.Cpu);
        // Per-app speeds need two TCP samples; take the first one as the panel opens, not on the next tick.
        if(networkDetailsWanted&&!observedNetworkDetails)schedule.Request(MonitoringStream.Network);
        if((hardwareDetails&~observedHardwareDetails)!=0)schedule.Request(MonitoringStream.Gpu);
        observedRamDetails=ramDetailsWanted;observedCpuDetails=cpuDetailsWanted;observedHardwareDetails=hardwareDetails;
        if(work.Busy)invalidatedDemand|=dropped;
        if((dropped&MonitoringStream.Cpu)!=0)samples.ResetCpuObservation();
        if((dropped&MonitoringStream.Network)!=0)samples.ResetNetworkObservation();
        observedDemand=demand;schedule.ObserveDemand(demand);
        if(observedActivityWanted!=activityWanted)
        {
            observedActivityWanted=activityWanted;activityGeneration++;
            if(!activityWanted){work.RequestRelease();diskActivitySamples=[];diskActivityWarmup.Reset();}
        }
        if(observedNetworkDetails!=networkDetailsWanted)
        {
            observedNetworkDetails=networkDetailsWanted;networkDetailsGeneration++;apps=[];
            if(networkDetailsWanted)resetNetworkDetails=true;
        }
        if(work.Busy){refreshPending|=demandChanged;return;}
        long demandTime=Environment.TickCount64;
        if(diskActivityWarmup.Update(activityWanted,demandTime))schedule.Request(MonitoringStream.Disk);
        var due=schedule.Due(app.Settings,demand,demandTime);if(due==MonitoringStream.None)return;
        bool cpuDue=(due&MonitoringStream.Cpu)!=0,ramDue=(due&MonitoringStream.Ram)!=0,gpuDue=(due&MonitoringStream.Gpu)!=0,networkDue=(due&MonitoringStream.Network)!=0,diskDue=(due&MonitoringStream.Disk)!=0;
        bool ramDetails=ramDue&&ramDetailsWanted,cpuDetails=cpuDue&&cpuDetailsWanted;
        if(!work.TryBegin(out int pauseGeneration))return;
        invalidatedDemand=MonitoringStream.None;int activityLease=activityGeneration,networkDetailsLease=networkDetailsGeneration;
        bool captureNetworkDetails=networkDue&&networkDetailsWanted,resetConnections=captureNetworkDetails&&resetNetworkDetails;
        if(captureNetworkDetails)resetNetworkDetails=false;
        try
        {
            var result=await Task.Run(()=>
            {
                long now=Environment.TickCount64;
                MonitorSnapshot? snap=cpuDue||ramDue||diskDue?SystemMonitor.Capture(false,diskDue,ramDetails,false,false,false,cpuDue,ramDue):null;
                MonitorHardware? hw=gpuDue?HardwareMonitor.Capture(hardwareDetails):null;string[]? ram=null;HardwareCpu[]? cpus=null;MayFinderNetworkApp[]? connections=null;
                if(captureNetworkDetails){if(resetConnections)network.ResetObservation();connections=network.Capture();}
                if(ramDetails&&modules.Length==0&&now-lastRamDetails>=10000){lastRamDetails=now;ram=ReadModules();}
                if(cpuDetails&&cpuModels.Length==0&&now-lastCpuDetails>=10000){lastCpuDetails=now;cpus=ReadCpuDetails();}
                MonitorNetwork[] counters=[];string[] aggregateIds=[];
                if(networkDue){var adapters=MayFinderAdapters.Capture();counters=adapters.Interfaces;aggregateIds=adapters.AggregateIds;}
                DiskActivitySample[]? activity=diskDue&&activityWanted?diskActivity.Capture((snap?.Drives??[]).Select(d=>d.Name)):null;
                return(snap,hw,ram,connections,counters,Stopwatch.GetTimestamp(),aggregateIds,cpus,activity);
            });
            if(disposed||!work.CanPublish(pauseGeneration))return;pollErrorLogged=false;
            var published=due&~invalidatedDemand;
            samples.ApplySnapshot(published,result.snap,ramDetails);
            if(result.activity!=null&&activityLease==activityGeneration&&observedActivityWanted){diskActivitySamples=result.activity;diskActivityWarmup.Sampled(Environment.TickCount64);}
            if((published&MonitoringStream.Gpu)!=0&&result.hw!=null){hardware=result.hw;if(cpuModels.Length==0&&hardware.Cpus.Count>0)cpuModels=hardware.Cpus.ToArray();}
            if((published&MonitoringStream.Cpu)!=0&&result.cpus is {Length:>0})cpuModels=result.cpus;
            if((published&MonitoringStream.Ram)!=0&&result.ram!=null)modules=result.ram;if((published&MonitoringStream.Network)!=0&&result.connections!=null&&networkDetailsLease==networkDetailsGeneration)apps=result.connections;
            samples.ApplyNetwork(published,result.counters,result.aggregateIds,result.Item6,Stopwatch.Frequency);
            if(published!=MonitoringStream.None){foreach(var v in VisibleViews())if((v.Id=="widgets"||(StreamsForView(app.Settings,v.Id)&published)!=0)&&v.Panel.TryGetTarget(out var panel))Render(panel,v.Id);Updated?.Invoke();}
        }
        catch(Exception error)
        {
            if(disposed||!work.CanPublish(pauseGeneration))return;
            if(!pollErrorLogged){pollErrorLogged=true;app.Store.Log(error);}
            snapshot=previous=null;hardware=null;cpuModels=[];modules=[];apps=[];samples.Processes=[];diskActivitySamples=[];diskActivity.Suspend();diskActivityWarmup.Reset();
            samples.ResetNetworkObservation();resetNetworkDetails=true;
            if(!disposed){foreach(var view in VisibleViews())if(view.Id!="widgets" && view.Panel.TryGetTarget(out var panel))Render(panel,view.Id);Updated?.Invoke();}
        }
        finally{work.Complete();if(refreshPending){refreshPending=false;Refresh();}}
    }
    private void Render(StackPanel panel,string id)
    {
        if(id=="pc-health"){RenderHealth(panel);return;}
        if(id=="widget-disk-activity"){RenderDiskActivity(panel);return;}
        if(MayFinderDrivePins.FromPanel(id) is string drive){RenderDisk(panel,drive);return;}
        if(id=="widget-network"){RenderNetwork(panel);return;}
        if(id=="start"){RenderStartWidgets(panel);return;}
        if(id=="widgets"){RenderHub(panel);return;}
        RenderMetricDetail(panel,id.Replace("widget-",""));
    }
    private string Value(string key)
    {
        if(diagnostics)return key switch{"cpu"=>"23%","ram"=>"21,43 ГБ","gpu"=>"28%",_=>"↑ 1,0 МБ/с"};
        return key switch{"cpu"=>snapshot!=null && SystemMonitor.Cpu(snapshot,previous) is double cpu?$"{cpu:0}%":"Измерение…","ram"=>snapshot?.Total is ulong total&&snapshot.Available is ulong available?Bytes(total-available):"Недоступно","gpu"=>hardware?.Gpus.Where(g=>g.Utilization.HasValue).Select(g=>g.Utilization!.Value).DefaultIfEmpty(double.NaN).Max() is double gpu&&double.IsFinite(gpu)?$"{gpu:0}%":"Недоступно",_=>$"↑ {Rate(NetworkRates.Upload)}  ↓ {Rate(NetworkRates.Download)}"};
    }
    private static string ShortLabel(string k)=>k switch{"cpu"=>"CPU","ram"=>"RAM","gpu"=>"GPU","disk-activity"=>Localization.Text("Disk activity"),_=>"Интернет"};
    private static FrameworkElement TrafficRow(string name,string up,string down,bool header=false)
    {
        var row=new Grid{Margin=new(0,5,0,5)};row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=new GridLength(75)});row.ColumnDefinitions.Add(new(){Width=new GridLength(75)});
        var title=Text(name,header?10:11);title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.VerticalAlignment=VerticalAlignment.Center;
        if(!header){var line=new DockPanel();var icon=new Border{Width=23,Height=23,CornerRadius=new(7),Background=MayFinderAppearance.Tile,Margin=new(0,0,7,0),Child=new TextBlock{Text=name.Length>0?name[..1]:"•",FontSize=11,Foreground=MayFinderAppearance.Ink,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};DockPanel.SetDock(icon,Dock.Left);line.Children.Add(icon);line.Children.Add(title);row.Children.Add(line);}else row.Children.Add(title);
        var upload=Text(up,header?10:11,!header);upload.TextWrapping=TextWrapping.NoWrap;upload.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(upload,1);row.Children.Add(upload);
        var download=Text(down,header?10:11,!header);download.TextWrapping=TextWrapping.NoWrap;download.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(download,2);row.Children.Add(download);return row;
    }
    private static string Label(string k)=>k switch{"cpu"=>"Процессор","ram"=>"Оперативная память","gpu"=>"Видеокарта","disk-activity"=>Localization.Text("Disk activity"),_=>"Интернет"};
    private static string Bytes(double value)=>MayFinderRateText.Capacity(value);
    private static string Rate(double? value)=>MayFinderRateText.Format(value);
    private static TextBlock Text(string text,double size,bool bold=false)=>new(){Text=text,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=MayFinderAppearance.Ink,TextWrapping=TextWrapping.Wrap,Margin=new(0,4,0,4)};
    private static Grid Row(string label,string value){var grid=new Grid{Margin=new(0,4,0,4)};grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.Children.Add(Text(label,12));var v=Text(value,12,true);Grid.SetColumn(v,1);v.Margin=new(10,4,0,4);grid.Children.Add(v);return grid;}
    private static Border Card(UIElement child){var card=MayFinderAppearance.Card(child);card.Padding=new(10);card.Margin=new(0,10,0,0);return card;}
    private static Border DetailCard(UIElement child){var card=MayFinderAppearance.Card(child);card.Padding=new(10);return card;}
    private static HardwareCpu[] ReadCpuDetails()
    {
        try
        {
            var rows=new List<HardwareCpu>();using var query=new ManagementObjectSearcher(new ManagementScope("root\\cimv2"),new ObjectQuery("SELECT Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed FROM Win32_Processor"),new EnumerationOptions{Timeout=TimeSpan.FromMilliseconds(500),ReturnImmediately=false});
            foreach(ManagementBaseObject item in query.Get())using(item)rows.Add(new(item["Name"]?.ToString()??"CPU",item["NumberOfCores"]==null?null:Convert.ToInt32(item["NumberOfCores"]),item["NumberOfLogicalProcessors"]==null?null:Convert.ToInt32(item["NumberOfLogicalProcessors"]),item["MaxClockSpeed"]==null?null:Convert.ToDouble(item["MaxClockSpeed"])));
            return rows.ToArray();
        }
        catch{return [];}
    }
    private static string[] ReadModules()
    {try{var rows=new List<string>();using var query=new ManagementObjectSearcher(new ManagementScope("root\\cimv2"),new ObjectQuery("SELECT DeviceLocator,Capacity,ConfiguredClockSpeed,SMBIOSMemoryType FROM Win32_PhysicalMemory"),new EnumerationOptions{Timeout=TimeSpan.FromMilliseconds(500),ReturnImmediately=false});foreach(ManagementBaseObject m in query.Get()){using(m){string type=Convert.ToInt32(m["SMBIOSMemoryType"]) switch{26=>"DDR4",34=>"DDR5",_=>"RAM"};rows.Add($"{m["DeviceLocator"]} · {type} · {Bytes(Convert.ToDouble(m["Capacity"]))} · {m["ConfiguredClockSpeed"]} МГц");}}return rows.ToArray();}catch{return [];}}
    public void Dispose(){disposed=true;diskActivity.Dispose();backgroundCounters.Dispose();app.SettingsChanged-=RepaintSettings;timer.Stop();counterAccess.Dispose();views.Clear();}
    private sealed class UniformGridCompat:System.Windows.Controls.Primitives.UniformGrid{internal UniformGridCompat(){Columns=2;}}
}
