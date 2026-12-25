using System;
using System.Windows.Media;
namespace MayBi;

public sealed partial class Settings
{
    public string ContextMenuStyle {get;set;}="Classic";
    // null deliberately preserves the existing shared MayBi glass/native material.
    // A person opts into the independent island colors in Appearance.
    public bool? CollapsedSameColor {get;set;}
    public string CollapsedBackground {get;set;}="#000000";
    public double CollapsedOpacity {get;set;}=1;
    internal void NormalizeAppearanceTheme()
    {
        if(ContextMenuStyle is not ("Classic" or "Glass"))ContextMenuStyle="Classic";
        if(!ValidColor(CollapsedBackground))CollapsedBackground="#000000";
        CollapsedOpacity=double.IsFinite(CollapsedOpacity)?Math.Clamp(CollapsedOpacity,.2,1):1;
    }
}
internal static class AppearanceTheme
{
    internal static readonly string[] Keys={nameof(Settings.MayFinderStyle),nameof(Settings.CollapsedSameColor),nameof(Settings.CollapsedBackground),nameof(Settings.CollapsedOpacity),nameof(Settings.GlassOpacity),nameof(Settings.GlassPalette),nameof(Settings.GlassTintColor),nameof(Settings.GlassTintStrength)};
    internal static readonly string[] Choices={"Glass","Dark","Light","System"};
    internal static readonly string[] Labels={"Liquid glass","Black theme","White theme","Follow Windows"};
}
internal static class IslandPalette
{
    internal const double MinimumCollapsedOpacity=.2;
    internal static bool SameColor(Settings s)=>s.CollapsedSameColor!=false;
    internal static bool CustomColors(Settings s)=>s.CollapsedSameColor.HasValue;
    internal static string Background(Settings s)=>s.Background;
    // An explicitly picked collapsed color is literal, including black in Light mode.
    internal static string Collapsed(Settings s)=>SameColor(s)?Background(s):s.CollapsedBackground;
    internal static double CollapsedOpacity(Settings s)=>s.CollapsedSameColor==false?s.CollapsedOpacity:1;
    internal static Brush Fill(Settings s,bool closed)
    {
        string color=closed?Collapsed(s):Background(s);
        var original=UI.Brush(color);double opacity=closed?CollapsedOpacity(s):1;
        if(opacity>=1)return original;
        var c=original.Color;return UI.Brush(Color.FromArgb((byte)Math.Round(c.A*opacity),c.R,c.G,c.B).ToString());
    }
    // Translucent custom surfaces may sit over any wallpaper. Stabilize only
    // their text paint, keeping the chosen island fill and alpha unchanged.
    internal static Brush? ReadingBacking(Settings s,bool closed,Tone tone)
        =>!Accessibility.HighContrast && closed && CustomColors(s) && CollapsedOpacity(s)<.85
            ?UI.Brush(tone==Tone.Light?"#F2FFFFFF":"#E017242B"):null;
    internal static Color Composite(Color over,Color under)
    {
        double a=over.A/255d;
        return Color.FromRgb((byte)Math.Round(over.R*a+under.R*(1-a)),(byte)Math.Round(over.G*a+under.G*(1-a)),(byte)Math.Round(over.B*a+under.B*(1-a)));
    }
    // Every ready-made island style is dark; a chosen colour decides by itself, otherwise the theme does.
    internal static Tone OpenTone(Settings s)=>IslandSkins.Active(s)?Tone.Dark:CustomColors(s)?ToneFor(Background(s)):MayFinderAppearance.Light?Tone.Light:Tone.Dark;
    internal static Tone ToneFor(string color)=>ThemeInk.IsLightSurface(color)?Tone.Light:Tone.Dark;
}
