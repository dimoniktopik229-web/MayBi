using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace MayBi;

internal sealed record DiskActivitySample(string Drive,double? ActivePercent,double? ReadBytesPerSecond,double? WriteBytesPerSecond)
{
    internal static DiskActivitySample Create(string drive,double? idle,double? read,double? write)=>
        new(drive,MayFinderEdgeMetrics.Percent(idle) is double percent?100-percent:null,MayFinderEdgeMetrics.Rate(read),MayFinderEdgeMetrics.Rate(write));
}

// One demand-scoped PDH query, called exclusively by the existing monitoring
// worker. PDH computes elapsed-time deltas, including changed sample intervals.
// https://learn.microsoft.com/windows/win32/api/pdh/nf-pdh-pdhgetformattedcountervalue
// https://learn.microsoft.com/windows/win32/api/pdh/nf-pdh-pdhaddenglishcounterw
internal sealed class MayFinderDiskActivity:IDisposable
{
    private sealed record Counters(string Drive,IntPtr Idle,IntPtr Read,IntPtr Write);
    private readonly object gate=new();private IntPtr query;private bool primed,disposed;private string[] ids=[];private Counters[] counters=[];
    [StructLayout(LayoutKind.Explicit,Size=16)] private struct FormattedValue
    {[FieldOffset(0)]public uint Status;[FieldOffset(8)]public double Value;}
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]private static extern uint PdhOpenQueryW(string? source,UIntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]private static extern uint PdhAddEnglishCounterW(IntPtr query,string path,UIntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")]private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]private static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,out uint type,out FormattedValue value);
    [DllImport("pdh.dll")]private static extern uint PdhCloseQuery(IntPtr query);
    internal DiskActivitySample[] Capture(IEnumerable<string> drives)
    {
        lock(gate)
        {
            var selected=drives.Select(MayFinderDrivePins.Normalize).OfType<string>().Distinct().OrderBy(id=>id).ToArray();
            if(disposed)return Missing(selected);
            try
            {
                if(!selected.SequenceEqual(ids)||query==IntPtr.Zero)
                {
                    Close();ids=selected;if(ids.Length==0)return [];
                    if(PdhOpenQueryW(null,UIntPtr.Zero,out query)!=0){Close();return Missing(selected);}
                    counters=ids.Select(id=>new Counters(id,Add(id,"% Idle Time"),Add(id,"Disk Read Bytes/sec"),Add(id,"Disk Write Bytes/sec"))).ToArray();
                }
                if(PdhCollectQueryData(query)!=0){primed=false;return Missing(selected);}
                if(!primed){primed=true;return Missing(selected);}
                return counters.Select(c=>DiskActivitySample.Create(c.Drive,Read(c.Idle,true),Read(c.Read,false),Read(c.Write,false))).ToArray();
            }
            catch{Close();return Missing(selected);}
        }
    }
    private IntPtr Add(string id,string name)=>PdhAddEnglishCounterW(query,@"\LogicalDisk("+id+@")\"+name,UIntPtr.Zero,out var counter)==0?counter:IntPtr.Zero;
    private static double? Read(IntPtr counter,bool percent)
    {
        if(counter==IntPtr.Zero)return null;
        // PDH caps percentage counters at 100 by default. Uncapped idle time on
        // a healthy idle drive can be 100.001 due to sampling clock precision.
        // Byte rates remain uncapped, and invalid API/counter statuses stay null.
        uint status=PdhGetFormattedCounterValue(counter,percent?0x200u:0x200u|0x8000u,out _,out var result);
        return CounterValue(status,result.Status,result.Value,percent);
    }
    internal static double? CounterValue(uint apiStatus,uint counterStatus,double value,bool percent)
    {
        if(apiStatus!=0||counterStatus>1||!double.IsFinite(value)||value<0)return null;
        return percent?value<=100.01?Math.Min(100,value):null:MayFinderEdgeMetrics.Rate(value);
    }
    private static DiskActivitySample[] Missing(IEnumerable<string> selected)=>selected.Select(id=>new DiskActivitySample(id,null,null,null)).ToArray();
    internal void Suspend(){lock(gate)Close();}
    private void Close(){if(query!=IntPtr.Zero)PdhCloseQuery(query);query=IntPtr.Zero;primed=false;ids=[];counters=[];}
    public void Dispose(){lock(gate){disposed=true;Close();}}
}

// Demand transitions prime the same shared worker twice, one second apart.
// After priming the normal configured disk interval is left in charge.
internal sealed class DiskActivityWarmup
{
    private bool demanded;private int remaining;private long next;
    internal bool Warming=>demanded&&remaining>0;
    internal bool Update(bool wanted,long now)
    {
        if(!wanted){demanded=false;remaining=0;next=0;return false;}
        if(!demanded){demanded=true;remaining=2;next=now;}
        return remaining>0&&now>=next;
    }
    internal void Sampled(long now){if(remaining>0)remaining--;next=now+1000;}
    internal void Reset(){demanded=false;remaining=0;next=0;}
}
