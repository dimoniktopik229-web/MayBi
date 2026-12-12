using System;
using System.Windows;
using System.Windows.Media;
namespace MayBi;

// These brushes are scoped to Settings chrome and schematic samples.
// Live island previews get the colors of their own draft.
internal static class SettingsTheme
{
    internal static Brush Void=>MayFinderAppearance.Surface;
    internal static Brush Sidebar=>MayFinderAppearance.Surface;
    internal static Brush Card=>MayFinderAppearance.Tile;
    internal static Brush CardRaised=>MayFinderAppearance.Tile;
    // Search results overlay real page text and therefore require full paint coverage.
    internal static Brush FloatingSurface=>Accessibility.HighContrast?SystemColors.WindowBrush:MayFinderAppearance.Light?SurfaceMaterial.Light:SurfaceMaterial.Dark;
    internal static Brush Line=>MayFinderAppearance.Line;
    internal static Brush LineSoft=>MayFinderAppearance.Line;
    internal static Brush Bone=>MayFinderAppearance.Ink;
    internal static Brush Quiet=>MayFinderAppearance.Muted;
    // The signal color is the person's interface accent (lime by default). The
    // names stay "Lime" so existing call sites keep working.
    internal const string DefaultAccent="#C7FF91";
    internal static Brush Lime=>AccentSet().Fill;
    internal static Brush LimeInk=>AccentSet().Ink;
    internal static Brush LimeWash=>AccentSet().Wash;
    internal static Brush LimeGlow=>AccentSet().Glow;
    // Very light accents (the default lime, white) disappear on light surfaces;
    // there the readable ink takes over as the signal color.
    internal static Brush AccentOn(ThemeSurface surface,bool lightSurface,Brush ink,Settings? settings=null)
    {
        var brush=ThemePalette.LiveAccentBrush(surface,settings);
        var c=brush.Color;
        return lightSurface&&(.2126*c.R+.7152*c.G+.0722*c.B)/255>.7?ink:brush;
    }
    private sealed record AccentBrushes(Color Key,Brush Fill,Brush Ink,Brush Wash,Brush Glow);
    private static AccentBrushes? accent;
    private static AccentBrushes AccentSet(Settings? settings=null)
    {
        var fill=ThemePalette.AccentBrush(ThemeSurface.Settings,settings);
        var c=fill.Color;
        if(accent is {} cached&&cached.Key==c)return cached;
        double luminance=(.2126*c.R+.7152*c.G+.0722*c.B)/255;
        var baseColor=Color.FromRgb(0x12,0x16,0x1B);
        byte Mix(byte a,byte b)=>(byte)Math.Round(b+(a-b)*.14);
        var wash=Color.FromRgb(Mix(c.R,baseColor.R),Mix(c.G,baseColor.G),Mix(c.B,baseColor.B));
        Brush Solid(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
        accent=new(c,fill,luminance>.55?Solid(Color.FromRgb(0x0B,0x13,0x06)):Solid(Colors.White),Solid(wash),Solid(Color.FromArgb(0x33,c.R,c.G,c.B)));
        return accent;
    }
    internal static readonly FontFamily Display=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#Manrope, Segoe UI Variable Display, Segoe UI");
    internal static readonly FontFamily Body=new("Segoe UI Variable Text, Segoe UI");
    internal static readonly FontFamily Mono=new("Cascadia Mono, Consolas");
    // Control template resources (see Theme.xaml) re-pointed for Settings only.
    internal static ResourceDictionary ChromeResources(Settings? settings=null)
    {
        var d=new ResourceDictionary();
        UpdateChromeResources(d,settings);
        return d;
    }

    internal static void UpdateChromeResources(ResourceDictionary d,Settings? settings=null)
    {
        d["PopupFill"]=FloatingSurface;d["PopupText"]=Bone;d["PopupBorder"]=Line;
        d["PopupSelectionFill"]=SelectionSurface;
        d["PopupSelectionText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Bone;
        if(Accessibility.HighContrast)
        {
            // Templates resolve these tokens instead of Control.Background. Keep the
            // entire control, including its popup, on the same system palette.
            d["Accent"]=SystemColors.HighlightBrush;d["AccentText"]=SystemColors.HighlightTextBrush;
            d["CheckedFill"]=SystemColors.HighlightBrush;d["CheckedText"]=SystemColors.HighlightTextBrush;
            d["SwitchKnob"]=SystemColors.WindowTextBrush;d["TrackFill"]=SystemColors.WindowBrush;
            d["ProgressFill"]=SystemColors.HighlightBrush;d["ProgressTrack"]=SystemColors.WindowBrush;
            d["ControlFill"]=SystemColors.WindowBrush;d["ControlBorder"]=SystemColors.WindowTextBrush;
            d["ControlText"]=SystemColors.WindowTextBrush;
            d["SelectionFill"]=SystemColors.HighlightBrush;d["SelectionText"]=SystemColors.HighlightTextBrush;
            return;
        }
        UseNeutralControls(d);
        if(settings!=null&&!ThemePalette.UsesDefault(ThemeSurface.Settings,settings))
        {
            var colors=AccentSet(settings);
            d["Accent"]=d["CheckedFill"]=d["ProgressFill"]=colors.Fill;
            d["AccentText"]=d["CheckedText"]=colors.Ink;
        }
    }

    internal static Brush NeutralAccent=>Accessibility.HighContrast?SystemColors.HighlightBrush:
        UI.Brush(MayFinderAppearance.Light?"#5A5855":"#DEDAD4");
    internal static Brush NeutralAccentInk=>Accessibility.HighContrast?SystemColors.HighlightTextBrush:
        UI.Brush(MayFinderAppearance.Light?"#FFFFFF":"#19191C");
    internal static Brush SelectionSurface=>Accessibility.HighContrast?SystemColors.HighlightBrush:
        UI.Brush(MayFinderAppearance.Light?"#E4E0DA":"#343337");
    internal static Brush IconSurface=>Accessibility.HighContrast?SystemColors.WindowBrush:
        UI.Brush(MayFinderAppearance.Light?"#F0EDE8":"#343337");

    internal static void UseNeutralControls(ResourceDictionary resources)
    {
        if(Accessibility.HighContrast)return;
        bool light=MayFinderAppearance.Light;
        resources["Accent"]=NeutralAccent;
        resources["AccentText"]=NeutralAccentInk;
        resources["CheckedFill"]=resources["Accent"];
        resources["CheckedText"]=resources["AccentText"];
        resources["ControlFill"]=UI.Brush(light?"#F4F1EC":"#212124");
        resources["ControlBorder"]=UI.Brush(light?"#C5C0BA":"#4B494D");
        resources["ControlText"]=Bone;
        resources["SwitchKnob"]=UI.Brush(light?"#65635F":"#D4D1CC");
        resources["TrackFill"]=UI.Brush(light?"#D6D1CC":"#494745");
        resources["ProgressFill"]=NeutralAccent;
        resources["ProgressTrack"]=resources["TrackFill"];
        resources["SelectionFill"]=SelectionSurface;
        resources["SelectionText"]=Bone;
        resources["PopupSelectionFill"]=SelectionSurface;
    }
}
