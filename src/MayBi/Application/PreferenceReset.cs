using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace MayBi;

internal static class PreferenceReset
{
    private static readonly string[] SharedDisplayPreferences=[nameof(Settings.MayDockIndependentDisplays),nameof(Settings.MayDockDisplayProfiles)];
    private static readonly string[] StartBackgroundPreferences=[nameof(Settings.StartBackgroundPath),nameof(Settings.StartBackgroundSolid),nameof(Settings.StartBackgroundDim),nameof(Settings.StartBackgroundSaturation),nameof(Settings.StartBackgroundOpacity),nameof(Settings.StartBackgroundBlur),nameof(Settings.StartBackdropBlur),nameof(Settings.StartBackgroundFit)];
    private const string StagePreferenceNames="MayStageAppPreferences WindowZonesEnabled WindowZoneLayout WindowZones HighlightPinnedWindows PinnedWindowColor MayStageEnabled MayStageIncludeMinimized MayStageIncludeOpen MayStageExcludedApps MayStageHideActive MayStageMonitor MayStageEdge MayStageVisibility MayStagePreviewSize MayStageMaxCards MayStageShowWindowTitle MayStageLivePreviews MayStageGroupByApp MayStageCompactStack MayStageAutoSize MayStagePrivateApps MayStageGroups MayStageCardStyle MayStageHighlightActive MayStageTitlesOnHover MayStageOrder MayStageMiddleClick MayStageArrange MayStageArrangeGap";
    // Older backups may predate these settings, regardless of which category
    // now owns them. Preserve the newer values when restoring such a backup.
    private static readonly string[] ExpandedModePreferences="AdaptiveContrast ManualContrastOpacity ContextSuggestionsEnabled ModeQuietNotifications ActiveModeProfile ModeProfiles PreviousModeSnapshot VideoModeEnabled VideoHideSurfaces VideoQuietNotifications LocalRulesEnabled LocalRulesPausedUntil LocalModeRules LocalAudioProfiles PetBodyColor PetEditorHat PetEditorMood PetEditorReduceMotion MayDockIdleOpacity MayDockIdleMonochrome MayDockIdleRail MayDockHoverAnimationMs MayDockHideAnimationMs MayDockIconStyle MayDockIconColor MayDockMaterial MayDockSharedAppIcons MayDockLibraryEnabled MayDockLibraryAutoAdd MayDockLibrarySearchAllApps MayDockLibraryColumns MayDockLibraryRows MayDockLibraryIconSize MayDockLibraryDim MayDockLibraryShowNames GlassOpacity GlassPalette GlassTintColor GlassTintStrength UiAccent SurfaceAccents ThemeMigrated NavigationIconsOffered IslandRedesignApplied MayDockItemOrder MayDockHiddenUtilities MayDockCustomNames MayDockLibraryMode MayDockSeparateRunning MayDockLibraryHorizontalSpacing MayDockLibraryVerticalSpacing MayDockLibrarySnapToGrid MayDockLibraryBlur MayDockLibrarySortByCategory MayDockLibrarySortMode MayDockLibraryPages MayDockLibraryPagesInitialized MayDockLibraryPageCapacity MayDockLibraryItemSizes MayDockLibraryAddedAt WindowsTaskbarHideEnabled WindowsTaskbarHotkeyModifiers WindowsTaskbarHotkeyKey MayDockLibraryAllIconSize MayDockLibraryAllHorizontalSpacing MayDockLibraryAllVerticalSpacing MayDockLibraryAllFieldWidth MayDockLibraryAllFieldHeight MayDockLibraryAutoRefresh MayDockAppGroups MayDockOffsetX MayDockOffsetY MayDockZonePercent MayDockSegmented MayDockSeparatorSize MayDockFolderHoverPreview MayDockWaveWidth MayDockIndicatorStyle MayDockIndicatorLength MayDockIndicatorThickness MayDockIndicatorOpacity MayDockPinnedSizePercent MayDockRunningSizePercent MayDockUtilitySizePercent MayDockSmartCollections MayDockLibraryRibbonPins MayDockLibraryIconImportUndo MayDockLibraryLabelSize MayDockLibraryLabelMode MayDockLibraryIconShape MayDockLibraryShadow MayDockLibraryAlignmentGuides MayDockLibraryView MayDockLibraryHotkeyEnabled MayDockLibraryHotkeyModifiers MayDockLibraryHotkeyKey MayDockLibraryShowUtilities MayDockLibraryTheme MayDockLibraryCategoryColors MayDockLibraryCategoryIcons HotCornersEnabled HotCornerTopLeft HotCornerTopRight HotCornerBottomLeft HotCornerBottomRight HotCornerDelayMs HotCornerSize HotCornersPauseInFullscreen HotCornerTrigger HotCornerEffect HotCornersPerMonitor HotCornerMonitors HotCornerLeft HotCornerRight MayDockLibraryNewLabels MayDockLibrarySearchMore MayDockFileDropEnabled MayDockIndependentDisplays MayDockDisplayProfiles MayDockItemAppearances MayDockDividers MayStageAppPreferences MayDockSavedLayouts MayDockPreviousLayout MayDockPreviousLibraryLayout MayDockLibraryUsage MayStageHideActive AppearancePacks PreviousAppearance MayFinderMonitoringAppearance MayFinderMonitoringDirection MayFinderMonitoringJoined MayStageGroupByApp MayStageCompactStack MayStageAutoSize MayStagePrivateApps MayStageGroups PanelNavigationStyle VolumeIndicatorStyle ReplaceSystemVolumeKeys StatusTabEnabled PresetScheduleEnabled PresetScheduleRules PresetScheduleLastAppliedRule MayStageCardStyle MayStageHighlightActive MayStageTitlesOnHover MayStageOrder MayStageMiddleClick MayStageArrange MayStageArrangeGap MayStageExcludedApps MayStageIncludeOpen".Split(' ');
    internal static readonly Dictionary<string,string[]> Categories=new()
    {
        ["ModeFeatures"]="ModeQuietNotifications ActiveModeProfile ModeProfiles PreviousModeSnapshot LocalRulesEnabled LocalRulesPausedUntil LocalModeRules".Split(' '),
        ["WidgetBuilder"]="CustomIslandWidgets NoteLook FloatingNoteEnabled FloatingNoteAutoHide FloatingNoteSnapToGrid FloatingNoteZone".Split(' '),
        // History collection and retention are privacy/data controls, not resettable preferences.
        ["OrganizationTools"]=Array.Empty<string>(),
        ["ActivityCapsules"]="ContentPlaces ActivityKindOrder ActivityEnabledKinds ActivityDoubleClick CapsuleAmbient CapsuleShape TimerLook CapsuleAppear CapsuleAppearMs CapsuleWheel CapsuleMove CapsuleSnap CapsuleGap CapsulePositions CapsuleLeftOrder CapsuleLeftClick CapsuleLeftDoubleClick CapsuleLeftWheel".Split(' '),
        ["SmartWarnings"]="SmartDiskWarnings SmartRamWarnings SmartHungWarnings SmartDiskFreeGb SmartRamPercent SmartHungSeconds SmartWarningCooldownMinutes SmartWarningsFollowQuiet".Split(' '),
        ["CaptureTools"]="CaptureRecordingFolder CaptureRecordingAutoSave CaptureRecording720p CaptureRecordingFps CaptureRecordingCountdown CaptureRecordingSystemAudio CaptureRecordingMicrophone CaptureOcrLanguage CaptureQuality CaptureBitrateMbps CaptureCodec CaptureFormat CaptureGifFps CaptureSystemEndpoint CaptureMicrophoneEndpoint CaptureMaximumHeight CaptureRecordingReserveMiB CaptureRecordingWarningMinutes CaptureMicrophoneProbeSeconds CaptureEraseMicrophoneProbeOnClose CapturePreset CapturePresets CaptureSourceKind CaptureRecordingPointer CaptureHotkeyEnabled CaptureHotkeyModifiers CaptureHotkeyKey CaptureMicrophoneMode CaptureMicrophoneVolume".Split(' '),
        ["DesktopTools"]="MusicDuckingEnabled MusicDuckingPercent MusicDuckingTransitionMs MusicDuckingApps PhoneTransferExpiryMinutes".Split(' '),
        ["Ambience"]="CoverAmbient ClosedAmbient AmbientStrength AmbientSpread AmbientMotion AmbientScope AmbientWidgets AmbientColorSource AmbientCustomColor AmbientSecondaryColor AmbientPalette AmbientDirection AmbientHeight AmbientBalance AmbientSoftness AmbientAudioResponse AmbientSensitivity".Split(' '),
        ["Wallpapers"]="WallpaperEnabled WallpaperLibrary WallpaperAssignments WallpaperProfiles WallpaperLockProfiles WallpaperRecent WallpaperRestoreLockScreenFrame WallpaperQuality WallpaperFps WallpaperSceneResolution WallpaperShowTypeBadges WallpaperRememberManagerTab WallpaperManagerHomeTab WallpaperRotate WallpaperRotateMinutes WallpaperRotateFavorites WallpaperRotateShuffle WallpaperRotatePauseGames WallpaperRotateMode WallpaperPlaylists WallpaperPlaylist WallpaperMorning WallpaperDay WallpaperEvening WallpaperNight WallpaperMorningHour WallpaperDayHour WallpaperEveningHour WallpaperNightHour WallpaperPauseGames WallpaperVolume WallpaperOtherAudio WallpaperPauseFullscreen WallpaperPauseMaximized WallpaperPauseBattery WallpaperPauseBusy WallpaperPauseLocked WallpaperPausePerMonitor WallpaperSceneMusic WallpaperSceneMouse WallpaperParallaxEnabled WallpaperParallaxStyle WallpaperParallaxStrength WallpaperParallaxSmoothness WallpaperParallaxInvert WallpaperParallaxPauseBattery WallpaperLiveLockEnabled WallpaperLiveLockIdleMinutes WallpaperLiveLockSyncFrame WallpaperLiveLockClock WallpaperLiveLockDate WallpaperLiveLockWeather WallpaperLiveLockMusic WallpaperLiveLockEvent WallpaperLiveLockHint WallpaperLockModFeed WallpaperEnginePath WallpaperSceneHostPath WallpaperSceneAssetsPath".Split(' '),
        ["Effects"]="AdminWindowsEnabled DesktopEffect DesktopEffectIntensity DesktopEffectSpeed DesktopEffectSize DesktopEffectWind DesktopEffectParticleStyle DesktopEffectSettle DesktopEffectPauseCovered DesktopEffectPauseFullscreen DesktopEffectPauseMaximized DesktopEffectPauseBattery DesktopEffectPauseGames WindowMotionEnabled WindowMotionStyle WindowMotionStrength WindowMotionBounce WindowMotionEdgeBounce WindowMotionPauseGames WindowMotionPauseFullscreen WindowMotionPauseBattery".Split(' '),
        ["Cursors"]="CursorStyle CursorPalette CursorSize CursorShadow CursorTrailEnabled CursorTrailPreset CursorTrailColor CursorTrailLength CursorTrailSize CursorTrailOpacity CursorTrailDensity CursorTrailClick CursorTrailFrameRate CursorTrailPauseGames CursorTrailPauseFullscreen CursorTrailPauseBattery CursorTrailHideFromCapture".Split(' '),
        ["Sounds"]="UiSoundsEnabled UiSoundPack UiSoundVolume UiSoundClick UiSoundToggle UiSoundNotification UiSoundDockLaunch UiSoundDockSwitch UiSoundFollowQuiet UiSoundPauseGames".Split(' '),
        ["Performance"]="EcoMode InterfaceRenderMode GameBoostEnabled GameBoostWindowsGameMode GameBoostNoBackgroundRecording GameBoostHighPerformancePower GameBoostDoNotDisturb GameBoostHighPriority GameBoostStopMayBiMotion GameBoostNoTransparency GameBoostNoPointerPrecision GameBoostPauseOneDrive GameBoostPauseIndexing GameBoostPauseUpdates GameBoostTrimStandby GameBoostCloseApps GameBoostApps GameBoostGames GameBoostScope GameBoostNever GameBoostIslandNotice".Split(' '),
        ["Motion"]="InteractionMotion AnimationMs OpenAnimationMs CloseAnimationMs ReduceMotion LiveActivity Performance".Split(' '),
        ["Clipboard"]="ClipboardHistory ClipboardKeepCount ClipboardKeepImages ClipboardSkipPasswords ClipboardExcludedApps ClipboardTemporaryMinutes ClipboardTemporaryClearOnLock".Split(' '),
        ["Weather"]="WeatherCity WeatherLatitude WeatherLongitude WeatherUnits WeatherOnClosed WeatherRainWarning".Split(' '),
        ["Visibility"]="MayFinderControlsAutoHide MayFinderLeftCapsuleAutoHide StartMenuAutoHide MayFinderMonitoringAutoHide MayFinderMonitoringAutoHideOverrides HideFullscreen HideMaximized AlwaysTucked TuckEdge TuckHotkeyEnabled TuckHotkeyKey TuckHotkeyModifiers VisibilityHotkeyEnabled VisibilityHotkeyKey VisibilityHotkeyModifiers SmartActivities BrowserMediaPreviews VideoModeEnabled VideoHideSurfaces VideoQuietNotifications ForcedHideMode ForcedHideKinds HideOverApps ForcedHideSurfaces ForcedHidePass ImportantPeople".Split(' '),
        ["Notifications"]="ExternalNotifications ExternalNotificationPlaces NoticeQueue ExternalNotificationPopup ExternalNotificationText ExternalNotificationQuietHours ExternalNotificationMergeMinutes ExternalNotificationMuted CountdownSound CountdownSoundVolume CountdownSoundFile NotificationSeconds NotificationAnimation QuietHours QuietStart QuietEnd NotificationsSnoozedUntil NotificationDelivery NotifyTimer NotifyFocus NotifyDownloads NotifyUpdates NotifyFailures NotifyEvents NoticeLook NoticePlaces ProgressSteam ProgressBrowser ProgressCopy ProgressTiles".Split(' '),
        ["IslandPet"]="PetCharacter PetProfiles PetEyesFollowEvents PetScreenCounts PetScreenWeather PetScreenForecast PetScreenWeatherOften PetSparkFollowPointer PetSparkIdleMotion PetSparkAccessories PetSparkAccessoryMode PetSparkAccessory PetSparkAccessoryHolidays PetSparkAccessoryWeather PetSparkAccessorySeasons PetSparkAccessoryAutoOff PetLiveReactions PetRareReactions PetReactionChance PetReactionCooldownSeconds PowerTimerAppearance PetBodyColor PetEditorHat PetEditorMood PetEditorReduceMotion PetSleepEnabled PetSleepStart PetSleepEnd".Split(' '),
        ["StartPet"]="StartMenuIconStyle StartMenuIconBefore StartPetOutfit StartPetAccessory StartMenuPlayful".Split(' '),
        ["Appearance"]="ContextMenuStyle IslandStyle Preset Radius Background CollapsedSameColor CollapsedBackground CollapsedOpacity MayFinderStyle Accent Opacity GlassStyle GlassStrength GlassOpacity GlassPalette GlassTintColor GlassTintStrength LiquidGlass LiquidGlassDock LiquidGlassIsland LiquidGlassCapsules LiquidGlassFinder LiquidGlassStrength LiquidGlassTint UiAccent SurfaceAccents ThemeMigrated NavigationIconsOffered IslandRedesignApplied AppearancePacks PreviousAppearance AlbumAccent AlbumCoverBackdrop TrackColorsEnabled TrackColorParts TrackColorStrength TrackColorSource TrackColorStyle TrackColorSpeed TrackColorKeepWhenPaused ControlFill ControlBorder SelectionFill CategoryStyle PanelNavigationStyle BoldMediaTitle BoldHeadings RecentColors AdaptiveContrast ManualContrastOpacity".Split(' '),
        ["SettingsWindowAppearance"]=[nameof(Settings.SettingsMaterial),nameof(Settings.SettingsContentScale),nameof(Settings.SettingsWindowTransparency),nameof(Settings.SettingsWheelZoom),nameof(Settings.SettingsRowDensity)],
        ["Layout"]="FollowMonitorAnimation FollowMonitorDuration DockUnlocked PanelAutoHeight PrivacyDotEnabled PrivacyDotMicrophone ClosedClockPosition Width Height Horizontal DockEdge DockVertical DockInset Top Monitor DisplayMode CompactLayout PanelWidth PanelMaxHeight PanelPadding PanelScale SectionGap".Split(' '),
        ["Content"]="HoverFollowsWidgets Widgets Tools QuickAccessTiles FunctionIcons StatusTabEnabled HoverViews FocusMinutes BreakMinutes ContextSuggestionsEnabled FocusDimEnabled FocusDimWithTimer FocusDimStrength FocusDimStyle FocusDimFadeMs FocusDimAllDisplays FocusDimPauseGames FocusDimPauseFullscreen FocusDimHideFromCapture FocusDimHotkeyEnabled FocusDimHotkeyModifiers FocusDimHotkeyKey".Split(' '),
        ["Controls"]="HoverPeek TwoStageHover HoverWidth HoverHeight HoverDelayMs HoverDetailDelayMs SwipeDistance PanelSwipe DropReveal DetachablePreviews CoverGestures WheelAction MiddleAction AltClickSettings VolumeStep HotkeyEnabled HotkeyKey HotkeyModifiers SelectedTextEnabled".Split(' '),
        ["Audio"]="MediaIntegrationEnabled MediaFollowsPlayback ExcludeBrowserMedia WaveformSource WaveformSensitivity LyricsEnabled LyricsAnimation LyricsTextMode LyricsSource LyricsOffset ClosedMediaIcon ClosedMediaContent ReactiveFeedback WaveformIdleMotion VolumeFeedback VolumeInIsland VolumeIndicatorStyle ReplaceSystemVolumeKeys BrightnessFeedback DeviceFeedback HiddenMediaApps IslandVolumeLook LocalAudioProfiles".Split(' '),
        ["System"]="Clock24Hour ClockSeconds ShowDate MonitorNetwork MonitorStorage MonitorProcesses MonitorSensors MonitorSeconds".Split(' '),
        ["MayFinder"]="MayFinderLayout MayFinderCapsuleTransparency MayFinderStrips MayFinderStripItems MayFinderStripOrder MayFinderWingsGrow MayFinderPlatesJoin MayFinderSmartClear MayFinderWindowButtons MayFinderGestures MayFinderAllScreens MiniWidgetLook MiniWidgetValuesBelow MiniWidgetSize MayFinderEdgeBatteryEnabled MayFinderEdgeClockEnabled MayFinderRightIcons MayFinderRightCapsuleEnabled MayFinderLeftCapsuleWidth MayFinderLeftCapsuleHeight MayFinderRightCapsuleWidth MayFinderRightCapsuleHeight MayFinderMonitoringMoveEnabled MayFinderMonitoringSnapToGrid MayFinderMonitoringGridSize MayFinderMonitoringPositions MayFinderMonitoringAppearance MayFinderMonitoringDirection MayFinderMonitoringJoined MayFinderMonitoringScaleOverrides MayFinderMonitoringMoveOverrides MayFinderMonitoringSnapOverrides MayFinderEdgeDiskActivityEnabled MayFinderTrafficEnabled MayFinderLeftSlot MayFinderEdgeCpuEnabled MayFinderEdgeRamEnabled MayFinderEdgeGpuEnabled MayFinderEdgeNetworkEnabled MayFinderEdgeDiskEnabled MayFinderEdgeDriveIds NetworkCountersAutomatic MonitoringIntervalSeconds MonitoringCpuIntervalSeconds MonitoringRamIntervalSeconds MonitoringGpuIntervalSeconds MonitoringNetworkIntervalSeconds MonitoringDiskIntervalSeconds".Split(' '),
        ["MayDock"]="DockNotificationBadges DockAttentionBounce MayDockEnabled MayDockGenieAnimationEnabled MayDockGenieAnimationStyle MayDockGenieAnimationDurationMs MayDockGenieAnimateRestore MayDockShowRunning MayDockMagnify MayDockLabelMode MayDockClickMinimize MayDockRespectTaskbar MayDockEdge MayDockMonitor MayDockVisibility MayDockIconSize MayDockMagnification MayDockSpacing MayDockOpacity MayDockCornerRadius MayDockIdleOpacity MayDockIdleMonochrome MayDockIdleRail MayDockHoverAnimationMs MayDockHideAnimationMs MayDockIconStyle MayDockIconColor MayDockMaterial MayDockSharedAppIcons MayDockLibraryEnabled MayDockLibraryAutoAdd MayDockLibrarySearchAllApps MayDockLibraryColumns MayDockLibraryRows MayDockLibraryIconSize MayDockLibraryDim MayDockLibraryShowNames MayDockHoverPreviews MayDockPreviewDelayMs MayDockFolderStacks MayDockCustomIcons MayDockCustomNames MayDockItemOrder MayDockHiddenUtilities MayDockLibraryMode MayDockSeparateRunning MayDockLibraryHorizontalSpacing MayDockLibraryVerticalSpacing MayDockLibrarySnapToGrid MayDockLibraryBlur MayDockLibrarySortByCategory MayDockLibrarySortMode MayDockLibraryPages MayDockLibraryPagesInitialized MayDockLibraryPageCapacity MayDockLibraryItemSizes MayDockLibraryAddedAt WindowsTaskbarHideEnabled WindowsTaskbarHotkeyModifiers WindowsTaskbarHotkeyKey MayDockLibraryAllIconSize MayDockLibraryAllHorizontalSpacing MayDockLibraryAllVerticalSpacing MayDockLibraryAllFieldWidth MayDockLibraryAllFieldHeight MayDockLibraryAutoRefresh MayDockAppGroups MayDockOffsetX MayDockOffsetY MayDockZonePercent MayDockSegmented MayDockSeparatorSize MayDockFolderHoverPreview MayDockWaveWidth MayDockIndicatorStyle MayDockIndicatorLength MayDockIndicatorThickness MayDockIndicatorOpacity MayDockPinnedSizePercent MayDockRunningSizePercent MayDockUtilitySizePercent MayDockSmartCollections MayDockLibraryRibbonPins MayDockLibraryIconImportUndo MayDockLibraryLabelSize MayDockLibraryLabelMode MayDockLibraryIconShape MayDockLibraryShadow MayDockLibraryAlignmentGuides MayDockLibraryView MayDockLibraryHotkeyEnabled MayDockLibraryHotkeyModifiers MayDockLibraryHotkeyKey MayDockLibraryShowUtilities MayDockLibraryTheme MayDockLibraryCategoryColors MayDockLibraryCategoryIcons HotCornersEnabled HotCornerTopLeft HotCornerTopRight HotCornerBottomLeft HotCornerBottomRight HotCornerDelayMs HotCornerSize HotCornersPauseInFullscreen HotCornerTrigger HotCornerEffect HotCornersPerMonitor HotCornerMonitors HotCornerLeft HotCornerRight MayDockLibraryNewLabels MayDockLibrarySearchMore MayDockFileDropEnabled MayDockItemAppearances MayDockDividers MayDockSavedLayouts MayDockPreviousLayout MayDockPreviousLibraryLayout MayDockLibraryUsage MayDockPins".Split(' '),
        ["MayStage"]=StagePreferenceNames.Split(' '),
        ["StartMenu"]=[.."StartKind StartSide StartSideAt StartWindowsAlign StartSectionOrder StartSearchBeside StartSearchClips StartSearchAi StartShowSearch StartShowMonitoring StartSearchApps StartSearchWeb StartShowGreeting StartShowPinned StartShowTools StartHideEmpty StartPhoneOpenApp StartPhoneWindowsSettings StartMenuKeepOpen StartPowerConfirm StartMenuWidth StartMenuHeight MayFinderCpuEnabled MayFinderRamEnabled MayFinderGpuEnabled MayFinderNetworkEnabled MayFinderDiskActivityEnabled StartContentMode StartContentEnabled StartRecommendedRows StartRecommendedApps StartRecommendedFiles StartMenuEnabled StartMenuCorner StartMenuMonitor StartMenuWinKey StartMenuPhonePanel StartSearchEverything StartEverythingPath StartSearchEngine StartSearchBrowser StartBrowsers StartCommandAliases StartPreferredAppVariants StartPlace StartNameLines".Split(' '),..StartBackgroundPreferences],
        ["FrameGlow"]="FrameGlowForm FrameGlowEnabled FrameGlowPreset FrameGlowColorSource FrameGlowColor1 FrameGlowColor2 FrameGlowEdge FrameGlowIsland FrameGlowLeftCapsule FrameGlowRightCapsule FrameGlowActivities FrameGlowEdgeSpan FrameGlowBrightness FrameGlowSize FrameGlowLine FrameGlowSpeed FrameGlowMusic FrameGlowFrameRate FrameGlowPauseGames FrameGlowPauseFullscreen FrameGlowExcludedApps FrameGlowStillOnBattery FrameGlowHideFromCapture".Split(' '),
        ["Launch"]="LaunchStyle".Split(' '),
        ["AI"]=Array.Empty<string>(),
        ["Application"]="AutoCheckUpdates AutoDownloadUpdates AutoInstallMayBiUpdates MayBiUpdateChannel UiLanguage AccessibilityTextScale AccessibilityHighContrast SettingsShowAll HomePinnedSettings InvisibleWindowBordersEnabled InvisibleWindowBordersSpecialWindows MayFilesOperationStyleEnabled FileOperationPreviewOptions SteamExplorerEnabled SteamExplorerLayout SteamExplorerPosition SteamExplorerIconStyle SteamExplorerNavigationIcon SteamExplorerGamesName SteamExplorerExcludedAppIds SteamExplorerShowRecent SteamExplorerRecentDays SteamExplorerShowNeverPlayed SteamExplorerShowStale SteamExplorerStaleMonths SteamExplorerShowBiggest SteamExplorerBiggestCount SteamExplorerShowUpdates SteamExplorerCleanupOnDisable NativeRunDialogEnabled RunDialogKind NativeRunDialogLayout NativeRunDialogTheme NativeRunDialogWidth NativeRunDialogCustomBackground NativeRunDialogCustomCornerRadius SettingsStylerEnabled SettingsStylerTheme DesktopContextMenuEnabled ExplorerStyleEnabled ExplorerReplacementEnabled FileManagerProvider LocalMediaRegistrationEnabled LocalMediaStartExpanded LocalMediaKeepOnTop LocalMediaAutoPlay LocalMediaRewindSeconds LocalMediaForwardSeconds LocalMediaMenuColor LocalMediaMenuSelection PresetScheduleEnabled PresetScheduleRules PresetScheduleLastAppliedRule".Split(' ')
    };
    internal static string Summary(string? category)
    {
        if(category=="MayStage")return "Reset MayStage preferences on all displays? MayDock, the application library and shared display routing are kept. A preference backup is saved first.";
        if(category=="MayDock")return "Reset MayDock, library and Windows taskbar preferences on all displays? MayStage and shared display routing are kept. A preference backup is saved first.";
        string Detail(string name)=>name switch
        {
            "ModeFeatures"=>"profiles and local automation rules",
            "WidgetBuilder"=>"widgets, their places and the notes",
            "OrganizationTools"=>"local history collection and retention preferences",
            "Appearance"=>"dock shape, colors, contrast and text style",
            "IslandPet"=>"island pet appearance and reactions",
            "StartPet"=>"Start icon and little surprises",
            "SettingsWindowAppearance"=>"Settings window material",
            "Ambience"=>"ambient colors, light shape, audio response and closed-dock glow",
            "Motion"=>"animation, reduced motion and performance preferences",
            "Wallpapers"=>"wallpaper library and playback preferences",
            "Effects"=>"snow, rain and petals over the wallpaper, and soft windows",
            "Cursors"=>"MayBi mouse cursors and the cursor trail; Windows cursors come back",
            "FrameGlow"=>"the glow along the top edge, around the island and the capsules",
            "Sounds"=>"interface sounds, their pack and volume",
            "Performance"=>"interface effects and rendering compatibility",
            "MayFinder"=>"widget visibility and monitoring intervals",
            "Clipboard"=>"clipboard capture preferences",
            "Weather"=>"weather city and temperature units",
            "Visibility"=>"hide, tuck, cinema, automatic previews and visibility shortcuts",
            "Notifications"=>"notification delivery, sounds, quiet hours and download alerts",
            "Layout"=>"island position, display and panel sizes",
            "Content"=>"widget/tool order, context suggestions, hover pages and focus durations",
            "Controls"=>"hover timing, gestures, tuck rules and global shortcuts",
            "Audio"=>"closed media display, waveform, feedback and saved audio profiles",
            "System"=>"clock format and monitor readings",
            "StartMenu"=>"corner launcher position and screen",
            "Launch"=>"launch appearance",
            "Application"=>"update checks and automatic downloads, interface language, text size and contrast",
            _=>"update checks, notification delivery and download monitoring"
        };
        string detail=category==null?string.Join("; ",Categories.Where(pair=>pair.Value.Length>0&&pair.Key!="Clipboard").Select(pair=>pair.Key+": "+Detail(pair.Key))):Detail(category);
        return $"Reset {(category??"all preferences")} to defaults ({ResetKeys(category).Length} preferences): {detail}. Startup, clipboard capture/history, local history choices, shortcuts, Notes, Tasks, shelf, calendar and activity targets are kept. A preference backup is saved first.";
    }
    private static string[] Keys(string? category)=>category==null?Categories.Values.SelectMany(v=>v).Concat(SharedDisplayPreferences).Where(key=>key!=nameof(Settings.ClipboardHistory)).Distinct().ToArray():Categories[category];
    // A general reset keeps every clipboard choice: a smaller limit would delete saved items, and an emptied
    // exclusion list would start recording the programs in it. Only a reset of the Clipboard section changes them.
    private static string[] ResetKeys(string? category)=>category==null?Keys(null).Except(Categories["Clipboard"]).ToArray():Keys(category);
    // Added after preference backups were already in use. A backup made before that is still complete:
    // whatever it does not know keeps its present value.
    private static readonly HashSet<string> LaterPreferences=("CaptureFormat CaptureGifFps PetScreenWeather PetScreenForecast PetScreenWeatherOften AlbumCoverBackdrop DeviceFeedback VolumeInIsland ContentPlaces IslandVolumeLook CapsuleAppear CapsuleAppearMs CapsuleShape TimerLook CapsuleWheel CapsuleMove CapsuleSnap CapsuleGap MayStageIncludeOpen MayStageExcludedApps OpenAnimationMs CloseAnimationMs WeatherOnClosed WeatherRainWarning "+
        "ForcedHideMode ForcedHideKinds HideOverApps ForcedHideSurfaces ForcedHidePass ImportantPeople PetSleepEnabled PetSleepStart PetSleepEnd MayFinderRightIcons MayFinderLayout MayFinderCapsuleTransparency MayFinderStrips MayFinderStripItems MayFinderStripOrder MayFinderWingsGrow MayFinderPlatesJoin MayFinderSmartClear MayFinderWindowButtons MayFinderGestures MayFinderAllScreens StartMenuIconBefore StartSearchBeside StartSearchClips StartSearchAi "+
        "HotCornerTrigger HotCornerEffect HotCornersPerMonitor HotCornerMonitors HotCornerLeft HotCornerRight StartPlace StartKind StartSide StartSideAt StartWindowsAlign StartNameLines StartPetOutfit StartPetAccessory StartSectionOrder StartShowSearch StartShowMonitoring StartSearchApps StartSearchWeb "+
        "FrameGlowExcludedApps DesktopEffectParticleStyle DesktopEffectSettle DesktopEffectPauseFullscreen DesktopEffectPauseMaximized "+
        "MiniWidgetLook MiniWidgetValuesBelow MiniWidgetSize MayFinderEdgeBatteryEnabled MayFinderEdgeClockEnabled NoteLook "+
        "WallpaperLiveLockClock WallpaperLiveLockDate WallpaperLiveLockWeather WallpaperLiveLockMusic WallpaperLiveLockEvent WallpaperLiveLockHint "+
        "WallpaperRotateMode WallpaperPlaylists WallpaperPlaylist WallpaperMorning WallpaperDay WallpaperEvening WallpaperNight WallpaperMorningHour WallpaperDayHour WallpaperEveningHour WallpaperNightHour WallpaperPauseGames WallpaperVolume WallpaperOtherAudio WallpaperRecent WallpaperSceneMusic WallpaperSceneMouse "+
        "DesktopEffect DesktopEffectIntensity DesktopEffectSpeed DesktopEffectSize DesktopEffectWind DesktopEffectPauseCovered DesktopEffectPauseBattery DesktopEffectPauseGames "+
        "WindowMotionEnabled WindowMotionStyle WindowMotionStrength WindowMotionBounce WindowMotionEdgeBounce WindowMotionPauseGames WindowMotionPauseFullscreen "+
        "WindowMotionPauseBattery CursorStyle CursorPalette CursorSize CursorShadow CursorTrailEnabled CursorTrailPreset CursorTrailColor CursorTrailLength CursorTrailSize "+
        "CursorTrailOpacity CursorTrailDensity CursorTrailClick CursorTrailFrameRate CursorTrailPauseGames CursorTrailPauseFullscreen CursorTrailPauseBattery "+
        "CursorTrailHideFromCapture UiSoundsEnabled UiSoundPack UiSoundVolume UiSoundClick UiSoundToggle UiSoundNotification UiSoundDockLaunch UiSoundDockSwitch UiSoundFollowQuiet "+
        "UiSoundPauseGames GameBoostEnabled GameBoostWindowsGameMode GameBoostNoBackgroundRecording GameBoostHighPerformancePower GameBoostDoNotDisturb GameBoostHighPriority "+
        "GameBoostStopMayBiMotion GameBoostNoTransparency GameBoostNoPointerPrecision GameBoostPauseOneDrive GameBoostPauseIndexing GameBoostPauseUpdates GameBoostTrimStandby "+
        "GameBoostCloseApps GameBoostApps GameBoostGames GameBoostScope GameBoostNever GameBoostIslandNotice NotifyEvents NoticeLook NoticePlaces ProgressSteam ProgressBrowser "+
        "ProgressCopy ProgressTiles PetEyesFollowEvents PetScreenCounts PetSparkAccessories PetSparkAccessoryMode PetSparkAccessory PetSparkAccessoryHolidays "+
        "PetSparkAccessoryWeather PetSparkAccessorySeasons PetSparkAccessoryAutoOff StartMenuIconStyle ContextMenuStyle IslandStyle LiquidGlass LiquidGlassDock LiquidGlassIsland "+
        "LiquidGlassCapsules LiquidGlassFinder LiquidGlassStrength LiquidGlassTint TrackColorsEnabled TrackColorParts TrackColorStrength TrackColorSource TrackColorStyle "+
        "TrackColorSpeed TrackColorKeepWhenPaused PrivacyDotEnabled PrivacyDotMicrophone FocusDimEnabled FocusDimWithTimer FocusDimStrength FocusDimStyle FocusDimFadeMs "+
        "FocusDimAllDisplays FocusDimPauseGames FocusDimPauseFullscreen FocusDimHideFromCapture FocusDimHotkeyEnabled FocusDimHotkeyModifiers FocusDimHotkeyKey AltClickSettings "+
        "LyricsSource DockNotificationBadges DockAttentionBounce MayDockGenieAnimationEnabled MayDockGenieAnimationStyle MayDockGenieAnimationDurationMs MayDockGenieAnimateRestore "+
        "FrameGlowEnabled FrameGlowPreset FrameGlowForm FrameGlowColorSource FrameGlowColor1 FrameGlowColor2 FrameGlowEdge FrameGlowIsland FrameGlowLeftCapsule "+
        "FrameGlowRightCapsule FrameGlowActivities FrameGlowEdgeSpan FrameGlowBrightness FrameGlowSize FrameGlowLine FrameGlowSpeed FrameGlowMusic FrameGlowFrameRate "+
        "FrameGlowPauseGames FrameGlowPauseFullscreen FrameGlowStillOnBattery FrameGlowHideFromCapture VolumeInIsland ContentPlaces MonitorSensors MonitorSeconds "+
        "StartHideEmpty StartMenuWidth StartMenuHeight StartMenuKeepOpen StartPhoneOpenApp StartPhoneWindowsSettings StartPowerConfirm StartShowGreeting StartShowPinned StartShowTools "+
        "MayStageArrange MayStageArrangeGap MayStageCardStyle MayStageHighlightActive MayStageMiddleClick MayStageOrder MayStageTitlesOnHover WindowZonesEnabled WindowZoneLayout WindowZones HighlightPinnedWindows PinnedWindowColor RunDialogKind "+
        "ClipboardKeepCount ClipboardKeepImages ClipboardSkipPasswords ClipboardExcludedApps SelectedTextEnabled HiddenMediaApps ExternalNotificationPlaces NoticeQueue SmartWarningsFollowQuiet AdminWindowsEnabled").Split(' ').ToHashSet(StringComparer.Ordinal);
    internal static string[] ResettableKeys=>Keys(null);
    internal static string[] KeysFor(string? category)=>Keys(category);
    internal static Settings CloneOf(Settings value)=>Clone(value);
    internal static Settings ResetCandidate(Settings target,string? category)
    {
        var candidate=Clone(target);
        var defaults=FactoryDefaults.Create();
        var keys=ResetKeys(category).Where(key=>key!=nameof(Settings.MayDockDisplayProfiles)).ToHashSet(StringComparer.Ordinal);
        foreach(string key in keys)Copy(defaults,candidate,key);
        if(category is null or "MayDock" or "MayStage")
        {
            var properties=typeof(IMayDockSurfaceSettings).GetProperties().Where(property=>keys.Contains(property.Name) &&
                property.Name is not (nameof(Settings.MayDockMonitor) or nameof(Settings.MayStageMonitor))).ToArray();
            foreach(var profile in candidate.MayDockDisplayProfiles)
            {
                var defaultProfile=new MayDockDisplayProfile();
                foreach(var property in properties)property.SetValue(profile,property.GetValue(defaultProfile));
                if(category is null or "MayStage"){profile.MayStageOrder=null;profile.MayStageCompactStack=null;profile.MayStageMiddleClick=null;}
            }
        }
        candidate.Normalize();
        return candidate;
    }
    internal static void Reset(Store store,Settings target,string? category)
    {
        var candidate=ResetCandidate(target,category);
        // Backup must succeed before either persisted or live preferences change.
        store.Save("preference-backup",target);
        Commit(store,target,candidate);
    }
    internal static void Restore(Store store,Settings target)
    {
        Commit(store,target,RestoreCandidate(store,target));
    }
    // A new setting goes into LaterPreferences, or backups made before it stop restoring.
    internal static string[] RequiredInBackup=>Keys(null).Where(key=>!NeverRequired(key)&&!LaterPreferences.Contains(key)).ToArray();
    private static bool NeverRequired(string key)=>key is nameof(Settings.SettingsContentScale) or nameof(Settings.SettingsWindowTransparency) or nameof(Settings.SettingsWheelZoom) or nameof(Settings.SettingsRowDensity) || // Older backups predate content scaling.
        key is "MayFinderRightCapsuleEnabled" or "PetCharacter" or "MayFinderLeftCapsuleWidth" or "MayFinderLeftCapsuleHeight" or "MayFinderRightCapsuleWidth" or "MayFinderRightCapsuleHeight" || key is "MayFinderMonitoringMoveEnabled" or "MayFinderMonitoringSnapToGrid" or "MayFinderMonitoringGridSize" or "MayFinderMonitoringPositions" or "MayFinderEdgeDiskActivityEnabled" || key is "MayFinderControlsAutoHide" or "MayFinderLeftCapsuleAutoHide" or "StartMenuAutoHide" or "MayFinderMonitoringAutoHide" or "MayFinderMonitoringAutoHideOverrides" || key is "MayFinderLeftSlot" or "MayFinderEdgeDriveIds" or "MayFinderDiskActivityEnabled" || Categories["Wallpapers"].Contains(key) || key is "StartContentMode" or "StartContentEnabled" or "StartRecommendedRows" or "StartRecommendedApps" or "StartRecommendedFiles" || MonitoringPolicy.Keys.Contains(key) || PremiumPreferences.Keys.Contains(key) || key is "DisplayMode" or "SettingsMaterial" || Categories["Application"].Contains(key) || Categories["ActivityCapsules"].Contains(key) || Categories["SmartWarnings"].Contains(key) || Categories["CaptureTools"].Contains(key) || Categories["DesktopTools"].Contains(key) ||
        ExpandedModePreferences.Contains(key) || Categories["WidgetBuilder"].Contains(key) || StartBackgroundPreferences.Contains(key);
    internal static Settings RestoreCandidate(Store store,Settings target)
    {
        string file=Path.Combine(store.DirectoryPath,"preference-backup.json");
        using var json=JsonDocument.Parse(File.ReadAllText(file));
        if(json.RootElement.ValueKind!=JsonValueKind.Object || !json.RootElement.TryGetProperty(nameof(Settings.Width),out _))throw new InvalidDataException("The preference backup is invalid.");
        foreach(string key in Keys(null))
        {
            if(NeverRequired(key) || LaterPreferences.Contains(key)&&!json.RootElement.TryGetProperty(key,out _))continue;
            bool nullable=Nullable.GetUnderlyingType(typeof(Settings).GetProperty(key)!.PropertyType)!=null;
            if(!json.RootElement.TryGetProperty(key,out var value) || value.ValueKind==JsonValueKind.Null && !nullable)
                throw new InvalidDataException("The preference backup is incomplete: "+key);
        }
        var restored=json.RootElement.Deserialize<Settings>()??throw new InvalidDataException("The preference backup is empty.");
        ThemePalette.Migrate(restored);
        var candidate=Clone(target);
        // A setting the backup doesn't know keeps its present value. Only the
        // window material differs: a backup without it is from the time of the solid window.
        foreach(string key in Keys(null))if(key==nameof(Settings.SettingsMaterial)||json.RootElement.TryGetProperty(key,out _))Copy(restored,candidate,key);
        // The clipboard history is not in the backup, so an older choice must not delete from it or record what is kept out of it now.
        candidate.ClipboardKeepCount=Math.Max(candidate.ClipboardKeepCount,target.ClipboardKeepCount);candidate.ClipboardSkipPasswords|=target.ClipboardSkipPasswords;
        candidate.ClipboardExcludedApps=candidate.ClipboardExcludedApps.Union(target.ClipboardExcludedApps,StringComparer.OrdinalIgnoreCase).ToList();
        candidate.SurfaceAccents=restored.SurfaceAccents;candidate.ThemeMigrated=restored.ThemeMigrated;
        candidate.Normalize();return candidate;
    }
    private static Settings Clone(Settings value)=>JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(value))!;
    private static void Copy(Settings source,Settings target,string key){var property=typeof(Settings).GetProperty(key)!;property.SetValue(target,property.GetValue(source));}
    private static void Commit(Store store,Settings target,Settings candidate)
    {
        store.Save("settings",candidate);
        foreach(var property in typeof(Settings).GetProperties().Where(p=>p.CanWrite))property.SetValue(target,property.GetValue(candidate));
    }
}

internal static class HotkeyPolicy
{
    internal static (string Id,bool Enabled,string Modifiers,string Key)[] Bindings(Settings s)=>
    [ ("Panel",s.HotkeyEnabled,s.HotkeyModifiers,s.HotkeyKey), ("Visibility",s.VisibilityHotkeyEnabled,s.VisibilityHotkeyModifiers,s.VisibilityHotkeyKey),
      ("Tuck",s.TuckHotkeyEnabled,s.TuckHotkeyModifiers,s.TuckHotkeyKey), ("WindowsTaskbar",s.WindowsTaskbarHideEnabled,s.WindowsTaskbarHotkeyModifiers,s.WindowsTaskbarHotkeyKey),
      ("Library",s.MayDockLibraryHotkeyEnabled,s.MayDockLibraryHotkeyModifiers,s.MayDockLibraryHotkeyKey),
      ("FocusDim",s.FocusDimHotkeyEnabled,s.FocusDimHotkeyModifiers,s.FocusDimHotkeyKey),
      ("Recording",s.CaptureHotkeyEnabled,s.CaptureHotkeyModifiers,s.CaptureHotkeyKey) ];
    internal static string? ConflictTarget(Settings s,string action)
    {
        var shortcuts=Bindings(s);
        var own=shortcuts.First(v=>v.Id==action);
        return shortcuts.FirstOrDefault(v=>v.Id!=action&&own.Enabled&&v.Enabled&&v.Modifiers==own.Modifiers&&v.Key==own.Key).Id;
    }
    internal static string Conflict(Settings s,string action)
    {
        string? other=ConflictTarget(s,action);
        return other==null?"":$"{action} shortcut conflicts with {other}. Choose a different key or modifiers.";
    }
}
