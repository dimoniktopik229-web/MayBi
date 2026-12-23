using System;
using System.Linq;
using System.Windows;

namespace MayBi;

[Flags]
internal enum MayFinderEdgeDemand { None=0,Cpu=1,Ram=2,Gpu=4,Network=8,Disk=16,DiskActivity=32,Battery=64,Clock=128 }

// Values are immutable copies of MayFinder's existing shared samples. Unknown
// and invalid samples remain null; an unavailable measurement is never zero.
internal sealed record MayFinderEdgeMetrics(double? CpuPercent,double? RamPercent,double? GpuPercent,
    double? Upload,double? Download,long? DiskFree,long? DiskTotal)
{
    internal double? DiskPercent=>DiskFree is long free&&DiskTotal is long total?100d*(total-free)/total:null;
    internal static double? Percent(double? value)=>value is double number&&double.IsFinite(number)&&number>=0&&number<=100?number:null;
    internal static double? Rate(double? value)=>value is double number&&double.IsFinite(number)&&number>=0?number:null;
    internal static MayFinderEdgeMetrics Create(double? cpu,ulong? available,ulong? total,double? gpu,double? upload,double? download,long? diskFree,long? diskTotal)
    {
        double? ram=total is >0&&available.HasValue&&available<=total?100d*(total.Value-available.Value)/total.Value:null;
        bool disk=diskTotal is >0&&diskFree is >=0&&diskFree<=diskTotal;
        return new(Percent(cpu),Percent(ram),Percent(gpu),Rate(upload),Rate(download),disk?diskFree:null,disk?diskTotal:null);
    }
}

internal static class MayFinderEdgePolicy
{
    internal const double Size=36,NetworkWidth=64,Gap=7,Inset=8,StartExtent=60;
    internal const double JoinedGap=2,JoinedPadding=4,JoinedRadius=15;
    internal static double FillHeight(double? percent,bool highContrast=false)=>highContrast?0:Size*(MayFinderEdgeMetrics.Percent(percent)??0)/100;
    internal static MayFinderEdgeDemand Configured(Settings settings)=>
        (settings.MayFinderEdgeCpuEnabled?MayFinderEdgeDemand.Cpu:0)|
        (settings.MayFinderEdgeRamEnabled?MayFinderEdgeDemand.Ram:0)|
        (settings.MayFinderEdgeGpuEnabled?MayFinderEdgeDemand.Gpu:0)|
        (settings.MayFinderEdgeNetworkEnabled?MayFinderEdgeDemand.Network:0)|
        (MayFinderDrivePins.Selected(settings).Length>0?MayFinderEdgeDemand.Disk:0)|
        (settings.MayFinderEdgeDiskActivityEnabled?MayFinderEdgeDemand.DiskActivity:0)|
        (settings.MayFinderEdgeBatteryEnabled?MayFinderEdgeDemand.Battery:0)|
        (settings.MayFinderEdgeClockEnabled?MayFinderEdgeDemand.Clock:0);
    // Battery and clock are read from Windows on the spot and need none of the shared samplers.
    internal const MayFinderEdgeDemand Unsampled=MayFinderEdgeDemand.Battery|MayFinderEdgeDemand.Clock;
    internal static bool NeedsSnapshot(MayFinderEdgeDemand demand)=>(demand&(MayFinderEdgeDemand.Cpu|MayFinderEdgeDemand.Ram|MayFinderEdgeDemand.Disk|MayFinderEdgeDemand.DiskActivity))!=0;
    internal static bool NeedsHardware(MayFinderEdgeDemand demand)=>(demand&MayFinderEdgeDemand.Gpu)!=0;
    internal static int Capacity(Rect work)=>work.IsEmpty||work.Width<Size+Inset*2?0:Math.Clamp((int)Math.Floor((work.Height-StartExtent-Inset*2+Gap)/(Size+Gap)),0,6);
    internal static Rect Place(Rect work,string corner,int count,bool network=false)
    {
        if(count<=0||count>Capacity(work))return Rect.Empty;
        double width=network?NetworkWidth:Size,height=count*Size+(count-1)*Gap;
        if(work.Width<width+Inset*2)return Rect.Empty;
        bool left=corner.EndsWith("Left",StringComparison.Ordinal),top=corner.StartsWith("Top",StringComparison.Ordinal);
        return new(left?work.Left+Inset:work.Right-Inset-width,top?work.Top+StartExtent+Gap:work.Bottom-StartExtent-Gap-height,width,height);
    }
    // New rail modes keep every metric and drive on the selected single axis.
    // Keep Layout/Place below unchanged for legacy helper callers.
    internal static (Rect Bounds,(string Id,Rect Bounds)[] Pins) RailLayout(Rect work,string corner,string[] ids,Func<string,Size> sizeFor,string direction,bool joined=false)
    {
        if(work.IsEmpty)return(Rect.Empty,[]);
        bool horizontal=direction=="Horizontal",left=corner.EndsWith("Left",StringComparison.Ordinal),top=corner.StartsWith("Top",StringComparison.Ordinal);
        double padding=joined?JoinedPadding:0,gap=joined?JoinedGap:Gap;
        double xInset=horizontal?StartExtent+Gap:Inset,yInset=horizontal?Inset:StartExtent+Gap;
        double availableWidth=work.Width-xInset-Inset-padding*2,availableHeight=work.Height-yInset-Inset-padding*2;
        var selected=new System.Collections.Generic.List<(string Id,Size Size)>();double length=0,cross=0;
        foreach(string id in ids)
        {
            var size=sizeFor(id);
            if(!double.IsFinite(size.Width)||!double.IsFinite(size.Height)||size.Width<=0||size.Height<=0)continue;
            double next=length+(selected.Count>0?gap:0)+(horizontal?size.Width:size.Height);
            if(next>(horizontal?availableWidth:availableHeight))break;
            if((horizontal?size.Height:size.Width)>(horizontal?availableHeight:availableWidth))continue;
            selected.Add((id,size));length=next;cross=Math.Max(cross,horizontal?size.Height:size.Width);
        }
        if(selected.Count==0)return(Rect.Empty,[]);
        double width=(horizontal?length:cross)+padding*2,height=(horizontal?cross:length)+padding*2;
        var bounds=new Rect(left?work.Left+xInset:work.Right-xInset-width,top?work.Top+yInset:work.Bottom-yInset-height,width,height);
        var pins=new System.Collections.Generic.List<(string Id,Rect Bounds)>();double offset=padding;
        foreach(var item in selected)
        {
            double x=horizontal?(left?offset:width-offset-item.Size.Width):(left?padding:width-padding-item.Size.Width);
            double y=horizontal?(top?padding:height-padding-item.Size.Height):offset;
            pins.Add((item.Id,new Rect(new Point(x,y),item.Size)));offset+=(horizontal?item.Size.Width:item.Size.Height)+gap;
        }
        return(bounds,pins.ToArray());
    }
    // Legacy layout puts disk capacities in one row and clips complete pins.
    internal static (Rect Bounds,(string Id,Rect Bounds)[] Pins) Layout(Rect work,string corner,string[] ids,Func<string,Size>? sizeFor=null)
    {
        if(sizeFor!=null)return SizedLayout(work,corner,ids,sizeFor);
        bool left=corner.EndsWith("Left",StringComparison.Ordinal);
        int capacity=Capacity(work),columns=Math.Max(0,(int)Math.Floor((work.Width-Inset*2+Gap)/(Size+Gap)));
        var rows=ids.Where(id=>!MayFinderMonitoringPlacement.IsCapacity(id)).Select(id=>new[]{id}).ToList();
        var disks=ids.Where(MayFinderMonitoringPlacement.IsCapacity).Take(columns).ToArray();if(disks.Length>0)rows.Add(disks);
        rows=rows.Take(capacity).ToList();if(rows.Count==0)return(Rect.Empty,[]);
        double width=rows.Max(row=>row.Length*(Size+Gap)-Gap);if(rows.Any(row=>row.Contains("network")))width=Math.Max(width,NetworkWidth);
        if(work.Width<width+Inset*2)return(Rect.Empty,[]);
        double height=rows.Count*(Size+Gap)-Gap;
        var bounds=new Rect(left?work.Left+Inset:work.Right-Inset-width,corner.StartsWith("Top",StringComparison.Ordinal)?work.Top+StartExtent+Gap:work.Bottom-StartExtent-Gap-height,width,height);
        var pins=new System.Collections.Generic.List<(string Id,Rect Bounds)>();
        for(int y=0;y<rows.Count;y++)for(int x=0;x<rows[y].Length;x++)
        {
            string id=rows[y][x];double pinWidth=id=="network"?NetworkWidth:Size;
            pins.Add((id,new Rect(left?x*(Size+Gap):width-pinWidth-x*(Size+Gap),y*(Size+Gap),pinWidth,Size)));
        }
        return(bounds,pins.ToArray());
    }
    private static (Rect Bounds,(string Id,Rect Bounds)[] Pins) SizedLayout(Rect work,string corner,string[] ids,Func<string,Size> sizeFor)
    {
        if(work.IsEmpty)return(Rect.Empty,[]);
        double availableWidth=work.Width-Inset*2,availableHeight=work.Height-StartExtent-Inset*2;
        var rows=new System.Collections.Generic.List<string[]>();double height=0;
        bool AddRow(string[] row)
        {
            double rowHeight=row.Max(id=>sizeFor(id).Height),next=height+(rows.Count>0?Gap:0)+rowHeight;
            if(rows.Count>=6||next>availableHeight)return false;rows.Add(row);height=next;return true;
        }
        foreach(string id in ids.Where(id=>!MayFinderMonitoringPlacement.IsCapacity(id)))
        {
            if(sizeFor(id).Width>availableWidth)continue;
            if(!AddRow([id]))break;
        }
        var disks=new System.Collections.Generic.List<string>();double diskWidth=0;
        foreach(string id in ids.Where(MayFinderMonitoringPlacement.IsCapacity))
        {
            double next=diskWidth+(disks.Count>0?Gap:0)+sizeFor(id).Width;
            if(next>availableWidth)break;disks.Add(id);diskWidth=next;
        }
        if(disks.Count>0)AddRow(disks.ToArray());if(rows.Count==0)return(Rect.Empty,[]);
        double width=rows.Max(row=>row.Sum(id=>sizeFor(id).Width)+(row.Length-1)*Gap);
        bool left=corner.EndsWith("Left",StringComparison.Ordinal),top=corner.StartsWith("Top",StringComparison.Ordinal);
        var bounds=new Rect(left?work.Left+Inset:work.Right-Inset-width,top?work.Top+StartExtent+Gap:work.Bottom-StartExtent-Gap-height,width,height);
        var pins=new System.Collections.Generic.List<(string Id,Rect Bounds)>();double y=0;
        foreach(var row in rows)
        {
            double x=0;
            foreach(string id in row){var size=sizeFor(id);pins.Add((id,new Rect(new Point(left?x:width-x-size.Width,y),size)));x+=size.Width+Gap;}
            y+=row.Max(id=>sizeFor(id).Height)+Gap;
        }
        return(bounds,pins.ToArray());
    }
}
