using System;
using System.Linq;
using System.Windows.Interop;

namespace MayBi;

public sealed partial class Settings
{
    public int MonitoringIntervalSeconds {get;set;}=2;
    public int MonitoringCpuIntervalSeconds {get;set;}
    public int MonitoringRamIntervalSeconds {get;set;}
    // GPU providers historically ran every ten seconds. Preserve that default.
    public int MonitoringGpuIntervalSeconds {get;set;}=10;
    public int MonitoringNetworkIntervalSeconds {get;set;}
    public int MonitoringDiskIntervalSeconds {get;set;}
    public bool EcoMode {get;set;}
    public string InterfaceRenderMode {get;set;}="Automatic";
    private void NormalizeMonitoringPerformance()
    {
        MonitoringIntervalSeconds=MonitoringPolicy.Normalize(MonitoringIntervalSeconds,2);
        MonitoringCpuIntervalSeconds=MonitoringPolicy.Normalize(MonitoringCpuIntervalSeconds,0,true);
        MonitoringRamIntervalSeconds=MonitoringPolicy.Normalize(MonitoringRamIntervalSeconds,0,true);
        MonitoringGpuIntervalSeconds=MonitoringPolicy.Normalize(MonitoringGpuIntervalSeconds,10,true);
        MonitoringNetworkIntervalSeconds=MonitoringPolicy.Normalize(MonitoringNetworkIntervalSeconds,0,true);
        MonitoringDiskIntervalSeconds=MonitoringPolicy.Normalize(MonitoringDiskIntervalSeconds,0,true);
        if(InterfaceRenderMode is not ("Automatic" or "SoftwareOnly"))InterfaceRenderMode="Automatic";
    }
}

[Flags]
internal enum MonitoringStream {None=0,Cpu=1,Ram=2,Gpu=4,Network=8,Disk=16,All=31}

internal static class MonitoringPolicy
{
    internal static readonly int[] Seconds=[1,2,5,10];
    internal static readonly string[] Keys=[nameof(Settings.MonitoringIntervalSeconds),nameof(Settings.MonitoringCpuIntervalSeconds),nameof(Settings.MonitoringRamIntervalSeconds),nameof(Settings.MonitoringGpuIntervalSeconds),nameof(Settings.MonitoringNetworkIntervalSeconds),nameof(Settings.MonitoringDiskIntervalSeconds),nameof(Settings.EcoMode),nameof(Settings.InterfaceRenderMode)];
    internal static int Normalize(int value,int fallback,bool inherit=false)=>Seconds.Contains(value)||inherit&&value==0?value:fallback;
    internal static int Interval(Settings s,MonitoringStream stream)
    {
        int value=stream switch{MonitoringStream.Cpu=>s.MonitoringCpuIntervalSeconds,MonitoringStream.Ram=>s.MonitoringRamIntervalSeconds,MonitoringStream.Gpu=>s.MonitoringGpuIntervalSeconds,MonitoringStream.Network=>s.MonitoringNetworkIntervalSeconds,MonitoringStream.Disk=>s.MonitoringDiskIntervalSeconds,_=>0};
        return value==0?Normalize(s.MonitoringIntervalSeconds,2):Normalize(value,2);
    }
    internal static RenderMode RenderModeFor(string value)=>value=="SoftwareOnly"?RenderMode.SoftwareOnly:RenderMode.Default;
    private static bool softwareRenderingActive;
    internal static bool EffectsReduced(bool economy,bool softwareOnly)=>economy||softwareOnly;
    internal static bool SimplifyEffects(Settings s)=>EffectsReduced(s.EcoMode,softwareRenderingActive);
    internal static void ApplyStartup(Settings s)
    {
        softwareRenderingActive=s.InterfaceRenderMode=="SoftwareOnly";
        System.Windows.Media.RenderOptions.ProcessRenderMode=RenderModeFor(s.InterfaceRenderMode);
    }
}

// One clock shared by Start, edge pins and detail popups. Planning uses synthetic
// monotonic time in tests and never touches a hardware provider.
internal sealed class MonitoringSchedule
{
    private readonly long?[] last=new long?[5];
    internal void ObserveDemand(MonitoringStream demand)=>Request(MonitoringStream.All&~demand);
    internal void Request(MonitoringStream requested)
    {for(int i=0;i<last.Length;i++)if((requested&(MonitoringStream)(1<<i))!=0)last[i]=null;}
    internal MonitoringStream Due(Settings settings,MonitoringStream demand,long now)
    {
        ObserveDemand(demand);
        MonitoringStream due=MonitoringStream.None;
        for(int i=0;i<last.Length;i++)
        {
            var stream=(MonitoringStream)(1<<i);
            if((demand&stream)==0)continue;
            if(last[i] is long time&&now>=time&&now-time<MonitoringPolicy.Interval(settings,stream)*1000L)continue;
            last[i]=now;due|=stream;
        }
        return due;
    }
}

// UI-owned work lease. Pausing invalidates its result immediately, but provider
// teardown waits for the sole worker to return, so it never waits on that
// worker's PDH lock from the input thread. A rapid resume still drops the old
// result and resets the provider before admitting the next sample.
internal sealed class MonitoringWorkGate(Action suspend)
{
    private bool releasePending;private int generation;
    internal bool Paused {get;private set;}
    internal bool Busy {get;private set;}
    internal bool SetPaused(bool paused)
    {
        if(Paused==paused)return false;Paused=paused;generation++;
        if(paused)RequestRelease();
        return true;
    }
    internal void RequestRelease(){releasePending=true;if(!Busy)Release();}
    internal bool TryBegin(out int lease)
    {lease=generation;if(Paused||Busy)return false;Busy=true;return true;}
    internal bool CanPublish(int lease)=>!Paused&&lease==generation;
    internal void Complete(){Busy=false;Release();}
    private void Release(){if(!releasePending)return;releasePending=false;suspend();}
}
