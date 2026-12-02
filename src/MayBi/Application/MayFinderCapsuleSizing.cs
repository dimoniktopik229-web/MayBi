using System;
using System.Windows;
namespace MayBi;
public sealed partial class Settings
{
    // Zero retains the original content-dependent capsule dimensions in old profiles.
    public double MayFinderLeftCapsuleWidth {get;set;}
    public double MayFinderLeftCapsuleHeight {get;set;}
    public double MayFinderRightCapsuleWidth {get;set;}
    public double MayFinderRightCapsuleHeight {get;set;}
    private void NormalizeCapsuleSizing()
    {
        MayFinderLeftCapsuleWidth=MayFinderCapsuleSizing.Normalize(MayFinderLeftCapsuleWidth,108,360);
        MayFinderLeftCapsuleHeight=MayFinderCapsuleSizing.Normalize(MayFinderLeftCapsuleHeight,32,72);
        MayFinderRightCapsuleWidth=MayFinderCapsuleSizing.Normalize(MayFinderRightCapsuleWidth,140,400);
        MayFinderRightCapsuleHeight=MayFinderCapsuleSizing.Normalize(MayFinderRightCapsuleHeight,32,72);
    }
}
internal static class MayFinderCapsuleSizing
{
    internal const double HorizontalInset=SurfaceBorder.CapsuleShoulderPadding*2+1.4,VerticalInset=1.4;
    internal static double Normalize(double value,double min,double max)=>!double.IsFinite(value)||value<=0?0:Math.Clamp(value,min,max);
    internal static Size Left(Settings settings,string source)=>new(settings.MayFinderLeftCapsuleWidth>0?settings.MayFinderLeftCapsuleWidth:(source=="Network"?96:154)+HorizontalInset,settings.MayFinderLeftCapsuleHeight>0?settings.MayFinderLeftCapsuleHeight:36+VerticalInset);
    internal static Size Content(Size outer,Rect monitor)=>new(Math.Max(1,Math.Min(outer.Width,monitor.Width)-HorizontalInset),Math.Max(1,Math.Min(outer.Height,monitor.Height)-VerticalInset));
}
