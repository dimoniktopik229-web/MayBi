using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MayBi;

// Generate feedback from the preferences actually saved, including custom controls.
// Never include file paths, locations, shortcuts or other free-form user content.
internal static class SettingsChangeFeedback
{
    private static readonly Dictionary<string,string> Labels=new()
    {
        [nameof(Settings.HomePinnedSettings)]="Pinned settings",
        [nameof(Settings.HoverPeek)]="Preview on hover",
        [nameof(Settings.TwoStageHover)]="Two-stage reveal",
        [nameof(Settings.HoverDelayMs)]="Hover delay",
        [nameof(Settings.HideMaximized)]="Tuck above maximized apps",
        [nameof(Settings.StartPlace)]="Where Start opens",[nameof(Settings.StartNameLines)]="Long names",
        [nameof(Settings.StartShowGreeting)]="Show greeting and date",
        [nameof(Settings.StartShowPinned)]="Show pinned apps",
        [nameof(Settings.StartBackgroundDim)]="Dim background (%)",
        [nameof(Settings.MayDockSharedAppIcons)]="Unified Dock and library icons",
        [nameof(Settings.MayDockLibraryShowNames)]="Show application names in library",
        [nameof(Settings.MayDockLibraryIconSize)]="Library icon size",
        [nameof(Settings.MayDockLibraryDim)]="Library wallpaper dimming",
        [nameof(Settings.MayFinderControlsAutoHide)]="Automatically hide MayFinder controls",
        [nameof(Settings.MayFinderLeftCapsuleAutoHide)]="Automatically hide the left capsule",
        [nameof(Settings.GlassStrength)]="Glass intensity",
        [nameof(Settings.ReduceMotion)]="Reduce motion",
        [nameof(Settings.BoldHeadings)]="Bold panel and tool headings",
        [nameof(Settings.QuietHours)]="Scheduled quiet hours",
        [nameof(Settings.NotifyTimer)]="Timer finished",
        [nameof(Settings.NotificationSeconds)]="Notification display time",
        [nameof(Settings.NotificationAnimation)]="Notification animation",
        ["VolumeIndicatorStyle"]="Volume indicator style",["ReplaceSystemVolumeKeys"]="Use MayBi for standard volume keys",
        ["MonitoringIntervalSeconds"]="Global interval",["MonitoringCpuIntervalSeconds"]="CPU interval",["MonitoringRamIntervalSeconds"]="RAM interval",["MonitoringGpuIntervalSeconds"]="GPU interval",["MonitoringNetworkIntervalSeconds"]="Network interval",["MonitoringDiskIntervalSeconds"]="Disk interval",
        ["EcoMode"]="Economy mode",["InterfaceRenderMode"]="Interface rendering",["StartContentMode"]="Start menu content",["StartContentEnabled"]="Show menu content section",["StartRecommendedRows"]="Recommended rows",["StartRecommendedApps"]="Show apps in menu content",["StartRecommendedFiles"]="Show files in menu content",
        ["WallpaperEnabled"]="Wallpapers",["WallpaperLiveLockEnabled"]="Live lock screen",["WallpaperLiveLockIdleMinutes"]="Show after inactivity",["WallpaperLiveLockSyncFrame"]="Use the current frame on the Windows lock screen",["WallpaperLockModFeed"]="Send wallpaper to the lock screen mod",["WallpaperLibrary"]="Wallpaper library",["WallpaperAssignments"]="Wallpaper displays",["WallpaperRecent"]="Recent wallpapers",["WallpaperQuality"]="Wallpaper quality",["WallpaperFps"]="Wallpaper scene FPS",["WallpaperPauseFullscreen"]="Pause wallpapers in fullscreen",["WallpaperPauseMaximized"]="Pause wallpapers with maximized windows",["WallpaperPauseBattery"]="Pause wallpapers on battery",["WallpaperPausePerMonitor"]="Pause wallpapers per display",["WallpaperParallaxEnabled"]="Parallax for image wallpapers",["WallpaperParallaxStyle"]="Parallax style",["WallpaperParallaxStrength"]="Parallax strength",["WallpaperParallaxSmoothness"]="Parallax smoothness",["WallpaperParallaxInvert"]="Reverse parallax direction",["WallpaperParallaxPauseBattery"]="Pause parallax on battery power",["WallpaperEnginePath"]="Wallpaper Engine",["WallpaperSceneHostPath"]="Scene playback in MayBi",["WallpaperSceneAssetsPath"]="Choose optional scene assets folder…",
        ["FrameGlowEnabled"]="Frame glow",["FrameGlowPreset"]="Glow style",["FrameGlowForm"]="Glow view",["FrameGlowColorSource"]="Glow colors",["FrameGlowColor1"]="First color",["FrameGlowColor2"]="Second color",
        ["FrameGlowEdge"]="Top edge",["FrameGlowIsland"]="Island",["FrameGlowLeftCapsule"]="Left capsule",["FrameGlowRightCapsule"]="Right capsule",["FrameGlowActivities"]="Activity capsule",
        ["FrameGlowEdgeSpan"]="Edge length",["FrameGlowBrightness"]="Glow brightness",["FrameGlowSize"]="Glow size",["FrameGlowLine"]="Bright line at the edge",["FrameGlowSpeed"]="Glow speed",
        ["FrameGlowMusic"]="Breathe with the music",["FrameGlowFrameRate"]="Glow smoothness",["FrameGlowPauseGames"]="Hide during games and in Gaming mode",["FrameGlowPauseFullscreen"]="Hide in full-screen apps",
        ["FrameGlowStillOnBattery"]="Stand still on battery power",["FrameGlowHideFromCapture"]="Hide the glow from screenshots and screen sharing",
        ["WindowMotionEnabled"]="Soft windows when you drag them",["WindowMotionStyle"]="Motion",["WindowMotionStrength"]="Motion strength",["WindowMotionBounce"]="Springiness",["WindowMotionEdgeBounce"]="Bounce off the screen edges",
        ["CoverAmbient"]="Ambient light",["ClosedAmbient"]="Light on the compact island",["AmbientScope"]="Light coverage",["AmbientColorSource"]="Light color source",
        ["AmbientWidgets"]="Selected widgets",["AmbientPalette"]="Album colors",["AmbientCustomColor"]="Custom light color",["AmbientSecondaryColor"]="Second light color",
        ["AmbientDirection"]="Light direction",["AmbientBalance"]="Two-color balance",["AmbientHeight"]="Light reach",["AmbientSoftness"]="Light softness",
        ["AmbientSpread"]="Light spread",["AmbientAudioResponse"]="React to music",["AmbientSensitivity"]="Light sensitivity",["AmbientMotion"]="Light movement",
        ["WindowsTaskbarHideEnabled"]="Allow hiding Windows taskbars",["MayDockRespectTaskbar"]="Keep clear of Windows taskbar",["StartMenuWinKey"]="Win opens MayBi Start",
        ["ExplorerStyleEnabled"]="MayBi styling for Windows Explorer",
        ["FileManagerProvider"]="File manager",
        ["ExplorerReplacementEnabled"]="Use the selected file manager in Windows",
        ["CapsuleLeftOrder"]="Left capsule content order",["MayFinderLeftSlot"]="Left capsule content",["MayFinderTrafficEnabled"]="Left capsule",["MayFinderRightCapsuleEnabled"]="Show right capsule",
        ["CapsuleLeftClick"]="Left capsule click",["CapsuleLeftDoubleClick"]="Left capsule double click",["CapsuleLeftWheel"]="Left capsule wheel",
        ["ActivityKindOrder"]="Activity priority",["ActivityEnabledKinds"]="Visible activity types",["CapsuleAmbient"]="Capsule lighting",["CapsuleShape"]="Capsule shape",["TimerLook"]="Timer look",["CapsuleAppear"]="Capsule entrance",["CapsuleAppearMs"]="Capsule entrance time",["CapsuleWheel"]="Scroll capsules with the wheel",["CapsuleMove"]="Move capsules with the mouse",["CapsuleSnap"]="Stick back to the island",["CapsuleGap"]="Distance from the island",["LiquidGlass"]="Glass lens effect",["LiquidGlassDock"]="Lens effect on MayDock",["LiquidGlassIsland"]="Lens effect on the island",["LiquidGlassCapsules"]="Lens effect on capsules",["LiquidGlassFinder"]="Lens effect on panels and widgets",["LiquidGlassStrength"]="Lens strength",["LiquidGlassTint"]="Tint over the lens",["CapsulePositions"]="Capsule positions",["ActivityDoubleClick"]="Activity capsule double click",
        ["AmbientStrength"]="Light brightness",["AutoCheckUpdates"]="Automatic update checks",
        ["MayStageLivePreviews"]="Enable live stage previews",["MayStageEdge"]="MayStage side",["MayStageEnabled"]="Enable MayStage",
        ["MayStageCardStyle"]="Stage card style",["MayStageHighlightActive"]="Highlight the window in front",["MayStageTitlesOnHover"]="Show titles on hover",
        ["MayStageOrder"]="Stage order",["MayStageArrange"]="Arrange opened windows",["MayStageArrangeGap"]="Space around windows",["MayStageMiddleClick"]="Middle click on a preview",
        ["AutoDownloadUpdates"]="Automatic update downloads",["AutoInstallMayBiUpdates"]="Automatic MayBi updates",["Width"]="Closed dock width",
        ["Height"]="Closed dock height",["TuckEdge"]="Tucked edge height",["Widgets"]="Widgets & order",
        ["StatusTabEnabled"]="Show Status tab",
        ["MayFinderMonitoringDirection"]="Mini-widget direction",["MayFinderMonitoringJoined"]="Shared glass background",
        ["Clock24Hour"]="24-hour clock",["ClockSeconds"]="Show seconds in Status",["ShowDate"]="Show date",
        ["HoverViews"]="Hover pages",["Tools"]="Tools & order",["Shortcuts"]="Shortcuts",
        ["Performance"]="Animation performance",["AutoStart"]="Start with Windows",["SettingsShowAll"]="Show all settings"
    };
    internal static string Describe(JsonElement before,Settings settings)=>Describe(before,JsonSerializer.SerializeToElement(settings));
    internal static string Describe(JsonElement before,JsonElement after)
    {
        var changes=new List<string>();
        foreach(var property in after.EnumerateObject())
        {
            if(before.TryGetProperty(property.Name,out var old) && old.GetRawText()==property.Value.GetRawText())continue;
            string label=Labels.GetValueOrDefault(property.Name)??Regex.Replace(property.Name,"(?<=[a-z0-9])([A-Z])"," $1");
            string value=property.Value.ValueKind switch
            {
                JsonValueKind.True=>Localization.Text("On"),JsonValueKind.False=>Localization.Text("Off"),
                JsonValueKind.Number when property.Name is "AmbientStrength" or "AmbientSpread" or "AmbientHeight" or "AmbientBalance" or "AmbientSoftness" or "AmbientSensitivity" =>
                    (property.Value.GetDouble()*100).ToString("0",Localization.DisplayCulture)+"%",
                JsonValueKind.Number=>property.Value.GetRawText(),
                _=>""
            };
            changes.Add(value.Length>0?Localization.Text(label)+": "+value:Localization.Format("{0} updated",Localization.Text(label)));
        }
        return changes.Count==0?Localization.Text("Saved on this device."):Localization.Text("Saved · ")+string.Join(" · ",changes.Take(3))+(changes.Count>3?Localization.Format(" · +{0} more",changes.Count-3):"");
    }
}
