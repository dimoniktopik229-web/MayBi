using System;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace MayBi;

internal static class ModeContrastMaterial
{
    private sealed class Cached{internal string Mode="";internal double Opacity;internal double? Luminance;internal Brush? Result;}
    private static readonly ConditionalWeakTable<Brush,Cached> cache=new();
    // Only Auto accepts an optional scalar from the bounded adjacent-pixel
    // sampler. Other modes depend entirely on MayBi's own declared material.
    internal static Brush Apply(Settings s,Brush original,double? backdropLuminance=null)
    {
        if(Accessibility.HighContrast||s.AdaptiveContrast=="Off")return original;
        if(s.AdaptiveContrast=="Auto"&&(IslandPalette.CustomColors(s)||s.EcoMode||Motion.SimplifyEffects))return original;
        if(s.AdaptiveContrast!="Auto"||IslandPalette.CustomColors(s)||s.EcoMode||Motion.SimplifyEffects)backdropLuminance=null;
        if(backdropLuminance.HasValue&&!double.IsFinite(backdropLuminance.Value))backdropLuminance=null;
        if(backdropLuminance.HasValue)backdropLuminance=Math.Round(Math.Clamp(backdropLuminance.Value,0,1)*10)/10;
        if(!original.IsFrozen)return Create(s,original,backdropLuminance);
        var stored=cache.GetValue(original,_=>new());
        if(stored.Result!=null&&stored.Mode==s.AdaptiveContrast&&stored.Opacity==s.ManualContrastOpacity&&stored.Luminance==backdropLuminance)return stored.Result;
        stored.Mode=s.AdaptiveContrast;stored.Opacity=s.ManualContrastOpacity;stored.Luminance=backdropLuminance;return stored.Result=Create(s,original,backdropLuminance);
    }
    internal static double AutoMinimum(double? luminance)=>luminance.HasValue&&double.IsFinite(luminance.Value) ? .42+.4*Math.Clamp(luminance.Value,0,1) : .62;
    // Ambient is drawn above the adaptive lens. On the standard expanded
    // glass only, Auto also limits excessive highlights in that light layer.
    // Explicit materials, modes and low-power rendering stay literal.
    internal static bool ProtectAmbient(Settings s,bool expanded,bool highContrast,bool simplifyEffects)=>
        expanded&&!highContrast&&!simplifyEffects&&!s.EcoMode&&s.AdaptiveContrast=="Auto"&&s.MayFinderStyle=="Glass"&&!IslandPalette.CustomColors(s)&&s.AmbientColorSource is not ("Custom color" or "Custom blend");
    private static Brush Create(Settings s,Brush original,double? luminance)
    {
        double minimum=s.AdaptiveContrast switch{"Manual"=>s.ManualContrastOpacity,"Strong"=>.88,_=>AutoMinimum(luminance)};
        if(original is SolidColorBrush solid)
        {
            var color=solid.Color;double alpha=color.A/255d*solid.Opacity;
            if(alpha>=minimum)return original;
            var result=new SolidColorBrush(Color.FromArgb((byte)Math.Round(255*minimum),color.R,color.G,color.B));result.Freeze();return result;
        }
        if(original is GradientBrush gradient)
        {
            // Composite the existing lens over a neutral tint within its own
            // contour. Raising white reflection stops alone would hurt contrast.
            var result=gradient.Clone();result.Opacity=1;
            foreach(var stop in result.GradientStops)
            {
                var color=stop.Color;double alpha=color.A/255d*gradient.Opacity,combined=alpha+minimum*(1-alpha);
                byte Blend(byte value,byte tint)=>(byte)Math.Round((value*alpha+tint*minimum*(1-alpha))/combined);
                stop.Color=Color.FromArgb((byte)Math.Round(255*combined),Blend(color.R,24),Blend(color.G,26),Blend(color.B,28));
            }
            result.Freeze();return result;
        }
        return original;
    }
}
