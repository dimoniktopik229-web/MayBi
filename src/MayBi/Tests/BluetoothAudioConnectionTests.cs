using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
namespace MayBi;
internal static class BluetoothAudioConnectionTests
{
    private sealed class Fake(Guid container):IBluetoothAudioApi
    {
        internal bool State,Apply=true,Foreign;internal int Reads,Writes,Error;internal Action? Reading;
        public BluetoothAudioEndpoint[] Read(Guid selected){Reads++;Reading?.Invoke();return new[]{new BluetoothAudioEndpoint(Foreign?Guid.NewGuid():container,"one","same-filter",State,true,true),new BluetoothAudioEndpoint(Foreign?Guid.NewGuid():container,"two","same-filter",State,true,true)};}
        public int Request(BluetoothAudioEndpoint endpoint,bool connect){Writes++;if(Apply&&Error>=0)State=connect;return Error;}
        public bool Connected(Guid selected)=>selected==container&&State;
    }
    internal static void Run(Action<string,bool> test)
    {
        var id=Guid.NewGuid();var native=new Fake(id);int writes=0;
        var connected=BluetoothAudioConnection.Execute(id,true,false,CancellationToken.None,native,()=>writes++,()=>Task.CompletedTask).GetAwaiter().GetResult();
        test("Bluetooth audio reconnect groups duplicate endpoint filters and waits for actual state",connected.Success&&native.State&&native.Writes==1&&writes==1);
        var disconnected=BluetoothAudioConnection.Execute(id,false,false,CancellationToken.None,native,()=>writes++,()=>Task.CompletedTask).GetAwaiter().GetResult();
        test("Bluetooth audio disconnect preserves device pairing and uses its exact container",disconnected.Success&&!native.State&&native.Writes==2&&writes==2);
        var diagnostic=new Fake(id);var blocked=BluetoothAudioConnection.Execute(id,true,true,CancellationToken.None,diagnostic,()=>throw new Exception()).GetAwaiter().GetResult();
        test("Bluetooth audio diagnostic gate blocks enumeration and physical driver calls",!blocked.Success&&diagnostic.Reads==0&&diagnostic.Writes==0);
        var foreign=new Fake(id){Foreign=true};var wrong=BluetoothAudioConnection.Execute(id,true,false,CancellationToken.None,foreign,()=>{},()=>Task.CompletedTask).GetAwaiter().GetResult();
        test("Bluetooth audio never substitutes another physical device with a similar name",!wrong.Success&&foreign.Writes==0);
        var unchanged=new Fake(id){Apply=false};var timeout=BluetoothAudioConnection.Execute(id,true,false,CancellationToken.None,unchanged,()=>{},()=>Task.CompletedTask).GetAwaiter().GetResult();
        test("Bluetooth audio driver acknowledgement alone never claims connection succeeded",!timeout.Success&&!unchanged.State&&unchanged.Writes==1);
        var denied=new Fake(id){Error=unchecked((int)0x80070005)};var failure=BluetoothAudioConnection.Execute(id,true,false,CancellationToken.None,denied,()=>{},()=>Task.CompletedTask).GetAwaiter().GetResult();
        test("Bluetooth audio access denial returns an error without changing service rights",!failure.Success&&denied.Writes==1&&!denied.State);
        using var cancellation=new CancellationTokenSource();var cancelled=new Fake(id){Reading=cancellation.Cancel};bool threw=false;
        try{BluetoothAudioConnection.Execute(id,true,false,cancellation.Token,cancelled,()=>{}).GetAwaiter().GetResult();}catch(OperationCanceledException){threw=true;}
        test("Bluetooth audio cancellation after enumeration prevents all driver writes",threw&&cancelled.Writes==0);
        test("Bluetooth physical grouping merges Classic and LE only with the same nonempty container",MayFinderSystem.BluetoothGroup(id,"classic")==MayFinderSystem.BluetoothGroup(id,"le")&&MayFinderSystem.BluetoothGroup(Guid.Empty,"a")!=MayFinderSystem.BluetoothGroup(Guid.Empty,"b")&&MayFinderSystem.BluetoothGroup(id,"a")!=MayFinderSystem.BluetoothGroup(Guid.NewGuid(),"a"));
        try
        {
            Localization.Configure(new Settings{UiLanguage="en"});
            var english=BluetoothAudioConnection.Execute(Guid.Empty,true,false,CancellationToken.None,new Fake(id),()=>{}).GetAwaiter().GetResult().Message;
            Localization.Configure(new Settings{UiLanguage="ru"});
            var russian=BluetoothAudioConnection.Execute(Guid.Empty,true,false,CancellationToken.None,new Fake(id),()=>{}).GetAwaiter().GetResult().Message;
            test("Bluetooth audio messages follow the interface language",english=="The selected audio device could not be identified."&&russian=="Не удалось определить выбранное аудиоустройство.");
        }
        finally{Localization.Configure(new Settings());}
        test("Bluetooth audio SDK property layout and container parsing are exact",BluetoothAudioNative.LayoutValid&&BluetoothAudioConnection.Container(id)==id&&BluetoothAudioConnection.Container(id.ToString())==id&&BluetoothAudioConnection.Container("Buds4 Pro")==Guid.Empty);
    }
}
