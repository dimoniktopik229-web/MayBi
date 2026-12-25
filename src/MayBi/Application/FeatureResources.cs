using System.Linq;
namespace MayBi;
public partial class App
{
    private bool MediaFeaturesWanted=>Settings.MediaIntegrationEnabled &&
        (Settings.Widgets.Any(w=>w.Enabled && w.Id=="media") || HoverPagePolicy.Pages(Settings).Contains("media") ||
         Settings.CustomIslandWidgets.Any(w=>w.Enabled && w.Blocks.Contains("music")) ||
         Settings.WallpaperLiveLockEnabled && Settings.WallpaperLiveLockClock!="Classic" && (Settings.WallpaperLiveLockMusic || Settings.WallpaperLiveLockClock=="Capsule") ||
         Settings.TrackColorsEnabled ||
         Settings.WallpaperEnabled && Settings.WallpaperSceneMusic && Settings.WallpaperAssignments.Any(a=>a.NativeSceneApproved) ||
         Settings.FrameGlowEnabled && (Settings.FrameGlowMusic || Settings.FrameGlowColorSource=="Music"));
}
