# MayBi: все ключи настроек (сгенерировано автоматически)

687 свойств класса `Settings`. Сгруппированы по файлу, где объявлены (пути от `src/MayBi`). «По умолчанию» — значение в коде; «в пресете» — значение из `docs/presets/default-preferences.json`, если отличается. «Правится в» — файлы окна настроек, где ключ встречается; «Читают» — остальной код (без тестов и диагностики).

Обновить: `python3 tools/settings-keys.py src/MayBi docs/SETTINGS_KEYS.md`.

## Application/ActivityToolsSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ActivityKindOrder` | `List<string>` | ["record","event","power","workspace"… | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `MayBiTools.Activities.cs`, `MayBiTools.cs` |
| `ActivityEnabledKinds` | `List<string>` | ["record","event","power","workspace"… | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `MayBiTools.Activities.cs`, `MayBiTools.cs` |
| `CapsuleLeftOrder` | `List<string>` | ["Network","Volume"] (в пресете ["Network", "Volume"]) | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.LeftEditor.cs`, `MayFinderSlotSettings.cs` |
| `CapsuleLeftClick` | `string` | "Open" | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.LeftEditor.cs`, `MayFinderWindow.LeftActions.cs` |
| `CapsuleLeftDoubleClick` | `string` | "None" | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.LeftEditor.cs`, `MayFinderWindow.LeftActions.cs` |
| `CapsuleLeftWheel` | `string` | "None" | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.LeftEditor.cs`, `MayFinderWindow.LeftActions.cs`, `MayFinderWindow.Slot.cs` |
| `CapsuleAmbient` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `MayBiTools.Activities.cs`, `SurfaceMaterial.cs` |
| `CapsulePositions` | `Dictionary<string,double[]>` | new() (в пресете {}) | `SettingsChangeFeedback.cs` | `CapsuleDrag.cs`, `CustomizationProfile.cs`, `MayBiTools.Activities.cs` |
| `ActivityDoubleClick` | `string` | "Open" | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `ActivityCapsuleSurface.cs`, `CustomizationProfile.cs`, `MayBiTools.Activities.cs` |
| `SmartDiskWarnings` | `bool` | — (в пресете false) | — | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |
| `SmartRamWarnings` | `bool` | — (в пресете false) | — | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs`, `MayFinderWidgets.cs` |
| `SmartHungWarnings` | `bool` | — (в пресете false) | — | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |
| `SmartDiskFreeGb` | `double` | 10 (в пресете 10) | `SettingsScene.cs` | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |
| `SmartRamPercent` | `int` | 90 (в пресете 90) | `SettingsScene.cs` | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |
| `SmartHungSeconds` | `int` | 15 | — | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |
| `SmartWarningCooldownMinutes` | `int` | 15 | — | `CustomizationProfile.cs`, `MayBiTools.Warnings.cs` |

## Application/AppearancePacks.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `AppearancePacks` | `List<AppearancePack>` | [] | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs` |
| `PreviousAppearance` | `AppearancePack?` | — | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs` |
| `UiAccent` | `string` | SettingsTheme.DefaultAccent (в пресете "#C7FF91") | `SettingsAppearancePage.cs`, `SettingsColors.cs` | `AppearancePacks.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SettingsPresets.cs` +1 |

## Application/AppearanceThemeSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ContextMenuStyle` | `string` | "Classic" | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `DesktopContextMenu.cs`, `SettingsPresetFile.cs` |
| `CollapsedSameColor` | `bool?` | — | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `CollapsedBackground` | `string` | "#000000" (в пресете "#000000") | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `CollapsedOpacity` | `double` | 1 | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |

## Application/CursorSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CursorStyle` | `string` | "Windows" | `SettingsCursors.cs` | `CursorScheme.cs`, `CustomizationProfile.cs` |
| `CursorPalette` | `string` | "Glass" | `SettingsCursors.cs` | `CursorScheme.cs`, `CustomizationProfile.cs` |
| `CursorSize` | `int` | 32 | `SettingsCursors.cs` | `CursorScheme.cs`, `CustomizationProfile.cs` |
| `CursorShadow` | `bool` | true | `SettingsCursors.cs` | `CursorScheme.cs`, `CustomizationProfile.cs` |

## Application/CursorTrailSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CursorTrailEnabled` | `bool` | — (в пресете false) | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |
| `CursorTrailPreset` | `string` | "Neon" | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailColor` | `string` | "" | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailLength` | `int` | 100 (в пресете 100) | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailSize` | `int` | 100 (в пресете 100) | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailOpacity` | `int` | 90 (в пресете 90) | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailDensity` | `int` | 100 (в пресете 100) | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailClick` | `string` | "Preset" | `SettingsCursorTrail.cs` | `CursorTrailPresets.cs`, `CustomizationProfile.cs` |
| `CursorTrailFrameRate` | `int` | 60 (в пресете 60) | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |
| `CursorTrailPauseGames` | `bool` | true | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |
| `CursorTrailPauseFullscreen` | `bool` | true | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |
| `CursorTrailPauseBattery` | `bool` | — (в пресете false) | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |
| `CursorTrailHideFromCapture` | `bool` | — (в пресете false) | `SettingsCursorTrail.cs` | `CursorTrailController.cs`, `CustomizationProfile.cs` |

## Application/CustomWidgetSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CustomIslandWidgets` | `List<CustomWidgetDefinition>` | [] | `CustomWidgetCreationWindow.cs`, `SettingsDesktopWidgets.cs`, `SettingsWidgetBuilder.cs` | `CustomWidgetBuilderPlacement.cs`, `CustomWidgets.cs`, `FeatureResources.cs`, `MayBiTools.CustomWidgets.cs` +1 |

## Application/DesktopEffectsSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `DesktopEffect` | `string` | "None" | `SettingsEffects.cs`, `SettingsPresetShare.cs`, `SettingsSandbox.cs` | `CustomizationProfile.cs`, `DesktopEffectLayer.cs`, `DesktopEffectPolicy.cs`, `DesktopEffectsController.cs` +3 |
| `DesktopEffectIntensity` | `int` | 50 (в пресете 50) | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectLayer.cs`, `SettingsPresetFile.cs` |
| `DesktopEffectSpeed` | `int` | 100 (в пресете 100) | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectLayer.cs`, `SettingsPresetFile.cs` |
| `DesktopEffectSize` | `int` | 100 (в пресете 100) | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectLayer.cs`, `SettingsPresetFile.cs` |
| `DesktopEffectWind` | `int` | — (в пресете 0) | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectLayer.cs`, `SettingsPresetFile.cs` |
| `DesktopEffectPauseCovered` | `bool` | true | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectsController.cs` |
| `DesktopEffectPauseBattery` | `bool` | true | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectsController.cs` |
| `DesktopEffectPauseGames` | `bool` | true | `SettingsEffects.cs` | `CustomizationProfile.cs`, `DesktopEffectsController.cs` |

## Application/DockAttentionSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `DockNotificationBadges` | `bool` | true | — | `CustomizationProfile.cs`, `DockAttention.cs` |
| `DockAttentionBounce` | `bool` | true | — | `CustomizationProfile.cs`, `MayDockCoordinator.cs` |

## Application/DockClockSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ClosedClockPosition` | `string` | "Automatic" | `IslandProfilePreview.cs`, `SettingsCustomization.cs`, `SettingsDockClock.cs`, `SettingsLayoutPage.cs` | `CustomizationProfile.cs`, `IdleDock.cs`, `SettingsPresetFile.cs` |

## Application/FlexibleExperience.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `HoverFollowsWidgets` | `bool` | true | `SettingsCustomization.cs`, `SettingsFeatureResources.cs`, `ToolSettingsPreview.cs`, `WelcomeWindow.cs` | `CustomizationProfile.cs`, `HoverPagePolicy.cs`, `SettingsPresetFile.cs` |
| `FollowMonitorAnimation` | `bool` | true | `GeometrySettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsLayoutPage.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `DisplayFollow.cs`, `SettingsPresetFile.cs` |
| `FollowMonitorDuration` | `double` | 360 (в пресете 360) | `GeometrySettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsLayoutPage.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `DisplayFollow.cs`, `SettingsPresetFile.cs` |
| `ClosedAmbient` | `bool` | — (в пресете true) | `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `SettingsPresetFile.cs` |
| `DockEdge` | `string` | "Top" | `AmbiencePreviewScene.cs`, `AppearanceThemePreview.cs`, `DockPositionEditor.cs`, `GeneralSettingsPreview.cs` +12 | `ActionHintWindow.cs`, `AutoTuck.cs`, `CustomizationProfile.cs`, `DisplayFollow.cs` +6 |
| `DockVertical` | `double` | 50 (в пресете 90) | `DockPositionEditor.cs`, `SettingsDesktopStudio.cs`, `SettingsDockPlacement.cs`, `SettingsLayoutPage.cs` +1 | `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs`, `OverlaySettings.cs` +1 |
| `DockInset` | `double` | 8 (в пресете 0) | `DockPositionEditor.cs`, `SettingsDockPlacement.cs`, `SettingsLayoutPage.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs`, `OverlaySettings.cs` +1 |
| `AmbientPalette` | `string` | "Cover blend" (в пресете "Cover blend") | `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `AmbientDirection` | `string` | "Bottom" | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `FlexibleExperience.cs`, `SettingsPresetFile.cs` |
| `AmbientHeight` | `double` | 1 (в пресете 1.26) | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `FlexibleExperience.cs`, `SettingsPresetFile.cs` |
| `AmbientBalance` | `double` | .5 (в пресете 0.16) | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `FlexibleExperience.cs`, `SettingsPresetFile.cs` |
| `AmbientSoftness` | `double` | .5 (в пресете 0.4) | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `FlexibleExperience.cs`, `SettingsPresetFile.cs` |
| `AmbientSecondaryColor` | `string` | "#CB72D9" | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `WeatherCity` | `string` | "" | `SettingsWeatherPreview.cs`, `ToolSettingsPreview.cs` | `ExtraHoverViews.cs`, `MayFinderWindow.Slot.cs`, `WeatherView.cs` |
| `WeatherLatitude` | `double?` | — | — | `DesktopEffectPolicy.cs`, `SparkAccessories.cs`, `WeatherService.cs`, `WeatherView.cs` |
| `WeatherLongitude` | `double?` | — | — | `WeatherService.cs`, `WeatherView.cs` |
| `WeatherUnits` | `string` | "Celsius" | `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomWidgetBuilderPreview.cs`, `MayFinderWindow.Slot.cs`, `WeatherPresentation.cs`, `WeatherService.cs` +2 |

## Application/FocusDimSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `FocusDimEnabled` | `bool` | — (в пресете false) | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs`, `FocusDimSettings.cs` |
| `FocusDimWithTimer` | `bool` | — (в пресете false) | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs`, `FocusDimSettings.cs` |
| `FocusDimStrength` | `int` | 55 | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs` |
| `FocusDimStyle` | `string` | "Black" | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs` |
| `FocusDimFadeMs` | `int` | 260 (в пресете 260) | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimSettings.cs` |
| `FocusDimAllDisplays` | `bool` | true | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs` |
| `FocusDimPauseGames` | `bool` | true | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimSettings.cs` |
| `FocusDimPauseFullscreen` | `bool` | true | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs`, `FocusDimSettings.cs` |
| `FocusDimHideFromCapture` | `bool` | — (в пресете false) | `SettingsFocusDim.cs` | `CustomizationProfile.cs`, `FocusDimController.cs` |
| `FocusDimHotkeyEnabled` | `bool` | true | `SettingsFocusDim.cs` | `FocusDimController.cs`, `PreferenceReset.cs`, `WindowsShellSettings.cs` |
| `FocusDimHotkeyModifiers` | `string` | "Ctrl+Alt" | `SettingsFocusDim.cs` | `FocusDimController.cs`, `PreferenceReset.cs`, `WindowsShellSettings.cs` |
| `FocusDimHotkeyKey` | `string` | "F" | `SettingsFocusDim.cs` | `FocusDimController.cs`, `PreferenceReset.cs`, `WindowsShellSettings.cs` |

## Application/FrameGlowSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `FrameGlowEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FeatureResources.cs`, `FrameGlowController.cs` |
| `FrameGlowPreset` | `string` | "Aurora" | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowColorSource` | `string` | "Preset" | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FeatureResources.cs`, `FrameGlowController.cs`, `FrameGlowLook.cs` |
| `FrameGlowColor1` | `string` | "#7C5CFF" | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowColor2` | `string` | "#22D3EE" | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowEdge` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowIsland` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowLeftCapsule` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowRightCapsule` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowActivities` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowEdgeSpan` | `int` | 100 (в пресете 100) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowBrightness` | `int` | 80 (в пресете 80) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowSize` | `int` | 100 (в пресете 100) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowLine` | `int` | 100 (в пресете 100) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowSpeed` | `int` | 100 (в пресете 100) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowLook.cs` |
| `FrameGlowMusic` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FeatureResources.cs`, `FrameGlowLook.cs` |
| `FrameGlowFrameRate` | `int` | 30 (в пресете 30) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowPauseGames` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowPauseFullscreen` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowStillOnBattery` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |
| `FrameGlowHideFromCapture` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsFrameGlow.cs` | `CustomizationProfile.cs`, `FrameGlowController.cs` |

## Application/FunctionIconSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `FunctionIcons` | `Dictionary<string,string>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsFunctionIcons.cs` | `CustomizationProfile.cs`, `FunctionIconSettings.cs`, `SettingsPresetFile.cs` |

## Application/GameBoostSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `GameBoostEnabled` | `bool` | — (в пресете false) | `SettingsGameBoost.cs`, `SettingsModeMenu.cs` | `GameBoost.cs`, `GameBoostSettings.cs` |
| `GameBoostWindowsGameMode` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostNoBackgroundRecording` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostHighPerformancePower` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostDoNotDisturb` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostHighPriority` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostStopMayBiMotion` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostNoTransparency` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostNoPointerPrecision` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostPauseOneDrive` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostPauseIndexing` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostPauseUpdates` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostTrimStandby` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostCloseApps` | `bool` | — (в пресете false) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostApps` | `List<string>` | new() (в пресете []) | `SettingsGameBoost.cs` | `GameBoost.cs` |
| `GameBoostGames` | `List<string>` | new() (в пресете []) | `SettingsGameBoost.cs` | `GameBoost.cs`, `GameBoostSettings.cs` |
| `GameBoostScope` | `string` | "Any" | `SettingsGameBoost.cs` | `GameBoostSettings.cs` |
| `GameBoostNever` | `List<string>` | GameBoostPolicy.DefaultNever() | `SettingsGameBoost.cs` | `GameBoostSettings.cs` |
| `GameBoostIslandNotice` | `bool` | true | `SettingsGameBoost.cs` | `GameBoost.cs`, `InternalNotifications.cs` |

## Application/GlassTransparency.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `GlassOpacity` | `double` | .65 (в пресете 0.65) | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs`, `SettingsColors.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomWidgets.cs`, `CustomizationProfile.cs` +9 |
| `GlassPalette` | `string` | "Neutral" | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs`, `SettingsColors.cs`, `SettingsHome.cs` | `AppearancePacks.cs`, `AppearanceRuntime.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs` +4 |
| `GlassTintColor` | `string` | "#909090" (в пресете "#909090") | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs`, `GlassTransparency.cs` +2 |
| `GlassTintStrength` | `double` | .65 (в пресете 0.65) | `SettingsAppearancePage.cs`, `SettingsAppearanceTheme.cs` | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `CustomizationProfile.cs`, `GlassTransparency.cs` +2 |

## Application/HomePinRegistry.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `HomePinnedSettings` | `List<string>` | [] | `SettingsChangeFeedback.cs`, `SettingsHomePinnedSettings.cs`, `SettingsUndo.cs` | `CustomizationProfile.cs`, `SettingsPresets.cs` |

## Application/LanguageAccessibilitySettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `UiLanguage` | `string` | "en" | `CardDesktopParts.cs`, `SettingEffectOutcomes.cs`, `SettingsGeneralPreviews.cs`, `SettingsLanguageAccessibility.cs` +1 | `App.cs`, `Localization.cs`, `SettingsPresets.cs` |
| `AccessibilityTextScale` | `double` | 1 | `CardDesktopParts.cs`, `SettingEffectOutcomes.cs`, `SettingsGeneralPreviews.cs`, `SettingsLanguageAccessibility.cs` +1 | `Accessibility.cs` |
| `AccessibilityHighContrast` | `bool` | — (в пресете false) | `SettingsGeneralPreviews.cs`, `SettingsLanguageAccessibility.cs`, `SettingsScene.cs` | `Accessibility.cs` |

## Application/LiquidGlassSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `LiquidGlass` | `bool` | — (в пресете false) | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassDock` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassIsland` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassCapsules` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassFinder` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassStrength` | `int` | 60 (в пресете 60) | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |
| `LiquidGlassTint` | `int` | 22 | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `LiquidGlass.cs` |

## Application/LocalMediaSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `LocalMediaRegistrationEnabled` | `bool` | — (в пресете false) | `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs`, `WelcomeWindow.cs` | `App.cs`, `LocalMediaRegistration.cs` |
| `LocalMediaStartExpanded` | `bool` | — (в пресете false) | `SettingsGeneralPreviews.cs`, `SettingsGeneralWindows.cs` | — |
| `LocalMediaKeepOnTop` | `bool` | — (в пресете false) | `SettingsGeneralPreviews.cs`, `SettingsGeneralWindows.cs` | — |
| `LocalMediaAutoPlay` | `bool` | true | `SettingsGeneralPreviews.cs`, `SettingsGeneralWindows.cs` | — |
| `LocalMediaRewindSeconds` | `int` | 5 | `SettingsGeneralWindows.cs` | — |
| `LocalMediaForwardSeconds` | `int` | 5 | `SettingsGeneralWindows.cs` | — |
| `LocalMediaMenuColor` | `string` | "#242527" | `SettingsGeneralWindows.cs` | — |
| `LocalMediaMenuSelection` | `string` | "#40464B" | `SettingsGeneralWindows.cs` | — |

## Application/MayFinderAppearance.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayFinderStyle` | `string` | "Glass" | `AppearanceThemePreview.cs`, `IslandProfilePreview.cs`, `PanelSettingPreviewScene.cs`, `SettingEffectOutcomes.cs` +10 | `AppearancePacks.cs`, `AppearanceRuntime.cs`, `AppearanceThemeSettings.cs`, `AssistantVoiceView.cs` +17 |
| `MayFinderRightCapsuleEnabled` | `bool` | true | `CardDesktopParts.cs`, `QuickSetupModulePreviews.cs`, `SettingsChangeFeedback.cs`, `SettingsQuickSetup.cs` +2 | `CustomizationProfile.cs`, `HomePinRegistry.cs`, `MayFinderWindow.RightCapsule.cs`, `MayFinderWindow.cs` +2 |
| `MayFinderTrafficEnabled` | `bool` | true | `QuickSetupModulePreviews.cs`, `SettingsChangeFeedback.cs`, `SettingsQuickSetup.cs` | `MayFinderSlotSettings.cs` |
| `MayFinderCpuEnabled` | `bool` | true | `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderWidgets.cs` |
| `MayFinderRamEnabled` | `bool` | true | `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderWidgets.cs` |
| `MayFinderGpuEnabled` | `bool` | true | `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderWidgets.cs` |
| `MayFinderNetworkEnabled` | `bool` | true | `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderWidgets.cs` |
| `NetworkCountersAutomatic` | `bool` | false | `SettingsNetworkService.cs`, `SettingsScene.cs` | `MayFinderWidgets.cs`, `MayFinderWidgetsNetwork.cs` |

## Application/MayFinderCapsuleSizing.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayFinderLeftCapsuleWidth` | `double` | — (в пресете 0) | `QuickSetupModulePreviews.cs`, `SettingsFinderCapsuleSizing.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `MayFinderCapsuleSizing.cs`, `PreferenceReset.cs`, `SettingsPresetFile.cs` |
| `MayFinderLeftCapsuleHeight` | `double` | — (в пресете 0) | `SettingsFinderCapsuleSizing.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `MayFinderCapsuleSizing.cs`, `PreferenceReset.cs`, `SettingsPresetFile.cs` |
| `MayFinderRightCapsuleWidth` | `double` | — (в пресете 0) | `QuickSetupModulePreviews.cs`, `SettingsFinderCapsuleSizing.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `MayFinderCapsuleVisual.cs`, `MayFinderWindow.cs`, `PreferenceReset.cs` +1 |
| `MayFinderRightCapsuleHeight` | `double` | — (в пресете 0) | `SettingsFinderCapsuleSizing.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `MayFinderCapsuleVisual.cs`, `MayFinderWindow.cs`, `PreferenceReset.cs` +1 |

## Application/MediaUxSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MediaFollowsPlayback` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsMediaSources.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `Services.cs` |
| `ExcludeBrowserMedia` | `bool` | — (в пресете false) | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsMediaSources.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `Services.cs` |
| `BrowserMediaPreviews` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `MediaPreviewPolicy.cs`, `Services.cs` |
| `DockUnlocked` | `bool` | — (в пресете false) | `GeometrySettingsPreview.cs`, `SettingsLayoutPage.cs`, `SettingsMediaExperience.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `DockEditing.cs` |
| `PanelAutoHeight` | `bool` | true | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs` +5 | `AdaptiveIslandLayout.cs`, `AssistantView.cs`, `CustomizationProfile.cs`, `DockEditing.cs` +3 |
| `WaveformSource` | `string` | "Spectrum" | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsMediaExperience.cs`, `SettingsPreviewMotion.cs` +1 | `App.cs`, `CustomizationProfile.cs`, `GameForegroundRuntime.cs` |
| `WaveformSensitivity` | `double` | 1.35 (в пресете 3) | `GeneralSettingsPreview.cs`, `IslandSettingDemo.cs`, `SettingEffectPreview.cs`, `SettingsMediaExperience.cs` +2 | `CustomizationProfile.cs`, `LiveActivity.cs` |
| `MediaIntegrationEnabled` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsFeatureResources.cs`, `SettingsFeatureStatus.cs`, `ToolSettingsPreview.cs` | `FeatureResources.cs`, `MayBiResourceBudget.cs` |
| `LyricsEnabled` | `bool` | — (в пресете true) | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsFeatureStatus.cs`, `SettingsMediaExperience.cs` +1 | `LyricsView.cs` |
| `LyricsAnimation` | `string` | "Slide" | `SettingEffectOutcomes.cs`, `SettingsMediaExperience.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `LyricsView.cs`, `SettingsPresetFile.cs` |
| `LyricsTextMode` | `string` | "Original" | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsMediaExperience.cs` | `App.cs`, `ClosedLyrics.cs`, `CustomizationProfile.cs`, `LyricsSourcesControl.cs` +1 |
| `LyricsOffset` | `double` | — (в пресете 0) | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsCustomization.cs`, `SettingsMediaExperience.cs` | `ClosedLyrics.cs`, `CustomizationProfile.cs`, `LyricsView.cs` |
| `CountdownSound` | `string` | "Chime" (в пресете "Bell") | `SettingEffectOutcomes.cs`, `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `CountdownAudio.cs` |
| `CountdownSoundVolume` | `double` | .7 (в пресете 1) | `SettingEffectOutcomes.cs`, `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `CountdownAudio.cs` |
| `CountdownSoundFile` | `string` | "" | `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs` | `CountdownAudio.cs` |

## Application/ModeFeaturesSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `AdaptiveContrast` | `string` | "Auto" | `SettingsAppearancePage.cs` | `BackdropContrastSampler.cs`, `MayBiTools.Modes.cs`, `ModeContrastMaterial.cs` |
| `ManualContrastOpacity` | `double` | .75 (в пресете 0.75) | `SettingsAppearancePage.cs` | `MayBiTools.Modes.cs`, `ModeContrastMaterial.cs` |
| `ContextSuggestionsEnabled` | `bool` | — (в пресете false) | `ToolSettingsPreview.cs` | `MayBiTools.Modes.cs`, `QuickAccessView.cs` |
| `ModeQuietNotifications` | `bool` | — (в пресете false) | `ToolSettingsPreview.cs` | `ModeFeaturesSettings.cs`, `PremiumPreferences.cs` |
| `ActiveModeProfile` | `string` | "" | `SettingsScene.cs`, `ToolSettingsPreview.cs` | `MayBiTools.Modes.cs` |
| `ModeProfiles` | `List<ModeProfile>` | ModeProfile.Defaults() | `ToolSettingsPreview.cs` | `MayBiTools.Modes.cs` |
| `PreviousModeSnapshot` | `ModeSnapshot?` | — | `ToolSettingsPreview.cs` | `MayBiTools.Modes.cs`, `ModeFeaturesSettings.cs` |
| `VideoModeEnabled` | `bool` | — (в пресете false) | `GeneralSettingsPreview.cs` | `GameBoost.cs`, `MayBiTools.Modes.cs`, `PremiumPreferences.cs`, `VisibilityCoordinator.cs` |
| `VideoHideSurfaces` | `bool` | true | `GeneralSettingsPreview.cs` | `MayBiTools.Modes.cs`, `VisibilityCoordinator.cs` |
| `VideoQuietNotifications` | `bool` | true | `GeneralSettingsPreview.cs` | `MayBiTools.Modes.cs`, `PremiumPreferences.cs` |
| `LocalRulesEnabled` | `bool` | — (в пресете false) | `ToolSettingsPreview.cs` | `MayBiTools.Modes.cs`, `ModeFeaturesSettings.cs` |
| `LocalRulesPausedUntil` | `DateTimeOffset?` | — | — | `MayBiTools.Modes.cs`, `ModeFeaturesSettings.cs` |
| `LocalModeRules` | `List<LocalModeRule>` | new() (в пресете []) | — | `MayBiTools.Modes.cs` |
| `LocalAudioProfiles` | `List<LocalAudioProfile>` | new() (в пресете []) | — | `MayBiTools.Modes.cs` |
| `PetBodyColor` | `string` | "#23262D" (в пресете "#23262D") | `SettingsAppearanceOptions.cs`, `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |
| `PetEditorHat` | `bool` | — (в пресете false) | `SettingsAppearanceOptions.cs`, `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |
| `PetEditorMood` | `string` | "Calm" | `SettingsAppearanceOptions.cs`, `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |
| `PetEditorReduceMotion` | `bool` | — (в пресете false) | `PetAnimationPreview.cs`, `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` | `CustomizationProfile.cs`, `IslandSparkWalk.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |

## Application/Models.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `NotificationDelivery` | `string` | "Notch" (в пресете "Both") | `CardDesktopParts.cs`, `PanelSettingPreviewScene.cs`, `SettingsDesktopStudio.cs`, `SettingsNotificationCardScenes.cs` +4 | `App.cs`, `InternalNotifications.cs`, `NotificationReminders.cs` |
| `NotifyTimer` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsNotificationCards.cs` | `HomePinRegistry.cs`, `InternalNotifications.cs`, `NamedTimers.cs`, `TimerUnlockReminders.cs` |
| `NotifyFocus` | `bool` | true | `SettingsNotificationCards.cs` | `App.cs`, `InternalNotifications.cs` |
| `NotifyDownloads` | `bool` | true | `SettingsNotificationCards.cs` | `InternalNotifications.cs` |
| `NotifyUpdates` | `bool` | true | `SettingsNotificationCards.cs` | `InternalNotifications.cs` |
| `NotifyFailures` | `bool` | true | `SettingsNotificationCards.cs` | `InternalNotifications.cs` |
| `ExternalNotifications` | `bool` | — (в пресете false) | `SettingsExternalNotifications.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `App.cs`, `DockAttention.cs`, `InternalNotifications.cs`, `StartCompanionNotifications.cs` +1 |
| `ExternalNotificationPopup` | `bool` | true | `SettingsExternalNotifications.cs`, `SettingsNotificationCardScenes.cs`, `SettingsNotificationPreviews.cs` | `InternalNotifications.cs`, `NotificationReminders.cs` |
| `ExternalNotificationText` | `bool` | true | `SettingsExternalNotifications.cs`, `SettingsNotificationCardScenes.cs`, `SettingsNotificationPreviews.cs` | `NotificationBanner.cs`, `NotificationOverlay.cs`, `StartCompanionPanel.cs` |
| `ExternalNotificationQuietHours` | `bool` | — (в пресете false) | `SettingsExternalNotifications.cs`, `SettingsNotificationPreviews.cs` | `InternalNotifications.cs`, `NotificationReminders.cs` |
| `ExternalNotificationMuted` | `List<string>` | new() (в пресете []) | `SettingsExternalNotifications.cs` | `ExternalNotifications.cs` |
| `Preset` | `string` | "Mac" | `AmbiencePreviewScene.cs`, `DockPositionEditor.cs`, `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs` +16 | `CursorTrailSettings.cs`, `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs` +4 |
| `Width` | `double` | 228 (в пресете 400) | `AmbiencePreviewScene.cs`, `CustomWidgetCreationWindow.cs`, `DockPositionEditor.cs`, `GeneralSettingsPreview.cs` +14 | `ActionHintWindow.cs`, `AssistantAttachmentView.cs`, `AudioClipEditorView.cs`, `AutoTuck.cs` +35 |
| `Height` | `double` | 32 (в пресете 41) | `AmbiencePreviewScene.cs`, `DockPositionEditor.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs` +13 | `ActionHintWindow.cs`, `AdaptiveIslandLayout.cs`, `AssistantAttachmentView.cs`, `AssistantIsland.cs` +40 |
| `Radius` | `double` | 16 (в пресете 13) | `AmbiencePreviewScene.cs`, `CardDesktopParts.cs`, `IslandProfilePreview.cs`, `IslandSettingDemo.cs` +8 | `AppearancePacks.cs`, `AssistantIsland.cs`, `CustomizationProfile.cs`, `OverlayMaterial.cs` +5 |
| `CompactLayout` | `bool` | true | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandProfilePreview.cs` +5 | `AdaptiveIslandLayout.cs`, `AssistantWidgetTools.cs`, `CompactOverlay.cs`, `CustomizationProfile.cs` +13 |
| `StatusTabEnabled` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsCustomization.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `IslandPanelPresentation.cs`, `OverlaySettings.cs`, `OverlayWindow.cs` +1 |
| `HoverPeek` | `bool` | true | `GeneralSettingsPreview.cs`, `IslandSettingDemo.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +1 | `CompactOverlay.cs`, `CustomizationProfile.cs`, `HomePinRegistry.cs`, `WeatherRefresh.cs` |
| `DropReveal` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsInteractionFeatures.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `DragShelf.cs` |
| `DetachablePreviews` | `bool` | true (в пресете false) | `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `SettingsInteractionFeatures.cs` | `CustomizationProfile.cs`, `DetachedPreviews.cs`, `PeekCarousel.cs` |
| `CoverGestures` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsInteractionFeatures.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `InteractionFeatures.cs` |
| `GlassStyle` | `bool` | true (в пресете false) | `IslandProfilePreview.cs`, `IslandSettingDemo.cs`, `SettingEffectPreview.cs`, `SettingsAppearancePage.cs` +3 | `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `LiveActivity.cs`, `OverlaySettings.cs` +2 |
| `SettingsMaterial` | `string` | "" (в пресете "Solid") | `SettingsAppearancePage.cs`, `SettingsMaterial.cs`, `SettingsPreviewVariants.cs`, `SettingsSearch.cs` +1 | `CustomizationProfile.cs`, `PreferenceReset.cs`, `SettingsBackdrop.cs`, `SettingsPresetFile.cs` |
| `SettingsContentScale` | `double` | 1.0 (в пресете 1.0) | `SettingsContentScale.cs` | `CustomizationProfile.cs`, `PreferenceReset.cs` |
| `SettingsShowAll` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsEssentials.cs`, `SettingsGeneral.cs`, `SettingsGeneralPreviews.cs` +1 | `SettingsPresets.cs` |
| `LiveActivity` | `bool` | true | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `IslandSettingDemo.cs` +7 | `AmbientAudio.cs`, `ClosedMediaIcon.cs`, `CompactOverlay.cs`, `CustomizationProfile.cs` +3 |
| `ClosedMediaIcon` | `string` | "Waveform" (в пресете "Artwork") | `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `SettingsCustomization.cs`, `SettingsInteractionFeatures.cs` +2 | `ClosedMediaIcon.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `ClosedMediaContent` | `string` | "Title" (в пресете "Waveform") | `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `IslandSettingDemo.cs`, `SettingEffectPreview.cs` +4 | `ClosedLyrics.cs`, `ClosedMediaIcon.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `ReactiveFeedback` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsControls.cs` | `App.cs`, `AppVolumeKeys.cs`, `LiveActivity.cs`, `OverlayFeedback.cs` |
| `SmartActivities` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `EnhancedInteraction.cs` |
| `AlbumAccent` | `bool` | false | `IslandSettingDemo.cs`, `SettingsAppearancePage.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `SettingsPresetFile.cs`, `ThemePalette.cs` |
| `TwoStageHover` | `bool` | false | `GeneralSettingsPreview.cs`, `IslandSettingDemo.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` | `CompactOverlay.cs`, `CustomizationProfile.cs`, `HomePinRegistry.cs`, `ThemePalette.cs` |
| `PanelWidth` | `double` | 384 (в пресете 526) | `IslandProfilePreview.cs`, `SettingsCustomization.cs`, `SettingsDesktopStudio.cs`, `SettingsLayoutPage.cs` +1 | `AdaptiveIslandLayout.cs`, `AssistantView.cs`, `CustomizationProfile.cs`, `DockEditing.cs` +4 |
| `PanelMaxHeight` | `double` | 408 (в пресете 417) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs` +6 | `AdaptiveIslandLayout.cs`, `AssistantView.cs`, `CustomizationProfile.cs`, `DockEditing.cs` +5 |
| `PanelPadding` | `double` | 32 | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandProfilePreview.cs` +6 | `AdaptiveIslandLayout.cs`, `AssistantView.cs`, `CustomizationProfile.cs`, `MediaLyricsLayout.cs` +3 |
| `PanelScale` | `double` | 1 (в пресете 1.04) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandProfilePreview.cs` +6 | `AdaptiveIslandLayout.cs`, `AssistantView.cs`, `AssistantVoiceOverlay.cs`, `CustomizationProfile.cs` +8 |
| `SectionGap` | `double` | 18 | `IslandProfilePreview.cs`, `SettingsCustomization.cs`, `SettingsLayoutPage.cs`, `SettingsScene.cs` | `CompactOverlay.cs`, `CustomizationProfile.cs`, `OverlaySettings.cs`, `SettingsPresetFile.cs` |
| `HoverWidth` | `double` | 350 (в пресете 447) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs` +7 | `CustomizationProfile.cs`, `DockEditing.cs`, `OverlaySettings.cs`, `PeekCarousel.cs` +1 |
| `HoverHeight` | `double` | 192 (в пресете 207) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs` +6 | `AssistantIsland.cs`, `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs` +4 |
| `HoverDelayMs` | `int` | 180 (в пресете 180) | `GeneralSettingsPreview.cs`, `IslandSettingDemo.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +1 | `AssistantIsland.cs`, `CustomizationProfile.cs`, `HomePinRegistry.cs`, `OverlaySettings.cs` +2 |
| `HoverDetailDelayMs` | `int` | 550 (в пресете 550) | `GeneralSettingsPreview.cs`, `IslandSettingDemo.cs`, `SettingsCustomization.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `OverlaySettings.cs`, `OverlayWindow.cs`, `PeekCarousel.cs` |
| `SwipeDistance` | `double` | 48 | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsCustomization.cs` | `CustomizationProfile.cs`, `PanelNavigation.cs`, `PeekCarousel.cs` |
| `GlassStrength` | `double` | 1 (в пресете 0.99) | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsAppearancePage.cs`, `SettingsChangeFeedback.cs` +3 | `AppearancePacks.cs`, `CustomizationProfile.cs`, `HomePinRegistry.cs`, `OverlaySettings.cs` +2 |
| `Clock24Hour` | `bool` | true | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +2 | `CustomWidgetBuilderPreview.cs`, `CustomWidgets.cs`, `CustomizationProfile.cs`, `ExtraHoverViews.cs` +5 |
| `ClockSeconds` | `bool` | — (в пресете false) | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +2 | `CustomizationProfile.cs`, `ModeFeaturesSettings.cs`, `OverlayWindow.cs`, `SettingsPresetFile.cs` |
| `ShowDate` | `bool` | true | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +2 | `CustomizationProfile.cs`, `IdleDock.cs`, `OverlayWindow.cs`, `SettingsPresetFile.cs` |
| `MonitorNetwork` | `bool` | true | `SettingsCustomization.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `OverlaySettings.cs`, `SystemMonitorOverlay.cs` |
| `MonitorStorage` | `bool` | true | `SettingsCustomization.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `OverlaySettings.cs`, `SystemMonitorOverlay.cs` |
| `MonitorProcesses` | `bool` | true | `SettingsCustomization.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `OverlaySettings.cs`, `SystemMonitorOverlay.cs` |
| `HoverViews` | `List<WidgetSetting>` | new[]{"media","timer","focus","calend… | `GeneralSettingsPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs`, `SettingsFeatureResources.cs` +2 | `CustomizationProfile.cs`, `DetachedPreviews.cs`, `HoverPagePolicy.cs`, `SettingsPresetFile.cs` +1 |
| `ClipboardHistory` | `bool` | — (в пресете true) | `CardDesktopParts.cs`, `SettingsScene.cs`, `SettingsWindow.cs`, `ToolSettingsPreview.cs` +1 | `App.cs`, `PreferenceReset.cs`, `SmartClipboardOverlay.cs` |
| `Tools` | `List<WidgetSetting>` | ToolNames.Keys.Select(id=>new WidgetS… | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsAppearanceRail.cs`, `SettingsChangeFeedback.cs` +11 | `App.TrayMenu.cs`, `AssistantProviderConnection.cs`, `AssistantProviderImageCheck.cs`, `AssistantProviderSettings.cs` +9 |
| `Performance` | `string` | "Auto" (в пресете "Maksimal") | `CardDesktopParts.cs`, `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsCardDesktop.cs` +11 | `CustomizationProfile.cs`, `FramePerformance.cs`, `MayBiTools.Modes.cs`, `MayDockWindow.cs` +4 |
| `WheelAction` | `string` | "volume" (в пресете "pages") | `GeneralSettingsPreview.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `EnhancedInteraction.cs` |
| `MiddleAction` | `string` | "toggle" | `GeneralSettingsPreview.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `EnhancedInteraction.cs` |
| `VolumeStep` | `int` | 2 | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `AppVolumeKeys.cs`, `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `MayFinderWindow.LeftActions.cs` |
| `HotkeyEnabled` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsWindow.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `HotkeyKey` | `string` | "I" | `GeneralSettingsPreview.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `HotkeyModifiers` | `string` | "Ctrl+Alt" | `GeneralSettingsPreview.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `Horizontal` | `double` | 50 (в пресете 50) | `DockPositionEditor.cs`, `MonitoringLayoutPreview.cs`, `SettingsCustomization.cs`, `SettingsDesktopStudio.cs` +4 | `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs`, `MayFinderEdgePolicy.cs` +3 |
| `Top` | `double` | 0 (в пресете 0) | `AmbiencePreviewScene.cs`, `DockPositionEditor.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs` +17 | `ActionHintWindow.cs`, `CornerStartSettings.cs`, `CustomizationProfile.cs`, `DesktopContextMenu.cs` +21 |
| `Monitor` | `string` | "" | `SettingEffectOutcomes.cs`, `SettingsDraft.cs`, `SettingsLayoutPage.cs`, `SettingsScene.cs` +2 | `CustomWidgetBuilderPlacement.cs`, `CustomizationProfile.cs`, `DockEditing.cs`, `EnvironmentWatch.cs` +12 |
| `DisplayMode` | `string` | "" (в пресете "Primary") | `GeometrySettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsLayoutPage.cs`, `SettingsScene.cs` +2 | `CustomWidgetBuilderPlacement.cs`, `CustomizationProfile.cs`, `DisplayFollow.cs`, `DockEditing.cs` +3 |
| `Background` | `string` | "#000000" (в пресете "#000000") | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `SettingsAppearancePage.cs` +6 | `AppearancePacks.cs`, `AppearanceThemeSettings.cs`, `ColorPicker.cs`, `CustomizationProfile.cs` +11 |
| `Accent` | `string` | "#FFFFFF" | `IslandProfilePreview.cs`, `SettingsArcDial.cs`, `SettingsCursorTrail.cs`, `SettingsFrameGlow.cs` +7 | `ActionHintWindow.cs`, `App.cs`, `AppearancePacks.cs`, `CursorArt.cs` +25 |
| `ControlFill` | `string` | "#16171B" | `IslandProfilePreview.cs`, `SettingEffectOutcomes.cs`, `SettingsAppearancePage.cs`, `SettingsControlAppearance.cs` +6 | `AssistantLocalVoiceSettings.cs`, `AssistantSetupOverview.cs`, `AssistantView.cs`, `AssistantVoiceView.cs` +20 |
| `ControlBorder` | `string` | "#303238" | `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `SettingEffectOutcomes.cs`, `SettingsAppearancePage.cs` +5 | `AssistantView.cs`, `AssistantVoiceView.cs`, `ColorPicker.cs`, `CompactOverlay.cs` +20 |
| `SelectionFill` | `string` | "#34373E" | `IslandProfilePreview.cs`, `SettingEffectOutcomes.cs`, `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` +6 | `AssistantControls.cs`, `AssistantLocalVoiceSettings.cs`, `AssistantSetupOverview.cs`, `AssistantView.cs` +18 |
| `PanelSwipe` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsInteractionFeatures.cs` | `CustomizationProfile.cs`, `PanelNavigation.cs` |
| `Opacity` | `double` | 1 | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandProfilePreview.cs` +12 | `CustomizationProfile.cs`, `DetachedPreviews.cs`, `EnhancedInteraction.cs`, `GlassTransparency.cs` +14 |
| `AnimationMs` | `double` | 420 (в пресете 400) | `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs`, `QuickSetupModulePreviews.cs` +7 | `AdaptiveIslandLayout.cs`, `AssistantIsland.cs`, `AutoTuck.cs`, `CompactOverlay.cs` +12 |
| `ReduceMotion` | `bool` | — (в пресете false) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `GeometrySettingsPreview.cs`, `IslandSettingDemo.cs` +22 | `AssistantIsland.cs`, `AssistantLauncher.cs`, `AssistantOrb.Characters.cs`, `AssistantOrb.cs` +27 |
| `HideFullscreen` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsInteractionFeatures.cs`, `SettingsModeMenu.cs` +2 | `App.cs`, `CornerStartWindow.cs`, `CustomWidgetBuilderPreview.cs`, `CustomWidgets.cs` +10 |
| `HideMaximized` | `bool` | — (в пресете true) | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsInteractionFeatures.cs` +1 | `App.cs`, `CustomWidgetBuilderPreview.cs`, `CustomWidgets.cs`, `CustomizationProfile.cs` +6 |
| `AlwaysTucked` | `bool` | — (в пресете false) | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsInteractionFeatures.cs`, `SettingsOrganization.cs` +1 | `AutoTuck.cs`, `CustomizationProfile.cs`, `OverlayWindow.cs`, `SettingsPresetFile.cs` |
| `TuckEdge` | `double` | 6 (в пресете 2) | `AmbiencePreviewScene.cs`, `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsChangeFeedback.cs` +3 | `AutoTuck.cs`, `CustomizationProfile.cs`, `DisplayFollow.cs`, `SettingsPresetFile.cs` |
| `TuckHotkeyEnabled` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsControls.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `TuckHotkeyKey` | `string` | "T" | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `TuckHotkeyModifiers` | `string` | "Ctrl+Alt" | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `VisibilityHotkeyEnabled` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsControls.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `VisibilityHotkeyKey` | `string` | "H" | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `VisibilityHotkeyModifiers` | `string` | "Ctrl+Alt" | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `App.cs`, `EnhancedInteraction.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `CategoryStyle` | `string` | "Dots" | `SettingsCustomization.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `OverlaySettings.cs` |
| `PanelNavigationStyle` | `string` | "Dots" (в пресете "Icons") | `IslandProfilePreview.cs`, `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` | `CustomizationProfile.cs`, `LauncherPresentation.cs`, `OverlaySettings.cs`, `SettingsPresetFile.cs` +1 |
| `NavigationIconsOffered` | `bool` | — (в пресете true) | — | `ThemePalette.cs` |
| `IslandRedesignApplied` | `bool` | — (в пресете true) | — | `ThemePalette.cs` |
| `LaunchStyle` | `string` | "IconsLabels" (в пресете "Icons") | `SettingsCustomization.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `LauncherPresentation.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `BoldMediaTitle` | `bool` | true | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsAppearancePage.cs`, `SettingsControlAppearance.cs` +3 | `AppearancePacks.cs`, `CompactOverlay.cs`, `CustomizationProfile.cs`, `DetachedPreviewViews.cs` +3 |
| `BoldHeadings` | `bool` | true | `IslandProfilePreview.cs`, `SettingEffectPreview.cs`, `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` +5 | `AppearancePacks.cs`, `CustomizationProfile.cs`, `HomePinRegistry.cs`, `LauncherPresentation.cs` +1 |
| `WaveformIdleMotion` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingEffectPreview.cs`, `SettingsControls.cs`, `SettingsPreviewMotion.cs` +1 | `CustomizationProfile.cs`, `LiveActivity.cs`, `SettingsPresetFile.cs` |
| `VolumeFeedback` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `AppVolumeKeys.cs`, `CustomizationProfile.cs`, `OverlayFeedback.cs` |
| `VolumeIndicatorStyle` | `string` | "Seam" | `GeneralSettingsPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsChangeFeedback.cs`, `SettingsControls.cs` | `CustomizationProfile.cs`, `OverlayFeedback.cs`, `SettingsPresetFile.cs`, `VolumeIndicatorWindow.cs` |
| `ReplaceSystemVolumeKeys` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `GeneralSettingsPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsGeneralWindows.cs` +2 | `AppVolumeKeys.cs` |
| `BrightnessFeedback` | `bool` | true | `GeneralSettingsPreview.cs`, `SettingsControls.cs`, `SettingsScene.cs` | `App.cs`, `CustomizationProfile.cs`, `LiveActivity.cs`, `OverlayFeedback.cs` |
| `RecentColors` | `List<string>` | new() (в пресете []) | `SettingsAmbiencePage.cs`, `SettingsAppearancePage.cs`, `SettingsColors.cs`, `SettingsCustomization.cs` +1 | `MayFinderEdgeMonitoring.Settings.cs` |
| `AutoCheckUpdates` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | — |
| `AutoStart` | `bool` | — (в пресете true) | `SettingsChangeFeedback.cs`, `SettingsCustomization.cs`, `SettingsGeneralPreviews.cs`, `SettingsScene.cs` +1 | `App.cs`, `Services.cs`, `SettingsPresets.cs` |
| `StartupMode` | `string` | "StartupFolder" | `CardDesktopParts.cs`, `SettingsGeneral.cs`, `SettingsGeneralPreviews.cs`, `SettingsStartup.cs` | `App.cs`, `Services.cs`, `SettingsPresets.cs` |
| `FocusMinutes` | `int` | 25 | `IslandProfilePreview.cs`, `SettingsCustomization.cs`, `SettingsScene.cs`, `SettingsWindow.cs` +1 | `CountdownView.cs`, `CustomWidgetBuilderPreview.cs`, `DetachedPreviewViews.cs`, `PeekCarousel.cs` |
| `BreakMinutes` | `int` | 5 | `SettingsCustomization.cs`, `SettingsScene.cs`, `SettingsWindow.cs` | `App.cs`, `CountdownView.cs` |
| `Widgets` | `List<WidgetSetting>` | Defaults() | `GeneralSettingsPreview.cs`, `IslandProfilePreview.cs`, `SettingsCategories.cs`, `SettingsChangeFeedback.cs` +9 | `AssistantWidgetTools.cs`, `CompactOverlay.cs`, `CustomizationProfile.cs`, `DetachedPreviews.cs` +8 |
| `Shortcuts` | `List<Shortcut>` | new()     {         new() { Name = "E… | `IslandProfilePreview.cs`, `SettingsCategories.cs`, `SettingsChangeFeedback.cs`, `SettingsCustomization.cs` +11 | `CompactOverlay.cs`, `CornerStartAppearance.cs`, `CornerStartMenu.cs`, `ExtraHoverViews.cs` +5 |

## Application/MonitoringPerformanceSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MonitoringIntervalSeconds` | `int` | 2 | `SettingEffectOutcomes.cs`, `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `MonitoringCpuIntervalSeconds` | `int` | — (в пресете 0) | `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `MonitoringRamIntervalSeconds` | `int` | — (в пресете 0) | `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `MonitoringGpuIntervalSeconds` | `int` | 10 (в пресете 10) | `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `MonitoringNetworkIntervalSeconds` | `int` | — (в пресете 0) | `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `MonitoringDiskIntervalSeconds` | `int` | — (в пресете 0) | `SettingsChangeFeedback.cs`, `SettingsMonitoringPerformance.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |
| `EcoMode` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `GeneralSettingsPreview.cs`, `SettingsChangeFeedback.cs`, `SettingsModeMenu.cs` +2 | `AppProgress.cs`, `BackdropContrastSampler.cs`, `CustomizationProfile.cs`, `LiquidGlass.cs` +3 |
| `InterfaceRenderMode` | `string` | "Automatic" | `SettingEffectOutcomes.cs`, `SettingsChangeFeedback.cs`, `SettingsPerformanceCards.cs`, `SettingsScene.cs` | `CustomizationProfile.cs`, `MonitoringPerformanceSettings.cs` |

## Application/MonitoringPlacementSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayFinderMonitoringDirection` | `string` | "Vertical" | `MonitoringLayoutPreview.cs`, `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsMonitoringPlacement.cs` +1 | `CustomizationProfile.cs`, `MayFinderEdgeMonitoring.cs`, `SettingsPresetFile.cs` |
| `MayFinderMonitoringJoined` | `bool` | — (в пресете false) | `MonitoringLayoutPreview.cs`, `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsMonitoringPlacement.cs` +1 | `CustomizationProfile.cs`, `MayFinderEdgeMonitoring.Hide.cs`, `MayFinderEdgeMonitoring.Rail.cs`, `MayFinderEdgeMonitoring.cs` +1 |
| `MayFinderMonitoringAppearance` | `Dictionary<string,MonitoringWidgetApp…` | new(StringComparer.Ordinal) (в пресете {}) | — | `MayFinderEdgeMonitoring.cs`, `MonitoringPlacementSettings.cs` |
| `MayFinderMonitoringMoveEnabled` | `bool` | — (в пресете false) | `MonitoringLayoutPreview.cs`, `SettingEffectOutcomes.cs`, `SettingsDesktopWidgets.cs`, `SettingsMonitoringPlacement.cs` +2 | `MayFinderEdgeMonitoring.cs`, `MayFinderMonitoringPlacement.cs`, `PreferenceReset.cs` |
| `MayFinderMonitoringSnapToGrid` | `bool` | true | `SettingEffectOutcomes.cs`, `SettingsDesktopWidgets.cs`, `SettingsMonitoringPlacement.cs`, `SettingsScene.cs` +1 | `CustomWidgetBuilderPlacement.cs`, `CustomWidgets.cs`, `MayFinderMonitoringPlacement.cs`, `PreferenceReset.cs` |
| `MayFinderMonitoringGridSize` | `int` | 16 | `SettingEffectOutcomes.cs`, `SettingsMonitoringPlacement.cs`, `SettingsScene.cs`, `StartFinderPreviewScene.cs` +1 | `CustomWidgetBuilderPlacement.cs`, `CustomWidgets.cs`, `FloatingNotes.cs`, `MayBiTools.Desktop.cs` +2 |
| `MayFinderMonitoringPositions` | `Dictionary<string,MonitoringPinPosition>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsMonitoringPlacement.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgeMonitoring.Drag.cs`, `MayFinderEdgeMonitoring.Settings.cs`, `MayFinderEdgeMonitoring.cs`, `MayFinderMonitoringPlacement.cs` +1 |
| `MayFinderEdgeDiskActivityEnabled` | `bool` | — (в пресете false) | `SettingsDesktopWidgets.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgePolicy.cs`, `PreferenceReset.cs` |
| `MayFinderControlsAutoHide` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsMonitoringPlacement.cs`, `SettingsScene.cs`, `StartFinderPreviewScene.cs` | `HomePinRegistry.cs`, `MayFinderSmartHide.cs`, `PreferenceReset.cs` |
| `MayFinderLeftCapsuleAutoHide` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsMonitoringPlacement.cs`, `SettingsScene.cs`, `StartFinderPreviewScene.cs` | `HomePinRegistry.cs`, `MayFinderSmartHide.cs`, `PreferenceReset.cs` |
| `StartMenuAutoHide` | `bool` | true | `SettingsMonitoringPlacement.cs`, `SettingsScene.cs`, `StartFinderPreviewScene.cs` | `CornerStartWindow.cs`, `PreferenceReset.cs` |
| `MayFinderMonitoringAutoHide` | `bool` | true | `SettingsDesktopWidgets.cs`, `SettingsMonitoringPlacement.cs`, `SettingsScene.cs`, `StartFinderPreviewScene.cs` | `MayFinderMonitoringPlacement.cs`, `PreferenceReset.cs` |
| `MayFinderMonitoringAutoHideOverrides` | `Dictionary<string,bool>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsMonitoringPlacement.cs` | `MayFinderEdgeMonitoring.Settings.cs`, `MayFinderMonitoringPlacement.cs`, `PreferenceReset.cs` |
| `MayFinderMonitoringScaleOverrides` | `Dictionary<string,double>` | new(StringComparer.Ordinal) (в пресете {}) | — | `MayFinderEdgeMonitoring.Settings.cs`, `MayFinderEdgeMonitoring.cs`, `MayFinderMonitoringPlacement.cs` |
| `MayFinderMonitoringMoveOverrides` | `Dictionary<string,bool>` | new(StringComparer.Ordinal) (в пресете {}) | `MonitoringLayoutPreview.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgeMonitoring.Settings.cs`, `MayFinderEdgeMonitoring.cs`, `MayFinderMonitoringPlacement.cs` |
| `MayFinderMonitoringSnapOverrides` | `Dictionary<string,bool>` | new(StringComparer.Ordinal) (в пресете {}) | `StartFinderPreviewScene.cs` | `MayFinderEdgeMonitoring.Settings.cs`, `MayFinderMonitoringPlacement.cs` |

## Application/NotificationReminders.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ExternalNotificationMergeMinutes` | `int` | 5 | `SettingsExternalNotifications.cs`, `SettingsNotificationPreviews.cs` | `NotificationReminders.cs`, `StartCompanionPanel.cs` |

## Application/OrganizationFeatureSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `LocalActivityHistory` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `SettingsOrganizationFeatures.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `MayBiTools.Organization.cs` |
| `LocalAppUsageHistory` | `bool` | — (в пресете false) | `SettingsOrganizationFeatures.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `MayBiTools.ForegroundUsage.cs`, `MayDockLibraryWindow.Extras.cs` |
| `LocalActivityRetentionDays` | `int` | 7 | `CardDesktopParts.cs`, `SettingsOrganizationFeatures.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `MayBiTools.ForegroundUsage.cs`, `MayBiTools.Organization.cs` |
| `PersistNotificationHistory` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `SettingsOrganizationFeatures.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `MayBiTools.Organization.cs` |
| `NotificationHistoryRetentionDays` | `int` | 7 | `CardDesktopParts.cs`, `SettingsOrganizationFeatures.cs`, `ToolSettingsPreview.cs` | `MayBiTools.Organization.cs` |

## Application/PetProfiles.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PetProfiles` | `Dictionary<string,PetPreferenceProfile>` | new(StringComparer.Ordinal) (в пресете {}) | — | `CustomizationProfile.cs`, `PetProfiles.cs` |
| `PetSparkFollowPointer` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |
| `PetSparkIdleMotion` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `IslandSparkWalk.cs`, `MayBiTools.Modes.cs`, `SettingsPresetFile.cs` |

## Application/PremiumPreferences.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CoverAmbient` | `bool` | true | `AmbiencePreviewScene.cs`, `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` +1 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SurfaceMaterial.cs` |
| `AmbientStrength` | `double` | .5 (в пресете 0.2) | `AmbiencePreviewScene.cs`, `PreviewDependencies.cs`, `SettingEffectPreview.cs`, `SettingsAmbiencePage.cs` +3 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `SettingsPresetFile.cs` +1 |
| `AmbientSpread` | `double` | .75 (в пресете 1.52) | `AmbiencePreviewScene.cs`, `SettingEffectPreview.cs`, `SettingsAmbiencePage.cs`, `SettingsAmbient.cs` +2 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `SettingsPresetFile.cs` +1 |
| `AmbientMotion` | `string` | "Drift" (в пресете "Breathe") | `AmbiencePreviewScene.cs`, `SettingEffectPreview.cs`, `SettingsAmbiencePage.cs`, `SettingsAmbient.cs` +2 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `EnhancedInteraction.cs`, `ModeFeaturesSettings.cs` +1 |
| `AmbientScope` | `string` | "All widgets" (в пресете "Music only") | `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `AmbientWidgets` | `List<string>` | Names.Keys.Where(id=>id!="tools").Con… | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `AmbientColorSource` | `string` | "Album cover" | `AmbiencePreviewScene.cs`, `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` +1 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `ModeContrastMaterial.cs`, `SettingsPresetFile.cs` |
| `AmbientCustomColor` | `string` | "#7AA8DC" | `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `AmbientAudioResponse` | `string` | "Responsive" | `AmbiencePreviewScene.cs`, `PreviewDependencies.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` +1 | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `AmbientSensitivity` | `double` | 1.4 (в пресете 3) | `AmbiencePreviewScene.cs`, `SettingsAmbiencePage.cs`, `SettingsChangeFeedback.cs` | `AmbientAudio.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |
| `InteractionMotion` | `string` | "Subtle" | `IslandSettingDemo.cs`, `SettingsGeometryPages.cs`, `SettingsWindow.cs` | `CustomizationProfile.cs`, `Motion.cs`, `SettingsPresetFile.cs` |
| `NotificationSeconds` | `double` | 12 (в пресете 10) | `SettingsChangeFeedback.cs`, `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `HomePinRegistry.cs`, `InternalNotifications.cs`, `NotificationBanner.cs` |
| `NotificationAnimation` | `string` | "Lift" | `SettingsChangeFeedback.cs`, `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `HomePinRegistry.cs`, `NotificationOverlay.cs` |
| `QuietHours` | `bool` | — (в пресете true) | `SettingsChangeFeedback.cs`, `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs`, `SettingsScene.cs` | `HomePinRegistry.cs`, `PremiumPreferences.cs` |
| `QuietStart` | `int` | 22 | `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs` | `PremiumPreferences.cs` |
| `QuietEnd` | `int` | 7 | `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs` | `PremiumPreferences.cs` |
| `NotificationsSnoozedUntil` | `DateTimeOffset?` | — | `SettingsNotificationCards.cs`, `SettingsNotificationPreviews.cs` | `PremiumPreferences.cs` |

## Application/PresetSchedule.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PresetScheduleEnabled` | `bool` | — (в пресете false) | `SettingsPresetSchedule.cs` | `App.cs`, `CustomizationProfile.cs`, `SettingsPresets.cs` |
| `PresetScheduleRules` | `List<PresetScheduleRule>` | new() (в пресете []) | `SettingsPresetSchedule.cs` | `App.cs`, `CustomizationProfile.cs`, `SettingsPresets.cs` |
| `PresetScheduleLastAppliedRule` | `PresetScheduleRule?` | — | — | `App.cs`, `CustomizationProfile.cs`, `SettingsPresets.cs` |

## Application/PrivacyDotSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PrivacyDotEnabled` | `bool` | true | `SettingsLayoutPage.cs` | `CustomizationProfile.cs`, `PrivacyDot.cs` |
| `PrivacyDotMicrophone` | `bool` | true | `SettingsLayoutPage.cs` | `CustomizationProfile.cs`, `PrivacyDot.cs` |

## Application/ProgressSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ProgressSteam` | `bool` | true | `SettingsNotificationCards.cs`, `SettingsNotificationProgress.cs`, `SettingsScene.cs` | `AppProgress.cs` |
| `ProgressBrowser` | `bool` | true | `SettingsNotificationCards.cs`, `SettingsNotificationProgress.cs`, `SettingsScene.cs` | `AppProgress.cs` |
| `ProgressCopy` | `bool` | true | `SettingsNotificationCards.cs`, `SettingsNotificationProgress.cs`, `SettingsScene.cs` | `AppProgress.cs` |
| `ProgressTiles` | `bool` | — (в пресете false) | — | `ProgressIsland.cs` |

## Application/QuickAccessSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `QuickAccessTiles` | `List<WidgetSetting>` | QuickAccessCatalog.Defaults() | `IslandProfilePreview.cs`, `SettingsScene.cs`, `SettingsWidgetOrder.cs`, `SettingsWindow.cs` +1 | `CustomizationProfile.cs`, `OverlaySettings.cs`, `QuickAccessView.cs` |

## Application/SettingsProduction.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `AutoDownloadUpdates` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | — |
| `AutoInstallMayBiUpdates` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `SettingsChangeFeedback.cs`, `SettingsMayBiReleaseDownload.cs` | `MayBiAutoUpdate.cs` |

## Application/ThemePalette.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `SurfaceAccents` | `Dictionary<string, string>` | new(StringComparer.Ordinal) (в пресете {}) | — | `AppearancePacks.cs`, `CustomizationProfile.cs`, `PreferenceReset.cs`, `SettingsPresetFile.cs` +1 |
| `ThemeMigrated` | `bool` | — (в пресете true) | — | `AppearancePacks.cs`, `CustomizationProfile.cs`, `PreferenceReset.cs`, `SettingsPresetFile.cs` +1 |

## Application/TrackColorSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `TrackColorsEnabled` | `bool` | — (в пресете false) | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `FeatureResources.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs` +1 |
| `TrackColorParts` | `List<string>` | [.. TrackColorPolicy.DefaultParts] | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs` |
| `TrackColorStrength` | `double` | .7 (в пресете 0.7) | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs`, `TrackColors.cs` |
| `TrackColorSource` | `string` | "Main" | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs` |
| `TrackColorStyle` | `string` | "Vivid" (в пресете "Vivid") | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs` |
| `TrackColorSpeed` | `string` | "Smooth" | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs`, `TrackColors.cs` |
| `TrackColorKeepWhenPaused` | `bool` | — (в пресете false) | `SettingsTrackColors.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `TrackColorSettings.cs`, `TrackColors.cs` |

## Application/UiSoundSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `UiSoundsEnabled` | `bool` | — (в пресете false) | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSounds.cs` |
| `UiSoundPack` | `string` | "Soft" | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSounds.cs` |
| `UiSoundVolume` | `int` | 45 | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSounds.cs` |
| `UiSoundClick` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSoundSynth.cs` |
| `UiSoundToggle` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSoundSynth.cs` |
| `UiSoundNotification` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSoundSynth.cs` |
| `UiSoundDockLaunch` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSoundSynth.cs` |
| `UiSoundDockSwitch` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSoundSynth.cs` |
| `UiSoundFollowQuiet` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSounds.cs` |
| `UiSoundPauseGames` | `bool` | true | `SettingsSounds.cs` | `CustomizationProfile.cs`, `UiSounds.cs` |

## Application/WallpaperRotationSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `WallpaperRotate` | `bool` | — (в пресете false) | — | `CustomizationProfile.cs`, `WallpaperRotation.cs` |
| `WallpaperRotateMinutes` | `int` | 30 (в пресете 30) | — | `CustomizationProfile.cs`, `WallpaperRotation.cs` |
| `WallpaperRotateFavorites` | `bool` | true | — | `CustomizationProfile.cs`, `WallpaperRotation.cs` |
| `WallpaperRotateShuffle` | `bool` | — (в пресете false) | — | `CustomizationProfile.cs`, `WallpaperRotation.cs` |
| `WallpaperRotatePauseGames` | `bool` | true | — | `CustomizationProfile.cs`, `WallpaperRotation.cs` |

## Application/WallpaperSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `WallpaperEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsPresetShare.cs` | `AppActionHints.cs`, `SettingsPresetFile.cs`, `WallpaperController.cs`, `WallpaperRotation.cs` |
| `WallpaperQuality` | `string` | "Balanced" (в пресете "Balanced") | `SettingsChangeFeedback.cs` | `WallpaperController.cs` |
| `WallpaperFps` | `int` | 30 (в пресете 30) | `SettingsChangeFeedback.cs` | `WallpaperController.cs` |
| `WallpaperSceneResolution` | `string` | "Display" | — | `WallpaperController.cs` |
| `WallpaperShowTypeBadges` | `bool` | true | — | — |
| `WallpaperRememberManagerTab` | `bool` | true | — | — |
| `WallpaperManagerHomeTab` | `string` | "collection" | — | — |
| `WallpaperLibrary` | `List<WallpaperEntry>` | new() (в пресете []) | `SettingsChangeFeedback.cs`, `SettingsSandbox.cs`, `SettingsScene.cs`, `SettingsWallpaperPublicCatalog.cs` +1 | `AppActionHints.cs`, `RuntimeRecovery.cs`, `SettingsPresetFile.cs`, `WallpaperController.cs` +1 |
| `WallpaperAssignments` | `List<WallpaperAssignment>` | new() (в пресете []) | `SettingsChangeFeedback.cs`, `SettingsScene.cs`, `SettingsWallpaperPublicCatalog.cs`, `SettingsWallpapers.cs` | `AppActionHints.cs`, `SettingsPresetFile.cs`, `WallpaperController.cs`, `WallpaperRotation.cs` |
| `WallpaperProfiles` | `List<WallpaperAssignment>` | new() (в пресете []) | — | `WallpaperController.cs`, `WallpaperRotation.cs` |
| `WallpaperLockProfiles` | `List<WallpaperLockProfile>` | new() (в пресете []) | `SettingsWallpapers.cs` | `RuntimeRecovery.cs`, `WallpaperController.cs` |
| `WallpaperRestoreLockScreenFrame` | `bool` | true | — | `RuntimeRecovery.cs` |
| `WallpaperPauseFullscreen` | `bool` | true | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperPauseMaximized` | `bool` | true | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperPauseBattery` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperPauseBusy` | `int` | — (в пресете 0) | — | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperPauseLocked` | `bool` | true | — | `WallpaperController.cs` |
| `WallpaperPausePerMonitor` | `bool` | true | `SettingsChangeFeedback.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperParallaxEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperParallaxStyle` | `string` | "Depth" | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperParallax.cs` |
| `WallpaperParallaxStrength` | `int` | 45 | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperParallax.cs` |
| `WallpaperParallaxSmoothness` | `int` | 60 (в пресете 60) | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperParallax.cs` |
| `WallpaperParallaxInvert` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperParallax.cs` |
| `WallpaperParallaxPauseBattery` | `bool` | true | `SettingsChangeFeedback.cs` | `CustomizationProfile.cs`, `WallpaperController.cs` |
| `WallpaperLiveLockEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | `LiveLockScreen.cs` |
| `WallpaperLiveLockIdleMinutes` | `int` | 5 | `SettingsChangeFeedback.cs` | `LiveLockScreen.cs` |
| `WallpaperLiveLockSyncFrame` | `bool` | true | `SettingsChangeFeedback.cs` | `LiveLockScreen.cs` |
| `WallpaperLockModFeed` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | `AppActionHints.cs`, `LiveLockScreen.cs`, `WallpaperController.cs` |
| `WallpaperEnginePath` | `string` | "" | `SettingsChangeFeedback.cs` | `WallpaperController.cs` |
| `WallpaperSceneHostPath` | `string` | "" | `SettingsChangeFeedback.cs`, `SettingsWallpaperPublicCatalog.cs` | `WallpaperController.cs` |
| `WallpaperSceneAssetsPath` | `string` | "" | `SettingsChangeFeedback.cs`, `SettingsWallpaperPublicCatalog.cs` | `WallpaperController.cs` |

## Application/WindowMotionSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `WindowMotionEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionController.cs` |
| `WindowMotionStyle` | `string` | "Spring" | `SettingsChangeFeedback.cs`, `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionEngine.cs` |
| `WindowMotionStrength` | `int` | 100 (в пресете 100) | `SettingsChangeFeedback.cs`, `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionEngine.cs` |
| `WindowMotionBounce` | `int` | 50 (в пресете 50) | `SettingsChangeFeedback.cs`, `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionEngine.cs` |
| `WindowMotionEdgeBounce` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionEngine.cs` |
| `WindowMotionPauseGames` | `bool` | true | `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionController.cs` |
| `WindowMotionPauseFullscreen` | `bool` | true | `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionController.cs` |
| `WindowMotionPauseBattery` | `bool` | — (в пресете false) | `SettingsWindowMotion.cs` | `CustomizationProfile.cs`, `WindowMotionController.cs` |

## Application/WindowPinSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `HighlightPinnedWindows` | `bool` | true | `SettingsScene.cs` | `CustomizationProfile.cs`, `WindowPins.cs` |
| `PinnedWindowColor` | `string` | "Accent" | — | `CustomizationProfile.cs`, `WindowPins.cs` |

## Features/Assistant/AssistantOrb.Characters.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PetCharacter` | `string` | "Spark" | `AssistantSettingsPreview.cs`, `IslandProfilePreview.cs`, `PetAnimationPreview.cs`, `SettingsAppearancePage.cs` +2 | `AssistantOrb.Characters.cs`, `AssistantOrb.cs`, `CustomizationProfile.cs`, `IslandSparkWalk.cs` +6 |

## Features/Assistant/PetReactionPolicy.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PetLiveReactions` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsScene.cs` | `App.cs`, `CustomizationProfile.cs`, `IslandSparkWalk.cs`, `PetLiveReactions.cs` +2 |
| `PetRareReactions` | `bool` | true | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` | `App.cs`, `CustomizationProfile.cs`, `IslandSparkWalk.cs`, `PetLiveReactions.cs` +2 |
| `PetReactionChance` | `int` | 15 | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsScene.cs` | `App.cs`, `CustomizationProfile.cs`, `IslandSparkWalk.cs`, `PetLiveReactions.cs` +2 |
| `PetReactionCooldownSeconds` | `int` | 90 (в пресете 90) | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs` | `CustomizationProfile.cs`, `PetReactionPolicy.cs` |
| `PowerTimerAppearance` | `string` | "Auto" | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsScene.cs` | `App.cs`, `CustomizationProfile.cs`, `SettingsPresetFile.cs` |

## Features/Assistant/SparkAccessories.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `PetSparkAccessories` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessoryMode` | `string` | "Auto" | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessory` | `string` | "NewYear" | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessoryHolidays` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessoryWeather` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessorySeasons` | `bool` | true | `SettingsAppearancePage.cs` | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |
| `PetSparkAccessoryAutoOff` | `string` | "" | — | `CustomizationProfile.cs`, `SettingsPresetFile.cs`, `SparkAccessories.cs` |

## Features/DesktopTools/DesktopToolsSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `FloatingNoteEnabled` | `bool` | true | `CardDesktopParts.cs`, `SettingsDesktopTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `FloatingNotes.cs`, `MayBiTools.Desktop.cs` |
| `FloatingNoteAutoHide` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `SettingsDesktopTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `FloatingNotes.cs`, `MayBiTools.Desktop.cs` |
| `FloatingNoteSnapToGrid` | `bool` | true | `SettingsDesktopTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `FloatingNotes.cs`, `MayBiTools.Desktop.cs` |
| `FloatingNoteZone` | `FloatingNoteZonePreferences` | new() | `ToolSettingsPreview.cs` | `FloatingNoteZoneEditor.cs`, `FloatingNotes.cs` |
| `MusicDuckingEnabled` | `bool` | — (в пресете false) | `SettingsDesktopTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Desktop.cs`, `MusicDuckingService.cs` |
| `MusicDuckingPercent` | `int` | 25 | `SettingsDesktopTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Desktop.cs`, `MusicDuckingService.cs` |
| `MusicDuckingTransitionMs` | `int` | 350 (в пресете 350) | `SettingsDesktopTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Desktop.cs`, `MusicDuckingService.cs` |
| `MusicDuckingApps` | `List<string>` | [] | `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Desktop.cs`, `MusicDuckingService.cs` |
| `PhoneTransferExpiryMinutes` | `int` | 10 (в пресете 10) | `SettingsDesktopTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Desktop.cs`, `MayBiTools.DesktopExpansion.cs`, `MayBiTools.PhonePackage.cs` |

## Features/Dock/DockAppGroups.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockAppGroups` | `List<MayDockAppGroup>` | [] | `QuickSetupModulePreviews.cs` | `DockAppGroups.cs`, `DockMineLayoutSnapshot.cs`, `MayDockAppGroupWindows.cs`, `MayDockLibraryWindow.Advanced.cs` +3 |
| `MayDockFileDropEnabled` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | — |

## Features/Dock/DockGenieAnimation.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockGenieAnimationEnabled` | `bool` | — (в пресете false) | `SettingsMayDockGenie.cs` | `DockGenieAnimation.cs`, `MayDockCoordinator.cs`, `MayDockWindow.cs` |
| `MayDockGenieAnimationStyle` | `string` | "classic" | `SettingsMayDockGenie.cs` | `DockGenieAnimation.cs` |
| `MayDockGenieAnimationDurationMs` | `int` | 450 (в пресете 450) | `SettingsMayDockGenie.cs` | `DockGenieAnimation.cs` |
| `MayDockGenieAnimateRestore` | `bool` | true | `SettingsMayDockGenie.cs` | `DockGenieAnimation.cs`, `MayDockCoordinator.cs` |

## Features/Dock/DockPanelOptions.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockOffsetX` | `int` | — (в пресете 0) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs` |
| `MayDockOffsetY` | `int` | — (в пресете 0) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs` |
| `MayDockZonePercent` | `int` | 100 (в пресете 100) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs` |
| `MayDockSegmented` | `bool` | — (в пресете false) | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.Options.cs`, `SettingsPresetFile.cs` |
| `MayDockSeparatorSize` | `int` | 12 | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockFolderHoverPreview` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | — |
| `MayDockWaveWidth` | `int` | 110 (в пресете 110) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `SettingsPresetFile.cs` |
| `MayDockIndicatorStyle` | `string` | "Line" | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockIndicatorLength` | `int` | 15 | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `SettingsPresetFile.cs` |
| `MayDockIndicatorThickness` | `int` | 2 | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `SettingsPresetFile.cs` |
| `MayDockIndicatorOpacity` | `int` | 100 (в пресете 100) | `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `SettingsPresetFile.cs` |
| `MayDockPinnedSizePercent` | `int` | 100 (в пресете 100) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockRunningSizePercent` | `int` | 100 (в пресете 100) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockUtilitySizePercent` | `int` | 100 (в пресете 100) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.Options.cs` | `DockPanelOptions.cs`, `SettingsPresetFile.cs` |

## Features/Dock/DockPersonalization.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockCustomNames` | `Dictionary<string,string>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `DockPersonalization.cs`, `MayDockDisplayProfiles.cs`, `MayDockLibraryCoordinator.cs` +1 |
| `MayDockItemOrder` | `List<string>` | [] | `QuickSetupModulePreviews.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs` |
| `MayDockHiddenUtilities` | `List<string>` | [] | `QuickSetupModulePreviews.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs` |

## Features/Dock/DockSelectedCustomization.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockItemAppearances` | `Dictionary<string,MayDockItemAppearance>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `QuickSetupModulePreviews.cs` | `DockSelectedCustomization.cs`, `DockSelectedCustomizationUi.cs` |
| `MayDockDividers` | `Dictionary<string,MayDockDividerKind>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs` | `DockSelectedCustomization.cs`, `DockSelectedCustomizationUi.cs`, `MayDockWindow.cs` |
| `MayStageAppPreferences` | `Dictionary<string,MayStageAppPreference>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `DockSelectedCustomization.cs`, `DockSelectedCustomizationUi.cs` |
| `MayDockSavedLayouts` | `List<MayDockSavedLayout>` | [] | — | `DockSelectedCustomization.cs`, `DockSelectedCustomizationUi.cs`, `MayDockCoordinator.cs` |
| `MayDockPreviousLayout` | `MayDockDisplayProfile?` | — | — | `DockSelectedCustomization.cs`, `MayDockCoordinator.cs` |
| `MayDockPreviousLibraryLayout` | `MayDockLibraryLayoutSnapshot?` | — | — | `DockSelectedCustomization.cs`, `MayDockCoordinator.cs` |

## Features/Dock/HotCorners.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `HotCornersEnabled` | `bool` | — (в пресете false) | — | `HotCorners.cs` |
| `HotCornerTopLeft` | `string` | "TaskView" | — | `HotCorners.cs` |
| `HotCornerTopRight` | `string` | "Library" | — | `HotCorners.cs` |
| `HotCornerBottomLeft` | `string` | "None" | — | `HotCorners.cs` |
| `HotCornerBottomRight` | `string` | "ShowDesktop" | — | `HotCorners.cs` |
| `HotCornerDelayMs` | `int` | 400 (в пресете 400) | — | `HotCorners.cs` |
| `HotCornerSize` | `int` | 6 | — | `HotCorners.cs` |
| `HotCornersPauseInFullscreen` | `bool` | true | — | `HotCorners.cs` |

## Features/Dock/MayDockCategorization.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockCategoryOverrides` | `Dictionary<string,string>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | — | `MayDockCoordinator.cs`, `MayDockLibraryCoordinator.cs`, `MayDockLibraryWindow.Extras.cs`, `MayDockLibraryWindow.cs` |

## Features/Dock/MayDockDisplayProfiles.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockIndependentDisplays` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs`, `SettingsSearch.cs` | `CustomWidgetBuilderPreview.cs`, `DockMonitorSession.cs`, `MayDockCoordinator.cs`, `PreferenceReset.cs` +1 |
| `MayDockDisplayProfiles` | `List<MayDockDisplayProfile>` | [] | `SettingsMayDock.cs`, `SettingsQuickSetup.cs` | `CustomWidgetBuilderPreview.cs`, `MayDockDisplayProfiles.cs`, `MayDockLibraryExtras.cs`, `MayDockLibraryWindow.Extras.cs` +2 |

## Features/Dock/MayDockLibraryAdvanced.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryAutoRefresh` | `bool` | true | `PanelSettingPreviewScene.cs` | `MayDockLibraryCoordinator.cs` |
| `MayDockSmartCollections` | `List<MayDockSmartCollection>` | [] | — | `MayDockLibraryAdvanced.cs`, `MayDockLibraryWindow.Advanced.cs`, `MayDockLibraryWindow.AdvancedDiagnostics.cs` |
| `MayDockLibraryRibbonPins` | `List<string>` | [] | — | `MayDockLibraryAdvanced.cs`, `MayDockLibraryWindow.Advanced.cs`, `MayDockLibraryWindow.AdvancedDiagnostics.cs`, `MayDockLibraryWindow.Extras.cs` |
| `MayDockLibraryIconImportUndo` | `Dictionary<string,string?>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | — | `MayDockLibraryAdvanced.cs` |
| `MayDockLibraryLabelSize` | `int` | 13 | — | `AppearancePacks.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs` +1 |
| `MayDockLibraryLabelMode` | `string` | "Always" | `SettingsSearch.cs` | `MayDockLibraryAdvanced.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryIconShape` | `string` | "Rounded" (в пресете "Rounded") | — | `AppearancePacks.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs` +2 |
| `MayDockLibraryShadow` | `int` | 0 (в пресете 0) | — | `AppearancePacks.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs` +1 |
| `MayDockLibraryAlignmentGuides` | `bool` | true | — | `MayDockLibraryWindow.Advanced.cs` |

## Features/Dock/MayDockLibraryCategoryLook.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryCategoryColors` | `Dictionary<string,string>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsLibraryLook.cs` | `MayDockLibraryCategoryLook.cs`, `MayDockLibraryWindow.CategoryLook.cs` |
| `MayDockLibraryCategoryIcons` | `Dictionary<string,string>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsLibraryLook.cs` | `MayDockLibraryCategoryLook.cs` |

## Features/Dock/MayDockLibraryExtras.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryUsage` | `Dictionary<string,MayDockLibraryUsage>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | — | `MayDockLibraryAdvanced.cs`, `MayDockLibraryExtras.cs`, `MayDockLibraryNew.cs`, `MayDockLibrarySearch.cs` +3 |

## Features/Dock/MayDockLibraryNew.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryNewLabels` | `bool` | true | — | `MayDockLibraryNew.cs` |

## Features/Dock/MayDockLibraryPreferences.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryView` | `string` | "Grid" (в пресете "Grid") | — | `MayDockLibraryPreferences.cs`, `MayDockLibraryWindow.ListView.cs` |
| `MayDockLibraryHotkeyEnabled` | `bool` | true | — | `MayDockLibraryHotkey.cs`, `OverlaySettings.cs`, `PreferenceReset.cs`, `WindowsShellSettings.cs` |
| `MayDockLibraryHotkeyModifiers` | `string` | "Ctrl+Alt" | — | `MayDockLibraryHotkey.cs`, `MayDockLibraryPreferences.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `MayDockLibraryHotkeyKey` | `string` | "L" | — | `MayDockLibraryHotkey.cs`, `MayDockLibraryPreferences.cs`, `OverlaySettings.cs`, `PreferenceReset.cs` +1 |
| `MayDockLibraryShowUtilities` | `bool` | false | — | `MayDockLibrarySettings.cs` |

## Features/Dock/MayDockLibrarySettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryEnabled` | `bool` | true | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsQuickSetup.cs` | `CustomWidgetBuilderPreview.cs`, `HotCorners.cs`, `MayDockCoordinator.cs`, `MayDockLibraryCoordinator.cs` +2 |
| `MayDockLibraryAutoAdd` | `bool` | true | — | — |
| `MayDockLibrarySearchAllApps` | `bool` | true | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryColumns` | `int` | 7 | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryRows` | `int` | 3 | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryIconSize` | `int` | 104 | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsChangeFeedback.cs` | `DockMineLayoutSnapshot.cs`, `HomePinRegistry.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryHorizontalSpacing` | `int` | 54 | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryVerticalSpacing` | `int` | 54 | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllIconSize` | `int` | 104 | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllHorizontalSpacing` | `int` | 54 | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllVerticalSpacing` | `int` | 54 | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllFieldWidth` | `int` | 100 (в пресете 100) | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllFieldHeight` | `int` | 100 (в пресете 100) | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryAllLayoutInitialized` | `bool` | — (в пресете true) | — | `MayDockLibrarySettings.cs` |
| `MayDockLibrarySnapToGrid` | `bool` | true | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryBlur` | `int` | — (в пресете 0) | — | `DockMineLayoutSnapshot.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs` +1 |
| `MayDockLibrarySortByCategory` | `bool` | — (в пресете false) | `QuickSetupModulePreviews.cs` | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.ActionPreviews.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibrarySortMode` | `string` | "Original" | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.ActionPreviews.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryPages` | `List<MayDockLibraryPageSettings>` | [] | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCoordinator.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibrarySettings.cs` +5 |
| `MayDockLibraryPagesInitialized` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.Customization.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryPageCapacity` | `int` | 21 | `PanelSettingPreviewScene.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCoordinator.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryItemSizes` | `Dictionary<string,int>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.Batch.cs` +1 |
| `MayDockLibraryAddedAt` | `Dictionary<string,long>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `QuickSetupModulePreviews.cs` | `MayDockLibraryNew.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.AppInfo.cs` |
| `MayDockLibraryPositions` | `List<MayDockLibraryPosition>` | [] | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibraryExtras.cs` +3 |
| `MayDockLibraryDim` | `int` | — (в пресете 0) | `SettingsChangeFeedback.cs` | `DockMineLayoutSnapshot.cs`, `HomePinRegistry.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryThemes.cs` +1 |
| `MayDockLibraryClearMigrated` | `bool` | — (в пресете true) | — | `MayDockLibrarySettings.cs` |
| `MayDockLibraryShowNames` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsSearch.cs` | `DockMineLayoutSnapshot.cs`, `HomePinRegistry.cs`, `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.Advanced.cs` +1 |
| `MayDockLibraryInitialized` | `bool` | — (в пресете false) | `QuickSetupModulePreviews.cs` | `MayDockLibrarySettings.cs` |
| `MayDockLibraryApps` | `List<Shortcut>` | [] | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockAppGroupWindows.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryCoordinator.cs` +7 |
| `MayDockLibraryCatalog` | `List<Shortcut>` | [] | `QuickSetupModulePreviews.cs` | `MayDockAppGroupWindows.cs`, `MayDockLibraryAdvanced.cs`, `MayDockLibraryExtras.cs`, `MayDockLibrarySettings.cs` +3 |
| `MayDockLibraryPersonalInitialized` | `bool` | — (в пресете true) | `QuickSetupModulePreviews.cs` | `MayDockLibrarySettings.cs` |
| `MayDockLibraryMode` | `string` | "Mine" | `QuickSetupModulePreviews.cs` | `MayDockLibraryCoordinator.cs`, `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryLegacyApps` | `List<Shortcut>` | [] | — | `MayDockLibrarySettings.cs`, `MayDockLibraryWindow.cs` |
| `MayDockLibraryLegacyPageBreaks` | `List<string>` | [] | — | `MayDockLibrarySettings.cs` |
| `MayDockLibraryKnownIds` | `List<string>` | [] | — | `MayDockLibrarySettings.cs` |
| `MayDockLibraryPageBreaks` | `List<string>` | [] | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `MayDockLibraryCustomization.cs`, `MayDockLibrarySettings.cs` |

## Features/Dock/MayDockLibraryThemes.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibraryTheme` | `string` | "Custom" | `SettingsLibraryLook.cs` | `MayDockLibraryThemes.cs`, `MayDockLibraryWindow.cs` |

## Features/Dock/MayDockLibraryWideSearch.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockLibrarySearchMore` | `bool` | true | — | `MayDockLibraryWindow.WideSearch.cs` |

## Features/Dock/MayDockSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayDockEnabled` | `bool` | true | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsMayDock.cs`, `SettingsQuickSetup.cs` +3 | `CustomWidgetBuilderPreview.cs`, `MayDockCoordinator.cs` |
| `MayDockShowRunning` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs`, `SettingsSearch.cs` | `MayDockCoordinator.cs` |
| `MayDockSeparateRunning` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs`, `SettingsSearch.cs` | `MayDockWindow.cs` |
| `MayDockMagnify` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockShowNames` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockClickMinimize` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockWindow.cs` |
| `MayDockRespectTaskbar` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsGeneralWindows.cs`, `SettingsMayDock.cs` +4 | `MayDockWindow.cs` |
| `MayDockEdge` | `string` | "Bottom" | `PanelSettingPreviewScene.cs`, `SettingsDesktopStudio.cs`, `SettingsMayDock.cs`, `SettingsPreviewPicking.cs` +1 | `MayDockCoordinator.cs`, `MayDockDisplayProfiles.cs`, `MayDockLibraryWindow.Motion.cs`, `MayDockLibraryWindow.cs` +2 |
| `MayDockMonitor` | `string` | "" | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `CustomWidgetBuilderPreview.cs`, `DockSelectedCustomization.cs`, `MayDockDisplayProfiles.cs`, `MayDockWindow.cs` +1 |
| `MayDockVisibility` | `string` | "Smart" | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockCoordinator.cs`, `MayDockDisplayProfiles.cs` |
| `MayDockIconSize` | `int` | 46 | `PanelSettingPreviewScene.cs`, `SettingsDesktopStudio.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockMagnification` | `int` | 65 | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockSpacing` | `int` | 5 | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockOpacity` | `int` | 86 | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockCornerRadius` | `int` | 24 | `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.Options.cs`, `SettingsPresetFile.cs` |
| `MayDockDesignVersion` | `int` | — (в пресете 2) | — | — |
| `MayDockIdleOpacity` | `int` | 45 | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `SettingsPresetFile.cs` |
| `MayDockIdleMonochrome` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `SettingsPresetFile.cs` |
| `MayDockIdleRail` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `SettingsPresetFile.cs` |
| `MayDockHoverAnimationMs` | `int` | 180 (в пресете 180) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `SettingsPresetFile.cs` |
| `MayDockHideAnimationMs` | `int` | 240 (в пресете 240) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `SettingsPresetFile.cs` |
| `MayDockIconStyle` | `string` | "Rounded" (в пресете "Rounded") | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs`, `MayDockWindow.cs`, `SettingsPresetFile.cs` |
| `MayDockSharedAppIcons` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs` | `HomePinRegistry.cs`, `MayDockLibraryWindow.Extras.cs`, `MayDockLibraryWindow.ListView.cs`, `MayDockLibraryWindow.cs` +1 |
| `MayDockHoverPreviews` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockWindow.cs` |
| `MayDockPreviewDelayMs` | `int` | 350 (в пресете 350) | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | `MayDockDisplayProfiles.cs` |
| `MayDockFolderStacks` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsMayDock.cs` | — |
| `MayDockCustomIcons` | `Dictionary<string,string>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | `QuickSetupModulePreviews.cs` | `DockMineLayoutSnapshot.cs`, `DockPersonalization.cs`, `MayDockDisplayProfiles.cs`, `MayDockLibraryAdvanced.cs` +2 |
| `MayDockPins` | `List<Shortcut>` | DockPinPolicy.Defaults() | `QuickSetupModulePreviews.cs`, `SettingsMayDock.cs` | `MayDockAppGroupWindows.cs`, `MayDockCoordinator.cs`, `MayDockDisplayProfiles.cs`, `MayDockLibraryExtras.cs` +2 |
| `MayStageEnabled` | `bool` | true | `CardDesktopParts.cs`, `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsChangeFeedback.cs` +4 | `MayDockCoordinator.cs` |
| `MayStageIncludeMinimized` | `bool` | true | `PanelSettingPreviewScene.cs` | `MayStageWindow.cs` |
| `MayStageHideActive` | `bool` | true | `PanelSettingPreviewScene.cs` | `MayStageWindow.cs` |
| `MayStageMonitor` | `string` | "" | `PanelSettingPreviewScene.cs` | `DockSelectedCustomization.cs`, `MayDockDisplayProfiles.cs`, `MayStageWindow.cs`, `PreferenceReset.cs` |
| `MayStageEdge` | `string` | "Right" | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsDesktopStudio.cs`, `SettingsScene.cs` | `MayDockCoordinator.cs`, `MayDockDisplayProfiles.cs`, `MayStageWindow.cs` |
| `MayStageVisibility` | `string` | "Smart" | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `MayDockCoordinator.cs`, `MayDockDisplayProfiles.cs`, `MayStageWindow.cs` |
| `MayStagePreviewSize` | `int` | 200 (в пресете 200) | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `MayDockDisplayProfiles.cs`, `MayStageWindow.cs` |
| `MayStageMaxCards` | `int` | 5 | `PanelSettingPreviewScene.cs` | `MayDockDisplayProfiles.cs`, `MayStageWindow.cs` |
| `MayStageShowWindowTitle` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `MayStageArrange.cs`, `MayStageWindow.cs` |
| `MayStageLivePreviews` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageWindow.cs` |

## Features/Dock/MayStageSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayStageGroupByApp` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `MayStageSettings.cs` |
| `MayStageCompactStack` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsScene.cs` | `MayStageWindow.Collections.cs`, `MayStageWindow.cs` |
| `MayStageAutoSize` | `bool` | true | — | `MayStageWindow.cs` |
| `MayStagePrivateApps` | `List<string>` | [] | — | `MayStageSettings.cs` |
| `MayStageGroups` | `List<MayStageWindowGroup>` | [] | — | `MayStageSettings.cs`, `MayStageWindow.Collections.cs` |
| `MayStageCardStyle` | `string` | "Glass" | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageArrange.cs`, `MayStageSettings.cs` |
| `MayStageHighlightActive` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageArrange.cs` |
| `MayStageTitlesOnHover` | `bool` | — (в пресете false) | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageArrange.cs` |
| `MayStageOrder` | `string` | "Opened" (в пресете "Opened") | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs` | `MayStageSettings.cs`, `MayStageWindow.cs` |
| `MayStageMiddleClick` | `string` | "None" | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs` | `MayStageSettings.cs`, `MayStageWindow.Arrange.cs` |
| `MayStageArrange` | `string` | "Off" | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageSettings.cs`, `MayStageWindow.Arrange.cs` |
| `MayStageArrangeGap` | `int` | 16 | `PanelSettingPreviewScene.cs`, `SettingsChangeFeedback.cs`, `SettingsScene.cs` | `MayStageSettings.cs`, `MayStageWindow.Arrange.cs` |

## Features/MayFinder/MayFinderEdgeSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayFinderEdgeCpuEnabled` | `bool` | — (в пресете false) | `SettingsDesktopWidgets.cs`, `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgePolicy.cs` |
| `MayFinderEdgeRamEnabled` | `bool` | — (в пресете false) | `SettingsDesktopWidgets.cs`, `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgePolicy.cs` |
| `MayFinderEdgeGpuEnabled` | `bool` | — (в пресете false) | `SettingsDesktopWidgets.cs`, `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgePolicy.cs` |
| `MayFinderEdgeNetworkEnabled` | `bool` | — (в пресете false) | `SettingsDesktopWidgets.cs`, `SettingsScene.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `MayFinderEdgePolicy.cs` |
| `MayFinderEdgeDiskEnabled` | `bool` | — (в пресете false) | — | `MayFinderDrivePins.cs` |
| `MayFinderEdgeDriveIds` | `System.Collections.Generic.List<string>` | [] | — | `MayFinderDrivePins.cs`, `PreferenceReset.cs` |
| `MayFinderDiskActivityEnabled` | `bool` | — (в пресете false) | `SettingsScene.cs`, `SettingsStartMenu.cs` | `MayFinderWidgets.cs`, `PreferenceReset.cs` |

## Features/MayFinder/MayFinderSlotSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `MayFinderLeftSlot` | `string` | "Network" | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsChangeFeedback.cs`, `SettingsQuickSetup.cs` +2 | `MayFinderSlotSettings.cs`, `PreferenceReset.cs` |

## Features/Productivity/TemporaryClipboard.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `ClipboardTemporaryMinutes` | `int` | 10 (в пресете 10) | `SettingsWindow.cs`, `ToolSettingsPreview.cs` | `SmartClipboardOverlay.cs` |
| `ClipboardTemporaryClearOnLock` | `bool` | true | `SettingsWindow.cs`, `ToolSettingsPreview.cs` | `SmartClipboardOverlay.cs` |

## Features/Start/CornerStartSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `StartMenuWinKey` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs`, `SettingsSearch.cs` +3 | `CornerStartCompanion.cs` |
| `StartMenuPhonePanel` | `bool` | true | `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `CornerStartCompanion.cs`, `CornerStartMenu.cs`, `CornerStartWindow.cs` |
| `StartSearchEverything` | `bool` | true | `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `CornerStartSearch.cs` |
| `StartEverythingPath` | `string` | "" | `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | — |
| `StartSearchEngine` | `string` | "Google" | `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `CornerStartSearch.cs`, `StartSearchServices.cs` |
| `StartSearchBrowser` | `string` | "" | `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `StartSearchServices.cs` |
| `StartBrowsers` | `List<StartBrowser>` | new() (в пресете []) | `SettingsStartMenu.cs` | `StartSearchServices.cs` |
| `StartCommandAliases` | `List<StartCommandAlias>` | new() (в пресете []) | `SettingsScene.cs` | `CornerStartResultActions.cs` |
| `StartPreferredAppVariants` | `Dictionary<string,string>` | new(StringComparer.OrdinalIgnoreCase) (в пресете {}) | — | `CornerStartResultActions.cs`, `CornerStartSearch.cs` |
| `StartMenuPlayful` | `bool` | true | `PanelSettingPreviewScene.cs`, `SettingsPetAppearance.cs`, `StartFinderPreviewScene.cs` | `CornerStartAppearance.cs`, `CornerStartExpedition.cs` |
| `StartMenuIconStyle` | `string` | "Concept10" (в пресете "Concept10") | `PanelSettingPreviewScene.cs`, `SettingsPetAppearance.cs`, `SettingsStartIconDesign.cs`, `StartFinderPreviewScene.cs` | `CornerStartExpedition.cs`, `CornerStartIcon.cs`, `CornerStartWindow.cs` |
| `StartMenuEnabled` | `bool` | true | `CardDesktopParts.cs`, `PanelSettingPreviewScene.cs`, `QuickSetupModulePreviews.cs`, `SettingsGeneralWindows.cs` +6 | `App.cs`, `CornerStartCompanion.cs`, `CornerStartExpedition.cs`, `CornerStartWindow.cs` +1 |
| `StartMenuCorner` | `string` | "BottomRight" | `CardDesktopParts.cs`, `PanelSettingPreviewScene.cs`, `SettingsDesktopStudio.cs`, `SettingsPetAppearance.cs` +2 | `CornerStartCompanion.cs`, `CornerStartExpedition.cs`, `CornerStartResize.cs`, `CornerStartWindow.cs` +3 |
| `StartMenuMonitor` | `string` | "" | `SettingsStartMenu.cs`, `StartFinderPreviewScene.cs` | `CornerStartWindow.cs`, `MayFinderEdgeMonitoring.cs` |
| `StartMenuWidth` | `double` | — (в пресете 0) | `SettingsStartMenu.cs` | `CornerStartMenu.cs`, `CornerStartResize.cs`, `CornerStartVisual.cs` |
| `StartMenuHeight` | `double` | — (в пресете 0) | `SettingsStartMenu.cs` | `CornerStartMenu.cs`, `CornerStartResize.cs`, `CornerStartVisual.cs` |
| `StartMenuKeepOpen` | `bool` | — (в пресете false) | — | `CornerStartMenu.cs`, `CornerStartPin.cs` |
| `StartPowerConfirm` | `bool` | — (в пресете false) | `SettingsStartMenu.cs` | `StartPower.cs` |
| `StartShowGreeting` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `SettingsStartSectionsPreview.cs` | `CornerStartAppearance.cs`, `CornerStartMenu.cs`, `CornerStartWindow.cs`, `HomePinRegistry.cs` |
| `StartShowPinned` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs` | `CornerStartMenu.cs`, `HomePinRegistry.cs`, `StartContentSettings.cs` |
| `StartShowTools` | `bool` | true | `SettingsStartContent.cs`, `SettingsStartSectionsPreview.cs` | `CornerStartAppearance.cs`, `CornerStartMenu.cs` |
| `StartHideEmpty` | `bool` | true | `SettingsStartContent.cs` | `CornerStartMenu.cs`, `StartContentSettings.cs` |
| `StartPhoneOpenApp` | `bool` | true | `SettingsStartContent.cs` | — |
| `StartPhoneWindowsSettings` | `bool` | true | `SettingsStartContent.cs` | — |

## Features/Start/StartBackgroundSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `StartBackgroundPath` | `string` | "" | `QuickSetupModulePreviews.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `PreferenceReset.cs`, `StartBackground.cs` |
| `StartBackgroundDim` | `double` | 48 | `SettingsChangeFeedback.cs`, `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `HomePinRegistry.cs`, `PreferenceReset.cs`, `StartBackground.cs` |
| `StartBackgroundSaturation` | `double` | 100 (в пресете 100) | `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `PreferenceReset.cs`, `StartBackground.cs` |
| `StartBackgroundOpacity` | `double` | 100 (в пресете 100) | `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `PreferenceReset.cs`, `StartBackground.cs` |
| `StartBackgroundBlur` | `double` | 0 (в пресете 0) | `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `PreferenceReset.cs`, `StartBackground.cs` |
| `StartBackdropBlur` | `double` | .35 (в пресете 0.35) | `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartWindow.cs`, `PreferenceReset.cs`, `StartBackgroundPreview.cs`, `StartCompanionPanel.cs` |
| `StartBackgroundFit` | `string` | "Cover" | `SettingsSearch.cs`, `SettingsStartMenuAppearance.cs` | `CornerStartBackground.cs`, `PreferenceReset.cs`, `StartBackground.cs` |

## Features/Start/StartContentSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `StartContentMode` | `string` | "Recent" | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `SettingsStartSectionsPreview.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `HomePinRegistry.cs`, `PreferenceReset.cs`, `StartContentSettings.cs` +1 |
| `StartContentEnabled` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `StartFinderPreviewScene.cs` | `CornerStartMenu.cs`, `CustomizationProfile.cs`, `PreferenceReset.cs`, `StartContentSettings.cs` +1 |
| `StartRecommendedRows` | `int` | 2 | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `SettingsStartSectionsPreview.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `PreferenceReset.cs`, `SettingsPresetFile.cs`, `StartContentSettings.cs` |
| `StartRecommendedApps` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `PreferenceReset.cs`, `StartContentSettings.cs` |
| `StartRecommendedFiles` | `bool` | true | `SettingsChangeFeedback.cs`, `SettingsStartContent.cs`, `StartFinderPreviewScene.cs` | `CustomizationProfile.cs`, `PreferenceReset.cs`, `StartContentSettings.cs` |

## Features/Tools/CaptureToolsSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CaptureRecordingFolder` | `string` | "" | `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecordingAutoSave` | `bool` | — (в пресете false) | `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecording720p` | `bool` | — (в пресете false) | `SettingsCaptureTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecordingFps` | `int` | 30 (в пресете 30) | `SettingsCaptureTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecordingCountdown` | `int` | 3 | `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecordingSystemAudio` | `bool` | — (в пресете false) | `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureRecordingMicrophone` | `bool` | — (в пресете false) | `SettingsCaptureTools.cs`, `SettingsScene.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |
| `CaptureOcrLanguage` | `string` | "auto" | `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `CustomizationProfile.cs`, `MayBiTools.Capture.cs` |

## Features/Tools/Settings.CaptureExpansion.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `CaptureQuality` | `int` | 85 | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs` |
| `CaptureBitrateMbps` | `int` | — (в пресете 0) | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs` |
| `CaptureCodec` | `string` | "H264" | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs` |
| `CaptureSystemEndpoint` | `string` | "" | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs` |
| `CaptureMicrophoneEndpoint` | `string` | "" | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs`, `MayBiTools.MicrophoneProbe.cs` |
| `CaptureMaximumHeight` | `int` | — (в пресете 0) | — | `MayBiTools.Capture.cs`, `MayBiTools.CaptureExpansion.cs` |
| `CaptureRecordingReserveMiB` | `int` | 512 | `PanelSettingPreviewScene.cs`, `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `MayBiTools.RecordingSpace.cs` |
| `CaptureRecordingWarningMinutes` | `int` | 2 | `PanelSettingPreviewScene.cs`, `SettingsCaptureTools.cs`, `ToolSettingsPreview.cs` | `MayBiTools.RecordingSpace.cs` |
| `CaptureMicrophoneProbeSeconds` | `int` | 3 | — | `MayBiTools.MicrophoneProbe.cs` |
| `CaptureEraseMicrophoneProbeOnClose` | `bool` | true | — | `MayBiTools.MicrophoneProbe.cs` |

## Features/WindowsShell/FileOperationPreviewSession.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `FileOperationPreviewOptions` | `Dictionary<string, string>` | new(StringComparer.Ordinal) (в пресете {}) | `SettingsNativeFileOperation.cs`, `SettingsNativeIntegrationLivePreviews.cs` | — |

## Features/WindowsShell/NativeRunDialogSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `NativeRunDialogEnabled` | `bool` | — (в пресете false) | `SettingsNativeRunDialog.cs` | `NativeRunDialogController.cs` |
| `NativeRunDialogLayout` | `string` | "classic" | `SettingsNativeRunDialog.cs` | `NativeRunDialogSettings.cs` |
| `NativeRunDialogTheme` | `string` | "windows_blur" | `SettingsNativeRunDialog.cs` | `NativeRunDialogSettings.cs` |
| `NativeRunDialogWidth` | `string` | "default" | `SettingsNativeRunDialog.cs` | `NativeRunDialogSettings.cs` |
| `NativeRunDialogCustomBackground` | `string` | "" | `SettingsNativeRunDialog.cs` | `NativeRunDialogSettings.cs` |
| `NativeRunDialogCustomCornerRadius` | `int` | -1 | `SettingsNativeRunDialog.cs` | `NativeRunDialogSettings.cs` |

## Features/WindowsShell/NativeSettingsStylerSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `SettingsStylerEnabled` | `bool` | — (в пресете false) | `SettingsNativeSettingsStyler.cs` | `NativeSettingsStylerController.cs` |
| `SettingsStylerTheme` | `string` | NativeSettingsStylerThemes.DefaultTitle (в пресете "Translucent Seamless") | `SettingsNativeSettingsStyler.cs` | `NativeSettingsStylerController.cs` |

## Features/WindowsShell/SteamExplorerSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `SteamExplorerEnabled` | `bool` | — (в пресете false) | `SettingsSteamExplorerIntegration.cs` | `App.SteamExplorer.cs`, `SteamExplorerIntegration.cs` |
| `SteamExplorerLayout` | `string` | "steam" | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerPosition` | `string` | "aboveThisPC" | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerIconStyle` | `string` | "icon" | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerNavigationIcon` | `string` | "" | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerGamesName` | `string` | "" | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerExcludedAppIds` | `string` | "228980" (в пресете "228980") | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerShowRecent` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerRecentDays` | `int` | 30 (в пресете 30) | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerShowNeverPlayed` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerShowStale` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerStaleMonths` | `int` | 6 | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerShowBiggest` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerBiggestCount` | `int` | 10 (в пресете 10) | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerShowUpdates` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | — |
| `SteamExplorerCleanupOnDisable` | `bool` | true | `SettingsSteamExplorerIntegration.cs` | `App.SteamExplorer.cs`, `SteamExplorerIntegration.cs` |

## Features/WindowsShell/WindowsShellSettings.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `WindowsTaskbarHideEnabled` | `bool` | — (в пресете false) | `CardDesktopParts.cs`, `SettingsChangeFeedback.cs`, `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs` +3 | `PreferenceReset.cs`, `WindowsShellController.cs` |
| `DesktopContextMenuEnabled` | `bool` | — (в пресете false) | `SettingsGeneralPreviews.cs`, `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs`, `SettingsWindowsIntegrationPreviews.cs` +1 | `AppDesktopContextMenu.cs` |
| `ExplorerStyleEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsDraft.cs`, `SettingsGeneralWindows.cs`, `SettingsQuickSetup.cs` +1 | `App.cs`, `ExplorerStyleController.cs` |
| `InvisibleWindowBordersEnabled` | `bool` | — (в пресете false) | `SettingsNativeIntegrationLivePreviews.cs`, `SettingsSystemWindowBorders.cs` | `WindowBorderController.cs` |
| `InvisibleWindowBordersSpecialWindows` | `bool` | — (в пресете false) | `SettingsSystemWindowBorders.cs` | `WindowBorderController.cs` |
| `MayFilesOperationStyleEnabled` | `bool` | — (в пресете false) | `SettingsNativeFileOperation.cs` | `App.cs` |
| `ExplorerReplacementEnabled` | `bool` | — (в пресете false) | `SettingsChangeFeedback.cs`, `SettingsDraft.cs`, `SettingsFileManagerLivePreview.cs`, `SettingsGeneralPreviews.cs` +4 | `App.cs`, `ExplorerStyleController.cs` |
| `FileManagerProvider` | `string` | "MayFiles" | `SettingsChangeFeedback.cs`, `SettingsFileManagerLivePreview.cs`, `SettingsGeneralPreviews.cs`, `SettingsGeneralWindows.cs` | `App.RunDialog.cs` |
| `WindowsTaskbarHotkeyModifiers` | `string` | "Ctrl+Alt" | `SettingsGeneralWindows.cs`, `SettingsScene.cs`, `SettingsSearch.cs`, `WelcomeWindow.cs` | `PreferenceReset.cs`, `WindowsShellController.cs`, `WindowsShellSettings.cs` |
| `WindowsTaskbarHotkeyKey` | `string` | "B" | `SettingsGeneralWindows.cs`, `SettingsScene.cs`, `SettingsSearch.cs`, `WelcomeWindow.cs` | `PreferenceReset.cs`, `WindowsShellController.cs`, `WindowsShellSettings.cs` |

## Motion/IslandSkins.cs

| Ключ | Тип | По умолчанию | Правится в | Читают |
|---|---|---|---|---|
| `IslandStyle` | `string` | IslandSkins.Classic (в пресете "Classic") | `SettingsAppearancePage.cs`, `SettingsIslandStyle.cs` | `CustomizationProfile.cs`, `IslandSkins.cs`, `OverlayMaterial.cs`, `PrivacyDot.cs` +1 |
