using System;
using System.Windows;
using System.Windows.Media;
namespace MayBi;

// These brushes are scoped to Settings chrome and schematic samples.
// Live island previews get the colors of their own draft.
internal static class SettingsTheme
{
    // The mockups' warm peach stands in until the person picks their own accent.
    // Every surface is a neutral base carrying a little of the accent, so each accent is its own theme.
    internal static Color Signal
    {
        get
        {
            var settings=App.Current?.Settings;
            if(settings==null||ThemePalette.UsesDefault(ThemeSurface.Settings,settings))return Hex(MayFinderAppearance.Light?"#C4633A":"#F2A07C");
            return ThemePalette.Accent(ThemeSurface.Settings,settings);
        }
    }
    private static Color Hex(string value)=>(Color)ColorConverter.ConvertFromString(value);
    internal static Color Mix(Color a,Color b,double amount)=>Color.FromRgb(
        (byte)Math.Round(a.R+(b.R-a.R)*amount),(byte)Math.Round(a.G+(b.G-a.G)*amount),(byte)Math.Round(a.B+(b.B-a.B)*amount));
    private static readonly System.Collections.Generic.Dictionary<Color,SolidColorBrush> painted=new();
    private static readonly System.Collections.Generic.HashSet<Brush> own=new();
    // MayFinderAppearance repaints neutral dark fills; these already are the theme.
    internal static bool Owns(Brush brush)=>own.Contains(brush);
    internal static Brush Paint(Color color)
    {
        lock(painted)
        {
            if(painted.TryGetValue(color,out var found))return found;
            var brush=new SolidColorBrush(color);brush.Freeze();painted[color]=brush;own.Add(brush);return brush;
        }
    }
    internal static Color Tone(string dark,string light,double amount)=>Mix(Hex(MayFinderAppearance.Light?light:dark),Signal,amount);
    private static Brush Themed(string dark,string light,double amount,Brush contrast)=>Accessibility.HighContrast?contrast:Paint(Tone(dark,light,amount));
    internal static Brush Void=>Themed("#20201F","#F6F3EE",.008,SystemColors.WindowBrush);
    internal static Brush Sidebar=>Themed("#191918","#EDE9E2",.005,SystemColors.WindowBrush);
    internal static Brush Card=>Themed("#272726","#FFFDFA",.012,SystemColors.WindowBrush);
    internal static Brush ButtonFace=>Themed("#383734","#FFFFFF",.06,SystemColors.WindowBrush);
    internal static Brush ButtonEdge=>Themed("#45443F","#D2CBC0",.08,SystemColors.WindowTextBrush);
    internal static Brush CardRaised=>Themed("#2E2E2D","#FFFFFF",.02,SystemColors.WindowBrush);
    // Menus and search results overlay real page text and therefore require full paint coverage.
    internal static Brush FloatingSurface=>Themed("#282827","#FFFDFA",.025,SystemColors.WindowBrush);
    internal static Brush Line=>Themed("#3A3937","#DCD6CD",.05,SystemColors.WindowTextBrush);
    internal static Brush LineSoft=>Themed("#323231","#E4DFD7",.03,SystemColors.WindowTextBrush);
    internal static Brush Bone=>Accessibility.HighContrast?SystemColors.WindowTextBrush:Paint(Hex(MayFinderAppearance.Light?"#23211F":"#F6F3EE"));
    internal static Brush Quiet=>Accessibility.HighContrast?SystemColors.GrayTextBrush:Paint(Hex(MayFinderAppearance.Light?"#6B665F":"#BCB9B2"));
    // The signal color is the person's interface accent: the mockups' peach by default (v3-6). The
    // names stay "Lime" so existing call sites keep working.
    internal const string DefaultAccent="#F2A07C";
    // The factory accent before v3. A profile that still holds it keeps it, and it still counts as untouched.
    internal const string LegacyDefaultAccent="#C7FF91";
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
    // The v3 mockups are set in Inter throughout.
    internal static readonly FontFamily Body=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#Inter, Segoe UI Variable Text, Segoe UI");
    internal static readonly FontFamily Display=Body;
    // Scenes that show the user's island and panels keep the app's own face.
    internal static readonly FontFamily Scene=new("Segoe UI Variable, Segoe UI");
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
    }

    internal static Brush NeutralAccent=>Accessibility.HighContrast?SystemColors.HighlightBrush:Paint(Signal);
    internal static Brush NeutralAccentInk
    {
        get
        {
            if(Accessibility.HighContrast)return SystemColors.HighlightTextBrush;
            var c=Signal;
            return Paint((.2126*c.R+.7152*c.G+.0722*c.B)/255>.5?Mix(Hex("#1A1918"),c,.12):Colors.White);
        }
    }
    internal static Brush SelectionSurface=>Themed("#353432","#EAE5DC",.16,SystemColors.HighlightBrush);
    internal static Brush IconSurface=>Themed("#343337","#F0EDE8",.12,SystemColors.WindowBrush);

    internal static void UseNeutralControls(ResourceDictionary resources)
    {
        if(Accessibility.HighContrast)return;
        bool light=MayFinderAppearance.Light;
        resources["Accent"]=NeutralAccent;
        resources["AccentText"]=NeutralAccentInk;
        resources["CheckedFill"]=resources["Accent"];
        resources["CheckedText"]=resources["AccentText"];
        resources["ControlFill"]=Card;
        resources["ControlBorder"]=Line;
        resources["ControlText"]=Bone;
        resources["SwitchKnob"]=UI.Brush(light?"#FFFFFF":"#D4D1CC");
        resources["TrackFill"]=Paint(Tone("#454341","#D6D1CC",.12));
        resources["ProgressFill"]=NeutralAccent;
        resources["ProgressTrack"]=resources["TrackFill"];
        resources["SelectionFill"]=SelectionSurface;
        resources["SelectionText"]=Bone;
        resources["PopupSelectionFill"]=SelectionSurface;
    }
}
