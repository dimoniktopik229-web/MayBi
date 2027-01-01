using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using Windows.Devices.Radios;
using Windows.Devices.WiFi;
using Windows.Devices.Enumeration;
using Windows.Devices.Bluetooth;

namespace MayBi;
internal sealed record MayFinderConnection(string Name,string Address,string Kind);
internal sealed record MayFinderWireless(string Name,string Security,int Bars,string Id="",bool Connected=false,string Ipv4="",bool RequiresPassword=false,bool? AutoConnect=null,string Protocol="",string Band="",bool CanConnect=true) {internal string Ssid=>Name;internal int SignalBars=>Bars;}
internal sealed record MayFinderBluetooth(string Name,string State,string Id="",bool Connected=false,bool Paired=false,string Kind="Bluetooth",int? Battery=null,bool CanPair=false,bool CanConnect=false,bool CanDisconnect=false,ulong? Address=null,bool Classic=false,string BatteryReminderId="",int? CurrentBattery=null);
internal sealed partial class MayFinderSystem
{
    internal bool Diagnostics {get;}
    internal int NativeWriteCount {get;private set;}
    internal MayFinderSystem(bool diagnostics)=>Diagnostics=diagnostics;
    internal bool Write(Action action){if(Diagnostics)return false;NativeWriteCount++;action();return true;}
    internal void Settings(string page)=>Write(()=>_=App.Current?.Launch(()=>Process.Start(new ProcessStartInfo("ms-settings:"+page){UseShellExecute=true})?.Dispose()));
    internal MayFinderConnection[] Networks()
    {
        if(Diagnostics)return [new("Ethernet","192.0.2.24","Ethernet"),new("Home Wi-Fi","192.0.2.25","Wi-Fi")];
        var active=MayFinderAdapters.Capture().Interfaces.Select(n=>n.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return NetworkInterface.GetAllNetworkInterfaces().Where(n=>Guid.TryParse(n.Id,out var id)&&active.Contains(id.ToString("D")))
            .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork)
            .Select(a=>new MayFinderConnection(n.Name,a.Address.ToString(),n.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?"Wi-Fi":n.NetworkInterfaceType==NetworkInterfaceType.Ethernet?"Ethernet":"VPN / сеть"))).ToArray();
    }
}

