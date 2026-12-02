using System.Windows;
using System.Windows.Media;

namespace MayBi;

// Secondary text is informational, not disabled. Keep a visual hierarchy
// through weight and a slightly softer ink, never through near-transparent text.
internal static class IslandCaptionInk
{
    internal static Color SecondaryColor(bool light,bool glass)=>light?Color.FromRgb(72,77,86):
        glass?Color.FromRgb(246,247,249):Color.FromRgb(217,220,226);
    internal static Brush Secondary(bool light,bool glass)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        UI.Brush(SecondaryColor(light,glass).ToString());
    internal static bool Light(Settings settings)=>IslandPalette.CustomColors(settings)?
        IslandPalette.ToneFor(IslandPalette.Background(settings))==Tone.Light:MayFinderAppearance.For(settings).Light;
    internal static bool Glass(Settings settings)=>settings.MayFinderStyle=="Glass" &&
        !IslandPalette.CustomColors(settings) && !Accessibility.HighContrast;
    internal static Brush Warning(bool light)=>Accessibility.HighContrast?SystemColors.WindowTextBrush:
        UI.Brush(light?"#A22B23":"#FFD2C6");
}
