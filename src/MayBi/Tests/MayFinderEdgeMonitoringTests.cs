using System;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayFinderEdgeMonitoringTests
{
    internal static void Run(Action<string,bool> test)
    {
        MayFinderMonitoringPlacementTests.Run(test);
        DiskActivityTests.Run(test);
        var defaults=new Settings();
        test("Edge monitoring is opt-in and does not alter existing Start or traffic widgets",MayFinderEdgePolicy.Configured(defaults)==MayFinderEdgeDemand.None&&defaults.MayFinderTrafficEnabled&&defaults.MayFinderCpuEnabled&&defaults.MayFinderRamEnabled&&defaults.MayFinderGpuEnabled&&defaults.MayFinderNetworkEnabled);
        var original=new Settings{MayFinderEdgeCpuEnabled=true,MayFinderEdgeRamEnabled=false,MayFinderEdgeGpuEnabled=true,MayFinderEdgeNetworkEnabled=false,MayFinderEdgeDiskEnabled=true};
        var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(original))!;
        test("Edge pins persist separately without enabling unselected pins",MayFinderEdgePolicy.Configured(copy)==(MayFinderEdgeDemand.Cpu|MayFinderEdgeDemand.Gpu|MayFinderEdgeDemand.Disk));
        test("Edge shared sampling demand requests only the required snapshot and GPU readers",!MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.None)&&!MayFinderEdgePolicy.NeedsHardware(MayFinderEdgeDemand.None)&&!MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.Network)&&!MayFinderEdgePolicy.NeedsHardware(MayFinderEdgeDemand.Network)&&MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.Cpu)&&!MayFinderEdgePolicy.NeedsHardware(MayFinderEdgeDemand.Cpu)&&MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.Ram)&&MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.Disk)&&MayFinderEdgePolicy.NeedsHardware(MayFinderEdgeDemand.Gpu));
        var valid=MayFinderEdgeMetrics.Create(38,6,16,26,1024,0,120,512);
        test("Edge metrics calculate RAM and C capacity from measured totals",valid.CpuPercent==38&&valid.RamPercent==62.5&&valid.GpuPercent==26&&valid.Upload==1024&&valid.Download==0&&Math.Abs(valid.DiskPercent!.Value-76.5625)<.001&&valid.DiskFree==120&&valid.DiskTotal==512);
        foreach(var invalid in new[]{MayFinderEdgeMetrics.Create(double.NaN,20,16,double.PositiveInfinity,-1,double.NaN,-1,512),MayFinderEdgeMetrics.Create(-1,0,0,101,double.NegativeInfinity,-1,513,512)})
            test("Edge invalid and impossible measurements remain unavailable",invalid.CpuPercent==null&&invalid.RamPercent==null&&invalid.GpuPercent==null&&invalid.Upload==null&&invalid.Download==null&&invalid.DiskPercent==null&&invalid.DiskFree==null&&invalid.DiskTotal==null);
        foreach(string corner in new[]{"TopLeft","TopRight","BottomLeft","BottomRight"})foreach(double scale in new[]{1d,1.25,1.5,2d})
        {
            var workPixels=new Rect(-2560,-1440,2560,1400);var work=new Rect(workPixels.X/scale,workPixels.Y/scale,workPixels.Width/scale,workPixels.Height/scale);
            var placed=MayFinderEdgePolicy.Place(work,corner,5,true);
            bool left=corner.EndsWith("Left",StringComparison.Ordinal),top=corner.StartsWith("Top",StringComparison.Ordinal);
            test("Edge rail stays inside selected work area at negative origins and mixed DPI",!placed.IsEmpty&&work.Contains(placed)&&placed.Width==64&&Math.Abs((left?placed.Left-work.Left:work.Right-placed.Right)-8)<.001&&Math.Abs((top?placed.Top-work.Top:work.Bottom-placed.Bottom)-67)<.001);
        }
        test("Edge pins never overlap Start or a taskbar on a small work area",MayFinderEdgePolicy.Capacity(new Rect(0,0,100,120))==1&&MayFinderEdgePolicy.Place(new Rect(0,0,100,120),"TopLeft",2).IsEmpty&&MayFinderEdgePolicy.Place(new Rect(0,0,40,900),"TopLeft",1).IsEmpty&&MayFinderEdgePolicy.Place(new Rect(0,0,70,900),"TopLeft",1,true).IsEmpty);
        var legacy=JsonSerializer.Deserialize<Settings>("{\"MayFinderEdgeDiskEnabled\":true}")!;
        test("Disk pins preserve the legacy C switch and new activity stays opt in",MayFinderDrivePins.Selected(legacy).SequenceEqual(new[]{"C:"})&&!legacy.MayFinderDiskActivityEnabled);
        MayFinderDrivePins.Set(legacy,"d:\\",true);MayFinderDrivePins.Set(legacy,"D:",true);MayFinderDrivePins.Set(legacy,"not-a-volume",true);
        var migrated=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(legacy))!;
        test("Disk pins normalize and persist independent fixed drive IDs",MayFinderDrivePins.Selected(migrated).SequenceEqual(new[]{"C:","D:"})&&migrated.MayFinderEdgeDiskEnabled&&migrated.MayFinderEdgeDriveIds.Count==1);
        MayFinderDrivePins.Set(migrated,"C:",false);
        test("Disk pin disabling C preserves D and the shared disk sampling demand",MayFinderDrivePins.Selected(migrated).SequenceEqual(new[]{"D:"})&&MayFinderEdgePolicy.Configured(migrated)==MayFinderEdgeDemand.Disk);
        test("Disk pin actions route D to D details and retain the legacy C route",MayFinderDrivePins.Panel("C:")=="widget-disk"&&MayFinderDrivePins.FromPanel(MayFinderDrivePins.Panel("D:"))=="D:"&&MayFinderDrivePins.FromPanel("widget-disk-activity")==null);
        var activity=DiskActivitySample.Create("D:",68,18*1024*1024,3*1024*1024);
        test("Disk activity uses actual idle and I O counters independently of capacity",activity.ActivePercent==32&&activity.ReadBytesPerSecond==18*1024*1024&&activity.WriteBytesPerSecond==3*1024*1024&&new MonitorDrive("D:",600,1000).Percent==40);
        var unavailable=DiskActivitySample.Create("D:",null,double.NaN,-1);var idle=DiskActivitySample.Create("D:",100,0,0);
        test("Disk activity distinguishes missing counters from an actually idle drive",unavailable.ActivePercent==null&&unavailable.ReadBytesPerSecond==null&&unavailable.WriteBytesPerSecond==null&&idle.ActivePercent==0&&idle.ReadBytesPerSecond==0&&idle.WriteBytesPerSecond==0&&DiskActivitySample.Create("C:",101,null,null).ActivePercent==null);
        foreach(string corner in new[]{"TopLeft","TopRight","BottomLeft","BottomRight"})foreach(double scale in new[]{1d,1.25,1.5,2d})
        {
            var work=new Rect(-2560/scale,-1440/scale,2560/scale,1400/scale);
            var layout=MayFinderEdgePolicy.Layout(work,corner,["cpu","ram","gpu","network","disk","disk:D:","disk:E:"]);
            var c=layout.Pins.Single(pin=>pin.Id=="disk").Bounds;var d=layout.Pins.Single(pin=>pin.Id=="disk:D:").Bounds;
            test("Disk capacity pins share one horizontal row with C at every corner and DPI",work.Contains(layout.Bounds)&&layout.Pins.Length==7&&c.Y==d.Y&&Math.Abs(c.X-d.X)==43&&layout.Pins.Single(pin=>pin.Id=="network").Bounds.Width==64&&layout.Pins.All(pin=>new Rect(0,0,layout.Bounds.Width,layout.Bounds.Height).Contains(pin.Bounds)));
        }
        var crowded=MayFinderEdgePolicy.Layout(new Rect(0,0,100,900),"BottomRight",Enumerable.Range(0,26).Select(i=>"disk:"+(char)('A'+i)+":").ToArray());
        test("Disk pin overflow keeps complete pins within selected monitor bounds",crowded.Pins.Length==2&&new Rect(0,0,100,900).Contains(crowded.Bounds)&&crowded.Pins.All(pin=>pin.Bounds.Width==36)&&crowded.Pins.Select(pin=>pin.Bounds.Y).Distinct().Count()==1);
    }
}
