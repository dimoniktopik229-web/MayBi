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
        [nameof(Settings.PetEyesFollowEvents)]="Eyes change color with events",[nameof(Settings.PetScreenCounts)]="What Spark’s screen shows",[nameof(Settings.PetScreenWeather)]="Weather on Spark’s screen",[nameof(Settings.PetScreenForecast)]="What to show¦spark weather",[nameof(Settings.PetScreenWeatherOften)]="How often¦spark weather",
        [nameof(Settings.HoverPeek)]="Preview on hover",
        [nameof(Settings.TwoStageHover)]="Two-stage reveal",
        [nameof(Settings.HoverDelayMs)]="Hover delay",
        [nameof(Settings.HideMaximized)]="Tuck above maximized apps",
        [nameof(Settings.StartPlace)]="Where Start opens",[nameof(Settings.StartKind)]="Whose Start opens",[nameof(Settings.StartSide)]="Edge of the Start handle",[nameof(Settings.StartSideAt)]="Place of the Start handle",[nameof(Settings.StartWindowsAlign)]="Place of Windows Start",[nameof(Settings.StartSearchBeside)]="Search beside the Start icon",[nameof(Settings.StartSearchClips)]="Find copied texts",[nameof(Settings.StartSearchAi)]="Ask May Ai from the search",
        [nameof(Settings.MayFinderSmartClear)]="Glass under a maximized window",[nameof(Settings.MayFinderWindowButtons)]="Window buttons on the strip",[nameof(Settings.MayFinderGestures)]="Gestures on the empty strip",[nameof(Settings.MayFinderAllScreens)]="Screens of the strip",[nameof(Settings.StartMenuIconBefore)]="Start icon before the white one",
        [nameof(Settings.MayFinderLayout)]="MayFinder style",[nameof(Settings.MayFinderCapsuleTransparency)]="Capsule transparency",[nameof(Settings.MayFinderStrips)]="MayFinder strips",[nameof(Settings.MayFinderStripItems)]="MayFinder strip items",
        [nameof(Settings.MayFinderStripOrder)]="MayFinder strip order",[nameof(Settings.MayFinderWingsGrow)]="Unfold the wings under the pointer",[nameof(Settings.MayFinderPlatesJoin)]="Join the plates into a line",
        [nameof(Settings.StartNameLines)]="Long names",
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
        ["WallpaperRecent"]="Recent wallpapers",["WallpaperEnabled"]="Wallpapers",["WallpaperSceneResolution"]="Scene resolution¦wallpaper",["WallpaperLiveLockEnabled"]="Live lock screen",["WallpaperLiveLockClock"]="How the clock looks¦lock",["WallpaperLiveLockDate"]="Date¦lock",["WallpaperLiveLockWeather"]="Weather¦lock",["WallpaperLiveLockMusic"]="Music¦lock",["WallpaperLiveLockEvent"]="Event¦lock",["WallpaperLiveLockHint"]="Key hint¦lock",["WallpaperLiveLockIdleMinutes"]="Show after inactivity",["WallpaperLiveLockSyncFrame"]="Use the current frame on the Windows lock screen",["WallpaperLockModFeed"]="Send wallpaper to the lock screen mod",["WallpaperLibrary"]="Wallpaper library",["WallpaperAssignments"]="Wallpaper displays",["WallpaperQuality"]="Wallpaper quality",["WallpaperFps"]="Wallpaper scene FPS",["WallpaperPauseFullscreen"]="Pause wallpapers in fullscreen",["WallpaperPauseMaximized"]="Pause wallpapers with maximized windows",["WallpaperPauseBattery"]="Pause wallpapers on battery",["WallpaperPausePerMonitor"]="Pause wallpapers per display",["WallpaperParallaxEnabled"]="Parallax for image wallpapers",["WallpaperParallaxStyle"]="Parallax style",["WallpaperParallaxStrength"]="Parallax strength",["WallpaperParallaxSmoothness"]="Parallax smoothness",["WallpaperParallaxInvert"]="Reverse parallax direction",["WallpaperSceneMusic"]="Move wallpapers with music",["WallpaperSceneMouse"]="Clicks on wallpapers",["WallpaperParallaxPauseBattery"]="Pause parallax on battery power",["WallpaperEnginePath"]="Wallpaper Engine",["WallpaperSceneHostPath"]="Scene playback in MayBi",["WallpaperSceneAssetsPath"]="Choose optional scene assets folder…",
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
        ["MayDockIconSize"]="Dock icon size",["MayDockSpacing"]="Dock icon spacing",["MayDockDisplayProfiles"]="Independent displays",["MayDockIndependentDisplays"]="Independent panels on every display",
        ["ExplorerStyleEnabled"]="MayBi styling for Windows Explorer",
        ["FileManagerProvider"]="File manager",
        ["ExplorerReplacementEnabled"]="Use the selected file manager in Windows",
        ["CapsuleLeftOrder"]="Left capsule content order",["MayFinderLeftSlot"]="Left capsule content",["MayFinderTrafficEnabled"]="Left capsule",["MayFinderRightCapsuleEnabled"]="Show right capsule",
        ["CapsuleLeftClick"]="Left capsule click",["CapsuleLeftDoubleClick"]="Left capsule double click",["CapsuleLeftWheel"]="Left capsule wheel",
        ["ActivityKindOrder"]="Activity priority",["ActivityEnabledKinds"]="Visible activity types",["CapsuleAmbient"]="Capsule lighting",["CapsuleShape"]="Capsule shape",["TimerLook"]="Timer look",["CapsuleAppear"]="Capsule entrance",["CapsuleAppearMs"]="Capsule entrance time",["CapsuleWheel"]="Scroll capsules with the wheel",["CapsuleMove"]="Move capsules with the mouse",["CapsuleSnap"]="Stick back to the island",["CapsuleGap"]="Distance from the island",["LiquidGlass"]="Glass lens effect",["LiquidGlassDock"]="Lens effect on MayDock",["LiquidGlassIsland"]="Lens effect on the island",["LiquidGlassCapsules"]="Lens effect on capsules",["LiquidGlassFinder"]="Lens effect on panels and widgets",["LiquidGlassStrength"]="Lens strength",["LiquidGlassTint"]="Tint over the lens",["CapsulePositions"]="Capsule positions",["ActivityDoubleClick"]="Activity capsule double click",["ContentPlaces"]="Where content shows",
        ["AmbientStrength"]="Light brightness",["AutoCheckUpdates"]="Automatic update checks",
        ["MayStageLivePreviews"]="Enable live stage previews",["MayStageEdge"]="MayStage side",["MayStageEnabled"]="Enable MayStage",
        ["MayStageCardStyle"]="Stage card style",["MayStageHighlightActive"]="Highlight the window in front",["MayStageTitlesOnHover"]="Show titles on hover",
        ["MayStageOrder"]="Stage order",["MayStageArrange"]="Arrange opened windows",["MayStageArrangeGap"]="Space around windows",["MayStageMiddleClick"]="Middle click on a preview",
        ["AutoDownloadUpdates"]="Automatic update downloads",["AutoInstallMayBiUpdates"]="Automatic MayBi updates",["MayBiUpdateChannel"]="Which versions to get¦updates",["Width"]="Closed dock width",
        ["Height"]="Closed dock height",["TuckEdge"]="Tucked edge height",["Widgets"]="Widgets & order",
        ["StatusTabEnabled"]="Show Status tab",
        ["MayFinderMonitoringDirection"]="Mini-widget direction",["MayFinderMonitoringJoined"]="Shared glass background",
        ["Clock24Hour"]="24-hour clock",["ClockSeconds"]="Show seconds in Status",["ShowDate"]="Show date",
        ["HoverViews"]="Hover pages",["Tools"]="Tools & order",["Shortcuts"]="Shortcuts",
        ["AlbumAccent"]="Color from album artwork",["BoldHeadings"]="Bold panel and tool headings",["BoldMediaTitle"]="Bold media titles",
        ["CapturePreset"]="What the recording is for¦capture",["CapturePresets"]="Ready sets¦capture",["CaptureMaximumHeight"]="Resolution¦capture",
        ["CaptureRecording720p"]="Resolution¦capture",["CaptureMicrophoneMode"]="Microphone volume¦capture",["CaptureMicrophoneVolume"]="Level¦capture",
        ["CaptureQuality"]="Picture quality¦capture",["CaptureRecordingAutoSave"]="Save without asking¦capture",["SelectedTextEnabled"]="Buttons over the selected text",["WindowZonesEnabled"]="Zones while dragging",["MonitorSensors"]="Sensors in the island",["MonitorSeconds"]="Refresh readings",["WindowZoneLayout"]="How to split the screen",["RunDialogKind"]="Which window to open",["HotCornersEnabled"]="Hot corners",["HotCornerDelayMs"]="How long to hold the mouse",["HotCornerTrigger"]="When it fires¦corners",["HotCornerEffect"]="How it answers¦corners",["HotCornerSize"]="Corner size",["HotCornersPerMonitor"]="Own corners on each monitor",["AdminWindowsEnabled"]="Work with administrator windows too",["CaptureRecordingCountdown"]="Countdown before recording¦capture",
        ["CaptureRecordingFps"]="Frames per second¦capture",["CaptureFormat"]="Record into¦capture",["CaptureGifFps"]="Frames per second¦capture",["CaptureCodec"]="Compression¦capture",["CaptureRecordingMicrophone"]="Microphone¦capture",["CaptureRecordingPointer"]="Show the pointer and clicks¦capture",
        ["CaptureRecordingReserveMiB"]="Keep free on the disk¦capture",["CaptureRecordingSystemAudio"]="Computer sound¦capture",["CaptureRecordingWarningMinutes"]="Warn in advance¦capture",
        ["CaptureSourceKind"]="What to record¦capture",["ClipboardHistory"]="Remember what is copied¦clipboard",["ClipboardKeepCount"]="How much to remember¦clipboard",
        ["ClipboardKeepImages"]="Pictures too¦clipboard",["ClipboardSkipPasswords"]="Passwords¦clipboard",["ClipboardExcludedApps"]="From these programs¦clipboard",
        ["CollapsedSameColor"]="Use same color for both states",["CursorShadow"]="Soft shadow",["CursorTrailEnabled"]="Show a trail behind the pointer",
        ["CursorTrailHideFromCapture"]="Hide the trail from screenshots and screen sharing",["CursorTrailPauseBattery"]="Pause on battery power",["CursorTrailPauseFullscreen"]="Pause in full-screen apps",
        ["CursorTrailPauseGames"]="Pause during games and in Gaming mode",["DesktopEffect"]="What falls on the desktop¦effects",["DesktopEffectIntensity"]="How many particles¦effects",
        ["DesktopEffectSize"]="Size¦effects",["DesktopEffectSpeed"]="Speed¦effects",["DesktopEffectWind"]="Wind¦effects",["DesktopEffectParticleStyle"]="How snow and rain look¦effects",["DesktopEffectSettle"]="Snow settles on windows and the dock¦effects",
        ["DesktopEffectPauseFullscreen"]="Pause the effect in full-screen programs",["DesktopEffectPauseGames"]="Pause the effect during games and in Gaming mode",["DesktopEffectPauseBattery"]="Pause the effect on battery power",
        ["DesktopEffectPauseMaximized"]="Pause the effect under a maximized window",["DockAttentionBounce"]="Bounce when an app needs attention",["DockNotificationBadges"]="Notification counts on icons",
        ["FloatingNoteAutoHide"]="Auto-hide floating notes",["FloatingNoteEnabled"]="Notes on the desktop¦tools",["FloatingNoteSnapToGrid"]="Align notes to widget grid",
        ["FocusDimAllDisplays"]="Dim other displays too",["FocusDimEnabled"]="Dim everything except the active window",["FocusDimHideFromCapture"]="Hide the shade from screenshots and screen sharing",
        ["FocusDimHotkeyEnabled"]="Switch dimming with a shortcut",["FocusDimPauseFullscreen"]="Pause dimming in full-screen apps",["FocusDimPauseGames"]="Pause dimming during games and in Gaming mode",
        ["ClosedMediaIcon"]="Icon beside it¦music",["ClosedMediaContent"]="What shows while music plays¦music",["MediaFollowsPlayback"]="Go to the one that started last¦music",
        ["ExcludeBrowserMedia"]="Browser¦music",["HiddenMediaApps"]="Whose music to show¦music",["WaveformSource"]="What the wave shows¦wave",["WaveformSensitivity"]="Sensitivity¦wave",
        ["WaveformIdleMotion"]="Move a little in quiet parts¦wave",["LyricsEnabled"]="Show the words with the music¦lyrics",["LyricsAnimation"]="How the words move¦lyrics",
        ["LyricsTextMode"]="Japanese songs¦lyrics",["LyricsOffset"]="Shift the lyrics¦lyrics",["ReactiveFeedback"]="All hints about volume and devices¦music",
        ["VolumeFeedback"]="Volume above windows¦music",["VolumeIndicatorStyle"]="Look of the volume above windows¦music",["BrightnessFeedback"]="Screen brightness¦music",
        ["FrameGlowExcludedApps"]="In these programs too¦frameglow",["HighlightPinnedWindows"]="Mark on pinned windows",["HoverFollowsWidgets"]="The same tabs on hover¦content",
        ["LiveActivity"]="Live activity · audio, progress & focus breathing",["LocalActivityHistory"]="Remember actions in MayBi¦history",["LocalActivityRetentionDays"]="Keep the actions¦history",
        ["LocalAppUsageHistory"]="Count the time in programs¦history",["MayFinderStyle"]="Look¦finder",["MusicDuckingApps"]="What gets quieter¦tools",
        ["MusicDuckingEnabled"]="Make the music quieter when you speak¦tools",["MusicDuckingPercent"]="Music volume meanwhile¦tools",["MusicDuckingTransitionMs"]="Smooth transition¦tools",
        ["NotificationHistoryRetentionDays"]="Keep the notifications¦history",["PersistNotificationHistory"]="Remember notifications¦history",["PhoneTransferExpiryMinutes"]="The link lives¦tools",
        ["ReduceMotion"]="Less motion¦row",["SettingsWheelZoom"]="Zoom with Ctrl and mouse wheel",["SettingsContentScale"]="Content scale",
        ["SettingsWindowTransparency"]="Window transparency",["UiSoundClick"]="Button press¦sound",["UiSoundFollowQuiet"]="During quiet hours¦sound",
        ["UiSoundPack"]="Sounds of presses and events¦sound",["UiSoundPauseGames"]="In games and Gaming mode¦sound",["UiSoundVolume"]="Overall volume¦sound",
        ["WallpaperPauseBusy"]="When the computer is busy¦wallpaper",["WallpaperPauseLocked"]="When Windows is locked¦wallpaper",["WallpaperRotate"]="How wallpapers change¦wallpaper",
        ["WallpaperRotateMinutes"]="Change every¦wallpaper",["WallpaperRotatePauseGames"]="Do not change during games¦wallpaper",["WallpaperRotateShuffle"]="In random order¦wallpaper",
        ["WallpaperShowTypeBadges"]="The “live” mark on cards¦wallpaper",["WindowMotionPauseFullscreen"]="Keep windows still in full-screen apps",["WindowMotionPauseGames"]="Keep windows still during games",
        ["WindowMotionPauseBattery"]="Keep windows still on battery power",
        ["ExternalNotifications"]="Notifications of other programs in MayBi¦notices",["ExternalNotificationPopup"]="Message¦notices",["ExternalNotificationText"]="Show the text of the message¦notices",["ExternalNotificationQuietHours"]="Other programs in quiet hours¦quiet",
        ["ExternalNotificationMergeMinutes"]="Merge the same ones¦notices",["ExternalNotificationMuted"]="Every program has its place¦notices",["ExternalNotificationPlaces"]="Every program has its place¦notices",["CountdownSound"]="Sound of the timer and focus¦notices",
        ["CountdownSoundVolume"]="Loudness of the timer and focus¦notices",["CountdownSoundFile"]="Own sound¦notices",["QuietStart"]="Quiet hours time¦notices",["QuietEnd"]="Quiet hours time¦notices",
        ["NotificationsSnoozedUntil"]="Do not disturb¦quiet",["NotificationDelivery"]="Pop-ups of MayBi¦notices",["NotifyFocus"]="Focus finished¦notices",["NotifyDownloads"]="Download ready¦notices",
        ["NotifyUpdates"]="MayBi update¦notices",["NotifyFailures"]="Error¦notices",["NotifyEvents"]="Calendar events¦notices",["NoticeLook"]="What a notification looks like¦notices",
        ["NoticePlaces"]="Where to show¦notices",["NoticeQueue"]="Several at once¦notices",["ProgressSteam"]="Steam downloads and updates",["ProgressBrowser"]="Browser downloads",
        ["ProgressCopy"]="Copying and moving in Explorer",["SmartDiskWarnings"]="Low space¦warnings",["SmartRamWarnings"]="Memory is low¦warnings",["SmartHungWarnings"]="A program hung¦warnings",
        ["SmartDiskFreeGb"]="Free on the disk¦warnings",["SmartRamPercent"]="Memory in use¦warnings",["SmartHungSeconds"]="Does not respond¦warnings",["SmartWarningCooldownMinutes"]="Repeat no more often than¦warnings",
        ["SmartWarningsFollowQuiet"]="Stay silent in quiet hours¦warnings",
        ["Performance"]="Animation performance",["WallpaperPlaylists"]="Playlists¦wallpaper",["WallpaperPlaylist"]="Which wallpapers to use¦wallpaper",["AutoStart"]="Start with Windows",["SettingsShowAll"]="Show all settings"
    };
    internal static string Label(string key)=>Labels.GetValueOrDefault(key)??Regex.Replace(key,"(?<=[a-z0-9])([A-Z])"," $1");
    internal static string Describe(JsonElement before,Settings settings)=>Describe(before,JsonSerializer.SerializeToElement(settings));
    internal static string Describe(JsonElement before,JsonElement after)
    {
        var changes=new List<string>();int unnamed=0;
        foreach(var property in after.EnumerateObject())
        {
            if(before.TryGetProperty(property.Name,out var old) && old.GetRawText()==property.Value.GetRawText())continue;
            string label=Label(property.Name);
            // A raw setting name in English is worse than nothing: it is only counted in "+N more".
            if(Localization.DisplayCulture.TwoLetterISOLanguageName!="en"&&Localization.Text(label)==label){unnamed++;continue;}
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
        int more=changes.Count-Math.Min(3,changes.Count)+unnamed;
        return changes.Count==0?Localization.Text("Saved on this device."):Localization.Text("Saved · ")+string.Join(" · ",changes.Take(3))+(more>0?Localization.Format(" · +{0} more",more):"");
    }
}
