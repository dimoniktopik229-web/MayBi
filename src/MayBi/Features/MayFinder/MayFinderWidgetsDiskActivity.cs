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
        panel.Children.Clear();
        var heading=new StackPanel();heading.Children.Add(Text(Localization.Text("Disk activity"),13,true));
        heading.Children.Add(Text(Localization.Text("Active time, read and write speed"),11));
        if(diskActivityWarmup.Warming)heading.Children.Add(Text(Localization.Text("Measuring disk activity…"),11));
        if(diagnostics)heading.Children.Add(Text("Пример показателей",10));
        heading.Children.Add(RemovalButton(SafeRemovalTitle,OpenSafeRemoval));panel.Children.Add(DetailCard(heading));
        foreach(var sample in ActivitySamples)
        {
            var body=new StackPanel();body.Children.Add(Text(MayFinderDrivePins.Caption(sample.Drive),13,true));
            body.Children.Add(Row(Localization.Text("Active time"),sample.ActivePercent.HasValue?DiskActivityText.Percent(sample.ActivePercent):Localization.Text("No data")));
            body.Children.Add(Row(Localization.Text("Read"),sample.ReadBytesPerSecond.HasValue?Rate(sample.ReadBytesPerSecond):Localization.Text("No data")));
            body.Children.Add(Row(Localization.Text("Write"),sample.WriteBytesPerSecond.HasValue?Rate(sample.WriteBytesPerSecond):Localization.Text("No data")));
            panel.Children.Add(Card(body));
        }
        if(ActivitySamples.Length==0)panel.Children.Add(Text(Localization.Text("No data"),12));
    }
}
