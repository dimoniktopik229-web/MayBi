using System.Drawing;
using System.Linq;

namespace MayBi;

public sealed partial class App
{
    internal bool GameForegroundPaused {get;private set;}
    internal void SetGameForegroundPaused(bool paused)
    {
        if(GameForegroundPaused==paused){MayFinder?.Widgets.SetGamePaused(paused);return;}GameForegroundPaused=paused;
        if(Audio!=null)Audio.SpectrumEnabled=!paused&&Settings.WaveformSource=="Spectrum";
        AmbientAudio?.Reconcile();Progress?.SetPaused(paused);overlay?.SetGameVisualPause(paused);MayFinder?.Widgets.SetGamePaused(paused);
    }
    // Where live wallpapers rest for a game: its own screen, or every screen while the Gaming mode is on.
    // Unlike GameForegroundPaused, a film in full screen doesn't count.
    private Rectangle? WallpaperGameScreen()
    {
        if(GameBoost?.Boost.Active==true)return Rectangle.Empty;
        var visible=VisibilityCoordinator.For(this).Current;
        if(!visible.Eligible||!visible.Game)return null;
        return System.Windows.Forms.Screen.AllScreens.FirstOrDefault(screen=>screen.DeviceName==visible.Monitor)?.Bounds??Rectangle.Empty;
    }
}
