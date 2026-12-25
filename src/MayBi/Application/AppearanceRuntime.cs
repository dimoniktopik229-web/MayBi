using System;
using System.Windows;
using System.Windows.Threading;
namespace MayBi;
public sealed partial class App
{
    private bool appearanceInitialized,applyingAppearance;
    private SlicedUpdate? appearanceUpdate;
    private void ApplyAppearance()
    {
        if(!appearanceInitialized){appearanceInitialized=true;ThemeInk.Register();GlassTip.Register();ThemeInk.Changed+=AppearanceChanged;WallpaperTint.Changed+=WallpaperTintChanged;WallpaperTint.Refresh();}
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
        // Dozens of windows listen, so they repaint in turns and the animations keep running.
        if(!applyingAppearance){AssistantOrb.ApplyLivePetSettings(Settings);(appearanceUpdate??=new(()=>SettingsChanged?.GetInvocationList()??[],()=>PublishUpdate(RuntimeChange.Settings),
            next=>Dispatcher.BeginInvoke(DispatcherPriority.Background,next),()=>Environment.TickCount64)).Start();}
    }
}
