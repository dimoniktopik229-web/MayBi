using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Radios;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
using Windows.Security.Credentials;

namespace MayBi;
internal sealed record MayFinderRadio(bool Available,bool Enabled,bool CanChange,string Status);
internal sealed record MayFinderOperationResult(bool Success,string Message,bool Unsupported=false);

internal sealed partial class MayFinderSystem
{
    private readonly SemaphoreSlim wifiGate=new(1,1);
    private readonly Dictionary<string,(WiFiAdapter Adapter,WiFiAvailableNetwork Network)> wifiChoices=new(StringComparer.Ordinal);
    private readonly Dictionary<string,bool> wifiReconnectChoices=new(StringComparer.Ordinal);
    private readonly object radioFixtureGate=new();
    private readonly Dictionary<RadioKind,bool> radioFixtures=new();
    internal void SetRadioFixture(RadioKind kind,bool? enabled)
    {
        if(!Diagnostics)throw new InvalidOperationException("Radio fixtures require isolated diagnostics.");
        lock(radioFixtureGate){if(enabled.HasValue)radioFixtures[kind]=enabled.Value;else radioFixtures.Remove(kind);}
    }
    internal async Task<MayFinderRadio> RadioInfo(RadioKind kind)
    {
        if(Diagnostics){lock(radioFixtureGate){bool fixture=radioFixtures.TryGetValue(kind,out bool enabled);return new(true,fixture?enabled:true,fixture,(fixture&&!enabled?"Выключен":"Включён")+" · пример");}}
        try
        {
            var radio=(await Radio.GetRadiosAsync()).FirstOrDefault(value=>value.Kind==kind);
            return radio==null?new(false,false,false,"Адаптер не найден"):new(true,radio.State==RadioState.On,radio.State is RadioState.On or RadioState.Off,radio.State==RadioState.On?"Включён":radio.State==RadioState.Disabled?"Отключён системой или аппаратным переключателем":"Выключен");
        }
        catch(Exception error)when(error is COMException or UnauthorizedAccessException){return new(false,false,false,"Windows не предоставила доступ к адаптеру.");}
    }
    internal async Task<string> RadioStatus(RadioKind kind)=>(await RadioInfo(kind)).Status;
    internal async Task<MayFinderOperationResult> SetRadio(RadioKind kind,bool enabled)
    {
        if(Diagnostics)
        {
            lock(radioFixtureGate){if(!radioFixtures.ContainsKey(kind))return new(false,"Диагностика: изменения отключены");radioFixtures[kind]=enabled;return new(true,(enabled?"Включён":"Выключен")+" · пример");}
        }
        try
        {
            if(await Radio.RequestAccessAsync()!=RadioAccessStatus.Allowed)return new(false,"Windows запретила управление адаптером.");
            var radio=(await Radio.GetRadiosAsync()).FirstOrDefault(value=>value.Kind==kind);
            if(radio==null)return new(false,"Адаптер не найден");
            if(radio.State==RadioState.Disabled)return new(false,"Адаптер отключён системой или аппаратным переключателем.");
            if((radio.State==RadioState.On)==enabled)return new(true,enabled?"Включён":"Выключен");
            NativeWriteCount++;var result=await radio.SetStateAsync(enabled?RadioState.On:RadioState.Off);
            return new(result==RadioAccessStatus.Allowed,result==RadioAccessStatus.Allowed?(enabled?"Включён":"Выключен"):"Windows запретила изменение: "+result);
        }
        catch(Exception error)when(error is COMException or UnauthorizedAccessException){return new(false,"Не удалось изменить состояние адаптера.");}
    }
    internal async Task<string> ToggleRadio(RadioKind kind)
    {var state=await RadioInfo(kind);return (await SetRadio(kind,!state.Enabled)).Message;}
    internal async Task<MayFinderWireless[]> Wifi(CancellationToken cancellation=default)
    {
        if(Diagnostics)return [new("Home Wi-Fi","WPA2-Personal",4,"fixture-home",true,"192.0.2.25",true,null,"802.11ac","5 ГГц"),new("Guest","Открытая сеть",3,"fixture-guest",false,"",false,null,"802.11n","2,4 ГГц")];
        await wifiGate.WaitAsync(cancellation);
        try
        {
            if(await WiFiAdapter.RequestAccessAsync().AsTask(cancellation)!=WiFiAccessStatus.Allowed)
                throw new InvalidOperationException("Windows не предоставила доступ к Wi-Fi. Проверь разрешение на местоположение в параметрах Windows.");
            var adapters=await WiFiAdapter.FindAllAdaptersAsync().AsTask(cancellation);var result=new List<MayFinderWireless>();wifiChoices.Clear();
            foreach(var adapter in adapters)
            {
                cancellation.ThrowIfCancellationRequested();await adapter.ScanAsync().AsTask(cancellation);
                var profile=await adapter.NetworkAdapter.GetConnectedProfileAsync().AsTask(cancellation);
                string ipv4=WifiIpv4(adapter.NetworkAdapter.NetworkAdapterId);
                foreach(var network in adapter.NetworkReport.AvailableNetworks.GroupBy(value=>(value.Ssid,value.SecuritySettings.NetworkAuthenticationType,value.SecuritySettings.NetworkEncryptionType)).Select(group=>group.OrderByDescending(value=>value.SignalBars).First()))
                {
                    string id=WifiIdentity(adapter.NetworkAdapter.NetworkAdapterId,network.Ssid,(int)network.SecuritySettings.NetworkAuthenticationType,(int)network.SecuritySettings.NetworkEncryptionType);
                    wifiChoices[id]=(adapter,network);
                    bool current=CurrentWifiMatches(adapter,network,profile);
                    bool open=IsOpenWifi((int)network.SecuritySettings.NetworkAuthenticationType,(int)network.SecuritySettings.NetworkEncryptionType);
                    bool canConnect=network.Ssid.Length>0&&!EnterpriseWifi((int)network.SecuritySettings.NetworkAuthenticationType);
                    result.Add(new(network.Ssid.Length==0?"Скрытая сеть":network.Ssid,WifiSecurity((int)network.SecuritySettings.NetworkAuthenticationType,(int)network.SecuritySettings.NetworkEncryptionType),Math.Clamp((int)network.SignalBars,0,5),id,current,current?ipv4:"",!open&&(int)network.SecuritySettings.NetworkAuthenticationType!=12,wifiReconnectChoices.TryGetValue(id,out bool automatic)?automatic:null,WifiProtocol(network.PhyKind.ToString()),WifiBand(network.ChannelCenterFrequencyInKilohertz),canConnect));
                }
            }
            return result.OrderByDescending(value=>value.Connected).ThenByDescending(value=>value.Bars).ThenBy(value=>value.Name).ToArray();
        }
        finally{wifiGate.Release();}
    }
    internal async Task<MayFinderOperationResult> ConnectWifi(string id,string? password,bool autoConnect,CancellationToken cancellation=default)
    {
        if(Diagnostics)return new(false,"Диагностика: подключения отключены");
        await wifiGate.WaitAsync(cancellation);
        try
        {
            if(!wifiChoices.TryGetValue(id,out var choice))return new(false,"Сеть больше недоступна. Обнови список.");
            if(choice.Network.Ssid.Length==0)return new(false,"Для скрытой сети нужен отдельный профиль с именем сети в Windows.",true);
            var authentication=choice.Network.SecuritySettings.NetworkAuthenticationType;
            if(EnterpriseWifi((int)authentication))return new(false,"Для корпоративной сети нужен профиль проверки подлинности Windows.",true);
            cancellation.ThrowIfCancellationRequested();var reconnect=autoConnect?WiFiReconnectionKind.Automatic:WiFiReconnectionKind.Manual;
            var result=await RequestWifiConnection(authentication,password,async credential=>
            {
                NativeWriteCount++;
                var operation=credential==null?choice.Adapter.ConnectAsync(choice.Network,reconnect):choice.Adapter.ConnectAsync(choice.Network,reconnect,credential);
                return (await operation.AsTask(cancellation)).ConnectionStatus;
            });
            if(result.Success)wifiReconnectChoices[id]=autoConnect;
            return result;
        }
        catch(OperationCanceledException){return new(false,"Подключение отменено. Проверь текущее состояние сети.");}
        catch(Exception error)when(error is COMException or UnauthorizedAccessException){return new(false,"Windows не разрешила подключение к этой сети.");}
        finally{wifiGate.Release();}
    }
    internal static async Task<MayFinderOperationResult> RequestWifiConnection(NetworkAuthenticationType authentication,string? password,
        Func<PasswordCredential?,Task<WiFiConnectionStatus>> connect)
    {
        const int invalidArgument=unchecked((int)0x80070057);
        bool hasPassword=!string.IsNullOrEmpty(password);
        if(hasPassword&&authentication==NetworkAuthenticationType.Wpa3Sae&&
            (password!.Length is <8 or >63||password.Any(char.IsControl)))
            return new(false,Localization.Text("A WPA3-Personal password must contain 8–63 printable characters."));

        try
        {
            var status=await connect(hasPassword?new PasswordCredential{Password=password!}:null);
            return new(status==WiFiConnectionStatus.Success,WifiConnectMessage(status,hasPassword));
        }
        catch(Exception error)when(error.HResult==invalidArgument)
        {
            return new(false,Localization.Text("Windows rejected the Wi-Fi connection request. Refresh the network list and try again."));
        }
    }
    internal async Task<MayFinderOperationResult> DisconnectWifi(string id,CancellationToken cancellation=default)
    {
        if(Diagnostics)return new(false,"Диагностика: отключения отключены");
        await wifiGate.WaitAsync(cancellation);
        try
        {
            if(!wifiChoices.TryGetValue(id,out var choice))return new(false,"Сеть больше недоступна. Обнови список.");
            var profile=await choice.Adapter.NetworkAdapter.GetConnectedProfileAsync().AsTask(cancellation);
            if(!CurrentWifiMatches(choice.Adapter,choice.Network,profile))return new(false,"Это подключение уже изменилось. Обнови список.");
            cancellation.ThrowIfCancellationRequested();NativeWriteCount++;choice.Adapter.Disconnect();return new(true,"Отключено");
        }
        catch(Exception error)when(error is COMException or UnauthorizedAccessException){return new(false,"Windows не разрешила отключение Wi-Fi.");}
        finally{wifiGate.Release();}
    }
    internal static string WifiIdentity(Guid adapter,string ssid,int authentication,int encryption)=>adapter.ToString("N")+"."+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ssid+"\0"+authentication+"\0"+encryption)));
    internal static bool WifiConnectionMatches(Guid adapter,string ssid,int authentication,int encryption,Guid? connectedAdapter,string? connectedSsid,int? connectedAuthentication,int? connectedEncryption)=>
        ssid.Length>0&&connectedAdapter==adapter&&string.Equals(ssid,connectedSsid,StringComparison.Ordinal)&&connectedAuthentication==authentication&&connectedEncryption==encryption;
    private static bool CurrentWifiMatches(WiFiAdapter adapter,WiFiAvailableNetwork network,ConnectionProfile? profile)
    {
        if(profile?.IsWlanConnectionProfile!=true||profile.NetworkAdapter==null||profile.NetworkSecuritySettings==null)return false;
        return WifiConnectionMatches(adapter.NetworkAdapter.NetworkAdapterId,network.Ssid,(int)network.SecuritySettings.NetworkAuthenticationType,(int)network.SecuritySettings.NetworkEncryptionType,
            profile.NetworkAdapter.NetworkAdapterId,profile.WlanConnectionProfileDetails.GetConnectedSsid(),(int)profile.NetworkSecuritySettings.NetworkAuthenticationType,(int)profile.NetworkSecuritySettings.NetworkEncryptionType);
    }
    internal static bool IsOpenWifi(int authentication,int encryption)=>authentication is 0 or 2&&encryption==0;
    internal static bool EnterpriseWifi(int authentication)=>authentication is 4 or 7 or 10 or 13;
    internal static string WifiSecurity(int authentication,int encryption)=>IsOpenWifi(authentication,encryption)?"Открытая сеть":authentication switch{3=>"WEP",4=>"WPA-Enterprise",5=>"WPA-Personal",7=>"WPA2-Enterprise",8=>"WPA2-Personal",10=>"WPA3-Enterprise (192-bit)",11=>"WPA3-Personal",12=>"Enhanced Open (OWE)",13=>"WPA3-Enterprise",_=>"Защищено"};
    internal static string WifiBand(int frequencyKhz)=>frequencyKhz is >=2400000 and <2500000?"2,4 ГГц":frequencyKhz is >=4900000 and <5925000?"5 ГГц":frequencyKhz is >=5925000 and <=7125000?"6 ГГц":"";
    private static string WifiProtocol(string phy)=>phy switch{"Ht"=>"802.11n","Vht"=>"802.11ac","He"=>"802.11ax","Eht"=>"802.11be","Ofdm"=>"802.11a","Erp"=>"802.11g","Hrdsss"=>"802.11b",_=>phy is "Unknown" or "Any"?"":phy};
    private static string WifiIpv4(Guid adapter)=>NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(value=>Guid.TryParse(value.Id,out var id)&&id==adapter)?.GetIPProperties().UnicastAddresses.FirstOrDefault(value=>value.Address.AddressFamily==AddressFamily.InterNetwork)?.Address.ToString()??"";
    private static string WifiConnectMessage(WiFiConnectionStatus status,bool hasPassword)=>status switch
    {
        WiFiConnectionStatus.Success=>"Подключено",
        WiFiConnectionStatus.InvalidCredential=>Localization.Text(hasPassword?"Check the network password.":"Enter the network password."),
        WiFiConnectionStatus.NetworkNotAvailable=>"Сеть больше недоступна.",
        WiFiConnectionStatus.AccessRevoked=>"Windows отозвала разрешение на подключение.",
        WiFiConnectionStatus.Timeout=>"Сеть не ответила вовремя.",
        WiFiConnectionStatus.UnsupportedAuthenticationProtocol=>"Windows не поддерживает способ защиты этой сети.",
        _=>"Не удалось подключиться: "+status
    };
}
