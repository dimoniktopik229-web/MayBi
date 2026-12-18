using System;
using System.Linq;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private DiskActivitySample[]? diskActivityFixture;
    private DiskActivitySample[] ActivitySamples=>diagnostics?diskActivityFixture??[
        new("C:",32,18*1024*1024,3*1024*1024),new("D:",7,2*1024*1024,512*1024)]:diskActivitySamples;
    internal void SetDiskFixture(MonitorDrive[] capacities,DiskActivitySample[] activity)
    {
        if(!diagnostics||!Environment.GetCommandLineArgs().Contains("--isolated-diagnostics"))throw new InvalidOperationException("Disk fixtures require isolated synthetic diagnostics.");
        diskCapacityFixture=capacities;diskActivityFixture=activity;
        foreach(var view in views.ToArray())if(view.Panel.TryGetTarget(out var panel))Render(panel,view.Id);
        Updated?.Invoke();
    }
    private string DiskActivityValue()
        =>DiskActivitySummary.Active.HasValue?DiskActivityText.Percent(DiskActivitySummary.Active):diskActivityWarmup.Warming?"…":Localization.Text("No data");
    internal (double? Active,double? Read,double? Write) DiskActivitySummary
    {
        get
        {
            var values=ActivitySamples;if(values.Length==0)return(null,null,null);
            var active=values.Where(sample=>sample.ActivePercent.HasValue).Select(sample=>sample.ActivePercent!.Value).ToArray();
            return(active.Length>0?active.Max():null,
                values.All(sample=>sample.ReadBytesPerSecond.HasValue)?values.Sum(sample=>sample.ReadBytesPerSecond!.Value):null,
                values.All(sample=>sample.WriteBytesPerSecond.HasValue)?values.Sum(sample=>sample.WriteBytesPerSecond!.Value):null);
        }
    }
    // Mockup A: the busiest disk in large figures with a bar, one card per disk with its read and write speed,
    // and safe removal at the end.
    private void RenderDiskActivity(StackPanel panel)
    {
        var details=BeginDetails(panel);var head=details.Section();var summary=DiskActivitySummary;
        head.Caption(summary.Active.HasValue?DiskActivityText.Percent(summary.Active):diskActivityWarmup.Warming?"…":Localization.Text("No data"),26,true);
        head.Caption(Localization.Text("Active time, read and write speed"),11.5,muted:true);
        if(summary.Active is double active)head.Meter(Math.Clamp(active,0,100),tone:"disk");
        if(diskActivityWarmup.Warming)head.Caption(Localization.Text("Measuring disk activity…"),11,muted:true);
        if(diagnostics)head.Caption("Пример показателей",10,muted:true);
        head.End();
        foreach(var sample in ActivitySamples)
        {
            var body=details.Section();body.Caption(MayFinderDrivePins.Caption(sample.Drive),13,true);
            body.Pair(Localization.Text("Active time"),sample.ActivePercent.HasValue?DiskActivityText.Percent(sample.ActivePercent):Localization.Text("No data"));
            if(sample.ActivePercent is double busy)body.Meter(Math.Clamp(busy,0,100),tone:"disk");
            body.Rates(Localization.Text("Read"),sample.ReadBytesPerSecond.HasValue?Rate(sample.ReadBytesPerSecond):Localization.Text("No data"),"down",
                Localization.Text("Write"),sample.WriteBytesPerSecond.HasValue?Rate(sample.WriteBytesPerSecond):Localization.Text("No data"),"up");
            body.End();
        }
        if(ActivitySamples.Length==0){var empty=details.Section();empty.Caption(Localization.Text("No data"),12,muted:true);empty.End();}
        var removal=details.Section();removal.ActionRow(SafeRemovalTitle,OpenSafeRemoval);removal.End();
        details.End();
    }
}
