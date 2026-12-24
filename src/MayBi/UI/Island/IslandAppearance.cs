using System.Windows;
using System.Windows.Media;
namespace MayBi;
public sealed partial class OverlayWindow
{
    // A capsule hanging beside the closed island borrows its paint and its text colour.
    internal IslandSurface CapsulePaint=>surface;
    internal System.Windows.Media.Brush CapsuleInk=>ThemeInk.LightAt(compact)?ThemeInk.Remap(UI.Brush("#F2F3F5"),ThemeInk.Role.Ink):UI.Brush("#F2F3F5");
    internal double CapsulePaintOpacity=>Opacity*surface.Opacity;
    private bool ClosedAppearance=>IsTucked||!expanded&&!peeking;
    private Tone? openAppearanceTone,closedAppearanceTone;
    private Brush? closedTextBacking;
    private void RefreshIslandAppearance()
    {
        var s=app.Settings;bool skin=IslandSkins.Active(s);bool custom=!skin&&IslandPalette.CustomColors(s);
        // Every ready-made island style is dark, so its text is always light.
        var open=skin?Tone.Dark:custom?IslandPalette.ToneFor(IslandPalette.Background(s)):MayFinderAppearance.Light?Tone.Light:Tone.Dark;
        var closed=custom?IslandPalette.ToneFor(IslandPalette.Collapsed(s)):open;
        if(openAppearanceTone!=open){openAppearanceTone=open;ThemeInk.SetTone(root,open);ThemeInk.Refresh(root);}
        // Preserve the reading tint for explicitly translucent custom colors.
        // Native glass uses the island surface itself behind all text.
        var textBacking=skin?null:IslandPalette.ReadingBacking(s,ClosedAppearance,closed);
        if(!ReferenceEquals(closedTextBacking,textBacking))
        {
            closedTextBacking=textBacking;
            compactClock.Background=idleDate.Background=textBacking;
            summary.Background=previousLyric.Background=textBacking;idleDateDay=default;
        }
        var header=ClosedAppearance?closed:open;
        if(closedAppearanceTone!=header){closedAppearanceTone=header;ThemeInk.SetTone(compact,header);ThemeInk.Refresh(compact);idleDateDay=default;}
    }
    // Pushes the current style and live accent to the island surface. The
    // accent brush changes when "Colors from music" starts or stops.
    private void RefreshIslandSkin()
    {
        surface.Skin=IslandSkins.Of(app.Settings);
        surface.SkinAccent=ThemePalette.LiveAccentBrush(ThemeSurface.Island,app.Settings);
    }
}
