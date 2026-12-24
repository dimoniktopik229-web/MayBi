using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
namespace MayBi;
internal static class MayFinderWidgetTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("Audio endpoint icons use documented form factors with a generic missing-property fallback",MayFinderPanels.EndpointIcon(9)=="screen"&&MayFinderPanels.EndpointIcon(3)=="headphones"&&MayFinderPanels.EndpointIcon(5)=="headphones"&&MayFinderPanels.EndpointIcon(4)=="mic"&&MayFinderPanels.EndpointIcon(1)=="volume"&&MayFinderPanels.EndpointIcon(null)=="volume"&&MayFinderPanels.EndpointIcon(10)=="volume"&&MayFinderPanels.EndpointIcon(null,true)=="mic"&&new int?[]{1,3,4,5,9,null}.All(form=>Icons.Has(MayFinderPanels.EndpointIcon(form))));
        NetworkCounterTests.Run(test);
        MayFinderWirelessTests.Run(test);
        var pendingTcp=MayFinderWidgets.NetworkAccessPresentation(true,true);var needsTcp=MayFinderWidgets.NetworkAccessPresentation(true,false);
        test("Network counter approved helper suppresses duplicate permission prompts while keeping unavailable rates explicit",!pendingTcp.ShowPermission&&pendingTcp.StatusOverride!=null&&!pendingTcp.StatusOverride.Contains("разрешить",StringComparison.OrdinalIgnoreCase)&&needsTcp.ShowPermission&&needsTcp.StatusOverride==null);
        MayFinderBrightnessTests.Run(test);
        // A restricted account may refuse Windows data protection; the remaining tests still run.
        try{TrayCaptureTests.Run(test);}
        catch(System.Security.Cryptography.CryptographicException error){test("Tray handoff needs Windows data protection: "+error.HResult.ToString("X8"),false);}
        MayFinderTrayContextTests.Run(test);
        MayFinderPopupPlacementTests.Run(test);
        var apps=MayFinderNetwork.Aggregate(new (uint,double?,double?)[]{(1,10,20),(1,null,null),(2,100,200),(3,null,null)},pid=>"App "+pid);
        test("Network apps sort by measured combined traffic",apps[0].Pid==2);
        test("New TCP connection preserves available process rates with partial flag",apps[1].Pid==1 && apps[1].Upload==10 && apps[1].Download==20 && apps[1].Partial);
        test("Unavailable TCP statistics never become a fabricated zero",apps[2].Upload==null && apps[2].Download==null);
        var fractional=MayFinderNetwork.Aggregate(new (uint,double?,double?)[]{(1,0,0),(2,null,0.5),(3,null,null)},pid=>"App "+pid);
        test("Network ordering places partial measured activity above measured zero and unknown",fractional.Select(row=>row.Pid).SequenceEqual(new[]{2,1,3})&&fractional[0].Upload==null&&fractional[0].Download==0.5&&fractional[0].Partial);
        var initialOrder=MayFinderNetwork.OrderApps(new[]{new MayFinderNetworkApp("Beta",2,1,100,1),new MayFinderNetworkApp("Alpha",1,1,1,1),new MayFinderNetworkApp("Waiting",3,1,null,null,true)});
        var updatedOrder=MayFinderNetwork.OrderApps(new[]{initialOrder[0] with {Upload=0,Download=0},initialOrder[1] with {Upload=50,Download=100},initialOrder[2]});
        var tiedOrder=MayFinderNetwork.OrderApps(new[]{new MayFinderNetworkApp("Beta",2,1,5,5),new MayFinderNetworkApp("Alpha",1,1,10,0)});
        test("Network ordering refreshes with rates and breaks measured ties by name",initialOrder.Select(row=>row.Pid).SequenceEqual(new[]{2,1,3})&&updatedOrder.Select(row=>row.Pid).SequenceEqual(new[]{1,2,3})&&tiedOrder.Select(row=>row.Pid).SequenceEqual(new[]{1,2}));
        var ranked=MayFinderWidgets.VisibleNetworkApps(new[]{new MayFinderNetworkApp("Unknown",31,1,null,null,true),new MayFinderNetworkApp("Idle",32,1,0,0),new MayFinderNetworkApp("Active",33,2,1024,2048),new MayFinderNetworkApp("Partly measured",34,2,null,512,true)});
        test("Compact application traffic puts current measured activity first and preserves idle and unknown rows",ranked.Select(row=>row.Pid).SequenceEqual(new[]{33,34,32,31})&&ranked[^1].Upload==null);
        test("Application traffic labels carry their own byte kilobyte megabyte and gigabyte units",MayFinderWidgets.AppTrafficNumber(820*1024)=="820 "+Localization.Text("KB/s")&&MayFinderWidgets.AppTrafficNumber(0)=="0 "+Localization.Text("B/s")&&MayFinderWidgets.AppTrafficNumber(2*1024*1024)=="2 "+Localization.Text("MB/s")&&MayFinderWidgets.AppTrafficNumber(1024d*1024*1024)=="1 "+Localization.Text("GB/s")&&MayFinderWidgets.AppTrafficNumber(null)=="—"&&MayFinderWidgets.AppTrafficNumber(double.NaN)=="—"&&MayFinderWidgets.AppTrafficNumber(1)=="1 "+Localization.Text("B/s")&&MayFinderWidgets.AppTrafficNumber(.1)=="<1 "+Localization.Text("B/s"));
        const string measuredStatus="Скорости TCP · без UDP и QUIC · новые соединения ожидают второй замер";
        test("Compact traffic footer shortens only a known measured state and keeps waiting denial and errors explicit",MayFinderWidgets.NetworkTrafficFooter(measuredStatus,ranked)=="Текущий трафик · TCP"&&MayFinderWidgets.NetworkTrafficFooter(measuredStatus,new[]{ranked[^1]}).Contains("второго замера",StringComparison.Ordinal)&&MayFinderWidgets.NetworkTrafficFooter("Доступ к TCP запрещён",ranked)=="Доступ к TCP запрещён"&&MayFinderWidgets.NetworkTrafficFooter("Счётчики TCP недоступны: example",[])=="Счётчики TCP недоступны: example");
        int iconLoads=0;var iconCache=new NetworkProcessIconCache(_=>{iconLoads++;return Task.FromResult<ImageSource?>(null);});
        var identity=new NetworkProcessIdentity(14,100,"synthetic.exe");var firstIcon=iconCache.Get(identity);var sameIcon=iconCache.Get(identity);iconCache.Get(identity with{Created=101});iconCache.Get(identity with{Pid=15});
        test("Traffic icons cache the stable PID and creation identity while PID reuse requests a fresh icon without native access",ReferenceEquals(firstIcon,sameIcon)&&iconLoads==3);
        test("Counter reset and first sample have no rate",SystemMonitor.Rate(2,4,1)==null && SystemMonitor.Rate(2,null,1)==null);
        var selected=MayFinderAdapters.Select(new[]{
            new MayFinderAdapter("ethernet","Ethernet",1,6,5,true,true,true,100,30),
            new MayFinderAdapter("ethernet","Duplicate API identity",1,6,5,true,true,true,100,30),
            new MayFinderAdapter("wfp","WFP Native MAC",2,6,7,true,true,true,100,30),
            new MayFinderAdapter("qos","QoS Packet Scheduler",3,6,2,true,true,true,100,30),
            new MayFinderAdapter("inactive","Ethernet unplugged",4,6,5,false,true,true,100,30),
            new MayFinderAdapter("no-route","Unrouted virtual switch",5,6,0,true,true,false,100,30),
            new MayFinderAdapter("loop","Loopback",6,24,0,true,true,true,100,30),
            new MayFinderAdapter("wifi","Wi-Fi",7,71,5,true,true,true,200,40),
            new MayFinderAdapter("vpn","Work VPN",8,131,0,true,true,true,50,20),
            new MayFinderAdapter("apipa","Unconfigured",9,6,5,true,false,true,100,30)});
        test("MayFinder IP interfaces exclude WFP QoS down unrouted loopback and unconfigured endpoints",selected.Length==3);
        test("MayFinder retains physical Ethernet Wi-Fi and routed VPN without name matching",Array.Exists(selected,a=>a.Id=="ethernet")&&Array.Exists(selected,a=>a.Id=="wifi")&&Array.Exists(selected,a=>a.Id=="vpn"));
        test("MayFinder logical adapter counters are counted once",System.Linq.Enumerable.Sum(selected,a=>a.Received)==350 && System.Linq.Enumerable.Sum(selected,a=>a.Sent)==90);
        var diagnosticTray=MayFinderTrayBackend.Load(true).GetAwaiter().GetResult();
        test("MayFinder own tray backend diagnostics never enumerate personal notification icons",diagnosticTray.Items.Count==0&&diagnosticTray.Status==MayFinderTrayBackend.DiagnosticStatus);
        test("MayFinder own tray actions reject a pinned taskbar app with the same registered Steam tooltip",!MayFinderTrayBackend.IsNotificationIconControl("Taskbar.TaskListButtonAutomationPeer","Appid: Steam","Steam",false)&&MayFinderTrayBackend.IsNotificationIconControl("SystemTray.NotifyIconView","SystemTrayIcon","Steam",false)&&MayFinderTrayBackend.IsNotificationIconControl("SystemTray.NormalButton","SystemTrayIcon","Steam",true));
        test("MayFinder own tray actions exclude input clock Omni and Chevron controls",!MayFinderTrayBackend.IsNotificationIconControl("SystemTray.NormalButton","SystemTrayIcon","Индикатор ввода в области уведомлений Русский",false)&&!MayFinderTrayBackend.IsNotificationIconControl("SystemTray.OmniButton","SystemTrayIcon","Часы",false)&&!MayFinderTrayBackend.IsNotificationIconControl("SystemTray.NormalButton","SystemTrayIcon","Показать скрытые значки",true));
        var syntheticTrayItem=new MayFinderTrayItem("fixture","Synthetic tray icon","fixture.exe",null,false,true,true);
        test("MayFinder own tray backend diagnostic action guard rejects claimed fixture capabilities",!MayFinderTrayBackend.Invoke(syntheticTrayItem,false,new System.Windows.Point(12,12),true).GetAwaiter().GetResult()&&!MayFinderTrayBackend.Invoke(syntheticTrayItem,true,new System.Windows.Point(12,12),true).GetAwaiter().GetResult());
        test("MayFinder native interface structure matches Windows SDK flags and counter offsets",MayFinderAdapters.NativeLayoutValid);
        var totals=MayFinderAdapters.AggregateIds(selected);
        test("MayFinder physical uplink total excludes duplicate VPN transport layer",totals.Length==2 && !Array.Exists(totals,a=>a=="vpn"));
        test("MayFinder VPN-only connectivity remains measurable",MayFinderAdapters.AggregateIds(Array.FindAll(selected,a=>a.Id=="vpn")).Length==1);
        test("MayFinder accepts IPv6 link-local gateway but rejects unspecified gateway",MayFinderAdapters.ValidGateway(System.Net.IPAddress.Parse("fe80::1"))&&!MayFinderAdapters.ValidGateway(System.Net.IPAddress.IPv6Any));
    }
}
