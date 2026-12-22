using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace MayBi;

internal sealed record MonitorNetwork(string Id,string Name,long Received,long Sent,uint Type=0,bool Hardware=true);
internal sealed record MonitorDrive(string Name,long Free,long Total)
{internal double? Percent=>Total>0&&Free>=0&&Free<=Total?100d*(Total-Free)/Total:null;}
internal sealed record MonitorProcess(string Name,int Id,long WorkingSet);
internal sealed record MonitorSnapshot(long Timestamp,long? Idle,long? CpuTotal,ulong? Available,ulong? Total,
    TimeSpan Uptime,int? ProcessCount,int? ThreadCount,bool PartialThreads,
    IReadOnlyList<MonitorNetwork> Networks,IReadOnlyList<MonitorDrive> Drives,IReadOnlyList<MonitorProcess> Processes,
    string[] Errors,MonitorHardware? Hardware=null);

internal static class SystemMonitor
{
    [StructLayout(LayoutKind.Sequential)] private struct Memory
    {public uint Length,Load;public ulong TotalPhysical,AvailablePhysical,TotalPage,AvailablePage,TotalVirtual,AvailableVirtual,Extended;}
    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref Memory memory);

    // Background monitor workers opt into each stream; native handles stay scoped here.
    internal static MonitorSnapshot Capture(bool network,bool storage,bool processes,bool processCounts=true,bool hardware=true,bool gpuOnly=false,bool cpu=true,bool ram=true)
    {
        var errors=new List<string>();long? idle=null,totalCpu=null;
        if(cpu){if(GetSystemTimes(out long i,out long k,out long u)){idle=i;totalCpu=k+u;}else errors.Add("CPU unavailable");}
        var memory=new Memory{Length=(uint)Marshal.SizeOf<Memory>()};
        bool hasMemory=ram && GlobalMemoryStatusEx(ref memory);if(ram && !hasMemory)errors.Add("Memory unavailable");
        var (count,threads,partial,top)=processCounts || processes?SharedProcesses(processes,processCounts):(null,null,false,Array.Empty<MonitorProcess>());
        if(processCounts && count==null)errors.Add("Process enumeration unavailable");
        var networks=new List<MonitorNetwork>();
        if(network)try
        {
            foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces())try
            {
                if(adapter.OperationalStatus!=OperationalStatus.Up || adapter.NetworkInterfaceType==NetworkInterfaceType.Loopback)continue;
                var stats=adapter.GetIPStatistics();networks.Add(new(adapter.Id,adapter.Name,stats.BytesReceived,stats.BytesSent));
            }catch{errors.Add("An interface is unavailable");}
        }catch{errors.Add("Network unavailable");}
        var drives=storage&&SharedDrives() is {} known?new List<MonitorDrive>(known):new List<MonitorDrive>();
        if(storage&&drives.Count==0)try
        {
            foreach(var drive in DriveInfo.GetDrives())try
            {
                if(drive.DriveType!=DriveType.Fixed || !drive.IsReady)continue;
                drives.Add(new(drive.Name,drive.TotalFreeSpace,drive.TotalSize));
            }catch{errors.Add("A volume is unavailable");}
        }catch{errors.Add("Storage unavailable");}
        if(storage&&drives.Count>0)KeepDrives(drives);
        return new(Stopwatch.GetTimestamp(),idle,totalCpu,hasMemory?memory.AvailablePhysical:null,hasMemory?memory.TotalPhysical:null,
            TimeSpan.FromMilliseconds(Environment.TickCount64),count,threads,partial,networks,drives,
            top,errors.Distinct().ToArray(),hardware?HardwareMonitor.Capture(gpuOnly?HardwareReadDetail.Usage:HardwareReadDetail.Full):null);
    }

    // The island panel and the capsules both read processes and drives every second or two. One reading
    // serves both while it is fresh, so the work is done once and both show the same numbers. CPU and
    // memory stay per call: they are cheap, and each reader works out its own change since its last call.
    private static readonly object shareGate=new();
    private static (long At,bool Top,bool Counts,(int? Count,int? Threads,bool Partial,MonitorProcess[] Top) Value)? processShare;
    private static (long At,MonitorDrive[] Value)? driveShare;
    internal const double ShareSeconds=1.5;
    internal static bool ShareFresh(long at,long now)=>at!=0&&now>=at&&Stopwatch.GetElapsedTime(at,now).TotalSeconds<ShareSeconds;
    internal static bool ShareCovers(bool sharedTop,bool sharedCounts,bool top,bool counts)=>(sharedTop||!top)&&(sharedCounts||!counts);
    private static (int? Count,int? Threads,bool Partial,MonitorProcess[] Top) SharedProcesses(bool top,bool counts)
    {
        long now=Stopwatch.GetTimestamp();
        lock(shareGate)if(processShare is {} known&&ShareFresh(known.At,now)&&ShareCovers(known.Top,known.Counts,top,counts))return known.Value;
        var value=CaptureProcesses(top,Process.GetProcesses,counts);
        lock(shareGate)processShare=(Stopwatch.GetTimestamp(),top,counts,value);
        return value;
    }
    private static MonitorDrive[]? SharedDrives()
    {
        lock(shareGate)return driveShare is {} known&&ShareFresh(known.At,Stopwatch.GetTimestamp())?known.Value:null;
    }
    private static void KeepDrives(List<MonitorDrive> drives){lock(shareGate)driveShare=(Stopwatch.GetTimestamp(),drives.ToArray());}

    internal static (int? Count,int? Threads,bool Partial,MonitorProcess[] Top) CaptureProcesses(bool includeTop,Func<Process[]> enumerate,bool includeCounts=true,Func<Process,int>? readThreads=null,Func<Process,MonitorProcess>? readTop=null)
    {
        int count=0,threads=0;bool partial=false;var top=new List<MonitorProcess>();
        try
        {
            foreach(var process in enumerate())
            {
                using(process)
                {
                    count++;
                    if(includeCounts)try{threads+=readThreads?.Invoke(process)??process.Threads.Count;}catch{partial=true;}
                    if(includeTop)try
                    {
                        var item=readTop?.Invoke(process)??new(process.ProcessName,process.Id,process.WorkingSet64);
                        // Preserve descending order and stable ties without retaining/sorting every process.
                        int index=0;while(index<top.Count&&top[index].WorkingSet>=item.WorkingSet)index++;
                        if(index==top.Count){if(top.Count<5)top.Add(item);}
                        else{top.Insert(index,item);if(top.Count>5)top.RemoveAt(5);}
                    }catch{}
                }
            }
        }
        catch{return (null,null,false,Array.Empty<MonitorProcess>());}
        return (includeCounts?count:null,includeCounts?threads:null,partial,top.ToArray());
    }

    internal static string ProcessCounts(int? count,int? threads,bool partial)=>
        count is null || threads is null?"Unavailable":$"{count} / {(partial?"≥ ":"")}{threads}";

    internal static double? Rate(long current,long? previous,double seconds)=>previous.HasValue && current>=previous.Value && seconds>0 && double.IsFinite(seconds)
        ?(current-previous.Value)/seconds:null;
    internal static double? Cpu(MonitorSnapshot current,MonitorSnapshot? previous)
    {
        if(previous?.CpuTotal is not long before || previous.Idle is not long beforeIdle || current.CpuTotal is not long after || current.Idle is not long afterIdle)return null;
        long elapsed=after-before,idle=afterIdle-beforeIdle;
        return elapsed>0 && idle>=0 && idle<=elapsed?100d*(elapsed-idle)/elapsed:null;
    }
    internal static string Bytes(double bytes)
    {
        if(!double.IsFinite(bytes) || bytes<0)return "Unavailable";
        string[] units={"B","KiB","MiB","GiB","TiB","PiB"};int unit=0;
        while(bytes>=1024 && unit<units.Length-1){bytes/=1024;unit++;}
        return bytes.ToString(unit==0?"0":"0.#",CultureInfo.InvariantCulture)+" "+units[unit];
    }
    internal static string RateText(double? rate)=>rate.HasValue?Bytes(rate.Value)+"/s":"Sampling…";
    internal static string Uptime(TimeSpan value)=>$"{(int)value.TotalDays}d {value.Hours}h {value.Minutes}m";
}
