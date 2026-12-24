using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace MayBi;

// Only panel preferences belong here. Catalog discovery, library pages, global
// appearance and native window actions remain shared by the application.
public partial interface IMayDockSurfaceSettings
{
    bool MayDockEnabled {get;set;}
    bool MayDockShowRunning {get;set;}
    bool MayDockSeparateRunning {get;set;}
    bool MayDockMagnify {get;set;}
    string MayDockLabelMode {get;set;}
    string MayDockMaterial {get;set;}
    bool MayDockClickMinimize {get;set;}
    bool MayDockRespectTaskbar {get;set;}
    string MayDockEdge {get;set;}
    string MayDockMonitor {get;set;}
    string MayDockVisibility {get;set;}
    int MayDockIconSize {get;set;}
    int MayDockMagnification {get;set;}
    int MayDockSpacing {get;set;}
    int MayDockOpacity {get;set;}
    int MayDockCornerRadius {get;set;}
    int MayDockIdleOpacity {get;set;}
    bool MayDockIdleMonochrome {get;set;}
    bool MayDockIdleRail {get;set;}
    int MayDockHoverAnimationMs {get;set;}
    int MayDockHideAnimationMs {get;set;}
    string MayDockIconStyle {get;set;}
    string MayDockIconColor {get;set;}
    bool MayDockHoverPreviews {get;set;}
    int MayDockPreviewDelayMs {get;set;}
    bool MayDockFolderStacks {get;set;}
    Dictionary<string,string> MayDockCustomIcons {get;set;}
    List<Shortcut> MayDockPins {get;set;}
    bool MayStageEnabled {get;set;}
    bool MayStageIncludeMinimized {get;set;}
    bool MayStageIncludeOpen {get;set;}
    bool MayStageHideActive {get;set;}
    string MayStageMonitor {get;set;}
    string MayStageEdge {get;set;}
    string MayStageVisibility {get;set;}
    int MayStagePreviewSize {get;set;}
    int MayStageMaxCards {get;set;}
    bool MayStageShowWindowTitle {get;set;}
    bool MayStageLivePreviews {get;set;}
    Dictionary<string,string> MayDockCustomNames {get;set;}
    List<string> MayDockItemOrder {get;set;}
    List<string> MayDockHiddenUtilities {get;set;}
    bool MayDockFileDropEnabled {get;set;}
    Dictionary<string,MayDockItemAppearance> MayDockItemAppearances {get;set;}
    Dictionary<string,MayDockDividerKind> MayDockDividers {get;set;}
    Dictionary<string,MayStageAppPreference> MayStageAppPreferences {get;set;}
}

public sealed partial class Settings:IMayDockSurfaceSettings
{
    public bool MayDockIndependentDisplays {get;set;}
    public List<MayDockDisplayProfile> MayDockDisplayProfiles {get;set;}=[];
    private void NormalizeMayDockDisplayProfiles()
    {
        MayDockDisplayProfiles=(MayDockDisplayProfiles??[]).Where(p=>p!=null&&MayDockDisplayProfilePolicy.ValidMonitorId(p.MonitorId))
            .DistinctBy(p=>p.MonitorId,StringComparer.OrdinalIgnoreCase).Take(64).ToList();
        foreach(var profile in MayDockDisplayProfiles)profile.Normalize();
    }
}

public sealed partial class MayDockDisplayProfile:IMayDockSurfaceSettings
{
    public string MonitorId {get;set;}="";
    public string DisplayName {get;set;}="";
    public bool MayDockEnabled {get;set;}=true;
    public bool MayDockShowRunning {get;set;}=true;
    public bool MayDockSeparateRunning {get;set;}=true;
    public bool MayDockMagnify {get;set;}=true;
    private string? mayDockLabelMode;
    public string MayDockLabelMode {get=>mayDockLabelMode??"Never";set=>mayDockLabelMode=value;}
    // Read old preferences once. An explicit mode wins regardless of JSON property order.
    [System.Text.Json.Serialization.JsonInclude]
    internal bool MayDockShowNames {set=>mayDockLabelMode??=value?"Always":"Never";}
    public string MayDockMaterial {get;set;}="Glass";
    public bool MayDockClickMinimize {get;set;}=true;
    public bool MayDockRespectTaskbar {get;set;}=true;
    public string MayDockEdge {get;set;}="Bottom";
    public string MayDockMonitor {get;set;}="";
    public string MayDockVisibility {get;set;}="Smart";
    public int MayDockIconSize {get;set;}=46;
    public int MayDockMagnification {get;set;}=65;
    public int MayDockSpacing {get;set;}=5;
    public int MayDockOpacity {get;set;}=86;
    public int MayDockCornerRadius {get;set;}=24;
    public int MayDockIdleOpacity {get;set;}=45;
    public bool MayDockIdleMonochrome {get;set;}=true;
    public bool MayDockIdleRail {get;set;}
    public int MayDockHoverAnimationMs {get;set;}=180;
    public int MayDockHideAnimationMs {get;set;}=240;
    public string MayDockIconStyle {get;set;}="Rounded";
    public string MayDockIconColor {get;set;}="Colored";
    public bool MayDockHoverPreviews {get;set;}=true;
    public int MayDockPreviewDelayMs {get;set;}=350;
    public bool MayDockFolderStacks {get;set;}=true;
    public Dictionary<string,string> MayDockCustomIcons {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<Shortcut> MayDockPins {get;set;}=DockPinPolicy.Defaults();
    public bool MayStageEnabled {get;set;}=true;
    public bool MayStageIncludeMinimized {get;set;}=true;
    public bool MayStageIncludeOpen {get;set;}=true;
    public bool MayStageHideActive {get;set;}=true;
    public string MayStageMonitor {get;set;}="";
    public string MayStageEdge {get;set;}="Right";
    public string MayStageVisibility {get;set;}="Smart";
    public int MayStagePreviewSize {get;set;}=200;
    public int MayStageMaxCards {get;set;}=5;
    public bool MayStageShowWindowTitle {get;set;}
    public bool MayStageLivePreviews {get;set;}=true;
    public Dictionary<string,string> MayDockCustomNames {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public List<string> MayDockItemOrder {get;set;}=[];
    public List<string> MayDockHiddenUtilities {get;set;}=[];
    public bool MayDockFileDropEnabled {get;set;}=true;
    public Dictionary<string,MayDockItemAppearance> MayDockItemAppearances {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,MayDockDividerKind> MayDockDividers {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string,MayStageAppPreference> MayStageAppPreferences {get;set;}=new(StringComparer.OrdinalIgnoreCase);

    // Null follows the shared choice, so a display behaves as before until it gets its own one.
    public string? MayStageOrder {get;set;}
    public bool? MayStageCompactStack {get;set;}
    public string? MayStageMiddleClick {get;set;}

    internal void Normalize()
    {
        if(MayStageOrder!=null)MayStageOrder=MayStagePolicy.Choice(MayStageOrder,MayStagePolicy.Orders);
        if(MayStageMiddleClick!=null)MayStageMiddleClick=MayStagePolicy.Choice(MayStageMiddleClick,MayStagePolicy.MiddleClickActions);
        DisplayName=string.IsNullOrWhiteSpace(DisplayName)?MonitorId:new string(DisplayName.Where(c=>!char.IsControl(c)).Take(120).ToArray());
        MayDockDisplayProfilePolicy.Normalize(this);
    }
}

internal static class MayDockDisplayProfilePolicy
{
    private static readonly PropertyInfo[] properties=typeof(IMayDockSurfaceSettings).GetProperties();
    internal static bool ValidMonitorId(string? id)=>!string.IsNullOrWhiteSpace(id)&&id.Length<=1024&&!id.Any(char.IsControl);
    internal static MayDockDisplayProfile Capture(IMayDockSurfaceSettings source,string monitorId,string caption)
    {
        if(!ValidMonitorId(monitorId))throw new ArgumentException("A monitor identity is required.",nameof(monitorId));
        var profile=new MayDockDisplayProfile{MonitorId=monitorId,DisplayName=caption};Copy(source,profile);profile.Normalize();return profile;
    }
    // Copy mutable values deeply: later dragging or renaming on one screen
    // must never mutate the legacy preferences or another screen's profile.
    internal static void Copy(IMayDockSurfaceSettings source,IMayDockSurfaceSettings destination)
    {
        foreach(var property in properties)
        {
            object? value=property.GetValue(source);
            value=value switch
            {
                List<Shortcut> pins=>pins.Where(p=>p!=null).Select(p=>new Shortcut{Name=p.Name,Target=p.Target,AppId=p.AppId}).ToList(),
                List<string> order=>order.ToList(),
                Dictionary<string,string> map=>new Dictionary<string,string>(map,StringComparer.OrdinalIgnoreCase),
                Dictionary<string,MayDockItemAppearance> appearance=>new Dictionary<string,MayDockItemAppearance>(appearance,StringComparer.OrdinalIgnoreCase),
                Dictionary<string,MayDockDividerKind> dividers=>new Dictionary<string,MayDockDividerKind>(dividers,StringComparer.OrdinalIgnoreCase),
                Dictionary<string,MayStageAppPreference> stage=>new Dictionary<string,MayStageAppPreference>(stage,StringComparer.OrdinalIgnoreCase),
                _=>value
            };
            property.SetValue(destination,value);
        }
    }
    internal static MayDockDisplayProfile GetOrCreate(Settings settings,string monitorId,string caption)
    {
        var existing=settings.MayDockDisplayProfiles.FirstOrDefault(p=>p.MonitorId.Equals(monitorId,StringComparison.OrdinalIgnoreCase));
        if(existing!=null)return existing;
        var profile=Capture(settings,monitorId,caption);
        profile.MayDockMonitor=profile.MayStageMonitor=monitorId;
        settings.MayDockDisplayProfiles.Add(profile);return profile;
    }
    internal static void NormalizeAppearance(IMayDockSurfaceSettings s)
    {
        s.MayDockIconStyle=s.MayDockIconStyle is "Circle" or "Square" or "Original"?s.MayDockIconStyle:"Rounded";
        s.MayDockIconColor=s.MayDockIconColor is "Accent" or "Muted"?s.MayDockIconColor:"Colored";
        s.MayDockLabelMode=s.MayDockLabelMode is "Always" or "Hover"?s.MayDockLabelMode:"Never";
        s.MayDockMaterial=s.MayDockMaterial is "Acrylic" or "Solid"?s.MayDockMaterial:"Glass";
    }
    internal static void Normalize(IMayDockSurfaceSettings s)
    {
        s.MayDockIdleOpacity=Math.Clamp(s.MayDockIdleOpacity,20,100);s.MayDockHoverAnimationMs=Math.Clamp(s.MayDockHoverAnimationMs,60,500);s.MayDockHideAnimationMs=Math.Clamp(s.MayDockHideAnimationMs,80,650);
        NormalizeAppearance(s);
        s.MayDockEdge=DockPlacement.Edges.Contains(s.MayDockEdge)?s.MayDockEdge:"Bottom";
        s.MayDockMonitor??="";s.MayStageMonitor??="";
        s.MayDockVisibility=DockPlacement.Modes.Contains(s.MayDockVisibility)?s.MayDockVisibility:"Smart";
        s.MayStageVisibility=DockPlacement.Modes.Contains(s.MayStageVisibility)?s.MayStageVisibility:"Smart";
        s.MayStageEdge=s.MayStageEdge is "Left" or "Right"?s.MayStageEdge:"Right";
        s.MayDockIconSize=Math.Clamp(s.MayDockIconSize,28,76);s.MayDockMagnification=Math.Clamp(s.MayDockMagnification,0,100);s.MayDockSpacing=Math.Clamp(s.MayDockSpacing,2,14);
        s.MayStagePreviewSize=Math.Clamp(s.MayStagePreviewSize,140,280);s.MayStageMaxCards=Math.Clamp(s.MayStageMaxCards,2,8);
        s.MayDockPins=(s.MayDockPins??[]).Where(DockPinPolicy.Valid).DistinctBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).Take(60).ToList();
        s.MayDockOpacity=Math.Clamp(s.MayDockOpacity,65,100);s.MayDockCornerRadius=Math.Clamp(s.MayDockCornerRadius,12,36);s.MayDockPreviewDelayMs=Math.Clamp(s.MayDockPreviewDelayMs,150,1200);
        s.MayDockCustomNames=(s.MayDockCustomNames??new()).Where(x=>DockPersonalization.ValidId(x.Key)&&DockPersonalization.ValidName(x.Value)).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(4096).ToDictionary(x=>x.Key,x=>x.Value.Trim(),StringComparer.OrdinalIgnoreCase);
        s.MayDockCustomIcons=(s.MayDockCustomIcons??new()).Where(x=>DockPersonalization.ValidId(x.Key)&&DockPinPolicy.ValidIconPath(x.Value)).GroupBy(x=>x.Key,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(4096).ToDictionary(x=>x.Key,x=>x.Value,StringComparer.OrdinalIgnoreCase);
        s.MayDockItemOrder=(s.MayDockItemOrder??[]).Where(DockPersonalization.ValidId).Distinct(StringComparer.OrdinalIgnoreCase).Take(4096).ToList();
        s.MayDockHiddenUtilities=(s.MayDockHiddenUtilities??[]).Where(DockPersonalization.Utility).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        DockAppearancePolicy.Normalize(s);DockPanelOptions.Normalize(s);
    }
}
