using System;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayFinderMonitoringPlacementTests
{
    internal static void Run(Action<string,bool> test)
    {
        MayFinderWidgetSettingsTests.Run(test);
        MayFinderPinHideTests.Run(test);
        RecordingBarTests.Run(test);
        WidgetLookTests.Run(test);
        var settings=new Settings();
        test("Monitoring placement starts with no moved pins and a separate disabled activity pin",!settings.MayFinderMonitoringMoveEnabled&&settings.MayFinderMonitoringPositions.Count==0&&!settings.MayFinderEdgeDiskActivityEnabled);
        foreach(double scale in new[]{1d,1.25,1.5,2d})
        {
            var work=new Rect(-2560,-1440,2560,1400);var size=new Size(64,36);
            var snapped=MayFinderMonitoringPlacement.ClampAndSnap(work,scale,size,new Point(-2201.25,-991.75),true,16);
            var free=MayFinderMonitoringPlacement.ClampAndSnap(work,scale,size,new Point(-2201.25,-991.75),false,16);
            test("Monitoring placement snaps relative to selected monitor work area at negative origins and mixed DPI",work.Contains(snapped)&&Math.Abs((snapped.X-work.X)/(16*scale)-Math.Round((snapped.X-work.X)/(16*scale)))<.0001&&Math.Abs((snapped.Y-work.Y)/(16*scale)-Math.Round((snapped.Y-work.Y)/(16*scale)))<.0001&&free.X==-2201.25&&free.Y==-991.75);
            var saved=MayFinderMonitoringPlacement.Save("monitor-left",work,snapped);var restored=MayFinderMonitoringPlacement.Restore(work,scale,size,saved);
            test("Monitoring placement persists each pin relative to its monitor without DPI drift",Math.Abs(snapped.X-restored.X)<.0001&&Math.Abs(snapped.Y-restored.Y)<.0001&&saved.Monitor=="monitor-left");
            var clamped=MayFinderMonitoringPlacement.ClampAndSnap(work,scale,size,new Point(100000,-100000),false,16);
            test("Monitoring placement clamps the whole widget including the wider network pin inside the work area",work.Contains(clamped)&&clamped.Top==work.Top&&clamped.Right==work.Right);
        }
        var area=new Rect(0,0,800,600);var candidate=new Rect(160,160,36,36);
        var resolved=MayFinderMonitoringPlacement.AvoidOverlap(candidate,area,1,true,16,[candidate]);
        test("Monitoring placement drop resolves overlap while retaining grid and work bounds",area.Contains(resolved)&&!resolved.IntersectsWith(candidate)&&resolved.X%16==0&&resolved.Y%16==0);
        settings.MayFinderMonitoringPositions["disk:D:"]=new(){Monitor="monitor-right",X=.7,Y=.4};settings.MayFinderMonitoringPositions["cpu"]=new(){Monitor="monitor-left",X=.1,Y=.9};
        settings.MayFinderMonitoringAutoHideOverrides["gpu"]=false;
        var restoredSettings=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        test("Monitoring placement stable drive IDs and per-widget visibility survive settings round trip",restoredSettings.MayFinderMonitoringPositions["disk:D:"].Monitor=="monitor-right"&&restoredSettings.MayFinderMonitoringPositions["cpu"].Y==.9&&!MayFinderMonitoringPlacement.AutoHide(restoredSettings,"gpu")&&MayFinderMonitoringPlacement.AutoHide(restoredSettings,"cpu"));
        restoredSettings.MayFinderMonitoringPositions.Clear();
        test("Monitoring placement explicit reset removes positions without enabling or disabling pins",restoredSettings.MayFinderMonitoringPositions.Count==0&&!restoredSettings.MayFinderEdgeDiskEnabled&&!restoredSettings.MayFinderEdgeCpuEnabled);
        test("Monitoring disk activity requests a distinct demand while capacity remains independent",MayFinderEdgePolicy.Configured(new Settings{MayFinderEdgeDiskActivityEnabled=true})==MayFinderEdgeDemand.DiskActivity&&MayFinderEdgePolicy.NeedsSnapshot(MayFinderEdgeDemand.DiskActivity)&&!MayFinderEdgePolicy.NeedsHardware(MayFinderEdgeDemand.DiskActivity));
        var rows=MayFinderEdgePolicy.Layout(new Rect(0,0,800,600),"TopLeft",["disk-activity","disk","disk:D:"]);
        test("Monitoring disk activity stays a separate pin from the horizontal capacity row",rows.Pins.Single(pin=>pin.Id=="disk-activity").Bounds.Y<rows.Pins.Single(pin=>pin.Id=="disk").Bounds.Y&&rows.Pins.Single(pin=>pin.Id=="disk").Bounds.Y==rows.Pins.Single(pin=>pin.Id=="disk:D:").Bounds.Y);
    }
}
