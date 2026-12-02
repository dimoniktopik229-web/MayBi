using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace MayBi;
internal static class BluetoothClassicDisconnectTests
{
    private sealed class Fake:IBluetoothClassicApi
    {
        internal readonly List<IntPtr> ClosedRadios=[];
        internal readonly List<IntPtr> ClosedFind=[];
        internal readonly List<(IntPtr Radio,uint Code,byte[] Input)> Writes=[];
        internal readonly Queue<IntPtr> Radios=new(new[]{new IntPtr(11),new IntPtr(12)});
        internal Func<IntPtr,ulong,(bool Connected,int Error)> State=(radio,_)=>radio==new IntPtr(12)?(true,0):(false,1168);
        internal int Error;
        internal bool ThrowControl;
        public IntPtr First(out IntPtr radio,out int error){radio=Radios.Dequeue();error=0;return new IntPtr(101);}
        public bool Next(IntPtr find,out IntPtr radio,out int error){radio=Radios.TryDequeue(out var next)?next:IntPtr.Zero;error=radio==IntPtr.Zero?259:0;return radio!=IntPtr.Zero;}
        public (bool Connected,int Error) Connected(IntPtr radio,ulong address)=>State(radio,address);
        public int Control(IntPtr radio,uint code,byte[] input){Writes.Add((radio,code,input));if(ThrowControl)throw new InvalidOperationException("Synthetic driver failure");return Error;}
        public void CloseRadio(IntPtr radio)=>ClosedRadios.Add(radio);
        public void CloseFind(IntPtr find)=>ClosedFind.Add(find);
    }
    internal static void Run(Action<string,bool> test)
    {
        var selected=new BluetoothClassicTarget("selected-snapshot-id",0x112233445566,true,true);var api=new Fake();int writes=0;
        var result=BluetoothClassicDisconnect.Execute(selected,false,CancellationToken.None,api,()=>writes++);
        test("Bluetooth Classic disconnect uses exact SDK IOCTL and only selected eight byte address",result.Success&&writes==1&&api.Writes.Count==1&&api.Writes[0].Radio==new IntPtr(12)&&api.Writes[0].Code==0x41000c&&api.Writes[0].Input.Length==8&&BitConverter.ToUInt64(api.Writes[0].Input)==selected.Address);
        test("Bluetooth Classic disconnect closes every radio and enumeration handle after success",api.ClosedRadios.SequenceEqual(new[]{new IntPtr(11),new IntPtr(12)})&&api.ClosedFind.SequenceEqual(new[]{new IntPtr(101)}));
        var diagnostic=new Fake();var denied=BluetoothClassicDisconnect.Execute(selected,true,CancellationToken.None,diagnostic,()=>throw new Exception("Write gate failed"));
        test("Bluetooth Classic diagnostics cannot enumerate or disconnect physical devices",!denied.Success&&diagnostic.Radios.Count==2&&diagnostic.Writes.Count==0);
        var ble=new Fake();var unsupported=BluetoothClassicDisconnect.Execute(selected with{Classic=false},false,CancellationToken.None,ble,()=>{});
        test("Bluetooth Classic disconnect never applies its control code to BLE",unsupported.Unsupported&&ble.Radios.Count==2&&ble.Writes.Count==0);
        using var cancelled=new CancellationTokenSource();var cancellationApi=new Fake{State=(radio,_)=>{cancelled.Cancel();return(true,0);}};
        var cancellationResult=BluetoothClassicDisconnect.Execute(selected,false,cancelled.Token,cancellationApi,()=>{});
        test("Bluetooth Classic cancellation before native control prevents writes and releases handles",!cancellationResult.Success&&cancellationApi.Writes.Count==0&&cancellationApi.ClosedRadios.Count==1&&cancellationApi.ClosedFind.Count==1);
        var access=new Fake{State=(_,_) =>(true,0),Error=5};var accessResult=BluetoothClassicDisconnect.Execute(selected,false,CancellationToken.None,access,()=>{});
        test("Bluetooth Classic access denial is truthful and never retries with elevation",!accessResult.Success&&!accessResult.Unsupported&&accessResult.Message.Contains("запретила")&&access.Writes.Count==1&&access.ClosedRadios.Count==1&&access.ClosedFind.Count==1);
        var failing=new Fake{State=(_,_) =>(true,0),ThrowControl=true};bool failed=false;
        try{BluetoothClassicDisconnect.Execute(selected,false,CancellationToken.None,failing,()=>{});}catch(InvalidOperationException){failed=true;}
        test("Bluetooth Classic native failures still close the radio and search handle",failed&&failing.ClosedRadios.Count==1&&failing.ClosedFind.Count==1);
        var multiple=new Fake{State=(radio,_)=>radio==new IntPtr(11)?(false,0):(true,0)};var multipleResult=BluetoothClassicDisconnect.Execute(selected,false,CancellationToken.None,multiple,()=>{});
        test("Bluetooth Classic checks every radio rather than trusting a disconnected cached copy",multipleResult.Success&&multiple.Writes.Single().Radio==new IntPtr(12));
        test("Bluetooth Classic parses only valid 48 bit snapshot addresses",BluetoothClassicDisconnect.Address("11:22:33:44:55:66")==selected.Address&&BluetoothClassicDisconnect.Address("112233445566")==selected.Address&&BluetoothClassicDisconnect.Address("00:00:00:00:00:00")==null&&BluetoothClassicDisconnect.Address("FF:FF:FF:FF:FF:FF")==null&&BluetoothClassicDisconnect.Address("arbitrary-device-path")==null);
        test("Bluetooth Classic native radio and device info match Windows SDK layouts",BluetoothClassicNative.LayoutValid);
    }
}
