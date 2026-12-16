using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MayBi;

internal sealed record MayFinderAdapter(string Id,string Name,uint Index,uint Type,byte Flags,bool Up,bool HasAddress,bool HasRoute,long Received,long Sent)
{
    internal bool Hardware=>(Flags&1)!=0;
    internal bool Filter=>(Flags&2)!=0;
}
internal sealed record MayFinderAdapterSnapshot(MonitorNetwork[] Interfaces,string[] AggregateIds);

// NDIS exposes filter miniports as interfaces too. Their counters must not be added
// to the real IP interface a second time. No display-name heuristics: VPN names are arbitrary.
internal static class MayFinderAdapters
{
    internal static bool NativeLayoutValid=>Marshal.SizeOf<InterfaceRow>()==1352 && Marshal.OffsetOf<InterfaceRow>(nameof(InterfaceRow.Flags)).ToInt32()==1152 && Marshal.OffsetOf<InterfaceRow>(nameof(InterfaceRow.InOctets)).ToInt32()==1208;
    internal static MayFinderAdapter[] Select(IEnumerable<MayFinderAdapter> source)=>source
        .Where(a=>a.Up && !a.Filter && (a.Flags&0x30)==0 && a.Type!=24 && a.HasAddress && a.HasRoute)
        .GroupBy(a=>a.Id,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
        .OrderByDescending(a=>a.Hardware).ThenBy(a=>a.Name,StringComparer.CurrentCultureIgnoreCase).ToArray();

    internal static string[] AggregateIds(IReadOnlyCollection<MayFinderAdapter> selected)=>selected.Where(a=>!selected.Any(n=>n.Hardware)||a.Hardware).Select(a=>a.Id).ToArray();
    internal static bool ValidGateway(IPAddress address)=>!IPAddress.IsLoopback(address)&&!address.Equals(IPAddress.Any)&&!address.Equals(IPAddress.IPv6Any);
    // Enumerating adapters, IP properties and routes costs ~10 ms of CPU; the
    // widget asks every second. Keep that topology until Windows reports an
    // address change (or a minute passes) and read only the cheap counters per tick.
    private sealed record Topology(string Name,uint Index,bool Address,bool Route);
    private static readonly object topologyGate=new();
    private static Topology[]? topology;
    private static long topologyAt;
    private static volatile bool topologyDirty=true;
    static MayFinderAdapters()
    {
        try{NetworkChange.NetworkAddressChanged+=(_,_)=>topologyDirty=true;NetworkChange.NetworkAvailabilityChanged+=(_,_)=>topologyDirty=true;}
        catch(Exception){/* Without notifications the one-minute refresh still applies. */}
    }
    private static Topology[] CurrentTopology()
    {
        lock(topologyGate)
        {
            long now=Environment.TickCount64;
            if(topology!=null&&!topologyDirty&&now-topologyAt<60_000)return topology;
            topologyDirty=false;
            var routes=RoutedInterfaces();var list=new List<Topology>();
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if(adapter.OperationalStatus!=OperationalStatus.Up)continue;
                    var ip=adapter.GetIPProperties();uint index=0;try{index=(uint)(ip.GetIPv4Properties()?.Index??0);}catch(NetworkInformationException){}
                    if(index==0)try{index=(uint)(ip.GetIPv6Properties()?.Index??0);}catch(NetworkInformationException){}
                    if(index==0)continue;
                    bool address=ip.UnicastAddresses.Any(a=>Usable(a.Address));
                    bool route=routes.Contains(index)||ip.GatewayAddresses.Any(a=>ValidGateway(a.Address));
                    list.Add(new(adapter.Name,index,address,route));
                }
                catch(NetworkInformationException){}
            }
            topology=list.ToArray();topologyAt=now;return topology;
        }
    }
    internal static MayFinderAdapterSnapshot Capture(bool hardwareOnly=false)
    {
        var candidates=new List<MayFinderAdapter>();
        foreach(var item in CurrentTopology())
        {
            try
            {
                var row=new InterfaceRow{Index=item.Index};if(GetIfEntry2(ref row)!=0){topologyDirty=true;continue;}
                candidates.Add(new(row.Guid.ToString("D"),item.Name,item.Index,row.Type,row.Flags,row.OperStatus==1,item.Address,item.Route,
                    checked((long)row.InOctets),checked((long)row.OutOctets)));
            }
            catch(OverflowException){}
        }
        var selected=Select(hardwareOnly?candidates.Where(a=>a.Hardware):candidates);
        // A VPN's payload is already present in the physical uplink's encrypted
        // traffic. Keep it selectable, but never add the two layers to one total.
        return new(selected.Select(a=>new MonitorNetwork(a.Id,a.Name,a.Received,a.Sent,a.Type,a.Hardware)).ToArray(),AggregateIds(selected));
    }
    private static bool Usable(IPAddress address)=>!IPAddress.IsLoopback(address) && !address.Equals(IPAddress.Any) && !address.Equals(IPAddress.IPv6Any) && !address.IsIPv6LinkLocal &&
        !(address.AddressFamily==AddressFamily.InterNetwork && address.GetAddressBytes()[0]==169 && address.GetAddressBytes()[1]==254);

    private static HashSet<uint> RoutedInterfaces()
    {
        var result=new HashSet<uint>();int size=0;GetIpForwardTable(IntPtr.Zero,ref size,false);
        if(size<4 || size>16*1024*1024)return result;var table=Marshal.AllocHGlobal(size);
        try
        {
            if(GetIpForwardTable(table,ref size,false)!=0)return result;
            int count=Marshal.ReadInt32(table);const int stride=56;
            for(int i=0;i<count && 4+(i+1)*stride<=size;i++)
            {
                IntPtr row=table+4+i*stride;uint destination=unchecked((uint)Marshal.ReadInt32(row));
                // Default and ordinary unicast routes count. Ignore multicast, loopback and APIPA routes.
                byte first=(byte)destination,second=(byte)(destination>>8);
                if(first>=224 || first==127 || first==169 && second==254)continue;
                uint nextHop=unchecked((uint)Marshal.ReadInt32(row,12)),protocol=unchecked((uint)Marshal.ReadInt32(row,24));
                if(destination!=0 && nextHop==0 && protocol==2)continue; // connected subnet alone is not an uplink
                result.Add(unchecked((uint)Marshal.ReadInt32(row,16)));
            }
        }
        finally{Marshal.FreeHGlobal(table);}return result;
    }

    // SDK MIB_IF_ROW2 layout, including its trailing statistics. Default 8-byte packing is required.
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct InterfaceRow
    {
        public ulong Luid;public uint Index;public Guid Guid;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=257)]public string Alias;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=257)]public string Description;
        public uint PhysicalLength;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)]public byte[] Physical;
        [MarshalAs(UnmanagedType.ByValArray,SizeConst=32)]public byte[] Permanent;
        public uint Mtu,Type,TunnelType,MediaType,PhysicalMediumType,AccessType,DirectionType;
        public byte Flags;public uint OperStatus,AdminStatus,MediaConnectState;public Guid NetworkGuid;public uint ConnectionType;
        public ulong TransmitSpeed,ReceiveSpeed,InOctets,InUnicast,InNonUnicast,InDiscards,InErrors,InUnknown,InUnicastOctets,InMulticastOctets,InBroadcastOctets;
        public ulong OutOctets,OutUnicast,OutNonUnicast,OutDiscards,OutErrors,OutUnicastOctets,OutMulticastOctets,OutBroadcastOctets,OutQueue;
    }
    [DllImport("iphlpapi.dll")]private static extern uint GetIfEntry2(ref InterfaceRow row);
    [DllImport("iphlpapi.dll")][return:MarshalAs(UnmanagedType.U4)]private static extern uint GetIpForwardTable(IntPtr table,ref int size,[MarshalAs(UnmanagedType.Bool)]bool order);
}
