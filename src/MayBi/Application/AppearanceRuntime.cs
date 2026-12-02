using System.Windows;
namespace MayBi;
public sealed partial class App
{
    private bool appearanceInitialized,applyingAppearance;
    private void ApplyAppearance()
    {
        if(!appearanceInitialized){appearanceInitialized=true;ThemeInk.Register();ThemeInk.Changed+=AppearanceChanged;}
        applyingAppearance=true;
        try{ThemeInk.Configure(Settings);}finally{applyingAppearance=false;}
        UI.ApplyControlTheme(Settings);
    }
    private void AppearanceChanged()
    {
        UI.ApplyControlTheme(Settings);
        // A Windows mode change uses the same update path as a style selection,
        // without changing or saving the person's chosen System preference.
        if(!applyingAppearance){AssistantOrb.ApplyLivePetSettings(Settings);SettingsChanged?.Invoke();PublishUpdate(RuntimeChange.Settings);}
    }
}
