namespace MayBi;

// One-press actions shared by the menus.
public sealed partial class App
{
    internal bool GameModeOn=>Settings.EcoMode&&Settings.HideFullscreen;
    internal void ToggleGameMode()
    {
        bool on=!GameModeOn;Settings.EcoMode=Settings.GameBoostEnabled=on;if(on)Settings.HideFullscreen=true;
        ChangeSettings();Notify(Localization.Text("Game mode"),Localization.Text(on?"On":"Off"));
    }
}
