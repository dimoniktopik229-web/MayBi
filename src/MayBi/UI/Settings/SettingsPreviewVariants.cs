using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// A pack as settings of its own, so its thumbnail and preview are painted by the real parts.
public sealed partial class SettingsWindow
{
    private Settings PackSettings(AppearancePack pack)=>new()
    {
        MayFinderStyle=pack.Style,GlassPalette=pack.Palette,GlassTintColor=pack.Tint,GlassTintStrength=pack.TintStrength,
        GlassOpacity=pack.GlassOpacity,GlassStrength=pack.GlassStrength,Radius=pack.CornerRadius,
        UiAccent=pack.UiAccent,SurfaceAccents=AppearancePackPolicy.PaletteOverrides(pack),Background=pack.IslandColor,CollapsedSameColor=pack.SameColor,CollapsedBackground=pack.CollapsedColor,
        CollapsedOpacity=pack.CollapsedOpacity,BoldMediaTitle=pack.BoldMediaTitle,BoldHeadings=pack.BoldHeadings,
        MayDockLibraryIconShape=pack.IconShape,MayDockLibraryShadow=pack.IconShadow,MayDockLibraryLabelSize=pack.LibraryLabelSize,
        Preset=Draft.Preset,SettingsMaterial=Draft.SettingsMaterial
    };
}
