using System;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace MayBi;

public sealed partial class Settings
{
    // The neutral point preserves the existing individually tuned materials.
    public double GlassOpacity {get;set;}=.65;
    public string GlassPalette {get;set;}="Neutral";
    public string GlassTintColor {get;set;}="#909090";
    public double GlassTintStrength {get;set;}=.65;
}

// Change the material paint, never the foreground/window opacity. Frozen paints
// are retained per source and value; refreshing a theme does not compound alpha.
internal static class GlassTransparency
{
    internal const double DefaultOpacity=.65;
    private sealed class Cached {internal double Level,Minimum;internal string Palette="";internal Brush? Result;}
    private sealed class Source {internal required Brush Brush;}
    private static readonly ConditionalWeakTable<Brush,Cached> cache=new();
    private static readonly ConditionalWeakTable<Brush,Source> sources=new();
    internal static double Level(Settings? settings=null)
    {
        double value=(settings??App.Current?.Settings)?.GlassOpacity??DefaultOpacity;
        return double.IsFinite(value)?Math.Clamp(value,.2,1):DefaultOpacity;
    }
    private static bool Enabled(Settings? settings)=>!Accessibility.HighContrast&&!Motion.SimplifyEffects&&(settings??App.Current?.Settings)?.MayFinderStyle=="Glass";
    internal static Brush Original(Brush brush)=>sources.TryGetValue(brush,out var source)?source.Brush:brush;
    internal static bool Is(Brush? brush,Brush original)=>brush!=null&&ReferenceEquals(Original(brush),original);
    internal static double NativeOpacity(Settings? settings=null)=>Enabled(settings)?Math.Min(1,Level(settings)/DefaultOpacity):1;
    internal static string PaletteKey(Settings? settings=null)
    {
        var s=settings??App.Current?.Settings;
        string palette=s?.GlassPalette??"Neutral";
        return palette=="Wallpaper"?$"Wallpaper/{WallpaperTint.Hex}":$"{palette}/{s?.GlassTintColor}/{s?.GlassTintStrength}";
    }
    // In the settings it is one of the own colours.
    internal static string Listed(string palette)=>palette=="Paint"?"Custom":palette;
    internal static void NormalizePalette(Settings s)
    {
        if(s.GlassPalette is not ("Neutral" or "Original" or "Warm" or "Custom" or "Wallpaper" or "Paint"))s.GlassPalette="Neutral";
        if(!ValidTint(s.GlassTintColor,out _))s.GlassTintColor="#909090";
        s.GlassTintStrength=double.IsFinite(s.GlassTintStrength)?Math.Clamp(s.GlassTintStrength,0,1):.65;
    }
    private static bool ValidTint(string? value,out Color color)
    {
        color=Colors.Gray;
        if(value==null||value.Length!=7||value[0]!='#'||!uint.TryParse(value.AsSpan(1),System.Globalization.NumberStyles.HexNumber,null,out uint rgb))return false;
        color=Color.FromRgb((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb);return true;
    }
    internal static Color Tone(Color color,Settings? settings=null)
    {
        var s=settings??App.Current?.Settings;string palette=s?.GlassPalette??"Neutral";
        if(palette=="Original"||color.A==0)return color;
        // "Paint" lays the own colour on the glass the same way: as it was picked, not only its hue. The looks of the quick setup use it.
        if(palette is "Wallpaper" or "Paint")
        {
            // The owner chose the coloured look of mockup mk65-glass (plan, glass-wall, 26.12): the glass takes the
            // wallpaper's own colour, light and clear like frosted glass, and not only its hue on a dark pane.
            var wall=WallpaperTint.Current;if(palette=="Paint")ValidTint(s?.GlassTintColor,out wall);double share=Math.Clamp(s?.GlassTintStrength??.65,0,1)*.8;
            byte Lift(byte c,byte w)=>(byte)Math.Clamp(Math.Round(c+(w-c)*share),0,255);
            return Color.FromArgb(color.A,Lift(color.R,wall.R),Lift(color.G,wall.G),Lift(color.B,wall.B));
        }
        double gray=.2126*color.R+.7152*color.G+.0722*color.B;
        Color tint=palette=="Warm"?Color.FromRgb(150,138,119):Colors.Gray;
        if(palette=="Custom")ValidTint(s?.GlassTintColor,out tint);
        else if(palette=="Wallpaper")tint=WallpaperTint.Current;
        double strength=palette is "Custom" or "Wallpaper"?s?.GlassTintStrength??.65:palette=="Warm"?.45:0;
        double luminance=.2126*tint.R+.7152*tint.G+.0722*tint.B;
        byte Channel(byte c)=>(byte)Math.Clamp(Math.Round(gray+(c-luminance)*strength),0,255);
        return Color.FromArgb(color.A,Channel(tint.R),Channel(tint.G),Channel(tint.B));
    }
    internal static Brush Apply(Brush original,Settings? settings=null,double minimumAlpha=0,bool preserveColor=false)
    {
        original=Original(original);
        if(!Enabled(settings))return original;
        double level=Level(settings);
        string palette=preserveColor?"Artwork":PaletteKey(settings);
        bool unchanged=preserveColor||(settings??App.Current?.Settings)?.GlassPalette=="Original";
        if(level==DefaultOpacity&&unchanged)return original;
        minimumAlpha=Math.Clamp(minimumAlpha,0,1);
        var stored=cache.GetValue(original,_=>new());
        if(stored.Result!=null&&stored.Level==level&&stored.Minimum==minimumAlpha&&stored.Palette==palette)return stored.Result;
        Color Adjust(Color color,double opacity)
        {
            if(!unchanged)color=Tone(color,settings);
            double alpha=color.A/255d*opacity;
            if(alpha<=0)return color;
            if(level<DefaultOpacity)
                return Color.FromArgb((byte)Math.Round(255*Math.Max(Math.Min(alpha,minimumAlpha),alpha*level/DefaultOpacity)),color.R,color.G,color.B);
            // Add a dark tint behind the original paint instead of making white
            // reflection stops solid white as the user increases opacity.
            double tint=(level-DefaultOpacity)/(1-DefaultOpacity),combined=alpha+tint*(1-alpha);
            byte Blend(byte value,byte target)=>(byte)Math.Round((value*alpha+target*tint*(1-alpha))/combined);
            var target=unchanged?Color.FromRgb(23,36,43):Tone(Color.FromRgb(23,36,43),settings);
            return Color.FromArgb((byte)Math.Round(255*combined),Blend(color.R,target.R),Blend(color.G,target.G),Blend(color.B,target.B));
        }
        Brush result;
        if(original is SolidColorBrush solid)result=new SolidColorBrush(Adjust(solid.Color,solid.Opacity));
        else if(original is GradientBrush gradient)
        {
            var copy=gradient.Clone();copy.Opacity=1;
            foreach(var stop in copy.GradientStops)stop.Color=Adjust(stop.Color,gradient.Opacity);
            result=copy;
        }
        else return original;
        result.Freeze();sources.Add(result,new Source{Brush=original});
        stored.Level=level;stored.Minimum=minimumAlpha;stored.Palette=palette;stored.Result=result;return result;
    }
}
