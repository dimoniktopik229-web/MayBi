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
        panel.Children.Clear();
        string sampled=diagnostics?Localization.Text("Synthetic measurements"):snapshot==null?Localization.Text("Waiting for a shared sample"):Localization.Format("Shared sample age: {0:0} s",Math.Max(0,Stopwatch.GetElapsedTime(snapshot.Timestamp).TotalSeconds));
        panel.Children.Add(UI.Text(sampled,11,MayFinderAppearance.Muted));
        if(work.Paused)panel.Children.Add(UI.Caption("Monitoring is paused while a game is active.",11,MayFinderAppearance.Muted));
        panel.Children.Add(Row("CPU",Value("cpu")));panel.Children.Add(Row("RAM",Value("ram")));panel.Children.Add(Row("GPU",Value("gpu")));
        if(snapshot!=null)panel.Children.Add(Row(Localization.Text("Uptime"),Localization.Format("{0} d {1} h {2} min",(int)snapshot.Uptime.TotalDays,snapshot.Uptime.Hours,snapshot.Uptime.Minutes)));
        foreach(var drive in snapshot?.Drives??[])panel.Children.Add(Row(drive.Name,Localization.Format("{0} free of {1}",SystemMonitor.Bytes(drive.Free),SystemMonitor.Bytes(drive.Total))));
        if(snapshot?.Drives.Count is not >0)panel.Children.Add(UI.Caption("Disk totals unavailable or waiting for a sample.",11,MayFinderAppearance.Muted));
        var sensors=hardware?.Sensors.Where(s=>s.Type=="Temperature").Take(6).ToArray();
        if(sensors is {Length:>0})foreach(var sensor in sensors)panel.Children.Add(Row(sensor.Name,HardwareMonitor.SensorValue(sensor)));
        else panel.Children.Add(UI.Caption("Temperature sensors unavailable or not sampled.",11,MayFinderAppearance.Muted));
        foreach(string error in snapshot?.Errors??[])panel.Children.Add(UI.Text(Localization.Text(error),11,MayFinderAppearance.Muted));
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
