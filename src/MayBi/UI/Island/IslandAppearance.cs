using System.Windows;
using System.Windows.Media;
namespace MayBi;
public sealed partial class OverlayWindow
{
    private bool ClosedAppearance=>IsTucked||!expanded&&!peeking;
    private Tone? openAppearanceTone,closedAppearanceTone;
    private Brush? closedTextBacking;
    private void RefreshIslandAppearance()
    {
        var s=app.Settings;bool custom=IslandPalette.CustomColors(s);
        var open=custom?IslandPalette.ToneFor(IslandPalette.Background(s)):MayFinderAppearance.Light?Tone.Light:Tone.Dark;
        var closed=custom?IslandPalette.ToneFor(IslandPalette.Collapsed(s)):open;
        if(openAppearanceTone!=open){openAppearanceTone=open;ThemeInk.SetTone(root,open);ThemeInk.Refresh(root);}
        // Preserve the reading tint for explicitly translucent custom colors.
        // Native glass uses the island surface itself behind all text.
        var textBacking=IslandPalette.ReadingBacking(s,ClosedAppearance,closed);
        if(!ReferenceEquals(closedTextBacking,textBacking))
        {
            closedTextBacking=textBacking;
            compactClock.Background=idleDate.Background=textBacking;
            summary.Background=previousLyric.Background=textBacking;idleDateDay=default;
        }
        var header=ClosedAppearance?closed:open;
        if(closedAppearanceTone!=header){closedAppearanceTone=header;ThemeInk.SetTone(compact,header);ThemeInk.Refresh(compact);idleDateDay=default;}
    }
}
