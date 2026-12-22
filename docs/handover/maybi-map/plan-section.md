## Карта MayBi

Коротко, где что лежит в коде (ветка `test`, коммит `c6323f7`). Полная карта: `docs/CODEBASE_MAP.md`, указатель всех файлов: `docs/CODEBASE_INDEX.md`. Пути от `src/MayBi`.

| Часть | Что делает | Ключевые файлы |
|---|---|---|
| Ядро | Старт, трей, тик раз в секунду, шина изменений | `Application/App.cs`, `App.TrayMenu.cs` |
| Настройки (данные) | Один класс `Settings`, черновик и Apply | `Application/Models.cs` + `*Settings.cs`, `UI/Settings/SettingsDraft.cs`, `docs/presets/default-preferences.json` |
| Окно настроек | Страницы, боковое меню, поиск, превью | `UI/Settings/SettingsWindow.cs` (`Navigate`), `SettingsCategories.cs`, `SettingsSidebar.cs`, `SettingsTheme.cs` |
| Остров | Закрытый вид, наведение, полная панель, уведомления | `UI/Island/OverlayWindow.cs`, `CompactOverlay.cs`, `PeekCarousel.cs`, `IslandPages.cs` |
| Капсулы (MayFinder) | Левая и правая капсулы, пункт управления, трей | `Features/MayFinder/MayFinderWindow*.cs` |
| Музыка и тексты | Плеер, волна, текст песни, цвета обложки | `Application/Services.cs`, `Features/Media/*` |
| Уведомления и загрузки | Свои и чужие уведомления, прогресс | `Application/InternalNotifications.cs`, `Features/Notifications`, `Features/Activities` |
| MayDock | Док, значки, библиотека приложений, горячие углы | `Features/Dock/MayDockCoordinator.cs`, `MayDockWindow*.cs`, `MayDockLibraryWindow*.cs` |
| MayStage и закреп окон | Полоса окон, «всегда наверху» | `Features/Dock/MayStageWindow*.cs`, `Features/WindowsShell/WindowPins.cs` |
| Пуск MayBi | Капля в углу, поиск, питание, клавиша Win | `Features/Start/CornerStartWindow.cs`, `StartPower*.cs`, `StartKeyHook.cs` |
| Виджеты и мониторинг | Карточки рабочего стола, булавки у края, служба сети | `Features/DesktopTools/CustomWidget*.cs`, `Features/MayFinder/MayFinderWidgets*.cs`, `Features/System/SystemMonitor.cs` |
| Обои | Картинка, видео, HTML, сцены, экран блокировки | `Features/Wallpapers/WallpaperController.cs`, `src/MayBi.WallpaperWeb`, `native/LockScreenMod` |
| Эффекты | Снег и дождь, курсоры, шлейф, окна, свечение, звуки | `Features/Effects`, `Cursors`, `FrameGlow`, `Sounds` |
| Интеграция с Windows | Панели задач, Проводник, «Выполнить», «Параметры» | `Features/WindowsShell/*`, `tools/native-*` |
| Игровой режим и режимы | Бусты с откатом, профили, «Режим кино» (будущее «Принудительное скрытие») | `Features/System/GameBoost.cs`, `Application/ForegroundGameDetector.cs`, `Features/Tools/MayBiTools.Modes.cs`, `Application/VisibilityCoordinator.cs` |
| Инструменты | Запись экрана, OCR, медиатека, буфер, таймеры | `Features/Tools/*`, `Features/Productivity/*` |
| May Ai и Spark | Чат и голос, питомец | `Features/Assistant/AssistantRuntime.cs`, `AssistantOrb*.cs` |
| Стекло и темы | Материал, линза, цвета | `Motion/SurfaceMaterial.cs`, `Motion/LiquidGlass.cs`, `Application/ThemePalette.cs` |
| Сборка и выпуск | `build.ps1`, CI со снимками в логе, выпуск в MayBi-Releases | `.github/workflows/*`, `docs/maybi-releases.md` |
| Погода | Прогноз Open-Meteo на острове, в капсуле, в эффектах | `Features/Weather/WeatherService.cs`, `WeatherSchedule.cs`, `WeatherView.cs` |
| Точка приватности | Точка камеры и микрофона на острове | `UI/Island/PrivacyDot.cs`, `Application/PrivacyDotPolicy.cs` |
| Трей | Значок и меню MayBi в трее | `Application/App.TrayMenu.cs` |
| Горячие углы, затемнение, каталог приложений | Действия в углах экрана, затемнение вокруг окна, общий список приложений и иконок | `Features/Dock/HotCorners.cs`, `Features/Focus/FocusDimController.cs`, `Features/Launch/AppCatalog.cs` |

Важное для плана:
- Наведение на остров сейчас сразу открывает полный мини-плеер (миграция ставит `TwoStageHover=false`), а по решению владельца полный плеер открывается по клику.
- «Принудительное скрытие» в коде пока называется «Режим кино» (`VideoModeEnabled`, `VideoHideSurfaces`).
- Вид v3 окна настроек есть только в черновых PR #89 и #85, в `test` окно ещё старое.
- Новая настройка регистрируется в пяти местах: `Settings.Normalize`, `PreferenceReset.cs`, `SettingsUndo.cs`, `CustomizationProfile.cs`, `default-preferences.json`, плюс строка в `Russian.json`.
