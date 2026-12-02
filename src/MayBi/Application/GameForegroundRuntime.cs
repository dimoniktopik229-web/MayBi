namespace MayBi;

public sealed partial class App
{
    internal bool GameForegroundPaused {get;private set;}
    internal void SetGameForegroundPaused(bool paused)
    {
        if(GameForegroundPaused==paused){MayFinder?.Widgets.SetGamePaused(paused);return;}GameForegroundPaused=paused;
        if(Audio!=null)Audio.SpectrumEnabled=!paused&&Settings.WaveformSource=="Spectrum";
        AmbientAudio?.Reconcile();overlay?.SetGameVisualPause(paused);MayFinder?.Widgets.SetGamePaused(paused);
    }
}
