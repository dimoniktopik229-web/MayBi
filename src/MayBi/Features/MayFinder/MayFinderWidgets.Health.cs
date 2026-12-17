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
    private void RenderHealth(StackPanel panel)
    {
        var details=BeginDetails(panel);var summary=details.Section();
        string sampled=diagnostics?Localization.Text("Synthetic measurements"):snapshot==null?Localization.Text("Waiting for a shared sample"):Localization.Format("Shared sample age: {0:0} s",Math.Max(0,Stopwatch.GetElapsedTime(snapshot.Timestamp).TotalSeconds));
        summary.Caption(sampled,11);
        if(work.Paused)summary.Caption(Localization.Text("Monitoring is paused while a game is active."),11);
        double? cpu=MetricLoad("cpu"),gpu=MetricLoad("gpu");
        summary.Gauge("cpu",cpu,Localization.Text("CPU"),cpu.HasValue?"":Value("cpu"));
        string memory=MemoryPercent.HasValue&&snapshot?.Total is ulong total&&snapshot.Available is ulong available
            ?Bytes(total-available):Localization.Text("No data");
        summary.Gauge("ram",MemoryPercent,Localization.Text("Memory"),memory);
        summary.Gauge("gpu",gpu,Localization.Text("GPU"),gpu.HasValue?"":Value("gpu"));
        if(snapshot!=null)summary.Pair(Localization.Text("Uptime"),Localization.Format("{0} d {1} h {2} min",(int)snapshot.Uptime.TotalDays,snapshot.Uptime.Hours,snapshot.Uptime.Minutes));
        summary.End();
        var storage=details.Section();
        foreach(var drive in snapshot?.Drives??[])
        {
            storage.Pair(drive.Name,drive.Percent.HasValue?Localization.Format("{0} free of {1}",SystemMonitor.Bytes(drive.Free),SystemMonitor.Bytes(drive.Total)):Localization.Text("No data"));
            if(drive.Percent is double percent)storage.Scale(percent,"disk");
        }
        if(snapshot?.Drives.Count is not >0)storage.Caption(Localization.Text("Disk totals unavailable or waiting for a sample."),11);
        storage.End();
        var temperatures=details.Section();
        var sensors=hardware?.Sensors.Where(s=>s.Type=="Temperature").Take(6).ToArray();
        if(sensors is {Length:>0})foreach(var sensor in sensors)temperatures.Pair(sensor.Name,HardwareMonitor.SensorValue(sensor));
        else temperatures.Caption(Localization.Text("Temperature sensors unavailable or not sampled."),11);
        foreach(string error in snapshot?.Errors??[])temperatures.Caption(Localization.Text(error),11);
        temperatures.End();details.End();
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
