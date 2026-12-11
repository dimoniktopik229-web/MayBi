using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Enumeration;
using Windows.Devices.Radios;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
namespace MayBi;
internal static class MayFinderWirelessTests
{
    internal static void Run(Action<string,bool> test)
    {
        PeripheralBatteryTests.Run(test);
        BluetoothClassicDisconnectTests.Run(test);
        BluetoothAudioConnectionTests.Run(test);
        var system=new MayFinderSystem(true);var wifi=system.Wifi().GetAwaiter().GetResult();var radio=system.RadioInfo(RadioKind.WiFi).GetAwaiter().GetResult();
        test("Wireless diagnostics expose structured radio state without parsing translated captions",radio.Available&&radio.Enabled&&!radio.CanChange);
        test("Wireless WiFi snapshots identify actual fields without inventing saved auto connect state",wifi.Length==2&&wifi[0].Connected&&wifi[0].Id!=""&&wifi[0].Ipv4.StartsWith("192.0.2.")&&wifi[0].AutoConnect==null&&wifi[1].RequiresPassword==false);
        bool connected=system.ConnectWifi(wifi[0].Id,"synthetic-password",true).GetAwaiter().GetResult().Success;
        bool disconnected=system.DisconnectWifi(wifi[0].Id).GetAwaiter().GetResult().Success;
        bool changed=system.SetRadio(RadioKind.WiFi,false).GetAwaiter().GetResult().Success;
        int confirmations=0;
        bool paired=system.PairBluetooth("fixture",_=>{confirmations++;return System.Threading.Tasks.Task.FromResult(new MayFinderPairingResponse(true));}).GetAwaiter().GetResult().Success;
        test("Wireless diagnostic native write gate blocks radio connect disconnect and pairing without invoking confirmation",!connected&&!disconnected&&!changed&&!paired&&confirmations==0&&system.NativeWriteCount==0);
        var bluetooth=system.Bluetooth(true).GetAwaiter().GetResult();
        test("Wireless Bluetooth diagnostics separate paired connected and nearby devices",bluetooth.Any(value=>value.Paired&&value.Connected)&&bluetooth.Any(value=>!value.Paired&&value.CanPair));
        test("Wireless Bluetooth unknown battery is null and diagnostic disconnect never writes",bluetooth.Any(value=>value.Battery==null)&&bluetooth.All(value=>!value.CanDisconnect)&&!system.DisconnectBluetooth("fixture").GetAwaiter().GetResult().Success&&system.NativeWriteCount==0);
        test("Wireless battery values preserve unknown and valid zero without default numbers",MayFinderSystem.BluetoothBattery(null)==null&&MayFinderSystem.BluetoothBattery((byte)101)==null&&MayFinderSystem.BluetoothBattery((byte)255)==null&&MayFinderSystem.BluetoothBattery((byte)0)==0&&MayFinderSystem.BluetoothBattery((byte)72)==72);
        var adapter=Guid.NewGuid();string id=MayFinderSystem.WifiIdentity(adapter,"Exact user SSID",8,6);
        test("Wireless network identity separates adapters and security while preserving user SSID",id==MayFinderSystem.WifiIdentity(adapter,"Exact user SSID",8,6)&&id!=MayFinderSystem.WifiIdentity(Guid.NewGuid(),"Exact user SSID",8,6)&&id!=MayFinderSystem.WifiIdentity(adapter,"Exact user SSID",5,6));
        test("Wireless current profile distinguishes equal SSIDs with open and WPA security",MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",8,6,adapter,"Same SSID",8,6)&&!MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",2,0,adapter,"Same SSID",8,6)&&!MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",8,2,adapter,"Same SSID",8,6));
        test("Wireless disconnect profile match rejects another adapter missing profile and case changed SSID",!MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",8,6,Guid.NewGuid(),"Same SSID",8,6)&&!MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",8,6,null,null,null,null)&&!MayFinderSystem.WifiConnectionMatches(adapter,"Same SSID",8,6,adapter,"same ssid",8,6));
        test("Wireless open WiFi requires both open authentication and no encryption",MayFinderSystem.IsOpenWifi(2,0)&&!MayFinderSystem.IsOpenWifi(2,2)&&!MayFinderSystem.IsOpenWifi(8,6));
        test("Wireless enterprise authentication never pretends to be a password only PSK network",MayFinderSystem.EnterpriseWifi(7)&&MayFinderSystem.EnterpriseWifi(10)&&!MayFinderSystem.EnterpriseWifi(8));
        WifiCredentials(test);
        test("Wireless frequency band derives from actual kilohertz and unknown stays blank",MayFinderSystem.WifiBand(2412000)=="2,4 ГГц"&&MayFinderSystem.WifiBand(5180000)=="5 ГГц"&&MayFinderSystem.WifiBand(5955000)=="6 ГГц"&&MayFinderSystem.WifiBand(0)=="");
        system.SetRadioFixture(RadioKind.WiFi,false);system.SetRadioFixture(RadioKind.Bluetooth,true);
        var wifiOff=system.RadioInfo(RadioKind.WiFi).GetAwaiter().GetResult();var bluetoothOn=system.RadioInfo(RadioKind.Bluetooth).GetAwaiter().GetResult();
        test("Wireless explicit radio fixtures independently expose WiFi OFF and Bluetooth ON",!wifiOff.Enabled&&wifiOff.CanChange&&bluetoothOn.Enabled&&bluetoothOn.CanChange);
        bool radioSet=system.SetRadio(RadioKind.WiFi,true).GetAwaiter().GetResult().Success;system.ToggleRadio(RadioKind.Bluetooth).GetAwaiter().GetResult();
        test("Wireless shared radio setter and toggle mutate explicit fixtures without native writes",radioSet&&system.RadioInfo(RadioKind.WiFi).GetAwaiter().GetResult().Enabled&&!system.RadioInfo(RadioKind.Bluetooth).GetAwaiter().GetResult().Enabled&&system.NativeWriteCount==0);
        system.SetRadioFixture(RadioKind.WiFi,null);bool resetBlocked=!system.SetRadio(RadioKind.WiFi,false).GetAwaiter().GetResult().Success;
        test("Wireless nullable fixture reset restores the default diagnostic write gate",resetBlocked&&!system.RadioInfo(RadioKind.WiFi).GetAwaiter().GetResult().CanChange);
        bool realRejected=false;var production=new MayFinderSystem(false);try{production.SetRadioFixture(RadioKind.WiFi,false);}catch(InvalidOperationException){realRejected=true;}
        test("Wireless production rejects radio fixtures before any native actions",realRejected&&production.NativeWriteCount==0);
        bool removed=false,cancelled=false;var pending=new TaskCompletionSource<MayFinderPairingResponse>(TaskCreationOptions.RunContinuationsAsynchronously);CancellationTokenRegistration registration=default;
        try
        {
            MayFinderSystem.ConfirmBluetoothPairing("Synthetic device",DevicePairingKinds.ConfirmPinMatch,"123456",request=>
            {registration=request.Cancellation.Register(()=>{removed=true;pending.TrySetResult(new(false));});return pending.Task;},null,CancellationToken.None,TimeSpan.FromMilliseconds(20)).GetAwaiter().GetResult();
        }
        catch(OperationCanceledException){cancelled=true;}
        finally{registration.Dispose();}
        test("Wireless pairing timeout cancels the actual UI request and releases its pending prompt",removed&&pending.Task.IsCompleted&&(cancelled||!pending.Task.Result.Accepted));
        CancellationToken promptToken=default;
        var accepted=MayFinderSystem.ConfirmBluetoothPairing("Synthetic device",DevicePairingKinds.ConfirmOnly,"",request=>{promptToken=request.Cancellation;return Task.FromResult(new MayFinderPairingResponse(true));},null,CancellationToken.None,TimeSpan.FromSeconds(60)).GetAwaiter().GetResult();
        test("Wireless completed pairing confirmation cancels and disposes prompt lifetime after returning the user choice",accepted.Accepted&&promptToken.IsCancellationRequested);
    }

    private static void WifiCredentials(Action<string,bool> test)
    {
        const string password=" Synthetic! ";
        var authentication=NetworkAuthenticationType.Wpa3Sae;
        bool preserved=false;
        try
        {
            var result=MayFinderSystem.RequestWifiConnection(authentication,password,credential=>
                Task.FromResult(credential?.Password==password?WiFiConnectionStatus.Success:WiFiConnectionStatus.InvalidCredential)).GetAwaiter().GetResult();
            preserved=result.Success;
        }
        catch(ArgumentException error)when(error.HResult==unchecked((int)0x80070057)){}
        test("Wireless WPA3 connection preserves OS success and the exact passphrase including spaces",preserved);

        bool attempted=false;
        bool rejected=false;
        try
        {
            var result=MayFinderSystem.RequestWifiConnection(authentication,"short",_=>
            {
                attempted=true;
                return Task.FromResult(WiFiConnectionStatus.Success);
            }).GetAwaiter().GetResult();
            rejected=!result.Success;
        }
        catch(ArgumentException error)when(error.HResult==unchecked((int)0x80070057)){}
        test("Wireless WPA3 rejects a short passphrase before calling the OS",rejected&&!attempted);

        attempted=false;
        var overlong=MayFinderSystem.RequestWifiConnection(authentication,new string('A',64),_=>
        {
            attempted=true;
            return Task.FromResult(WiFiConnectionStatus.Success);
        }).GetAwaiter().GetResult();
        test("Wireless WPA3 rejects a 64-character raw WPA2 key",!overlong.Success&&!attempted);

        var saved=MayFinderSystem.RequestWifiConnection(authentication,"",credential=>
            Task.FromResult(credential==null?WiFiConnectionStatus.Success:WiFiConnectionStatus.InvalidCredential)).GetAwaiter().GetResult();
        test("Wireless WPA3 allows Windows to use a saved profile when the password is blank",saved.Success);

        var incorrect=MayFinderSystem.RequestWifiConnection(authentication,password,_=>
            Task.FromResult(WiFiConnectionStatus.InvalidCredential)).GetAwaiter().GetResult();
        test("Wireless WPA3 reports a credential rejection from the OS",!incorrect.Success&&incorrect.Message==Localization.Text("Check the network password."));

        var invalidRequest=MayFinderSystem.RequestWifiConnection(authentication,password,_=>
            Task.FromException<WiFiConnectionStatus>(new ArgumentException(password))).GetAwaiter().GetResult();
        test("Wireless WPA3 handles a rejected request without exposing credential data",!invalidRequest.Success&&!invalidRequest.Message.Contains(password,StringComparison.Ordinal));

        bool cancelled=false;
        try
        {
            MayFinderSystem.RequestWifiConnection(authentication,password,_=>
                Task.FromCanceled<WiFiConnectionStatus>(new CancellationToken(true))).GetAwaiter().GetResult();
        }
        catch(OperationCanceledException){cancelled=true;}
        test("Wireless WPA3 credential lifetime preserves cancellation",cancelled);
    }
}
