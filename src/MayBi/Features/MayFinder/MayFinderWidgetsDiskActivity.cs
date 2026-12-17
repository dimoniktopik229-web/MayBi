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
    private void RenderDiskActivity(StackPanel panel)
    {
        var details=BeginDetails(panel);var heading=details.Section();
        heading.Caption(Localization.Text("Active time, read and write speed"),12,true);
        if(diskActivityWarmup.Warming)heading.Caption(Localization.Text("Measuring disk activity…"),11);
        if(diagnostics)heading.Caption(Localization.Text("Synthetic measurements"),10);
        heading.ActionRow(SafeRemovalTitle,OpenSafeRemoval);heading.End();
        var drives=ActivitySamples;
        double peak=drives.Select(d=>Math.Max(d.ReadBytesPerSecond??0,d.WriteBytesPerSecond??0)).DefaultIfEmpty().Max();
        string missing=Localization.Text("No data");
        foreach(var sample in drives)
        {
            var body=details.Section();
            body.Gauge("disk",sample.ActivePercent,MayFinderDrivePins.Caption(sample.Drive),Localization.Text("Active time"),
                sample.ActivePercent.HasValue?DiskActivityText.Percent(sample.ActivePercent):missing);
            RateLine("Read",sample.ReadBytesPerSecond,"down");
            RateLine("Write",sample.WriteBytesPerSecond,"up");
            body.End();

            void RateLine(string label,double? rate,string tone)
            {
                body.Pair(Localization.Text(label),rate.HasValue?Rate(rate):missing);
                if(rate.HasValue)body.Scale(peak>0?100*rate.Value/peak:0,tone);
            }
        }
        if(drives.Length==0){var empty=details.Section();empty.Caption(missing,12);empty.End();}
        details.End();
    }
}
