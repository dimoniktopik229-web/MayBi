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
    internal static readonly Brush Lime=Frozen("#C7FF91");
    internal static readonly Brush LimeInk=Frozen("#0B1306");
    internal static readonly Brush LimeWash=Frozen("#1C2716");
    internal static readonly Brush LimeGlow=Frozen("#33C7FF91");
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
