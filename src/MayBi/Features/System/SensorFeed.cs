using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace MayBi;

// Percent fills the tile. Value is in the unit of the warning. Text is the short figure on the tile.
internal sealed record SensorReading(double? Percent,double? Value,string Text,string Detail)
{
    internal static readonly SensorReading None=new(null,null,"—","");
    internal bool Missing=>Percent==null&&Value==null;
}

// What one background pass measured. Rates need the pass before it.
internal sealed record SensorSample(long At,long? Idle,long? CpuTotal,double? Clock,ulong? Available,ulong? Total,long? Received,long? Sent,
    MonitorDrive[] Drives,MonitorProcess? Top);

// When a sensor is read, and when a limit is worth a notice. No clock and no Windows calls, so tests can run it.
internal sealed class SensorSchedule
{
    internal const long SustainedMs=10_000;
    private readonly Dictionary<string,long> last=new(StringComparer.Ordinal),over=new(StringComparer.Ordinal);
    internal string[] Due(Settings settings,bool visible,long now)
    {
        var due=new List<string>();
        foreach(string id in MonitorSensors.Ids)
        {
            var sensor=MonitorSensors.Get(settings,id);
            if(!Wanted(sensor,visible)){last.Remove(id);over.Remove(id);continue;}
            if(last.TryGetValue(id,out long at)&&now>=at&&now-at<MonitorSensors.Interval(settings,sensor)*1000L-50)continue;
            last[id]=now;due.Add(id);
        }
        return due.ToArray();
    }
    internal static bool Wanted(MonitorSensor sensor,bool visible)=>sensor.On&&(visible||sensor.WarnAbove>0);
    // A rate has no value after its first pass: read it again on the next tick.
    internal void Again(string id)=>last.Remove(id);
    // Short peaks are normal, so the limit has to be crossed for ten seconds.
    internal bool Warn(string id,MonitorSensor sensor,double? value,long now)
    {
        if(!MonitorSensors.Exceeds(id,sensor,value)){over.Remove(id);return false;}
        if(!over.TryGetValue(id,out long since)){over[id]=now;return false;}
        return now-since>=SustainedMs;
    }
}

// Reads the sensors of the island. It works only while the Status page is open or a sensor has a limit.
internal sealed class SensorFeed:IDisposable
{
    internal const int HistoryLength=30;
    private readonly App app;
    private readonly Action<string,MonitorSensor,SensorReading> warn;
    private readonly DispatcherTimer timer=new(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(1)};
    private readonly SensorSchedule schedule=new();
    private readonly Dictionary<string,SensorReading> readings=new(StringComparer.Ordinal);
    private readonly Dictionary<string,Queue<double>> history=new(StringComparer.Ordinal);
    private readonly HashSet<object> viewers=new(ReferenceEqualityComparer.Instance);
    private readonly ProcessorClock clock=new();
    private SensorSample? cpuBefore,networkBefore;
    private bool busy,disposed,logged;
    internal event Action? Updated;

    internal SensorFeed(App app,Action<string,MonitorSensor,SensorReading> warn)
    {
        this.app=app;this.warn=warn;timer.Tick+=(_,_)=>Read();app.SettingsChanged+=Configure;Configure();
    }
    internal SensorReading Reading(string id)=>readings.GetValueOrDefault(id,SensorReading.None);
    internal IReadOnlyCollection<double> History(string id)=>history.TryGetValue(id,out var known)?known:Array.Empty<double>();
    internal void Watch(object viewer,bool visible)
    {
        if(visible?!viewers.Add(viewer):!viewers.Remove(viewer))return;
        Configure();if(visible&&timer.IsEnabled)Read();
    }
    private bool Wanted=>MonitorSensors.Ids.Any(id=>SensorSchedule.Wanted(MonitorSensors.Get(app.Settings,id),viewers.Count>0));
    private void Configure()
    {
        if(disposed)return;
        if(!app.DiagnosticMode&&Wanted){timer.Start();return;}
        timer.Stop();cpuBefore=networkBefore=null;history.Clear();if(!busy)clock.Close();
    }
    private async void Read()
    {
        if(busy||disposed||app.GameForegroundPaused)return;
        long now=Environment.TickCount64;
        var due=schedule.Due(app.Settings,viewers.Count>0,now);if(due.Length==0)return;
        busy=true;bool readClock=due.Contains("cpu")&&MonitorSensors.Get(app.Settings,"cpu").Show=="Clock";
        try
        {
            var sample=await Task.Run(()=>Measure(due,readClock));
            if(disposed||!timer.IsEnabled)return;
            foreach(string id in due)
            {
                var reading=id=="battery"?Battery(Forms.SystemInformation.PowerStatus):Create(id,sample,id=="cpu"?cpuBefore:networkBefore);
                if(reading.Missing&&(id=="cpu"&&cpuBefore==null||id=="network"&&networkBefore==null))schedule.Again(id);
                readings[id]=reading;
                if((id=="network"?reading.Value:reading.Percent) is double point)
                {
                    if(!history.TryGetValue(id,out var line))history[id]=line=new();
                    line.Enqueue(point);while(line.Count>HistoryLength)line.Dequeue();
                }
                var sensor=MonitorSensors.Get(app.Settings,id);
                if(sensor.On&&schedule.Warn(id,sensor,reading.Value,now))warn(id,sensor,reading);
            }
            if(due.Contains("cpu"))cpuBefore=sample;if(due.Contains("network"))networkBefore=sample;
            Updated?.Invoke();
        }
        catch(Exception error){if(!logged){logged=true;app.Store.Log(error);}}
        finally{busy=false;if(disposed||!timer.IsEnabled)clock.Close();}
    }
    private SensorSample Measure(string[] due,bool readClock)
    {
        bool storage=due.Contains("storage"),processes=due.Contains("processes");
        var system=SystemMonitor.Capture(false,storage,processes,false,false,false,due.Contains("cpu"),due.Contains("memory"));
        long? received=null,sent=null;
        if(due.Contains("network"))
        {
            var adapters=MayFinderAdapters.Capture();var counted=adapters.Interfaces.Where(n=>adapters.AggregateIds.Contains(n.Id)).ToArray();
            received=counted.Sum(n=>n.Received);sent=counted.Sum(n=>n.Sent);
        }
        return new(system.Timestamp,system.Idle,system.CpuTotal,readClock?clock.Read():null,system.Available,system.Total,received,sent,system.Drives.ToArray(),system.Processes.FirstOrDefault());
    }
    internal static SensorReading Create(string id,SensorSample now,SensorSample? before)
    {
        switch(id)
        {
            case "cpu":
                if(now.Idle is not long idle||now.CpuTotal is not long total||before?.Idle is not long idleBefore||before.CpuTotal is not long totalBefore)return SensorReading.None;
                long elapsed=total-totalBefore,rest=idle-idleBefore;if(elapsed<=0||rest<0||rest>elapsed)return SensorReading.None;
                double load=100d*(elapsed-rest)/elapsed;
                string speed=now.Clock is double mhz?Localization.Format("{0} GHz",(mhz/1000).ToString("0.0",Localization.DisplayCulture)):"";
                return new(load,load,speed.Length>0?speed:Percent(load),speed.Length>0?Percent(load)+" · "+speed:Percent(load));
            case "memory":
                if(now.Total is not >0||now.Available is not {} free||free>now.Total)return SensorReading.None;
                double used=now.Total.Value-free,share=100*used/now.Total.Value;
                return new(share,share,MayFinderRateText.Capacity(used),Localization.Format("{0} of {1}",MayFinderRateText.Capacity(used),MayFinderRateText.Capacity(now.Total.Value)));
            case "network":
                double seconds=before==null?0:(now.At-before.At)/(double)System.Diagnostics.Stopwatch.Frequency;
                if(now.Received is not long inNow||now.Sent is not long outNow||SystemMonitor.Rate(inNow,before?.Received,seconds) is not double down||SystemMonitor.Rate(outNow,before?.Sent,seconds) is not double up)return SensorReading.None;
                string rates="↑ "+MayFinderRateText.Format(up)+"\n↓ "+MayFinderRateText.Format(down);
                return new(null,Math.Max(up,down)/(1024*1024),rates,rates.Replace("\n"," · "));
            case "storage":
                // The fullest drive is the one worth knowing about.
                var drive=now.Drives.Where(d=>d.Percent.HasValue).OrderByDescending(d=>d.Percent).FirstOrDefault();if(drive==null)return SensorReading.None;
                return new(drive.Percent,drive.Percent,MayFinderRateText.Capacity(drive.Free),drive.Name.TrimEnd('\\')+" · "+Localization.Format("Free {0} of {1}",MayFinderRateText.Capacity(drive.Free),MayFinderRateText.Capacity(drive.Total)));
            case "processes":
                if(now.Top is not {} top)return SensorReading.None;
                string size=MayFinderRateText.Capacity(top.WorkingSet);
                return new(null,top.WorkingSet/1073741824d,size,top.Name+" · "+size);
            default:return SensorReading.None;
        }
    }
    internal static SensorReading Battery(Forms.PowerStatus power)
    {
        if(power.BatteryChargeStatus==Forms.BatteryChargeStatus.Unknown||power.BatteryChargeStatus.HasFlag(Forms.BatteryChargeStatus.NoSystemBattery)||power.BatteryLifePercent is not (>=0 and <=1))return SensorReading.None;
        double level=power.BatteryLifePercent*100;bool charging=power.PowerLineStatus==Forms.PowerLineStatus.Online;
        // On the charger a low level is no reason for a notice.
        return new(level,charging?100:level,Percent(level),Percent(level)+(charging?" · "+Localization.Text("Charging"):""));
    }
    private static string Percent(double value)=>Localization.Format("{0:0}%",value);
    public void Dispose()
    {
        if(disposed)return;disposed=true;timer.Stop();app.SettingsChanged-=Configure;viewers.Clear();if(!busy)clock.Close();
    }
}

// The present processor speed, worked out as Task Manager does: nominal frequency times performance.
internal sealed class ProcessorClock
{
    private readonly object gate=new();
    private IntPtr query,frequency,performance;private bool primed,unavailable;
    [StructLayout(LayoutKind.Explicit,Size=16)] private struct FormattedValue
    {[FieldOffset(0)]public uint Status;[FieldOffset(8)]public double Value;}
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]private static extern uint PdhOpenQueryW(string? source,UIntPtr user,out IntPtr query);
    [DllImport("pdh.dll",CharSet=CharSet.Unicode)]private static extern uint PdhAddEnglishCounterW(IntPtr query,string path,UIntPtr user,out IntPtr counter);
    [DllImport("pdh.dll")]private static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll")]private static extern uint PdhGetFormattedCounterValue(IntPtr counter,uint format,out uint type,out FormattedValue value);
    [DllImport("pdh.dll")]private static extern uint PdhCloseQuery(IntPtr query);
    internal double? Read()
    {
        lock(gate)
        {
            if(unavailable)return null;
            if(query==IntPtr.Zero)
            {
                const string all=@"\Processor Information(_Total)\";
                if(PdhOpenQueryW(null,UIntPtr.Zero,out query)!=0||PdhAddEnglishCounterW(query,all+"Processor Frequency",UIntPtr.Zero,out frequency)!=0||PdhAddEnglishCounterW(query,all+"% Processor Performance",UIntPtr.Zero,out performance)!=0)
                {Close();unavailable=true;return null;}
            }
            if(PdhCollectQueryData(query)!=0)return null;
            if(!primed){primed=true;return null;}
            return Value(frequency) is double mhz&&Value(performance) is double percent&&mhz>0&&percent>0?mhz*percent/100:null;
        }
    }
    // 0x200 = double, 0x8000 = not capped at 100: turbo runs above the nominal frequency.
    private static double? Value(IntPtr counter)=>PdhGetFormattedCounterValue(counter,0x8200,out _,out var value)==0&&value.Status<=1&&double.IsFinite(value.Value)?value.Value:null;
    internal void Close(){lock(gate){if(query!=IntPtr.Zero)PdhCloseQuery(query);query=IntPtr.Zero;primed=false;}}
}

internal sealed partial class MayBiTools
{
    internal SensorFeed Sensors {get;private set;}=null!;
    private void InitializeSensors()=>Sensors=new(App,WarnAboutSensor);
    private void WarnAboutSensor(string id,MonitorSensor sensor,SensorReading reading)
    {
        // The reasons of the smart warnings are shared, so one full disk is reported once.
        string reason=id switch{"memory"=>"ram","storage"=>"disk:"+reading.Detail.Split(' ')[0]+"\\",_=>"sensor:"+id};
        if(!warningCooldown.Accept(reason,DateTimeOffset.UtcNow,TimeSpan.FromMinutes(App.Settings.SmartWarningCooldownMinutes)))return;
        string title=id switch{"cpu"=>"The processor is busy","memory"=>"Memory almost full","network"=>"The network is busy","storage"=>"Low disk space","processes"=>"An app takes a lot of memory",_=>"The battery is low"};
        InsideNotice("smart-warning",title,reading.Detail);
    }
}
