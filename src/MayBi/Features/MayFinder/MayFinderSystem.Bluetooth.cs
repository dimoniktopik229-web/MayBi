using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Foundation;

namespace MayBi;
internal sealed record MayFinderPairingRequest(string Name,DevicePairingKinds Kind,string Pin,CancellationToken Cancellation);
internal sealed record MayFinderPairingResponse(bool Accepted,string Pin="");

internal sealed partial class MayFinderSystem
{
    private readonly SemaphoreSlim bluetoothGate=new(1,1);
    private readonly Dictionary<string,DeviceInformation> bluetoothChoices=new(StringComparer.Ordinal);
    private readonly Dictionary<string,BluetoothClassicTarget> bluetoothClassicChoices=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Guid> bluetoothAudioChoices=new(StringComparer.Ordinal);
    private const string BluetoothConnectedProperty="System.Devices.Aep.IsConnected";
    private const string BluetoothContainerProperty="System.Devices.Aep.ContainerId";
    private const string BluetoothBatteryProperty="System.Devices.BatteryLife";
    private static readonly string[] bluetoothProperties={BluetoothConnectedProperty,"System.Devices.Aep.IsPresent","System.Devices.Aep.Bluetooth.Cod.Major",BluetoothBatteryProperty,"System.Devices.Aep.DeviceAddress",BluetoothContainerProperty};
    private static readonly string[] bluetoothBatteryProperties=[BluetoothConnectedProperty,BluetoothContainerProperty,BluetoothBatteryProperty];
    private static Guid BluetoothContainer(DeviceInformation info)=>info.Properties.TryGetValue(BluetoothContainerProperty,out var value)?BluetoothAudioConnection.Container(value):Guid.Empty;
    private static bool BluetoothEndpointConnected(DeviceInformation info)=>info.Properties.TryGetValue(BluetoothConnectedProperty,out var value)&&value is true;
    private static int? BluetoothEndpointBattery(DeviceInformation info)=>info.Properties.TryGetValue(BluetoothBatteryProperty,out var value)?BluetoothBattery(value):null;
    internal static string BluetoothGroup(Guid container,string id)=>container!=Guid.Empty?"container:"+container.ToString("D"):"endpoint:"+id;

    private static async Task<(DeviceInformationCollection Classic,DeviceInformationCollection Le)> PairedBluetooth(string[] properties,CancellationToken cancellation)
    {
        var classic=DeviceInformation.FindAllAsync(BluetoothDevice.GetDeviceSelectorFromPairingState(true),properties,DeviceInformationKind.AssociationEndpoint).AsTask(cancellation);
        var le=DeviceInformation.FindAllAsync(BluetoothLEDevice.GetDeviceSelectorFromPairingState(true),properties,DeviceInformationKind.AssociationEndpoint).AsTask(cancellation);
        await Task.WhenAll(classic,le);
        return (classic.Result,le.Result);
    }

    internal static async Task<IReadOnlyDictionary<string,int>> ReadPairedBatteryLevels(IReadOnlySet<string> remembered,CancellationToken cancellation)
    {
        var paired=await PairedBluetooth(bluetoothBatteryProperties,cancellation);
        return PeripheralBatteryPolicy.CurrentLevels(paired.Classic.Concat(paired.Le).Where(info=>info.Pairing.IsPaired)
            .Select(info=>(Id:BluetoothGroup(BluetoothContainer(info),info.Id),Connected:BluetoothEndpointConnected(info),Level:BluetoothEndpointBattery(info)))
            .Where(endpoint=>remembered.Contains(endpoint.Id)));
    }

    // The lowest charge among connected headphones and speakers, or null while none reports one.
    internal static async Task<int?> HeadphonesBattery(CancellationToken cancellation)
    {
        var paired=await PairedBluetooth(bluetoothProperties,cancellation);
        return paired.Classic.Concat(paired.Le).Where(info=>BluetoothEndpointConnected(info)&&info.Properties.TryGetValue("System.Devices.Aep.Bluetooth.Cod.Major",out var major)&&BluetoothKind(major)=="Audio")
            .Select(BluetoothEndpointBattery).Min();
    }

    internal async Task<MayFinderBluetooth[]> Bluetooth(bool includeNearby=false,CancellationToken cancellation=default)
    {
        if(Diagnostics)
        {
            var examples=new List<MayFinderBluetooth>{new("Наушники","Подключено","fixture-headphones",true,true,"Audio",72,BatteryReminderId:"endpoint:fixture-headphones",CurrentBattery:72),new("Клавиатура","Сопряжено","fixture-keyboard",false,true,"Peripheral",BatteryReminderId:"endpoint:fixture-keyboard")};
            if(includeNearby)examples.Add(new("Колонка · пример","Доступно для сопряжения","fixture-speaker",false,false,"Audio",null,true));return examples.ToArray();
        }
        await bluetoothGate.WaitAsync(cancellation);
        try
        {
            var pairedEndpoints=await PairedBluetooth(bluetoothProperties,cancellation);
            var items=pairedEndpoints.Classic.Select(info=>(Info:info,Classic:true)).Concat(pairedEndpoints.Le.Select(info=>(Info:info,Classic:false))).ToList();
            if(includeNearby)
            {
                var found=await Task.WhenAll(DiscoverBluetooth(BluetoothDevice.GetDeviceSelectorFromPairingState(false),cancellation),DiscoverBluetooth(BluetoothLEDevice.GetDeviceSelectorFromPairingState(false),cancellation));
                for(int index=0;index<found.Length;index++)items.AddRange(found[index].Where(info=>info.Pairing.IsPaired||info.Pairing.CanPair).Select(info=>(info,index==0)));
            }
            bluetoothChoices.Clear();bluetoothClassicChoices.Clear();bluetoothAudioChoices.Clear();var result=new List<MayFinderBluetooth>();
            bool radioAvailable=BluetoothClassicDisconnect.HasRadio(new BluetoothClassicNative());
            foreach(var group in items.DistinctBy(value=>value.Info.Id).Where(value=>!string.IsNullOrWhiteSpace(value.Info.Name)).GroupBy(value=>BluetoothGroup(BluetoothContainer(value.Info),value.Info.Id)))
            {
                var members=group.OrderByDescending(value=>value.Info.Pairing.IsPaired).ThenByDescending(value=>value.Classic).ToArray();var selected=members[0];
                var info=selected.Info;
                bluetoothChoices[info.Id]=info;
                bool classicConnected=selected.Classic&&BluetoothEndpointConnected(info);
                bool connected=members.Any(member=>BluetoothEndpointConnected(member.Info));
                bool paired=info.Pairing.IsPaired;
                int? battery=members.Select(member=>BluetoothEndpointBattery(member.Info)).FirstOrDefault(value=>value!=null);
                int? currentBattery=members.Where(member=>member.Info.Pairing.IsPaired&&BluetoothEndpointConnected(member.Info)).Select(member=>BluetoothEndpointBattery(member.Info)).Min();
                string kind=info.Properties.TryGetValue("System.Devices.Aep.Bluetooth.Cod.Major",out var major)?BluetoothKind(major):"Bluetooth";
                ulong? address=selected.Classic&&info.Properties.TryGetValue("System.Devices.Aep.DeviceAddress",out var deviceAddress)?BluetoothClassicDisconnect.Address(deviceAddress):null;
                if(selected.Classic&&address.HasValue)bluetoothClassicChoices[info.Id]=new(info.Id,address.Value,true,classicConnected);
                var container=BluetoothContainer(info);var audio=paired&&container!=Guid.Empty?await Task.Run(()=>new BluetoothAudioNative().Read(container),cancellation):Array.Empty<BluetoothAudioEndpoint>();
                bool canConnect=false,canDisconnect=classicConnected&&address.HasValue&&radioAvailable;
                if(audio.Length>0){bluetoothAudioChoices[info.Id]=container;kind="Audio";connected=audio.Any(value=>value.Connected);canConnect=audio.Any(value=>value.CanConnect);canDisconnect=audio.Any(value=>value.CanDisconnect);}
                result.Add(new(info.Name,connected?"Подключено":paired?"Сопряжено":"Доступно для сопряжения",info.Id,connected,paired,kind,battery,!paired&&info.Pairing.CanPair,canConnect,canDisconnect,address,selected.Classic,group.Key,currentBattery));
            }
            return result.OrderByDescending(value=>value.Connected).ThenByDescending(value=>value.Paired).ThenBy(value=>value.Name).ToArray();
        }
        finally{bluetoothGate.Release();}
    }
    private static async Task<DeviceInformation[]> DiscoverBluetooth(string selector,CancellationToken cancellation)
    {
        var entries=new Dictionary<string,DeviceInformation>(StringComparer.Ordinal);var gate=new object();
        var watcher=DeviceInformation.CreateWatcher(selector,bluetoothProperties,DeviceInformationKind.AssociationEndpoint);
        TypedEventHandler<DeviceWatcher,DeviceInformation> added=(_,info)=>{lock(gate)entries[info.Id]=info;};
        TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> updated=(_,change)=>{lock(gate){if(entries.TryGetValue(change.Id,out var info))info.Update(change);}};
        TypedEventHandler<DeviceWatcher,DeviceInformationUpdate> removed=(_,change)=>{lock(gate)entries.Remove(change.Id);};
        watcher.Added+=added;watcher.Updated+=updated;watcher.Removed+=removed;
        try{watcher.Start();await Task.Delay(7000,cancellation);lock(gate)return entries.Values.ToArray();}
        finally
        {
            if(watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)watcher.Stop();
            watcher.Added-=added;watcher.Updated-=updated;watcher.Removed-=removed;
        }
    }
    internal async Task<MayFinderOperationResult> PairBluetooth(string id,Func<MayFinderPairingRequest,Task<MayFinderPairingResponse>> confirm,CancellationToken cancellation=default)
    {
        if(Diagnostics)return new(false,"Диагностика: сопряжение отключено");
        if(confirm==null)return new(false,"Для сопряжения нужно подтверждение пользователя.");
        var context=SynchronizationContext.Current;await bluetoothGate.WaitAsync(cancellation);
        try
        {
            if(!bluetoothChoices.TryGetValue(id,out var info))return new(false,"Устройство больше недоступно. Повтори поиск.");
            info=await DeviceInformation.CreateFromIdAsync(info.Id,bluetoothProperties,DeviceInformationKind.AssociationEndpoint).AsTask(cancellation);
            if(info==null)return new(false,"Устройство больше недоступно. Повтори поиск.");
            if(info.Pairing.IsPaired)return new(true,"Устройство уже сопряжено");
            if(!info.Pairing.CanPair)return new(false,"Это устройство сейчас недоступно для сопряжения.");
            var custom=info.Pairing.Custom;
            TypedEventHandler<DeviceInformationCustomPairing,DevicePairingRequestedEventArgs> handler=async(_,request)=>
            {
                var deferral=request.GetDeferral();
                try
                {
                    var response=await ConfirmBluetoothPairing(info.Name,request.PairingKind,request.Pin??"",confirm,context,cancellation,TimeSpan.FromSeconds(60));
                    if(!response.Accepted||cancellation.IsCancellationRequested)return;
                    if(request.PairingKind==DevicePairingKinds.ProvidePin){if(!string.IsNullOrWhiteSpace(response.Pin))request.Accept(response.Pin);}
                    else if(request.PairingKind is DevicePairingKinds.ConfirmOnly or DevicePairingKinds.DisplayPin or DevicePairingKinds.ConfirmPinMatch)request.Accept();
                }
                // Never accept when the UI callback fails, times out or closes.
                // This is an async WinRT event; exceptions cannot escape to PairAsync.
                catch(Exception){}
                finally{try{deferral.Complete();}catch(COMException){}}
            };
            custom.PairingRequested+=handler;
            try
            {
                cancellation.ThrowIfCancellationRequested();NativeWriteCount++;
                var result=await custom.PairAsync(DevicePairingKinds.ConfirmOnly|DevicePairingKinds.DisplayPin|DevicePairingKinds.ProvidePin|DevicePairingKinds.ConfirmPinMatch,DevicePairingProtectionLevel.Default).AsTask(cancellation);
                bool success=result.Status is DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired;
                return new(success,success?"Сопряжение выполнено":"Сопряжение не завершено: "+result.Status);
            }
            finally{custom.PairingRequested-=handler;}
        }
        catch(OperationCanceledException){return new(false,"Сопряжение отменено. Проверь состояние устройства.");}
        catch(Exception error)when(error is COMException or UnauthorizedAccessException){return new(false,"Windows не разрешила сопряжение с этим устройством.");}
        finally{bluetoothGate.Release();}
    }
    private static Task<MayFinderPairingResponse> PairingConfirmation(MayFinderPairingRequest request,Func<MayFinderPairingRequest,Task<MayFinderPairingResponse>> confirm,SynchronizationContext? context)
    {
        if(context==null||ReferenceEquals(SynchronizationContext.Current,context))return confirm(request);
        var result=new TaskCompletionSource<MayFinderPairingResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        context.Post(async _=>{try{result.TrySetResult(await confirm(request));}catch(Exception error){result.TrySetException(error);}},null);return result.Task;
    }
    internal static async Task<MayFinderPairingResponse> ConfirmBluetoothPairing(string name,DevicePairingKinds kind,string pin,Func<MayFinderPairingRequest,Task<MayFinderPairingResponse>> confirm,SynchronizationContext? context,CancellationToken cancellation,TimeSpan timeout)
    {
        cancellation.ThrowIfCancellationRequested();
        // One owner cancels/disposes the prompt. A timer cancelling this same
        // source concurrently could leave its UI callback racing disposal.
        using var prompt=new CancellationTokenSource();
        try{return await PairingConfirmation(new(name,kind,pin,prompt.Token),confirm,context).WaitAsync(timeout,cancellation);}
        catch(TimeoutException){throw new OperationCanceledException("Bluetooth confirmation timed out.",prompt.Token);}
        finally{await prompt.CancelAsync();}
    }
    private async Task<MayFinderOperationResult> ChangeBluetoothAudio(string id,bool connect,CancellationToken cancellation)
    {
        if(!bluetoothAudioChoices.TryGetValue(id,out var container))return new(false,"Для этого устройства аудиоподключение недоступно.",true);
        var current=await DeviceInformation.CreateFromIdAsync(id,bluetoothProperties,DeviceInformationKind.AssociationEndpoint).AsTask(cancellation);
        if(BluetoothContainer(current)!=container)return new(false,"Устройство изменилось. Повтори поиск.");
        return await Task.Run(()=>BluetoothAudioConnection.Execute(container,connect,Diagnostics,cancellation,new BluetoothAudioNative(),()=>NativeWriteCount++),cancellation);
    }
    internal async Task<MayFinderOperationResult> ConnectBluetooth(string id,CancellationToken cancellation=default)
    {
        if(Diagnostics)return new(false,"Диагностика: подключение отключено");await bluetoothGate.WaitAsync(cancellation);
        try{return await ChangeBluetoothAudio(id,true,cancellation);}
        catch(OperationCanceledException){return new(false,"Подключение отменено.");}
        catch(Exception error)when(error is COMException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){return new(false,"Драйвер не выполнил подключение Bluetooth.");}
        finally{bluetoothGate.Release();}
    }
    internal async Task<MayFinderOperationResult> DisconnectBluetooth(string id,CancellationToken cancellation=default)
    {
        if(Diagnostics)return new(false,"Диагностика: отключения отключены");
        await bluetoothGate.WaitAsync(cancellation);
        try
        {
            if(bluetoothAudioChoices.ContainsKey(id))return await ChangeBluetoothAudio(id,false,cancellation);
            if(!bluetoothClassicChoices.TryGetValue(id,out var target))return new(false,"Для этого устройства отключение Bluetooth Classic недоступно. Сопряжение не удалено.",true);
            var current=await DeviceInformation.CreateFromIdAsync(id,bluetoothProperties,DeviceInformationKind.AssociationEndpoint).AsTask(cancellation);
            ulong? address=current.Properties.TryGetValue("System.Devices.Aep.DeviceAddress",out var value)?BluetoothClassicDisconnect.Address(value):null;
            if(address!=target.Address)return new(false,"Идентификатор устройства изменился. Обнови список.");
            bool connected=current.Properties.TryGetValue("System.Devices.Aep.IsConnected",out var state)&&state is true;
            return await Task.Run(()=>BluetoothClassicDisconnect.Execute(target with{Connected=connected},false,cancellation,new BluetoothClassicNative(),()=>NativeWriteCount++),cancellation);
        }
        catch(OperationCanceledException){return new(false,"Отключение отменено. Проверь состояние устройства.");}
        catch(Exception error)when(error is COMException or UnauthorizedAccessException or System.ComponentModel.Win32Exception){return new(false,"Windows не разрешила отключение Bluetooth. Сопряжение не удалено.");}
        finally{bluetoothGate.Release();}
    }
    internal static int? BluetoothBattery(object? value)=>value switch{byte n when n<=100=>n,int n when n is >=0 and <=100=>n,uint n when n<=100=>(int)n,_=>null};
    private static string BluetoothKind(object? value)
    {
        int number=value switch{byte n=>n,ushort n=>n,uint n=>(int)n,int n=>n,_=>-1};
        return number switch{1=>"Computer",2=>"Phone",3=>"Network",4=>"Audio",5=>"Peripheral",6=>"Imaging",7=>"Wearable",8=>"Toy",9=>"Health",_=>"Bluetooth"};
    }
}
