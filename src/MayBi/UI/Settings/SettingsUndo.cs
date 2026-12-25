using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
namespace MayBi;
public sealed partial class SettingsWindow
{
    private readonly Button undoSettings=UI.CaptionButton("Undo",()=>{});
    private readonly Dictionary<string,JsonElement> undoValues=new();
    private static readonly HashSet<string> UndoKeys=new((nameof(Settings.HomePinnedSettings)+" WindowZonesEnabled WindowZoneLayout RunDialogKind MonitorSeconds HotCornersEnabled HotCornerTopLeft HotCornerTopRight HotCornerBottomLeft HotCornerBottomRight HotCornerLeft HotCornerRight HotCornerDelayMs HotCornerSize HotCornersPauseInFullscreen HotCornerTrigger HotCornerEffect HotCornersPerMonitor HotCornerMonitors AdminWindowsEnabled SelectedTextEnabled CaptureFormat CaptureGifFps CaptureCodec FrameGlowForm MayBiUpdateChannel SettingsWindowTransparency SettingsWheelZoom SettingsRowDensity Preset Width Height Radius Top Horizontal DockEdge DockVertical DockInset Monitor DisplayMode Background CollapsedSameColor CollapsedBackground CollapsedOpacity IslandStyle MayFinderStyle ClosedClockPosition Accent Opacity SettingsMaterial SettingsContentScale GlassStyle GlassStrength GlassOpacity GlassPalette GlassTintColor GlassTintStrength UiAccent SurfaceAccents ThemeMigrated CoverAmbient ClosedAmbient AmbientStrength AmbientSpread AmbientMotion AmbientScope AmbientWidgets AmbientColorSource AmbientCustomColor AmbientSecondaryColor AmbientPalette AmbientDirection AmbientHeight AmbientBalance AmbientSoftness AmbientAudioResponse AmbientSensitivity AlbumAccent ControlFill ControlBorder SelectionFill PanelWidth PanelMaxHeight PanelPadding PanelScale SectionGap HoverWidth HoverHeight AnimationMs ReduceMotion LiveActivity ClosedMediaIcon ClosedMediaContent Performance CategoryStyle LaunchStyle BoldMediaTitle BoldHeadings Widgets StatusTabEnabled MayFinderMonitoringDirection MayFinderMonitoringJoined Tools QuickAccessTiles HoverViews HoverFollowsWidgets DesktopEffect DesktopEffectIntensity DesktopEffectSpeed DesktopEffectSize DesktopEffectWind DesktopEffectPauseFullscreen DesktopEffectPauseMaximized DesktopEffectPauseBattery DesktopEffectPauseGames WindowMotionEnabled WindowMotionStyle WindowMotionStrength WindowMotionBounce WindowMotionEdgeBounce WindowMotionPauseGames WindowMotionPauseFullscreen WindowMotionPauseBattery WallpaperPauseBusy WallpaperPauseBattery WallpaperPauseFullscreen WallpaperPauseLocked WallpaperPauseMaximized WallpaperPausePerMonitor WallpaperQuality WallpaperFps WallpaperSceneResolution WallpaperRotate WallpaperRotateMinutes WallpaperRotateFavorites WallpaperRotateMode WallpaperPlaylists WallpaperPlaylist WallpaperMorning WallpaperDay WallpaperEvening WallpaperNight WallpaperMorningHour WallpaperDayHour WallpaperEveningHour WallpaperNightHour WallpaperPauseGames WallpaperVolume WallpaperOtherAudio WallpaperSceneMusic WallpaperSceneMouse WallpaperRotatePauseGames WallpaperRotateShuffle WallpaperShowTypeBadges WallpaperParallaxEnabled WallpaperParallaxInvert WallpaperParallaxPauseBattery WallpaperParallaxSmoothness WallpaperParallaxStrength WallpaperParallaxStyle CapturePreset CapturePresets CaptureSourceKind CaptureRecording720p CaptureMaximumHeight CaptureRecordingFps CaptureQuality CaptureRecordingPointer CaptureRecordingSystemAudio CaptureRecordingMicrophone CaptureMicrophoneMode CaptureMicrophoneVolume CaptureRecordingCountdown CaptureRecordingAutoSave CaptureRecordingReserveMiB CaptureRecordingWarningMinutes ClipboardKeepCount ClipboardKeepImages ClipboardSkipPasswords CursorStyle CursorOwnFiles CustomIslandWidgets NoteLook MiniWidgetLook MiniWidgetValuesBelow MiniWidgetSize MayFinderEdgeBatteryEnabled MayFinderEdgeClockEnabled MayFinderEdgeCpuEnabled MayFinderEdgeRamEnabled MayFinderEdgeGpuEnabled MayFinderEdgeNetworkEnabled MayFinderEdgeDiskActivityEnabled MayFinderEdgeDriveIds MayFinderMonitoringPositions MayFinderMonitoringSnapToGrid MayFinderMonitoringMoveEnabled MayFinderMonitoringAutoHide MayFinderMonitoringScaleOverrides CursorPalette CursorSize CursorShadow CursorTrailEnabled CursorTrailPreset CursorTrailColor CursorTrailLength CursorTrailSize CursorTrailOpacity CursorTrailDensity CursorTrailClick CursorTrailFrameRate CursorTrailPauseGames CursorTrailPauseFullscreen CursorTrailPauseBattery CursorTrailHideFromCapture PrivacyDotEnabled PrivacyDotMicrophone DockNotificationBadges DockAttentionBounce FocusDimEnabled FocusDimWithTimer FocusDimStrength FocusDimStyle FocusDimFadeMs FocusDimAllDisplays FocusDimPauseGames FocusDimPauseFullscreen FocusDimHideFromCapture FocusDimHotkeyEnabled FocusDimHotkeyModifiers FocusDimHotkeyKey UiSoundsEnabled UiSoundPack UiSoundVolume UiSoundClick UiSoundToggle UiSoundNotification UiSoundDockLaunch UiSoundDockSwitch UiSoundFollowQuiet UiSoundPauseGames FrameGlowEnabled FrameGlowPreset FrameGlowColorSource FrameGlowColor1 FrameGlowColor2 FrameGlowEdge FrameGlowIsland FrameGlowLeftCapsule FrameGlowRightCapsule FrameGlowActivities FrameGlowEdgeSpan FrameGlowBrightness FrameGlowSize FrameGlowLine FrameGlowSpeed FrameGlowMusic FrameGlowFrameRate FrameGlowPauseGames FrameGlowPauseFullscreen FrameGlowExcludedApps FrameGlowStillOnBattery FrameGlowHideFromCapture PresetScheduleEnabled PresetScheduleRules PresetScheduleLastAppliedRule TrackColorsEnabled TrackColorParts TrackColorStrength TrackColorSource TrackColorStyle TrackColorSpeed TrackColorKeepWhenPaused HighlightPinnedWindows PinnedWindowColor MusicDuckingEnabled MusicDuckingPercent MusicDuckingTransitionMs MusicDuckingApps PhoneTransferExpiryMinutes LocalActivityHistory LocalAppUsageHistory LocalActivityRetentionDays PersistNotificationHistory NotificationHistoryRetentionDays FloatingNoteEnabled FloatingNoteAutoHide FloatingNoteSnapToGrid FloatingNoteZone MediaFollowsPlayback ExcludeBrowserMedia HiddenMediaApps WaveformSource WaveformSensitivity LyricsEnabled LyricsAnimation LyricsTextMode LyricsOffset ReactiveFeedback WaveformIdleMotion VolumeFeedback VolumeIndicatorStyle BrightnessFeedback ExternalNotifications ExternalNotificationPopup ExternalNotificationText ExternalNotificationQuietHours ExternalNotificationMergeMinutes ExternalNotificationMuted CountdownSound CountdownSoundVolume NotificationSeconds NotificationAnimation QuietHours QuietStart QuietEnd NotificationsSnoozedUntil NotificationDelivery NotifyTimer NotifyFocus NotifyDownloads NotifyUpdates NotifyFailures NotifyEvents NoticeLook NoticePlaces NoticeQueue ExternalNotificationPlaces ProgressSteam ProgressBrowser ProgressCopy ProgressTiles SmartDiskWarnings SmartRamWarnings SmartHungWarnings SmartDiskFreeGb SmartRamPercent SmartHungSeconds SmartWarningCooldownMinutes SmartWarningsFollowQuiet WeatherRainWarning WallpaperLiveLockClock WallpaperLiveLockDate WallpaperLiveLockWeather WallpaperLiveLockMusic WallpaperLiveLockEvent WallpaperLiveLockHint DesktopEffectParticleStyle DesktopEffectSettle").Split(' '));
    internal static Dictionary<string,JsonElement> ChangedUndoValues(JsonElement before,JsonElement after)
    {
        var changes=new Dictionary<string,JsonElement>();
        foreach(string key in UndoKeys)
            if(before.TryGetProperty(key,out var old) && after.TryGetProperty(key,out var next) && old.GetRawText()!=next.GetRawText())changes[key]=old.Clone();
        return changes;
    }
    private void CaptureSettingsUndo(JsonElement before,JsonElement after)
    {
        var changes=ChangedUndoValues(before,after);
        // Window placement and other unrelated saves must not erase the last visual Undo.
        if(changes.Count==0)return;
        undoValues.Clear();foreach(var item in changes)undoValues[item.Key]=item.Value;
        undoSettings.ToolTip=Localization.Text("Undo the last saved appearance, layout or widget change. Saved content, connections and background permissions are preserved.");
    }
    private void UndoSettings()
    {
        if(undoValues.Count==0)return;
        System.Windows.Input.Keyboard.ClearFocus();
        try
        {
            foreach(var item in undoValues)
            {
                var property=typeof(Settings).GetProperty(item.Key);
                if(property?.CanWrite==true)property.SetValue(Draft,JsonSerializer.Deserialize(item.Value.GetRawText(),property.PropertyType));
            }
            if(current!="AI")Navigate(current);Save();
            SetSaveFeedback("Apply to restore the previous appearance, layout or widget choices.");
        }
        catch(Exception ex){app.Store.Log(ex);SetSaveFeedback("Could not prepare these changes for Undo.",true);}
    }
}
