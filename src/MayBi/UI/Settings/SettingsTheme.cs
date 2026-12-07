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
    internal static readonly FontFamily Display=new(new Uri("pack://application:,,,/"),"./Assets/Fonts/#Manrope, Segoe UI Variable Display, Segoe UI");
    internal static readonly FontFamily Body=new("Segoe UI Variable Text, Segoe UI");
    internal static readonly FontFamily Mono=new("Cascadia Mono, Consolas");
    // Control template resources (see Theme.xaml) re-pointed for Settings only.
    internal static ResourceDictionary ChromeResources()
    {
        var d=new ResourceDictionary();
        UpdateChromeResources(d);
        return d;
    }

    internal static void UpdateChromeResources(ResourceDictionary d)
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
