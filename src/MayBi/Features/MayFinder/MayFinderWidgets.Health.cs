using System;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    internal FrameworkElement BuildHealthView()=>Build("pc-health");
    // The same cards as the monitoring panels: current load, disks with a bar each, then temperatures.
    private void RenderHealth(StackPanel panel)
    {
        string sampled=diagnostics?Localization.Text("Synthetic measurements"):snapshot==null?Localization.Text("Waiting for a shared sample"):Localization.Format("Shared sample age: {0:0} s",Math.Max(0,Stopwatch.GetElapsedTime(snapshot.Timestamp).TotalSeconds));
        var details=BeginDetails(panel);var now=details.Section();
        now.Caption(Localization.Text("Now"),13,true);now.Caption(sampled,11,muted:true);
        if(work.Paused)now.Caption(Localization.Text("Monitoring is paused while a game is active."),11,muted:true);
        now.Pair(Localization.Text("Processor¦start"),Value("cpu"));now.Pair(Localization.Text("Memory¦start"),Value("ram"));now.Pair(Localization.Text("Graphics card¦start"),Value("gpu"));
        if(snapshot!=null)now.Pair(Localization.Text("Uptime"),Localization.Format("{0} d {1} h {2} min",(int)snapshot.Uptime.TotalDays,snapshot.Uptime.Hours,snapshot.Uptime.Minutes));
        now.End();
        var storage=details.Section();storage.Caption(Localization.Text("Storage"),13,true);
        foreach(var drive in snapshot?.Drives??[])
        {
            storage.Pair(drive.Name,Localization.Format("{0} free of {1}",SystemMonitor.Bytes(drive.Free),SystemMonitor.Bytes(drive.Total)));
            if(drive.Total>0)storage.Meter(Math.Clamp(100d*(drive.Total-drive.Free)/drive.Total,0,100),tone:"disk");
        }
        if(snapshot?.Drives.Count is not >0)storage.Caption(Localization.Text("Disk totals unavailable or waiting for a sample."),11,muted:true);
        storage.End();
        var heat=details.Section();heat.Caption(Localization.Text("Temperatures"),13,true);
        var sensors=hardware?.Sensors.Where(s=>s.Type=="Temperature").Take(6).ToArray();
        if(sensors is {Length:>0})foreach(var sensor in sensors)heat.Pair(sensor.Name,HardwareMonitor.SensorValue(sensor));
        else heat.Caption(Localization.Text("Temperature sensors unavailable or not sampled."),11,muted:true);
        foreach(string error in snapshot?.Errors??[])heat.Caption(Localization.Text(error),11,muted:true);
        heat.End();details.End();
    }
    internal string HealthReport()=>JsonSerializer.Serialize(new
    {
        Version=1,ExportedAt=DateTimeOffset.UtcNow,Synthetic=diagnostics,
        SampleAgeSeconds=diagnostics||snapshot==null?(double?)null:Math.Max(0,Stopwatch.GetElapsedTime(snapshot.Timestamp).TotalSeconds),
        CpuPercent=snapshot==null?(double?)null:SystemMonitor.Cpu(snapshot,previous),
        MemoryTotalBytes=snapshot?.Total,MemoryAvailableBytes=snapshot?.Available,UptimeSeconds=snapshot?.Uptime.TotalSeconds,
        Drives=snapshot?.Drives.Select(d=>new{Volume=d.Name,FreeBytes=d.Free,TotalBytes=d.Total}).ToArray(),
        Note="Shared MayBi observations, not a diagnosis. Sample age refers to the latest shared update; CPU, memory and disk streams may have different sampling times. No process names, user file paths or automatic repairs."
    },new JsonSerializerOptions{WriteIndented=true});
}
