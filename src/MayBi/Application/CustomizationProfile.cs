using System;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class CustomizationProfile
{
    internal static readonly string[] CustomizationKeys={nameof(Settings.HomePinnedSettings),"CursorStyle","CursorPalette","CursorSize","CursorShadow","CursorTrailEnabled","CursorTrailPreset","CursorTrailColor","CursorTrailLength","CursorTrailSize","CursorTrailOpacity","CursorTrailDensity","CursorTrailClick","CursorTrailFrameRate","CursorTrailPauseGames","CursorTrailPauseFullscreen","CursorTrailPauseBattery","CursorTrailHideFromCapture","ContextMenuStyle","DesktopEffect","DesktopEffectIntensity","DesktopEffectSpeed","DesktopEffectSize","DesktopEffectWind","DesktopEffectPauseCovered","DesktopEffectPauseBattery","DesktopEffectPauseGames","PetCharacter","PetProfiles","PetSparkFollowPointer","PetSparkIdleMotion","PetBodyColor","PetEditorHat","PetEditorMood","PetEditorReduceMotion","ActivityKindOrder","ActivityEnabledKinds","ActivityDoubleClick","CapsuleLeftOrder","CapsuleLeftClick","CapsuleLeftDoubleClick","CapsuleLeftWheel","SmartDiskWarnings","SmartRamWarnings","SmartHungWarnings","SmartDiskFreeGb","SmartRamPercent","SmartHungSeconds","SmartWarningCooldownMinutes","CaptureRecordingFolder","CaptureRecordingAutoSave","CaptureRecording720p","CaptureRecordingFps","CaptureRecordingCountdown","CaptureRecordingSystemAudio","CaptureRecordingMicrophone","CaptureOcrLanguage","FloatingNoteEnabled","FloatingNoteAutoHide","FloatingNoteSnapToGrid","MusicDuckingEnabled","MusicDuckingPercent","MusicDuckingTransitionMs","MusicDuckingApps","PhoneTransferExpiryMinutes","MayFinderLeftCapsuleWidth","MayFinderLeftCapsuleHeight","MayFinderRightCapsuleEnabled","MayFinderRightCapsuleWidth","MayFinderRightCapsuleHeight","WallpaperRotate","WallpaperRotateMinutes","WallpaperRotateFavorites","WallpaperRotateShuffle","WallpaperRotatePauseGames","WallpaperPauseFullscreen","WallpaperPauseMaximized","WallpaperPauseBattery","WallpaperPauseBusy","WallpaperPausePerMonitor","WallpaperParallaxEnabled","WallpaperParallaxStyle","WallpaperParallaxStrength","WallpaperParallaxSmoothness","WallpaperParallaxInvert","WallpaperParallaxPauseBattery","MonitoringIntervalSeconds","MonitoringCpuIntervalSeconds","MonitoringRamIntervalSeconds","MonitoringGpuIntervalSeconds","MonitoringNetworkIntervalSeconds","MonitoringDiskIntervalSeconds","EcoMode","InterfaceRenderMode","StartContentMode","StartContentEnabled","StartRecommendedRows","StartRecommendedApps","StartRecommendedFiles","PetLiveReactions","PetRareReactions","PetReactionChance","PetReactionCooldownSeconds","PowerTimerAppearance","HoverFollowsWidgets","FollowMonitorAnimation","FollowMonitorDuration","DockUnlocked","PanelAutoHeight","BrowserMediaPreviews","WaveformSource","WaveformSensitivity","LyricsAnimation","LyricsTextMode","LyricsOffset","HideFullscreen","HideMaximized","AlwaysTucked","TuckEdge","Preset","Width","Height","Radius","Top","Horizontal","DockEdge","DockVertical","DockInset","Monitor","DisplayMode","Background","CollapsedSameColor","CollapsedBackground","CollapsedOpacity","MayFinderStyle","ClosedClockPosition","MediaFollowsPlayback","ExcludeBrowserMedia","Accent","Opacity","SettingsMaterial","GlassStyle","GlassStrength","GlassOpacity","GlassPalette","GlassTintColor","GlassTintStrength","UiAccent","SurfaceAccents","ThemeMigrated","CoverAmbient","ClosedAmbient","AmbientStrength","AmbientSpread","AmbientMotion","AmbientScope","AmbientWidgets","AmbientColorSource","AmbientCustomColor","AmbientSecondaryColor","AmbientPalette","AmbientDirection","AmbientHeight","AmbientBalance","AmbientSoftness","AmbientAudioResponse","AmbientSensitivity","InteractionMotion","AlbumAccent","PanelWidth","PanelMaxHeight","PanelPadding","PanelScale","SectionGap","HoverWidth","HoverHeight","HoverDelayMs","HoverDetailDelayMs","SwipeDistance","HoverViews","Widgets","QuickAccessTiles","FunctionIcons","StatusTabEnabled","MayFinderMonitoringDirection","MayFinderMonitoringJoined","CompactLayout","HoverPeek","TwoStageHover","AnimationMs","ReduceMotion","LiveActivity","ClosedMediaIcon","ClosedMediaContent","Performance","WheelAction","MiddleAction","VolumeStep","Clock24Hour","ClockSeconds","ShowDate","MonitorNetwork","MonitorStorage","MonitorProcesses","CategoryStyle","PanelNavigationStyle","LaunchStyle","BoldMediaTitle","BoldHeadings","WaveformIdleMotion","VolumeFeedback","VolumeIndicatorStyle","BrightnessFeedback","PresetScheduleEnabled","PresetScheduleRules","PresetScheduleLastAppliedRule"};
    internal static string Export(Settings settings)
    {
        var values=CustomizationKeys.Concat(new[]{"DropReveal","DetachablePreviews","CoverGestures","ControlFill","ControlBorder","SelectionFill","PanelSwipe","Tools"}).ToDictionary(key=>key,key=>typeof(Settings).GetProperty(key)!.GetValue(settings));
        values[nameof(Settings.SurfaceAccents)]=ThemePalette.NormalizeOverrides(settings.SurfaceAccents);
        return JsonSerializer.Serialize(new{format="luma.layout.v1",values},new JsonSerializerOptions{WriteIndented=true});
    }
    internal static void Import(string source,Settings target)
    {
        if(source.Length>262144)throw new InvalidDataException("Layout file is too large.");
        using var document=JsonDocument.Parse(source);
        var root=document.RootElement;
        if(root.ValueKind!=JsonValueKind.Object || !root.TryGetProperty("format",out var format) || format.GetString()!="luma.layout.v1" || !root.TryGetProperty("values",out var values) || values.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Choose a MayBi layout file.");
        var allKeys=CustomizationKeys.Concat(new[]{"DropReveal","DetachablePreviews","CoverGestures","ControlFill","ControlBorder","SelectionFill","PanelSwipe","Tools"}).ToArray();
        var keys=allKeys.Where(key=>values.TryGetProperty(key,out _)).ToArray();if(keys.Length==0)throw new InvalidDataException("The layout has no customization values.");
        var incoming=JsonSerializer.Deserialize<Settings>(values.GetRawText())??throw new InvalidDataException("Layout is empty.");
        var candidate=JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(target))!;
        foreach(string key in keys){var property=typeof(Settings).GetProperty(key)!;property.SetValue(candidate,property.GetValue(incoming));}
        if(values.TryGetProperty(nameof(Settings.Accent),out _) && !values.TryGetProperty(nameof(Settings.SurfaceAccents),out _))
            ThemePalette.ImportLegacyAccent(candidate,candidate.Accent);
        candidate.ThemeMigrated=true;
        if(values.TryGetProperty("Monitor",out _) && !values.TryGetProperty("DisplayMode",out _))candidate.DisplayMode=string.IsNullOrEmpty(incoming.Monitor)?"Primary":"Selected";
        candidate.Normalize();
        foreach(string key in allKeys){var property=typeof(Settings).GetProperty(key)!;property.SetValue(target,property.GetValue(candidate));}
    }
}
