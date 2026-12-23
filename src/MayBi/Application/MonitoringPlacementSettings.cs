using System;
using System.Collections.Generic;
using System.Linq;
namespace MayBi;
public sealed class MonitoringWidgetAppearance
{
    // Empty: the common look, Settings.MiniWidgetLook.
    public string Style {get;set;}="";
    public string FillColor {get;set;}="";
    public string Meter {get;set;}="Fill";
    public string Tint {get;set;}="Default";
    public bool ShowValue {get;set;}
    public string ShowWhen {get;set;}="Always";
    internal static MonitoringWidgetAppearance Get(Settings settings,string id)=>settings.MayFinderMonitoringAppearance.TryGetValue(id,out var value)?value:new();
    internal static MonitoringWidgetAppearance Edit(Settings settings,string id){if(!settings.MayFinderMonitoringAppearance.TryGetValue(id,out var value))settings.MayFinderMonitoringAppearance[id]=value=new();return value;}
}
public sealed partial class Settings
{
    public string MayFinderMonitoringDirection {get;set;}="Vertical";
    public bool MayFinderMonitoringJoined {get;set;}
    public Dictionary<string,MonitoringWidgetAppearance> MayFinderMonitoringAppearance {get;set;}=new(StringComparer.Ordinal);
    public bool MayFinderMonitoringMoveEnabled {get;set;}
    public bool MayFinderMonitoringSnapToGrid {get;set;}=true;
    public int MayFinderMonitoringGridSize {get;set;}=16;
    public Dictionary<string,MonitoringPinPosition> MayFinderMonitoringPositions {get;set;}=new(StringComparer.Ordinal);
    public bool MayFinderEdgeDiskActivityEnabled {get;set;}
    public bool MayFinderControlsAutoHide {get;set;}=true;
    public bool MayFinderLeftCapsuleAutoHide {get;set;}=true;
    public bool StartMenuAutoHide {get;set;}=true;
    public bool MayFinderMonitoringAutoHide {get;set;}=true;
    public Dictionary<string,bool> MayFinderMonitoringAutoHideOverrides {get;set;}=new(StringComparer.Ordinal);
    public Dictionary<string,double> MayFinderMonitoringScaleOverrides {get;set;}=new(StringComparer.Ordinal);
    public Dictionary<string,bool> MayFinderMonitoringMoveOverrides {get;set;}=new(StringComparer.Ordinal);
    public Dictionary<string,bool> MayFinderMonitoringSnapOverrides {get;set;}=new(StringComparer.Ordinal);
    private void NormalizeMonitoringPlacement()
    {
        NormalizeCapsuleSizing();NormalizeWidgetLooks();
        if(MayFinderMonitoringDirection is not ("Vertical" or "Horizontal"))MayFinderMonitoringDirection="Vertical";
        MayFinderMonitoringGridSize=Math.Clamp(MayFinderMonitoringGridSize,8,64);
        MayFinderMonitoringPositions??=new(StringComparer.Ordinal);
        MayFinderMonitoringAutoHideOverrides??=new(StringComparer.Ordinal);
        MayFinderMonitoringScaleOverrides=(MayFinderMonitoringScaleOverrides??new()).Where(p=>MayFinderMonitoringPlacement.ValidPinId(p.Key)).ToDictionary(p=>p.Key,p=>MayFinderMonitoringPlacement.NormalizeScale(p.Value),StringComparer.Ordinal);
        MayFinderMonitoringMoveOverrides=(MayFinderMonitoringMoveOverrides??new()).Where(p=>MayFinderMonitoringPlacement.ValidPinId(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        MayFinderMonitoringSnapOverrides=(MayFinderMonitoringSnapOverrides??new()).Where(p=>MayFinderMonitoringPlacement.ValidPinId(p.Key)).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        MayFinderMonitoringAppearance=(MayFinderMonitoringAppearance??new()).Where(p=>MayFinderMonitoringPlacement.ValidPinId(p.Key)&&p.Value!=null).ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var value in MayFinderMonitoringAppearance.Values){if(value.Style is not ("" or "Standard" or "GlassFill" or "GlassIcon" or "Tile"))value.Style="Standard";if(!ValidColor(value.FillColor))value.FillColor="";value.Meter=WidgetPresentation.Meter(value.Meter);if(value.Tint!="Default"&&!CustomWidgetCatalog.Tints.Contains(value.Tint))value.Tint="Default";if(value.ShowWhen is not ("Always" or "Desktop" or "Hover"))value.ShowWhen="Always";}
    }
}
