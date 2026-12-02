using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

public partial interface IMayDockSurfaceSettings
{
    int MayDockOffsetX {get;set;}
    int MayDockOffsetY {get;set;}
    int MayDockZonePercent {get;set;}
    bool MayDockSegmented {get;set;}
    int MayDockSeparatorSize {get;set;}
    bool MayDockRecentFilesEnabled {get;set;}
    string MayDockRecentAddonEdge {get;set;}
    string MayDockRecentDockSide {get;set;}
    bool MayDockFolderHoverPreview {get;set;}
    int MayDockWaveWidth {get;set;}
    string MayDockIndicatorStyle {get;set;}
    int MayDockIndicatorLength {get;set;}
    int MayDockIndicatorThickness {get;set;}
    int MayDockIndicatorOpacity {get;set;}
    int MayDockPinnedSizePercent {get;set;}
    int MayDockRunningSizePercent {get;set;}
    int MayDockUtilitySizePercent {get;set;}
}

public sealed partial class Settings
{
    public int MayDockOffsetX {get;set;}
    public int MayDockOffsetY {get;set;}
    public int MayDockZonePercent {get;set;}=100;
    public bool MayDockSegmented {get;set;}
    public int MayDockSeparatorSize {get;set;}=12;
    public bool MayDockRecentFilesEnabled {get;set;}
    public string MayDockRecentAddonEdge {get;set;}="Dock";
    public string MayDockRecentDockSide {get;set;}="End";
    public bool MayDockFolderHoverPreview {get;set;}
    public int MayDockWaveWidth {get;set;}=110;
    public string MayDockIndicatorStyle {get;set;}="Line";
    public int MayDockIndicatorLength {get;set;}=15;
    public int MayDockIndicatorThickness {get;set;}=2;
    public int MayDockIndicatorOpacity {get;set;}=100;
    public int MayDockPinnedSizePercent {get;set;}=100;
    public int MayDockRunningSizePercent {get;set;}=100;
    public int MayDockUtilitySizePercent {get;set;}=100;
}

public sealed partial class MayDockDisplayProfile
{
    public int MayDockOffsetX {get;set;}
    public int MayDockOffsetY {get;set;}
    public int MayDockZonePercent {get;set;}=100;
    public bool MayDockSegmented {get;set;}
    public int MayDockSeparatorSize {get;set;}=12;
    public bool MayDockRecentFilesEnabled {get;set;}
    public string MayDockRecentAddonEdge {get;set;}="Dock";
    public string MayDockRecentDockSide {get;set;}="End";
    public bool MayDockFolderHoverPreview {get;set;}
    public int MayDockWaveWidth {get;set;}=110;
    public string MayDockIndicatorStyle {get;set;}="Line";
    public int MayDockIndicatorLength {get;set;}=15;
    public int MayDockIndicatorThickness {get;set;}=2;
    public int MayDockIndicatorOpacity {get;set;}=100;
    public int MayDockPinnedSizePercent {get;set;}=100;
    public int MayDockRunningSizePercent {get;set;}=100;
    public int MayDockUtilitySizePercent {get;set;}=100;
}

internal static class DockPanelOptions
{
    internal static void Normalize(IMayDockSurfaceSettings s)
    {
        s.MayDockOffsetX=Math.Clamp(s.MayDockOffsetX,-2000,2000);s.MayDockOffsetY=Math.Clamp(s.MayDockOffsetY,-2000,2000);
        if(s.MayDockRecentAddonEdge!="Dock"&&!DockPlacement.Edges.Contains(s.MayDockRecentAddonEdge))s.MayDockRecentAddonEdge="Dock";
        if(s.MayDockRecentDockSide!="Start")s.MayDockRecentDockSide="End";
        s.MayDockZonePercent=Math.Clamp(s.MayDockZonePercent,20,100);s.MayDockSeparatorSize=Math.Clamp(s.MayDockSeparatorSize,4,60);
        s.MayDockWaveWidth=Math.Clamp(s.MayDockWaveWidth,40,300);
        s.MayDockIndicatorStyle=s.MayDockIndicatorStyle is "Line" or "Dot" or "Square" or "Count" or "Halo" or "None"?s.MayDockIndicatorStyle:"Line";
        s.MayDockIndicatorLength=Math.Clamp(s.MayDockIndicatorLength,4,30);s.MayDockIndicatorThickness=Math.Clamp(s.MayDockIndicatorThickness,1,6);
        s.MayDockIndicatorOpacity=Math.Clamp(s.MayDockIndicatorOpacity,20,100);
        s.MayDockPinnedSizePercent=Math.Clamp(s.MayDockPinnedSizePercent,65,100);s.MayDockRunningSizePercent=Math.Clamp(s.MayDockRunningSizePercent,65,100);s.MayDockUtilitySizePercent=Math.Clamp(s.MayDockUtilitySizePercent,65,100);
    }
    internal static string Signature(IMayDockSurfaceSettings s)=>$"{s.MayDockSegmented}/{s.MayDockSeparatorSize}/{s.MayDockRecentFilesEnabled}/{s.MayDockRecentAddonEdge}/{s.MayDockIndicatorStyle}/{s.MayDockIndicatorLength}/{s.MayDockIndicatorThickness}/{s.MayDockIndicatorOpacity}/{s.MayDockPinnedSizePercent}/{s.MayDockRunningSizePercent}/{s.MayDockUtilitySizePercent}";
    internal static Rect Offset(Rect bounds,Rect work,double x,double y,double inset=8)
        =>new(Math.Clamp(bounds.X+x,work.Left+inset,Math.Max(work.Left+inset,work.Right-bounds.Width-inset)),Math.Clamp(bounds.Y+y,work.Top+inset,Math.Max(work.Top+inset,work.Bottom-bounds.Height-inset)),bounds.Width,bounds.Height);
    internal static void ApplyIndicator(Border indicator,IMayDockSurfaceSettings s,bool horizontal,int count,bool active)
    {
        indicator.Opacity=count>0&&s.MayDockIndicatorStyle is not ("None" or "Halo")?s.MayDockIndicatorOpacity/100d:0;
        if(s.MayDockIndicatorStyle=="Count")
        {
            indicator.Width=CountWidth(s);indicator.Height=CountHeight(s);indicator.CornerRadius=new(indicator.Height/2);
            return;
        }
        double thickness=s.MayDockIndicatorThickness,length=s.MayDockIndicatorStyle=="Line"?(active?s.MayDockIndicatorLength:Math.Max(thickness,s.MayDockIndicatorLength*.4)):Math.Max(4,thickness+2);
        indicator.Width=horizontal?length:thickness;indicator.Height=horizontal?thickness:length;
        if(s.MayDockIndicatorStyle is "Dot" or "Square")indicator.Width=indicator.Height=length;
        indicator.CornerRadius=new(s.MayDockIndicatorStyle=="Square"?0:Math.Max(indicator.Width,indicator.Height));
    }
    internal static double CountWidth(IMayDockSurfaceSettings s)=>Math.Clamp(s.MayDockIndicatorLength+8,22,35);
    internal static double CountHeight(IMayDockSurfaceSettings s)=>12+s.MayDockIndicatorThickness;
    internal static void ApplyHalo(Border halo,IMayDockSurfaceSettings s,int count,bool active,Brush tint)
    {
        halo.Visibility=count>0?Visibility.Visible:Visibility.Collapsed;
        if(count==0)return;
        halo.Opacity=s.MayDockIndicatorOpacity/100d;
        if(Accessibility.HighContrast||Motion.SimplifyEffects)
        {
            halo.Margin=new(-1);halo.BorderBrush=tint;halo.BorderThickness=new(Math.Clamp(s.MayDockIndicatorThickness,1,3));halo.Background=null;
            return;
        }
        halo.Margin=new(-Math.Clamp(s.MayDockIndicatorLength/5d,2,6));halo.BorderThickness=new(0);
        var color=tint is SolidColorBrush solid?solid.Color:Colors.LightGray;
        var transparent=Color.FromArgb(0,color.R,color.G,color.B);
        var bright=Color.FromArgb((byte)Math.Round(color.A*(active ? .66 : .43)),color.R,color.G,color.B);
        var brush=new RadialGradientBrush{GradientStops=new(){new(transparent,Math.Clamp(.91-s.MayDockIndicatorThickness*.04,.67,.87)),new(bright,.92),new(transparent,1)}};
        brush.Freeze();halo.Background=brush;
    }
}
