using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;

namespace MayBi;

public sealed partial class Settings
{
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
    public int MayDockDesignVersion {get;set;}
    public int MayDockIdleOpacity {get;set;}=45;
    public bool MayDockIdleMonochrome {get;set;}=true;
    public bool MayDockIdleRail {get;set;}
    public int MayDockHoverAnimationMs {get;set;}=180;
    public int MayDockHideAnimationMs {get;set;}=240;
    public string MayDockIconStyle {get;set;}="Rounded";
    public string MayDockIconColor {get;set;}="Colored";
    public bool MayDockSharedAppIcons {get;set;}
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
    private void NormalizeMayDock()
    {
        // Migrate the previous untouched magnification preset. An explicitly
        // different value remains intact. The new stage defaults to imagery.
        if(MayDockDesignVersion<1){if(MayDockMagnification==25)MayDockMagnification=65;MayStageShowWindowTitle=false;MayDockDesignVersion=1;}
        // The old shipped Desktop preset hid Stage on every app activation.
        // Migrate it once; a later explicit Desktop choice stays persistent.
        if(MayDockDesignVersion<2){if(MayStageVisibility=="Desktop")MayStageVisibility="Smart";MayDockDesignVersion=2;}
        MayDockIdleOpacity=Math.Clamp(MayDockIdleOpacity,20,100);MayDockHoverAnimationMs=Math.Clamp(MayDockHoverAnimationMs,60,500);MayDockHideAnimationMs=Math.Clamp(MayDockHideAnimationMs,80,650);
        MayDockDisplayProfilePolicy.NormalizeAppearance(this);
        NormalizeMayDockLibrary();
        MayDockEdge=DockPlacement.Edges.Contains(MayDockEdge)?MayDockEdge:"Bottom";
        MayDockMonitor??="";MayStageMonitor??="";
        MayDockVisibility=DockPlacement.Modes.Contains(MayDockVisibility)?MayDockVisibility:"Smart";
        MayStageVisibility=DockPlacement.Modes.Contains(MayStageVisibility)?MayStageVisibility:"Smart";
        MayStageEdge=MayStageEdge is "Left" or "Right"?MayStageEdge:"Right";
        MayDockIconSize=Math.Clamp(MayDockIconSize,28,76);MayDockMagnification=Math.Clamp(MayDockMagnification,0,100);MayDockSpacing=Math.Clamp(MayDockSpacing,2,14);
        MayStagePreviewSize=Math.Clamp(MayStagePreviewSize,140,280);MayStageMaxCards=Math.Clamp(MayStageMaxCards,2,8);
        MayDockPins=(MayDockPins??[]).Where(DockPinPolicy.Valid).DistinctBy(DockPinPolicy.Identity,StringComparer.OrdinalIgnoreCase).Take(60).ToList();
        MayDockOpacity=Math.Clamp(MayDockOpacity,65,100);MayDockCornerRadius=Math.Clamp(MayDockCornerRadius,12,36);MayDockPreviewDelayMs=Math.Clamp(MayDockPreviewDelayMs,150,1200);
        DockAppGroupPolicy.Normalize(this);
        NormalizeDockPersonalization();
        NormalizeMayDockDisplayProfiles();
        DockAppearancePolicy.Normalize(this);DockSavedLayoutPolicy.Normalize(this);
        MayStagePolicy.Normalize(this);DockPanelOptions.Normalize(this);
    }
}
internal static class DockPinPolicy
{
    internal static List<Shortcut> Defaults()=>[
        new(){Name="File Explorer",Target="explorer.exe"},
        new(){Name="Downloads",Target="%USERPROFILE%\\Downloads"},
        new(){Name="Windows settings",Target="ms-settings:"}];
    internal static string Identity(Shortcut s)=>s.AppId is {} id?"app:"+id:"target:"+s.Target.Trim();
    internal static bool Valid(Shortcut? s)
    {
        if(s==null||string.IsNullOrWhiteSpace(s.Name)||string.IsNullOrWhiteSpace(s.Target)||s.Target.Any(char.IsControl))return false;
        if(s.AppId!=null)return WindowsAppCatalog.ValidAppId(s.AppId);
        var target=Environment.ExpandEnvironmentVariables(s.Target.Trim());
        if(target.Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))return true;
        if(target.StartsWith("\\\\",StringComparison.Ordinal)||target.StartsWith("//",StringComparison.Ordinal))return false;
        if(Path.IsPathFullyQualified(target))return true;
        return Uri.TryCreate(target,UriKind.Absolute,out var uri)&&uri.Scheme is "https" or "http" or "ms-settings";
    }
    internal static string Key(string path,string? appId=null)
        => !string.IsNullOrEmpty(appId)?"app:"+appId:"exe:"+path;
    internal static bool ValidIconPath(string? value)
    {
        if(string.IsNullOrWhiteSpace(value)||value.Any(char.IsControl)||value.StartsWith(@"\\",StringComparison.Ordinal)||value.StartsWith("//",StringComparison.Ordinal)||!Path.IsPathFullyQualified(value))return false;
        return new[]{".png",".jpg",".jpeg",".ico",".bmp"}.Contains(Path.GetExtension(value),StringComparer.OrdinalIgnoreCase);
    }
    internal static bool IsFolder(Shortcut shortcut)
    {
        if(shortcut.AppId!=null)return false;
        var path=Environment.ExpandEnvironmentVariables(shortcut.Target);
        // The kinds of file a program pin has: no need to wake up a sleeping disk for the answer.
        if(Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk" or ".url")return false;
        return Path.IsPathFullyQualified(path)&&!path.StartsWith(@"\\",StringComparison.Ordinal)&&Directory.Exists(path);
    }
    internal static string? MatchKey(Shortcut shortcut)
    {
        if(shortcut.AppId is {} id&&WindowsAppCatalog.ValidAppId(id))return Key("",id);
        var target=Environment.ExpandEnvironmentVariables(shortcut.Target.Trim());
        if(target.Equals("explorer.exe",StringComparison.OrdinalIgnoreCase))return Key(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"));
        if(target.StartsWith("ms-settings:",StringComparison.OrdinalIgnoreCase))return Key(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"ImmersiveControlPanel","SystemSettings.exe"));
        var path=WorkspaceService.MatchExecutable(target);return path==null?null:Key(path);
    }
    internal static bool Move(List<Shortcut> pins,string identity,int index)
    {
        int from=pins.FindIndex(p=>Identity(p).Equals(identity,StringComparison.OrdinalIgnoreCase));if(from<0||pins.Count==0)return false;
        index=Math.Clamp(index,0,pins.Count-1);if(from==index)return false;var item=pins[from];pins.RemoveAt(from);pins.Insert(index,item);return true;
    }
}
internal static class DockPlacement
{
    internal static readonly string[] Edges=["Bottom","Left","Right","Top"];
    internal static readonly string[] Modes=["Smart","Desktop","Always","Hover"];
    internal static bool Horizontal(string edge)=>edge is "Bottom" or "Top";
    internal static System.Windows.Controls.Primitives.PlacementMode InwardPopup(string edge)=>edge switch
    {
        "Left"=>System.Windows.Controls.Primitives.PlacementMode.Right,
        "Right"=>System.Windows.Controls.Primitives.PlacementMode.Left,
        "Top"=>System.Windows.Controls.Primitives.PlacementMode.Bottom,
        _=>System.Windows.Controls.Primitives.PlacementMode.Top
    };
    internal static Rect Place(Rect work,double width,double height,string edge,double inset=8)
    {
        width=Math.Min(width,Math.Max(1,work.Width-2*inset));height=Math.Min(height,Math.Max(1,work.Height-2*inset));
        double x=edge=="Left"?work.Left+inset:edge=="Right"?work.Right-width-inset:work.Left+(work.Width-width)/2;
        double y=edge=="Top"?work.Top+inset:edge=="Bottom"?work.Bottom-height-inset:work.Top+(work.Height-height)/2;
        return new(x,y,width,height);
    }
    internal static bool GameBlocked(VisibilitySnapshot snapshot,string monitor)=>snapshot.Eligible&&(snapshot.Game||snapshot.FullscreenManaged)&&snapshot.Monitor==monitor;
    internal static bool NormallyVisible(string mode,VisibilitySnapshot snapshot,string monitor,Rect pixels,bool desktop)
    {
        if(GameBlocked(snapshot,monitor))return false;
        if(mode=="Always")return true;
        if(mode=="Hover")return false;
        if(desktop||!snapshot.Eligible||snapshot.Monitor!=monitor)return true;
        if(mode=="Desktop")return false;
        return !snapshot.Maximized&&!snapshot.Frame.IntersectsWith(pixels);
    }
    internal static bool StageNormallyVisible(string mode,VisibilitySnapshot snapshot,string monitor,Rect display,Rect work,Rect stagePixels,bool desktop)
    {
        if(GameBlocked(snapshot,monitor))return false;
        if(mode=="Always")return true;
        if(mode=="Hover")return false;
        if(desktop||!snapshot.Eligible)return true;
        if(mode=="Desktop")return snapshot.Monitor!=monitor;
        if(snapshot.Monitor==monitor&&(snapshot.Maximized||snapshot.Covers(monitor,display,work,true,true)))return false;

        // A foreground window can reach into a display other than its primary monitor.
        // Use the painted frame to avoid hiding Stage for invisible resize borders.
        var overlap=Rect.Intersect(snapshot.Frame,stagePixels);
        return overlap.IsEmpty||overlap.Width<=0||overlap.Height<=0;
    }
    internal static Rect Preview(Rect work,Rect dock,Rect anchor,double width,double height,string edge,double gap)
    {
        width=Math.Min(width,Math.Max(1,work.Width-gap*2));height=Math.Min(height,Math.Max(1,work.Height-gap*2));
        double x=edge=="Left"?dock.Right+gap:edge=="Right"?dock.Left-width-gap:anchor.Left+(anchor.Width-width)/2;
        double y=edge=="Top"?dock.Bottom+gap:edge=="Bottom"?dock.Top-height-gap:anchor.Top+(anchor.Height-height)/2;
        x=Math.Clamp(x,work.Left+gap,Math.Max(work.Left+gap,work.Right-width-gap));
        y=Math.Clamp(y,work.Top+gap,Math.Max(work.Top+gap,work.Bottom-height-gap));
        return new(x,y,width,height);
    }
    internal static Rect Hidden(Rect visible,Rect screen,string edge,double margin=2)
    {
        double x=edge=="Left"?screen.Left-visible.Width-margin:edge=="Right"?screen.Right+margin:visible.X;
        double y=edge=="Top"?screen.Top-visible.Height-margin:edge=="Bottom"?screen.Bottom+margin:visible.Y;
        return new(x,y,visible.Width,visible.Height);
    }
    internal static Rect Interpolate(Rect start,Rect end,double t)
    {
        t=Math.Clamp(t,0,1);double eased=1-Math.Pow(1-t,3);
        return new(start.X+(end.X-start.X)*eased,start.Y+(end.Y-start.Y)*eased,end.Width,end.Height);
    }
    internal static double SlideDuration(Rect start,Rect target,Rect visible,Rect hidden,double duration)
    {
        static double Distance(Rect a,Rect b)=>Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
        double complete=Distance(visible,hidden),remaining=Distance(start,target);
        return Math.Max(1,duration*Math.Clamp(remaining/Math.Max(1,complete),0,1));
    }
    internal static Rect Wake(Rect bounds,Rect work,string edge,double size)
    {
        if(edge=="Bottom")return new(bounds.Left,work.Bottom-size,bounds.Width,size);
        if(edge=="Top")return new(bounds.Left,work.Top,bounds.Width,size);
        if(edge=="Left")return new(work.Left,bounds.Top,size,bounds.Height);
        return new(work.Right-size,bounds.Top,size,bounds.Height);
    }
}
