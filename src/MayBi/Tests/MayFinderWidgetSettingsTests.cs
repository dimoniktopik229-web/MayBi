using System;
using System.Linq;
using System.Text.Json;
using System.Windows;

namespace MayBi;

internal static class MayFinderWidgetSettingsTests
{
    internal static void Run(Action<string,bool> test)
    {
        var settings=new Settings{MayFinderMonitoringMoveEnabled=true,MayFinderMonitoringSnapToGrid=true};
        settings.MayFinderMonitoringScaleOverrides["cpu"]=1.5;
        settings.MayFinderMonitoringScaleOverrides["network"]=1.8;
        settings.MayFinderMonitoringMoveOverrides["cpu"]=false;
        settings.MayFinderMonitoringSnapOverrides["network"]=false;
        settings.MayFinderMonitoringAutoHideOverrides["cpu"]=false;
        settings.MayFinderMonitoringPositions["cpu"]=new(){Monitor="left",X=.2,Y=.4};
        settings.MayFinderMonitoringPositions["network"]=new(){Monitor="right",X=.8,Y=.3};
        var copy=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(settings))!;
        test("Monitoring widget overrides persist independently and inherit untouched global behavior",MayFinderMonitoringPlacement.Size(copy,"cpu")==new Size(54,54)&&MayFinderMonitoringPlacement.Size(copy,"network")==new Size(115.2,64.8)&&!MayFinderMonitoringPlacement.MoveEnabled(copy,"cpu")&&MayFinderMonitoringPlacement.MoveEnabled(copy,"network")&&!MayFinderMonitoringPlacement.SnapToGrid(copy,"network")&&MayFinderMonitoringPlacement.SnapToGrid(copy,"cpu")&&!MayFinderMonitoringPlacement.AutoHide(copy,"cpu"));
        MayFinderMonitoringPlacement.ResetSize(copy,"cpu");MayFinderMonitoringPlacement.ResetPosition(copy,"cpu");
        test("Monitoring single-widget size and position reset preserves other pins and all behavior overrides",MayFinderMonitoringPlacement.Size(copy,"cpu")==new Size(36,36)&&!copy.MayFinderMonitoringPositions.ContainsKey("cpu")&&copy.MayFinderMonitoringPositions["network"].Monitor=="right"&&MayFinderMonitoringPlacement.Scale(copy,"network")==1.8&&!MayFinderMonitoringPlacement.MoveEnabled(copy,"cpu")&&!MayFinderMonitoringPlacement.AutoHide(copy,"cpu"));
        test("Monitoring scales stay finite within the supported range",MayFinderMonitoringPlacement.NormalizeScale(double.NaN)==1&&MayFinderMonitoringPlacement.NormalizeScale(double.PositiveInfinity)==1&&MayFinderMonitoringPlacement.NormalizeScale(-5)==.75&&MayFinderMonitoringPlacement.NormalizeScale(9)==1.8);
        test("Monitoring widget identifiers preserve canonical drive keys",new[]{"cpu","ram","gpu","network","disk-activity","disk","disk:D:"}.All(MayFinderMonitoringPlacement.ValidPinId)&&new[]{"","CPU","disk:C:","disk:d:","disk:no","unknown"}.All(id=>!MayFinderMonitoringPlacement.ValidPinId(id)));
        foreach(string corner in new[]{"TopLeft","TopRight","BottomLeft","BottomRight"})
        {
            var work=new Rect(-800,-600,800,600);
            var layout=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"],id=>id=="network"?new(115.2,64.8):id=="disk:D:"?new(54,54):new(36,36));
            var local=new Rect(new Point(),layout.Bounds.Size);
            test("Monitoring mixed widget sizes fit every corner without overlap",work.Contains(layout.Bounds)&&layout.Pins.Length==4&&layout.Pins.All(pin=>local.Contains(pin.Bounds))&&layout.Pins.All(pin=>layout.Pins.All(other=>pin.Id==other.Id||!pin.Bounds.IntersectsWith(other.Bounds))));
            var original=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"]);
            var defaults=MayFinderEdgePolicy.Layout(work,corner,["cpu","network","disk","disk:D:"],id=>new(id=="network"?64:36,36));
            test("Monitoring default scale retains the original rail geometry",original.Bounds==defaults.Bounds&&original.Pins.SequenceEqual(defaults.Pins));
        }
    }
}
