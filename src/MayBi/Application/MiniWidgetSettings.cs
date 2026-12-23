using System;
using System.Linq;

namespace MayBi;

// How the small monitoring tiles, the desktop widgets and the notes look. The defaults here are the looks
// MayBi had before; new installs start with the new ones (default-preferences.json).
public sealed partial class Settings
{
    public bool MayFinderEdgeBatteryEnabled {get;set;}
    public bool MayFinderEdgeClockEnabled {get;set;}
    // Classic: the tile follows the panel theme. Tile: a dark square filled with the color of its own kind.
    // A style chosen for one tile (MonitoringWidgetAppearance.Style) wins over this.
    public string MiniWidgetLook {get;set;}="Classic";
    // The number stands under the tile instead of inside it.
    public bool MiniWidgetValuesBelow {get;set;}
    // The common size: one of MiniWidgets.Sizes. A size chosen for one tile wins over this.
    public string MiniWidgetSize {get;set;}="Medium";
    // One of WidgetLook.Notes.
    public string NoteLook {get;set;}="Classic";

    private void NormalizeWidgetLooks()
    {
        if(!MiniWidgets.Looks.Contains(MiniWidgetLook))MiniWidgetLook="Classic";
        if(!MiniWidgets.Sizes.Contains(MiniWidgetSize))MiniWidgetSize="Medium";
        if(!WidgetLook.Notes.Contains(NoteLook))NoteLook="Classic";
    }
}

internal static class MiniWidgets
{
    internal static readonly string[] Looks=["Classic","Tile"];
    internal static readonly string[] Sizes=["Small","Medium","Large"];
    // Height of the number under a tile, in the tile's own units.
    internal const double CaptionHeight=16;
    internal static double Scale(string? size)=>size switch{"Small"=>.8,"Large"=>1.4,_=>1};

    // Puts every tile at the common size, including the ones resized on their own before.
    internal static void SetSize(Settings settings,string size)
    {
        settings.MiniWidgetSize=Sizes.Contains(size)?size:"Medium";
        settings.MayFinderMonitoringScaleOverrides.Clear();
    }

    internal static string Style(Settings settings,string id)=>MonitoringWidgetAppearance.Get(settings,id).Style is {Length:>0} own?own:
        settings.MiniWidgetLook=="Tile"?"Tile":"Standard";
    internal static bool IsTile(Settings settings,string id)=>Style(settings,id)=="Tile";
    // The classic network tile is two lines of numbers already.
    internal static bool HasCaption(Settings settings,string id)=>settings.MiniWidgetValuesBelow&&(id!="network"||IsTile(settings,id));

    internal static string Color(string id)=>id switch
    {
        "cpu"=>"#5AA9FF","ram"=>"#B98CFF","gpu"=>"#5BE07F","network"=>"#FFC665","disk-activity"=>"#FF7FA6",
        "battery"=>"#FFA62B","clock"=>"#8FC2FF",_=>"#2FD0C8"
    };

    // Network speed has no natural full mark, so the level is logarithmic: empty at 10 KB/s, full at 100 MB/s.
    internal static double? NetworkLevel(double? upload,double? download)
    {
        if(MayFinderEdgeMetrics.Rate(upload)==null&&MayFinderEdgeMetrics.Rate(download)==null)return null;
        double total=NetworkTotal(upload,download);
        return total<=10240?0:Math.Clamp(Math.Log10(total/10240)/4*100,0,100);
    }
    internal static double NetworkTotal(double? upload,double? download)=>(MayFinderEdgeMetrics.Rate(upload)??0)+(MayFinderEdgeMetrics.Rate(download)??0);

    internal static string Caption(string id,double? percent,double? upload,double? download,DateTime now,bool clock24)
    {
        if(id=="clock")return now.ToString(clock24?"HH:mm":"h:mm",Localization.DisplayCulture);
        if(id=="network")return MayFinderEdgeMetrics.Rate(upload)==null&&MayFinderEdgeMetrics.Rate(download)==null?"—":MayFinderRateText.Capacity(NetworkTotal(upload,download));
        return percent is double value&&double.IsFinite(value)?FormattableString.Invariant($"{value:0}\u00A0%"):"—";
    }
}
