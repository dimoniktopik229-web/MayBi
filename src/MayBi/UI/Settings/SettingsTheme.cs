using System;
using System.Windows;
using System.Windows.Media;
namespace MayBi;

// Settings uses the owner-selected MayBi identity: near-black, bone text and a lime
// signal reserved for "on", "selected" and the one primary action on screen.
// These resources are scoped to the Settings chrome so the live island preview keeps the
// user's own island colors.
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
    internal static Brush AccentOn(bool lightSurface,Brush ink)
    {
        if(!lightSurface)return Lime;
        var c=AccentColor(App.Current?.Settings?.UiAccent);
        return (.2126*c.R+.7152*c.G+.0722*c.B)/255>.7?ink:Lime;
    }
    private sealed record AccentBrushes(string Key,Brush Fill,Brush Ink,Brush Wash,Brush Glow);
    private static AccentBrushes? accent;
    internal static Color AccentColor(string? hex)
    {
        try{if(!string.IsNullOrWhiteSpace(hex)&&ColorConverter.ConvertFromString(hex) is Color color)return Color.FromRgb(color.R,color.G,color.B);}
        catch(Exception ex) when(ex is FormatException or NotSupportedException){}
        return Color.FromRgb(0xC7,0xFF,0x91);
    }
    private static AccentBrushes AccentSet()
    {
        string key=App.Current?.Settings?.UiAccent??DefaultAccent;
        if(accent is {} cached&&cached.Key==key)return cached;
        var c=AccentColor(key);
        double luminance=(.2126*c.R+.7152*c.G+.0722*c.B)/255;
        var baseColor=Color.FromRgb(0x12,0x16,0x1B);
        byte Mix(byte a,byte b)=>(byte)Math.Round(b+(a-b)*.14);
        var wash=Color.FromRgb(Mix(c.R,baseColor.R),Mix(c.G,baseColor.G),Mix(c.B,baseColor.B));
        Brush Solid(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
        accent=new(key,Solid(c),luminance>.55?Solid(Color.FromRgb(0x0B,0x13,0x06)):Solid(Colors.White),Solid(wash),Solid(Color.FromArgb(0x33,c.R,c.G,c.B)));
        return accent;
    }
    internal static readonly FontFamily Display=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#Manrope, Segoe UI Variable Display, Segoe UI");
    internal static readonly FontFamily Body=new("Segoe UI Variable Text, Segoe UI");
    internal static readonly FontFamily Mono=new("Cascadia Mono, Consolas");
    private static Brush Frozen(string hex){var brush=UI.Brush(hex);if(brush.CanFreeze && !brush.IsFrozen)brush=brush.CloneCurrentValue();brush.Freeze();return brush;}
    // Control template resources (see Theme.xaml) re-pointed for Settings only.
    internal static ResourceDictionary ChromeResources()
    {
        var d=new ResourceDictionary();
        d["PopupFill"]=FloatingSurface;d["PopupText"]=Bone;d["PopupBorder"]=Line;
        d["PopupSelectionFill"]=Accessibility.HighContrast?SystemColors.HighlightBrush:UI.Brush(MayFinderAppearance.Light?"#DCE5EE":"#303B46");d["PopupSelectionText"]=Accessibility.HighContrast?SystemColors.HighlightTextBrush:Bone;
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
            return d;
        }
        d["Accent"]=Lime;d["AccentText"]=LimeInk;
        d["CheckedFill"]=Lime;d["CheckedText"]=LimeInk;d["SwitchKnob"]=Frozen("#C9D0C3");
        d["TrackFill"]=Frozen("#28302A");d["ProgressFill"]=Lime;d["ProgressTrack"]=Frozen("#28302A");
        d["ControlFill"]=Card;d["ControlBorder"]=Line;d["ControlText"]=Bone;
        d["SelectionFill"]=LimeWash;d["SelectionText"]=Bone;
        return d;
    }
}
