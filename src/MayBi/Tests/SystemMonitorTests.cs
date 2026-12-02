using System;
using System.Diagnostics;
using System.Linq;

namespace MayBi;

internal static class SystemMonitorTests
{
    internal static void Run(Action<string,bool> check)
    {
        HardwareMonitorTests.Run(check);
        var unavailable=SystemMonitor.CaptureProcesses(false,()=>throw new InvalidOperationException("Enumeration failed"));
        check("Failed process enumeration leaves both counts unavailable",unavailable.Count==null && unavailable.Threads==null && unavailable.Top.Length==0);
        check("Unavailable process counts render explicitly",SystemMonitor.ProcessCounts(unavailable.Count,unavailable.Threads,unavailable.Partial)=="Unavailable");
        var empty=SystemMonitor.CaptureProcesses(false,()=>Array.Empty<Process>());
        check("Successful empty enumeration remains a measured zero",empty.Count==0 && empty.Threads==0 && !empty.Partial && SystemMonitor.ProcessCounts(empty.Count,empty.Threads,empty.Partial)=="0 / 0");
        // Unassociated Process objects cannot expose Threads: no native process inspection is needed.
        var partial=SystemMonitor.CaptureProcesses(false,()=>new[]{new Process()});
        check("Per-process thread failure retains available process count",partial.Count==1 && partial.Threads==0 && partial.Partial);
        check("Partial thread count retains its lower-bound marker",SystemMonitor.ProcessCounts(partial.Count,partial.Threads,partial.Partial)=="1 / ≥ 0");
        // RAM detail displays working sets, not process/thread totals. Synthetic
        // process objects and delegates avoid touching live system processes.
        int threadReads=0,workingSets=0;
        var sizes=new long[]{9,2,10,4,10,20,5,19,15,10};
        var ramOnly=SystemMonitor.CaptureProcesses(true,()=>sizes.Select(_=>new Process()).ToArray(),false,
            _=>{threadReads++;return 11;},_=>{int i=workingSets++;return new("Fixture "+i,i,sizes[i]);});
        check("RAM-only top-five avoids every per-process thread enumeration",
            threadReads==0&&workingSets==sizes.Length&&ramOnly.Count==null&&ramOnly.Threads==null&&!ramOnly.Partial);
        check("Top-five retains descending memory and original order for tied values",
            ramOnly.Top.Select(p=>p.Id).SequenceEqual(new[]{5,7,8,2,4}));
        var counted=SystemMonitor.CaptureProcesses(false,()=>new[]{new Process(),new Process()},true,
            _=>{threadReads++;return 11;},_=>throw new InvalidOperationException());
        check("Process-count view still reads every thread count",counted.Count==2&&counted.Threads==22&&threadReads==2);
        check("Network baseline is sampling",SystemMonitor.Rate(100,null,2)==null);
        check("Network delta uses elapsed seconds",SystemMonitor.Rate(1100,100,2)==500);
        check("Unchanged network counter is a real zero",SystemMonitor.Rate(100,100,2)==0);
        check("Counter reset starts a new baseline",SystemMonitor.Rate(10,100,2)==null);
        check("Invalid elapsed intervals do not produce rates",SystemMonitor.Rate(100,10,0)==null && SystemMonitor.Rate(100,10,double.NaN)==null);
        check("Binary byte units are explicit",SystemMonitor.Bytes(0)=="0 B" && SystemMonitor.Bytes(1024)=="1 KiB" && SystemMonitor.Bytes(1073741824)=="1 GiB");
        check("Unprimed rate is never shown as zero",SystemMonitor.RateText(null)=="Sampling…" && SystemMonitor.RateText(0)=="0 B/s");
        check("Uptime retains days",SystemMonitor.Uptime(TimeSpan.FromMinutes(1501))=="1d 1h 1m");
        MonitorSnapshot Sample(long idle,long total)=>new(0,idle,total,1,2,TimeSpan.Zero,0,0,false,Array.Empty<MonitorNetwork>(),Array.Empty<MonitorDrive>(),Array.Empty<MonitorProcess>(),Array.Empty<string>());
        check("CPU requires a baseline",SystemMonitor.Cpu(Sample(10,20),null)==null);
        check("CPU excludes idle time",SystemMonitor.Cpu(Sample(40,200),Sample(10,100))==70);
        check("CPU reset or zero interval is unavailable",SystemMonitor.Cpu(Sample(1,2),Sample(10,100))==null && SystemMonitor.Cpu(Sample(10,100),Sample(10,100))==null);
    }
}
