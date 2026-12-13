using System.Windows;
namespace MayBi;
public sealed partial class App
{
    private bool appearanceInitialized,applyingAppearance;
    private void ApplyAppearance()
    {
        if(!appearanceInitialized){appearanceInitialized=true;ThemeInk.Register();ThemeInk.Changed+=AppearanceChanged;WallpaperTint.Changed+=WallpaperTintChanged;WallpaperTint.Refresh();}
        applyingAppearance=true;
        try{ThemeInk.Configure(Settings);}finally{applyingAppearance=false;}
        UI.ResourceBrush("MenuAccent",Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.LiveAccentBrush(ThemeSurface.Menus,Settings));
        UI.ApplyControlTheme(Settings);
    }
    // The wallpaper palette follows the desktop image; refresh only when it is in use.
    private void WallpaperTintChanged()
    {
        if(Settings.MayFinderStyle=="Glass"&&Settings.GlassPalette=="Wallpaper")AppearanceChanged();
    }
    private void AppearanceChanged()
    {
        UI.ResourceBrush("MenuAccent",Accessibility.HighContrast?SystemColors.HighlightBrush:ThemePalette.LiveAccentBrush(ThemeSurface.Menus,Settings));
        UI.ApplyControlTheme(Settings);
        // A Windows mode change uses the same update path as a style selection,
        // without changing or saving the person's chosen System preference.
        if(!applyingAppearance){AssistantOrb.ApplyLivePetSettings(Settings);SettingsChanged?.Invoke();PublishUpdate(RuntimeChange.Settings);}
    }
}
