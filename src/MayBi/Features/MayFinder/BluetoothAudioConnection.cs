using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using NAudio.CoreAudioApi;

namespace MayBi;

internal sealed record BluetoothAudioEndpoint(Guid Container,string Id,string Filter,bool Connected,bool CanConnect,bool CanDisconnect,int ConnectProbe=0,int DisconnectProbe=0);
internal interface IBluetoothAudioApi
{
    BluetoothAudioEndpoint[] Read(Guid container);
    int Request(BluetoothAudioEndpoint endpoint,bool connect);
    bool Connected(Guid container);
}
internal static class BluetoothAudioConnection
{
    internal static Guid Container(object? value)=>value is Guid guid?guid:Guid.TryParse(value as string,out var parsed)?parsed:Guid.Empty;
    internal static bool Matches(Guid selected,Guid candidate)=>selected!=Guid.Empty&&selected==candidate;
    internal static async Task<MayFinderOperationResult> Execute(Guid container,bool connect,bool diagnostics,CancellationToken cancellation,IBluetoothAudioApi api,Action writing,Func<Task>? pause=null)
    {
        if(diagnostics)return new(false,Localization.Text("Diagnostics: connecting devices is disabled"));
        if(container==Guid.Empty)return new(false,Localization.Text("The selected audio device could not be identified."),true);
        cancellation.ThrowIfCancellationRequested();
        var endpoints=api.Read(container).Where(value=>Matches(container,value.Container)).ToArray();
        if(endpoints.Length==0)return new(false,Localization.Text("Windows has not registered the audio device yet. Search again."),true);
        if(endpoints.Any(value=>value.Connected)==connect)return new(true,connect?Localization.Text("The headphones are already connected"):Localization.Text("The headphones are already disconnected"));
        var targets=endpoints.Where(value=>connect?value.CanConnect:value.CanDisconnect).DistinctBy(value=>value.Filter,StringComparer.OrdinalIgnoreCase).ToArray();
        if(targets.Length==0)return new(false,Localization.Text("The headphone driver does not support this action."),true);
        int last=0;bool requested=false;
        foreach(var target in targets)
        {cancellation.ThrowIfCancellationRequested();writing();last=api.Request(target,connect);requested|=last>=0;}
        if(!requested)return new(false,Localization.Format("The driver did not run the request ({0}). Pairing is kept.",last.ToString("X8")));
        for(int attempt=0;attempt<24;attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            if(api.Connected(container)==connect)return new(true,connect?Localization.Text("The headphones are connected"):Localization.Text("The headphones are disconnected. Pairing is kept."));
            if(pause!=null)await pause();else await Task.Delay(250,cancellation);
        }
        return new(false,connect?Localization.Text("The connection request was sent, but the headphones did not answer. Check that they are on and in range."):Localization.Text("The disconnect request was sent, but the driver still reports a connection."));
    }
}

// SDK ksmedia.h: KSPROPSETID_BtAudio, GET-only one-shot properties 0/1.
// Match the exact WinRT physical container, not a friendly name or default output.
internal sealed class BluetoothAudioNative(Action<string>? trace=null):IBluetoothAudioApi
{
    private static readonly Guid PropertySet=new("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D");
    private static readonly PropertyKey ContainerKey=new(new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"),2);
    internal static bool LayoutValid=>Marshal.SizeOf<KsProperty>()==24;
    public BluetoothAudioEndpoint[] Read(Guid container)
    {
        if(container==Guid.Empty)return Array.Empty<BluetoothAudioEndpoint>();
        var result=new List<BluetoothAudioEndpoint>();using var enumerator=new MMDeviceEnumerator();
        foreach(var endpoint in enumerator.EnumerateAudioEndPoints(DataFlow.All,DeviceState.All))
        using(endpoint)
        {
            try
            {
                if(!BluetoothAudioConnection.Matches(container,ReadContainer(endpoint)))continue;
                string filter=Filter(endpoint.ID);if(filter.Length==0)continue;
                var first=Property(filter,0,true);var second=Property(filter,1,true);
                result.Add(new(container,endpoint.ID,filter,endpoint.State==DeviceState.Active,first.Supported,second.Supported,first.Error,second.Error));
            }
            catch(Exception error)when(error is COMException or InvalidCastException or InvalidOperationException or ArgumentException){trace?.Invoke(error.ToString());}
        }
        return result.ToArray();
    }
    public bool Connected(Guid container)
    {
        using var enumerator=new MMDeviceEnumerator();
        foreach(var endpoint in enumerator.EnumerateAudioEndPoints(DataFlow.All,DeviceState.Active))
        using(endpoint){try{if(BluetoothAudioConnection.Matches(container,ReadContainer(endpoint)))return true;}catch(COMException){}}
        return false;
    }
    public int Request(BluetoothAudioEndpoint endpoint,bool connect)
    {
        // Re-resolve the physical endpoint immediately before touching its driver.
        using var enumerator=new MMDeviceEnumerator();using var current=enumerator.GetDevice(endpoint.Id);
        if(!BluetoothAudioConnection.Matches(endpoint.Container,ReadContainer(current)))return unchecked((int)0x80070057);
        string filter=Filter(current.ID);if(!string.Equals(filter,endpoint.Filter,StringComparison.OrdinalIgnoreCase))return unchecked((int)0x80070057);
        return Property(filter,connect?0u:1u,false).Error;
    }
    private static Guid ReadContainer(MMDevice endpoint)=>BluetoothAudioConnection.Container(endpoint.Properties[ContainerKey].Value);
    private static string Filter(string id)
    {
        object? enumerator=null,device=null,topology=null,connector=null;
        try
        {
            enumerator=NewEnumerator();var api=(IDevices)enumerator;Marshal.ThrowExceptionForHR(api.GetDevice(id,out var native));device=native;
            var iid=typeof(ITopology).GUID;Marshal.ThrowExceptionForHR(native.Activate(ref iid,23,IntPtr.Zero,out topology));var graph=(ITopology)topology;
            Marshal.ThrowExceptionForHR(graph.GetConnector(0,out var plug));connector=plug;Marshal.ThrowExceptionForHR(plug.GetDeviceIdConnectedTo(out string filter));return filter;
        }
        finally{Release(connector);Release(topology);Release(device);Release(enumerator);}
    }
    private static (bool Supported,int Error) Property(string filter,uint id,bool probe)
    {
        object? enumerator=null,device=null,control=null;IntPtr data=IntPtr.Zero;
        try
        {
            enumerator=NewEnumerator();int error=((IDevices)enumerator).GetDevice(filter,out var native);if(error<0)return(false,error);device=native;
            var iid=typeof(IKsControl).GUID;error=native.Activate(ref iid,23,IntPtr.Zero,out control);if(error<0)return(false,error);
            var property=new KsProperty{Set=PropertySet,Id=id,Flags=probe?0x200u:1u};if(probe){data=Marshal.AllocHGlobal(4);Marshal.WriteInt32(data,0);}
            error=((IKsControl)control).KsProperty(ref property,24,data,probe?4u:0u,out _);
            return(error>=0&&(!probe||(Marshal.ReadInt32(data)&1)!=0),error);
        }
        catch(COMException error){return(false,error.HResult);}
        finally{if(data!=IntPtr.Zero)Marshal.FreeHGlobal(data);Release(control);Release(device);Release(enumerator);}
    }
    private static void Release(object? value){if(value!=null&&Marshal.IsComObject(value))Marshal.ReleaseComObject(value);}
    private static object NewEnumerator()=>Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"),true)!)!;
    [StructLayout(LayoutKind.Sequential)]private struct KsProperty{internal Guid Set;internal uint Id,Flags;}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface IDevices
    {
        [PreserveSig]int EnumAudioEndpoints(int flow,uint state,out IntPtr collection);
        [PreserveSig]int GetDefaultAudioEndpoint(int flow,int role,out IDevice device);
        [PreserveSig]int GetDevice([MarshalAs(UnmanagedType.LPWStr)]string id,out IDevice device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface IDevice
    {[PreserveSig]int Activate(ref Guid iid,uint context,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object value);}
    [ComImport,Guid("2A07407E-6497-4A18-9787-32F79BD0D98F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface ITopology
    {[PreserveSig]int GetConnectorCount(out uint count);[PreserveSig]int GetConnector(uint index,out IConnector connector);}
    [ComImport,Guid("9c2c4058-23f5-41de-877a-df3af236a09e"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface IConnector
    {
        [PreserveSig]int GetType(out int type);[PreserveSig]int GetDataFlow(out int flow);[PreserveSig]int ConnectTo(IConnector other);[PreserveSig]int Disconnect();[PreserveSig]int IsConnected([MarshalAs(UnmanagedType.Bool)]out bool value);[PreserveSig]int GetConnectedTo(out IConnector other);[PreserveSig]int GetConnectorIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)]out string id);[PreserveSig]int GetDeviceIdConnectedTo([MarshalAs(UnmanagedType.LPWStr)]out string id);
    }
    [ComImport,Guid("28F54685-06FD-11D2-B27A-00A0C9223196"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]private interface IKsControl
    {[PreserveSig]int KsProperty(ref KsProperty property,uint propertyLength,IntPtr data,uint dataLength,out uint returned);}
}
