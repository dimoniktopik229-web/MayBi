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
        if(openAppearanceTone!=open){openAppearanceTone=open;ThemeInk.SetTone(root,open);RefreshIslandAccent();IslandPages.ApplyGlass(body,s);ThemeInk.Refresh(root);}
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
        if(closedAppearanceTone!=header){closedAppearanceTone=header;ThemeInk.SetTone(compact,header);RefreshIslandAccent();ThemeInk.Refresh(compact);idleDateDay=default;}
    }
    // The accent of the island's own controls on its open and closed parts.
    private void RefreshIslandAccent()
    {
        bool open=openAppearanceTone==Tone.Light,closed=closedAppearanceTone==Tone.Light;
        ThemeInk.ScopeAccent(root,open);ThemeInk.ScopeAccent(compact,closed,keep:open);
        foreach(var key in new[]{"calendar","weather"})if(open && compactPages.TryGetValue(key,out var page))ThemeInk.ScopeAccent(page,false,keep:true);
    }
    private void IslandAccentChanged(){RefreshIslandAccent();if(openAppearanceTone==Tone.Light||closedAppearanceTone==Tone.Light)ThemeInk.Refresh(root);}
    // Pushes the current style and live accent to the island surface. The
    // accent brush changes when "Colors from music" starts or stops.
    private void RefreshIslandSkin()
    {
        surface.Skin=IslandSkins.Of(app.Settings);
        surface.SkinAccent=ThemePalette.LiveAccentBrush(ThemeSurface.Island,app.Settings);
    }
}
