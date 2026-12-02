using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace MayBi;

internal sealed partial class MayFinderWidgets
{
    private MayFinderEdgeDemand edgeDemand;
    internal MayFinderEdgeDemand EdgeDemand=>edgeDemand;
    internal void RegisterEdgeDemand(MayFinderEdgeDemand demand)
    {
        if(disposed||edgeDemand==demand)return;
        edgeDemand=demand;
        // Reuse the same busy gate and the same shared monitoring worker. No pin owns a
        // timer, hardware reader, process enumerator or network counter session.
        Refresh();
    }
    internal MayFinderEdgeMetrics EdgeMetrics
    {
        get
        {
            if(diagnostics)return MayFinderEdgeMetrics.Create(23,22UL*1024*1024*1024,32UL*1024*1024*1024,28,1024*1024,344*1024,120L*1024*1024*1024,512L*1024*1024*1024);
            var disk=snapshot?.Drives.FirstOrDefault(d=>d.Name.TrimEnd('\\').Equals("C:",StringComparison.OrdinalIgnoreCase));
            double? gpu=hardware?.Gpus.Select(g=>MayFinderEdgeMetrics.Percent(g.Utilization)).Where(g=>g.HasValue).DefaultIfEmpty(null).Max();
            return MayFinderEdgeMetrics.Create(snapshot==null?null:SystemMonitor.Cpu(snapshot,previous),snapshot?.Available,snapshot?.Total,gpu,NetworkRates.Upload,NetworkRates.Download,disk?.Free,disk?.Total);
        }
    }
    private MonitorDrive[]? diskCapacityFixture;
    internal MonitorDrive? DriveMetric(string id)=>diagnostics?
        diskCapacityFixture!=null?diskCapacityFixture.FirstOrDefault(d=>MayFinderDrivePins.Normalize(d.Name)==id):new(id,(id=="C:"?120L:600L)*1024*1024*1024,(id=="C:"?512L:1024L)*1024*1024*1024):
        snapshot?.Drives.FirstOrDefault(d=>MayFinderDrivePins.Normalize(d.Name)==id);
    private void RenderDisk(StackPanel panel,string drive)
    {
        var details=BeginDetails(panel);var disk=DriveMetric(drive);var body=details.Section();
        body.Caption(MayFinderDrivePins.Caption(drive),13,true);
        body.Caption(disk?.Percent is double used?$"{used:0}%":Localization.Text("No data"),26,true);
        body.Caption(Localization.Text("Used space"),11);
        if(disk?.Percent.HasValue==true&&disk is {Free:long free,Total:long total})
        {
            body.Meter(disk?.Percent??0,true);
            body.Caption(Localization.Format("Free {0} of {1}",Bytes(free),Bytes(total)),12);
        }
        if(diagnostics)body.Caption("Пример показателей",10);
        body.End();
        var removal=details.Section();
        removal.ActionRow(SafeRemovalTitle,OpenSafeRemoval);
        removal.End();details.End();
    }
}
