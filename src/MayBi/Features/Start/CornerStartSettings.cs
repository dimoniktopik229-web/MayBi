using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    public bool StartMenuWinKey {get;set;}=true;
    public bool StartMenuPhonePanel {get;set;}=true;
    public bool StartSearchEverything {get;set;}=true;
    public string StartEverythingPath {get;set;}="";
    public string StartSearchEngine {get;set;}="Google";
    public string StartSearchBrowser {get;set;}="";
    public List<StartBrowser> StartBrowsers {get;set;}=new();
    public List<StartCommandAlias> StartCommandAliases {get;set;}=new();
    public Dictionary<string,string> StartPreferredAppVariants {get;set;}=new(StringComparer.OrdinalIgnoreCase);
    public bool StartMenuPlayful {get;set;}=true;
    public string StartMenuIconStyle {get;set;}="Concept10";
    public bool StartMenuEnabled {get;set;}=true;
    public string StartMenuCorner {get;set;}="BottomRight";
    public string StartMenuMonitor {get;set;}="";
    // The size the person dragged Start to, in DIPs; zero keeps the standard size.
    public double StartMenuWidth {get;set;}
    public double StartMenuHeight {get;set;}
    // The header pin: Start stays open until closed by hand.
    public bool StartMenuKeepOpen {get;set;}
    // Ask for a second click before shutting down, restarting or signing out.
    public bool StartPowerConfirm {get;set;}
    public bool StartShowGreeting {get;set;}=true;
    public bool StartShowPinned {get;set;}=true;
    public bool StartShowTools {get;set;}=true;
    public bool StartHideEmpty {get;set;}=true;
    public bool StartPhoneOpenApp {get;set;}=true;
    public bool StartPhoneWindowsSettings {get;set;}=true;
    internal void NormalizeStartMenu()
    {
        NormalizeStartContent();StartPlace=StartDockLayout.Normalize(StartPlace);StartSide=StartSide=="Left"?"Left":"Right";StartSideAt=double.IsFinite(StartSideAt)?Math.Clamp(StartSideAt,.05,.95):.5;StartKind=StartKind=="Windows"?"Windows":"MayBi";StartWindowsAlign=TaskbarAlign.Choices.Contains(StartWindowsAlign)?StartWindowsAlign:"Keep";StartNameLines=StartPinnedName.Normalize(StartNameLines);
        StartSectionOrder=StartSections.Join(StartSections.Parse(StartSectionOrder));
        NormalizeStartBackground();
        StartMenuIconStyle=CornerStartIcon.Normalize(StartMenuIconStyle);StartMenuIconBefore=CornerStartIcon.Normalize(StartMenuIconBefore);if(StartMenuIconBefore=="WindowsWhite")StartMenuIconBefore="Concept10";
        StartPetOutfit=MayBi.StartPetOutfit.Normalize(StartPetOutfit);
        StartPetAccessory=SparkAccessories.Normalize(StartPetAccessory);
        StartMenuWidth=StartMenuWidth>0?Math.Clamp(StartMenuWidth,CornerStartLayout.MinimumSize.Width,CornerStartLayout.MaximumSize.Width):0;
        StartMenuHeight=StartMenuHeight>0?Math.Clamp(StartMenuHeight,CornerStartLayout.MinimumSize.Height,CornerStartLayout.MaximumSize.Height):0;
        if(Array.IndexOf(CornerStartLayout.Corners,StartMenuCorner)<0)StartMenuCorner="BottomRight";
        StartMenuMonitor??="";StartEverythingPath??="";StartSearchBrowser??="";
        if(Array.IndexOf(StartWebSearch.Engines,StartSearchEngine)<0)StartSearchEngine="Google";
        StartBrowsers=(StartBrowsers??new()).Where(b=>b!=null && !string.IsNullOrWhiteSpace(b.Name) && Path.IsPathFullyQualified(b.Path??"") && b.Path!.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)).GroupBy(b=>b.Path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).Take(16).ToList();
        StartCommandAliases=StartUniversalSearch.NormalizeAliases(StartCommandAliases);
        StartPreferredAppVariants=(StartPreferredAppVariants??new()).Where(entry=>entry.Key.Length is >0 and <=256
            &&entry.Value?.Length is >0 and <=4096&&!entry.Key.Any(char.IsControl)&&!entry.Value.Any(char.IsControl))
            .DistinctBy(entry=>entry.Key,StringComparer.OrdinalIgnoreCase).Take(32).ToDictionary(entry=>entry.Key,entry=>entry.Value,StringComparer.OrdinalIgnoreCase);
    }
}

// All dimensions here are DIPs. Physical monitor origins are converted only at the HWND boundary.
internal static class CornerStartLayout
{
    // The rounding of the open Start window; panels attached to it use the same value.
    internal const double OpenRadius=26;
    internal static readonly Size MinimumSize=new(480,480),MaximumSize=new(900,900);
    // The standard height leaves this much free under one row of readings.
    private const double Spare=7;
    // Two readings stand in a row. The network reading has two lines and sets the height of all rows.
    internal static double Extra(Settings settings)=>Readings(settings)+StartPinnedName.Extra(settings);
    private static double Readings(Settings settings)
    {
        if(!settings.StartShowMonitoring)return 0;
        int rows=(MayFinderWidgets.StartReadings(settings)+1)/2;
        return rows<2?0:rows*StartDockLayout.ReadingRow+(MayFinderWidgets.StartReadings(settings,"network")?rows*5:0)-StartDockLayout.ReadingRow-Spare;
    }
    internal static readonly string[] Corners={"BottomRight","BottomLeft","TopRight","TopLeft"};
    internal static bool Left(string corner)=>corner.EndsWith("Left",StringComparison.Ordinal);
    internal static bool Top(string corner)=>corner.StartsWith("Top",StringComparison.Ordinal);
    internal static Rect Frame(double width,double height,double progress,double hover,string corner)
    {
        progress=Math.Clamp(progress,0,1);hover=Math.Clamp(hover,0,1)*(1-progress);
        double w=Math.Min(width,60+(width-60)*progress+10*hover);
        double h=Math.Min(height,60+(height-60)*progress+5*hover);
        return new(Left(corner)?0:width-w,Top(corner)?0:height-h,w,h);
    }
    internal static Point Position(Rect workArea,double scale,double width,double height,string corner)
        =>new(Left(corner)?workArea.Left:workArea.Right-Math.Ceiling(width*scale),Top(corner)?workArea.Top:workArea.Bottom-Math.Ceiling(height*scale));
    internal static Geometry Contour(Rect box,double progress,string corner)
    {
        // The closed drop fills the screen corner: that corner stays square until the pane leaves the edges.
        // The opposite corner is the drop's belly.
        progress=Math.Clamp(progress,0,1);
        double belly=50-(50-OpenRadius)*progress,shoulder=OpenRadius*progress,attached=OpenRadius*Math.Max(0,(progress-.1)/.9);
        double tl=shoulder,tr=shoulder,br=shoulder,bl=shoulder;
        switch(corner){case "TopLeft":tl=attached;br=belly;break;case "TopRight":tr=attached;bl=belly;break;case "BottomLeft":bl=attached;tr=belly;break;default:br=attached;tl=belly;break;}
        double limit=Math.Min(box.Width,box.Height)/2;
        tl=Math.Min(tl,limit);tr=Math.Min(tr,limit);br=Math.Min(br,limit);bl=Math.Min(bl,limit);
        double x=box.X,y=box.Y,r=box.Right,b=box.Bottom,k=.62;
        var g=new StreamGeometry();using(var c=g.Open())
        {
            c.BeginFigure(new(x+tl,y),true,true);c.LineTo(new(r-tr,y),true,false);
            c.BezierTo(new(r-tr+k*tr,y),new(r,y+tr-k*tr),new(r,y+tr),true,false);
            c.LineTo(new(r,b-br),true,false);c.BezierTo(new(r,b-br+k*br),new(r-br+k*br,b),new(r-br,b),true,false);
            c.LineTo(new(x+bl,b),true,false);c.BezierTo(new(x+bl-k*bl,b),new(x,b-bl+k*bl),new(x,b-bl),true,false);
            c.LineTo(new(x,y+tl),true,false);c.BezierTo(new(x,y+tl-k*tl),new(x+tl-k*tl,y),new(x+tl,y),true,false);
        }
        g.Freeze();return g;
    }
}
