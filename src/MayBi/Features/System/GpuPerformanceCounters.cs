using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MayBi;

// The WMI raw GPU classes cost tens of milliseconds per sample (plus WmiPrvSE).
// PDH reads the same raw counters in-process; rows keep the WMI property names,
// and null tells the caller to fall back to WMI.
internal static class GpuPerformanceCounters
{
    private const uint MoreData=0x800007D2;
    private static readonly object gate=new();
    private static IntPtr query,utilization,dedicated,shared;
    // A failure (driver reset, counters rebuilt by Windows) is tried again after 5 s, then less often,
    // instead of leaving the slow WMI path in charge until MayBi restarts.
    private static readonly SensorRetry retry=new(5000,600000);

    internal static List<Dictionary<string,object?>>? Query(string wql)
    {
        bool engines=wql.EndsWith("_GPUEngine",StringComparison.Ordinal),memory=wql.EndsWith("_GPUAdapterMemory",StringComparison.Ordinal);
        if(!engines&&!memory)return null;
        lock(gate)
        {
            if(!Open())return null;
            if(PdhCollectQueryData(query)!=0){Close();retry.Failed(Environment.TickCount64);return null;}
            var rows=new List<Dictionary<string,object?>>();
            if(engines)
            {
                if(Read(utilization) is not {} values)return null;
                foreach(var v in values)rows.Add(new(){["Name"]=v.Name,["UtilizationPercentage"]=v.Value,["Timestamp_Sys100NS"]=v.Time});
            }
            else
            {
                if(Read(dedicated) is not {} own||Read(shared) is not {} common)return null;
                var byName=new Dictionary<string,ulong>(StringComparer.Ordinal);foreach(var v in common)byName[v.Name]=v.Value;
                foreach(var v in own)rows.Add(new(){["Name"]=v.Name,["DedicatedUsage"]=v.Value,["SharedUsage"]=byName.TryGetValue(v.Name,out var s)?s:null});
            }
            return rows;
        }
    }
    private static bool Open()
    {
        if(query!=IntPtr.Zero)return true;
        long now=Environment.TickCount64;
        if(!retry.Ready(now))return false;
        if(PdhOpenQuery(null,IntPtr.Zero,out var handle)==0)
        {
            if(PdhAddEnglishCounter(handle,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out utilization)==0 &&
               PdhAddEnglishCounter(handle,@"\GPU Adapter Memory(*)\Dedicated Usage",IntPtr.Zero,out dedicated)==0 &&
               PdhAddEnglishCounter(handle,@"\GPU Adapter Memory(*)\Shared Usage",IntPtr.Zero,out shared)==0){query=handle;retry.Succeeded();return true;}
            PdhCloseQuery(handle);
        }
        utilization=dedicated=shared=IntPtr.Zero;
        retry.Failed(now);return false;
    }
    private static void Close()
    {
        if(query!=IntPtr.Zero)PdhCloseQuery(query);
        query=utilization=dedicated=shared=IntPtr.Zero;
    }
    private static List<(string Name,ulong Value,ulong Time)>? Read(IntPtr counter)
    {
        // Instances come and go with processes, so the size can grow between calls.
        for(int attempt=0;attempt<3;attempt++)
        {
            int size=0;if(PdhGetRawCounterArray(counter,ref size,out _,IntPtr.Zero)!=MoreData||size<=0)return null;
            var buffer=Marshal.AllocHGlobal(size);
            try
            {
                uint status=PdhGetRawCounterArray(counter,ref size,out int count,buffer);
                if(status==MoreData)continue;if(status!=0)return null;
                var values=new List<(string,ulong,ulong)>(count);int stride=Marshal.SizeOf<RawItem>();
                for(int i=0;i<count;i++)
                {
                    var item=Marshal.PtrToStructure<RawItem>(buffer+i*stride);
                    if(item.Status>1||item.First<0||Marshal.PtrToStringUni(item.Name) is not {Length:>0} name)continue;
                    values.Add((name,(ulong)item.First,((ulong)item.TimeHigh<<32)|item.TimeLow));
                }
                return values;
            }
            finally{Marshal.FreeHGlobal(buffer);}
        }
        return null;
    }
    internal static bool Waiting=>!retry.Ready(Environment.TickCount64);
    // PDH_RAW_COUNTER_ITEM_W
    [StructLayout(LayoutKind.Sequential)]private struct RawItem{public IntPtr Name;public uint Status,TimeLow,TimeHigh;public long First,Second;public uint Multi;}
    [DllImport("pdh.dll",EntryPoint="PdhOpenQueryW",CharSet=CharSet.Unicode)]private static extern uint PdhOpenQuery(string? source,IntPtr user,out IntPtr query);
    [DllImport("pdh.dll",EntryPoint="PdhAddEnglishCounterW",CharSet=CharSet.Unicode)]private static extern uint PdhAddEnglishCounter(IntPtr query,string path,IntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")]private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]private static extern uint PdhCloseQuery(IntPtr query);
    [DllImport("pdh.dll",EntryPoint="PdhGetRawCounterArrayW")]private static extern uint PdhGetRawCounterArray(IntPtr counter,ref int size,out int count,IntPtr items);
}

// When a sensor may be tried again after it failed: first after a short wait, then doubling up to a ceiling.
internal sealed class SensorRetry(long first,long max)
{
    private long next=long.MinValue,delay=first;
    internal bool Ready(long now)=>now>=next;
    internal void Failed(long now){next=now+delay;delay=Math.Min(delay*2,max);}
    internal void Succeeded(){next=long.MinValue;delay=first;}
}
