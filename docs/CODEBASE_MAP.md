# Карта MayBi: что есть и где это в коде

Снято с ветки `test` на коммите `c6323f7` (19 декабря 2026). Пути даны от `src/MayBi`, если не сказано иное.
Полный список файлов с типами внутри: [CODEBASE_INDEX.md](CODEBASE_INDEX.md) (обновляется скриптом `tools/codebase-index.py`).

Как читать: **✔** проверено чтением кода, **≈** выведено по именам, комментариям и заголовкам файлов.
Перед правкой всё равно откройте нужный файл: карта говорит, куда смотреть, а не заменяет код.

---

## 1. Обзор

- **Что это:** настольное приложение Windows для оформления ПК. Остров сверху экрана, капсулы по бокам, свой док, свой Пуск, обои (в том числе видео, HTML и сцены Wallpaper Engine), виджеты, эффекты, инструменты (запись экрана, OCR, медиатека), ИИ-помощник May Ai, питомец Spark.
- **Стек:** C# / WPF на .NET 10 (`net10.0-windows10.0.19041.0`), интерфейс собирается в коде, XAML почти нет. WinForms только для `Screen` и значка в трее. Версия в `MayBi.csproj` (сейчас 2.26.7). ✔
- **Размер:** около 190 тыс. строк C#. Самые крупные части: Features (88 тыс.), UI/Settings (38 тыс.), Diagnostics (25 тыс.), Tests (19 тыс.). ✔
- **Проекты** (`src/`): ✔
  - `MayBi` — само приложение (один exe, много ролей по аргументам).
  - `MayBi.WallpaperWeb` — WebView2-хост для HTML-обоев (запускается как дочерний процесс).
  - `MayBi.StartupService` — служба автозапуска (Native AOT), ставится вручную.
  - `MayBi.NetworkCounters` — защищённая служба счётчиков трафика (Native AOT), она же хостит живой экран блокировки.
  - `MayBi.ExplorerLauncher` — маленький брокер, когда MayBi подменяет Проводник.
- **Папки `src/MayBi`:**

| Папка | Что внутри |
|---|---|
| `Application/` | Ядро: `App` (старт, трей, обновления), модель `Settings`, `Store`, установщик, обновления, политики видимости, темы |
| `Features/<Часть>/` | Отдельные функции: Dock, Start, MayFinder, Wallpapers, Tools, Assistant, Media, System… |
| `UI/Island/` | Окно острова `OverlayWindow` и всё, что на нём |
| `UI/Settings/` | Окно настроек `SettingsWindow` (≈180 partial-файлов) |
| `UI/Shared/` | Общие контролы, иконки, локализация (`Russian.json`), доступность |
| `Motion/` | Материал стекла, линза, геометрия острова, пружинные анимации |
| `Diagnostics/` | Изолированные проверки и снимки экранов (`--diagnostics`, `--*-only`) |
| `Tests/` | Логические тесты, запускаются через `--self-test` |
| `Assets/` | Иконки, шрифты Manrope/Inter, картинки Spark, превью для настроек |

- **Корень репозитория:** `build.ps1` (сборка и тесты), `AGENTS.md` (правила для агентов: без окон ошибок, только `--self-test`/`--isolated-diagnostics`), `PRODUCT.md` и `DESIGN.md` (продукт и дизайн), `docs/` (макеты v3 в `docs/settings-focus`, пресеты `docs/presets`, проверки и выпуски), `native/LockScreenMod` (мод экрана блокировки), `tools/` (скрипты и нативные помощники), `website/` (сайт), `supabase/` (одна миграция документов).

### Данные пользователя ✔
Папка `%LOCALAPPDATA%\MayBi`. Главное:
- `settings.json` — все настройки (класс `Settings`), рядом `settings.schema.json`.
- `session.json` — таймеры, фокус, секундомер (`SessionState`).
- `assistant.json` — настройки May Ai (ключи API лежат в Диспетчере учётных данных Windows).
- `errors.log` / `errors.old.log` — журнал ошибок; отчёты о падениях пишет `Application/CrashReports.cs`.
- Ещё: `productivity`, `floating-notes`, `calendar.json`, `welcome.json`, `preference-backup.json`, `wallpaper-runtime.json`, `game-boost-restore`, `updates/`, `release-downloads/`, `sandbox/`, `local-speech/`.
- Запись идёт через `Application/StoreDocuments.cs` (`Store.Load<T>` / `Store.Save`) с файлом-замком `.store-write.lock`.

### Роли одного exe ✔
`App.Main` (`Application/App.cs`) разбирает аргументы до создания окон. Обычный запуск без аргументов создаёт интерфейс. Другие роли:
- `--self-test` — логические тесты (`Tests/SelfTests.cs`).
- `--isolated-diagnostics --diagnostics <папка> --<что>-only` — проверка или снимки одной части в изолированном профиле (≈130 флагов в `Diagnostics/`).
- `--install`, имя `*-Setup.exe` — установщик (`Application/Installer.cs`). `--update-handoff` — помощник обновления.
- `--wallpaper-web-host` — HTML-обои. `--speech-worker` — локальный голос. `--widget-mcp` — мост ИИ к страницам виджетов. `--lyrics-romaji-worker` — ромадзи для текстов.
- Роли служб и медиа: `--network-counter-worker`, `--open-media` / `--view-media` / `--media-library`, `--capture-exit-probe`, `--exit`, `--settings`, `--background`, `maybi://` ссылки на пресеты.

---

## 2. Ядро: как всё связано

- **Старт** (`App.StartupCore`, `Application/App.cs`) ✔. Порядок:
  1. Мьютекс одного экземпляра `Local\MayBi.Desktop`. Повторный запуск открывает настройки.
  2. `Store` → `Settings.Normalize()` → `Localization.Configure` → `ThemePalette` / `Motion`.
  3. Сервисы: `Audio`, `Media`, `Productivity`, `Weather`, `Calendar`, `Assistant`.
  4. Трей → остров `OverlayWindow` (это `MainWindow`) → `MayFinderWindow` → `MayBiTools` → `WindowsShellController` → Пуск `CornerStartWindow` → док `MayDockCoordinator` → `GameBoostRuntime`.
  5. Обои и эффекты: `WallpaperController`, `LiveLockScreen`, `DesktopEffects`, курсоры, шлейф, движение окон, `FocusDim`, звуки, свечение рамки, ротация обоев.
  6. Проверка обновлений, затем тик раз в секунду.
- **В режиме диагностики** не создаются док, Пуск, оболочка Windows, игровой режим и обои. Окон ошибок нет. ✔
- **Шина изменений:** ✔
  - `App.SettingsChanged` — после «Применить» в настройках. На него подписаны почти все контроллеры.
  - `App.Updated` + `App.PublishUpdate(RuntimeChange)` — живые данные: часы, медиа, звук, система, таймеры. Флаги перечислены в `Application/RuntimeUpdates.cs`.
- **Тик 1 с** (в `App.cs`) ✔: таймеры и фокус (`CheckCountdowns`), уведомления, «не засыпать», раз в 2 с звук и загрузка ЦП (только если панель видна), раз в 60 с проверка выпуска, погода.
- **Настройки** ✔:
  - `Settings` — один partial-класс. База в `Application/Models.cs`, остальное в ≈220 файлах `*Settings.cs` рядом со своими функциями.
  - Значения по умолчанию: `docs/presets/default-preferences.json` (686 ключей, встроен в exe).
  - Окно настроек правит **черновик** `SettingsDraft` (`UI/Settings/SettingsDraft.cs`); `App.ApplySettingsDraft` применяет его.
- **Видимость над полноэкранными окнами** (`Application/VisibilityCoordinator.cs`, `FullscreenSurfaceVisibility.cs`) ✔:
  - Хуки WinEvent, без постоянного опроса.
  - Над игрой или видео остров, капсулы и капля таймера прячутся через DWM-cloak.
  - Вернуть их можно, задержав курсор у края.
  - Док, Пуск, MayFinder и виджеты подписаны на `VisibilityCoordinator.Changed`.
- **Игра на переднем плане** (`Application/GameForegroundRuntime.cs`, `ForegroundGameDetector.cs`): `App.SetGameForegroundPaused` ставит на паузу спектр, мониторинг, анимации острова и виджеты. ✔
- **Ошибки:**
  - Необработанные ошибки пишутся в `errors.log` и отчёт о падении.
  - При фатальной ошибке `WindowsShell.EmergencyRestore()` возвращает панели задач Windows.
  - Повтор одной и той же ошибки показывается не чаще раза в 10 мин. ✔

---

## 3. Части приложения

### 3.1 Остров (`UI/Island`) ✔
- **Что:** плашка сверху экрана.
  - Закрытый вид: часы, волна трека, таймер, загрузка, уведомление.
  - Наведение (peek): короткие карточки — музыка, таймер, фокус, календарь, файлы, загрузки, погода.
  - Клик: полная панель со вкладками, инструментами, микшером и мониторингом.
- **Файлы:**
  - `OverlayWindow.cs` — окно; `Reveal` / `Collapse` / `ApplySettings` / `CheckEnvironment` / `Update`.
  - `CompactOverlay.cs` — наведение и задержки; `PeekCarousel.cs` — колода карточек.
  - `IslandPanelPresentation.cs`, `IslandPages.cs` — вид панели; тот же код рисует превью в настройках.
  - `AdaptiveIslandLayout.cs` — размеры; `AutoTuck.cs`, `EnvironmentWatch.cs`, `DisplayFollow.cs` — поджатие и переход между мониторами.
  - Уведомления: `NotificationOverlay.cs`, `NotificationBanner.cs`, `NotificationCenter.cs`.
  - Прочее: `ProgressIsland.cs` (загрузки), `PrivacyDot.cs`, `VolumeIndicatorWindow.cs` (OSD громкости), `PowerCountdown*.cs` (капля таймера), `QuickAccessView.cs`.
- **Важно:** `OverlayWindow` — partial примерно из 70 файлов. Часть кода острова лежит в Features: Media (`ClosedLyrics`, `LyricsView`, `MixerOverlay`), Activities, Interaction (`DragShelf`, `HoverTools`, `CoverGesture`), System (`SystemMonitorOverlay` — панель мониторинга), Assistant.
- **Настройки:** `Width/Height/Radius`, `CompactLayout`, `HoverPeek`, `TwoStageHover`, `HoverWidth/Height`, `HoverDelayMs`, `HoverViews`, `Widgets`, `Tools`, `PanelWidth`, `PanelMaxHeight`, `PanelAutoHeight`, `PanelNavigationStyle`, `ClosedMediaIcon/Content`, `DockEdge`, `AlwaysTucked`, `TuckEdge`.
  - Правятся в `SettingsCustomization.cs`, `SettingsWidgetOrder.cs`, `SettingsIslandCards.cs`, `SettingsIslandStyle.cs`, `SettingsGeometryPages.cs`, `SettingsLayoutPage.cs`, `SettingsInteractionFeatures.cs`.
- **Обратите внимание:** миграция в `Application/ThemePalette.cs` (`Migrate`) один раз ставит `TwoStageHover=false`. Карточка музыки при наведении сразу открывает полный мини-плеер (`PeekCarousel.cs`). Это расходится с решением владельца «наведение — только компактный вид, полный плеер по клику».

### 3.2 Капсулы и MayFinder (`Features/MayFinder`) ✔
- **Что:** две капсулы по бокам острова.
  - Левая (слот): сеть, мониторинг или активности.
  - Правая: пункт управления — Wi‑Fi, Bluetooth, звук, дисплей, раскладка, трей, колокольчик, инструменты.
  - Клик открывает всплывающую панель.
- **Файлы:**
  - `MayFinderWindow.cs` + partial (`.Slot`, `.RightCapsule`, `.LeftActions`, `.Edge`, `.Activities`) — три окна (traffic, tools, flyout), `ShowPanel(id)`.
  - `MayFinderPanels*.cs`; `MayFinderCapsuleVisual.cs` / `Placement.cs` / `CapsuleDrag.cs`; `MayFinderSmartHide.cs`.
  - `MayFinderTray*.cs` + `TrayCaptureHost.cs` — перехват чужих значков трея.
  - `MayFinderNetwork.cs` + `NetworkCounter*.cs` — сеть (служба).
- **Настройки:** `MayFinderStyle`, `MayFinderRightCapsuleEnabled`, `MayFinderTrafficEnabled`, `MayFinderLeftSlot`, `MayFinderLeft/RightCapsuleWidth/Height` (0 = авто).
  - Правятся в `SettingsStartMenu.cs` (метод `MayFinderSettings`), `SettingsFinderSlot.cs`, `SettingsFinderCapsuleSizing.cs`, `SettingsNewTools.cs` (капсулы активностей).
- **Слабые места:**
  - Разбор пакета трея привязан к сборке Windows (есть комментарий про 26300).
  - Около 20 пустых `catch`.
  - Строки «Измерение…» и «Недоступно» в `MayFinderWidgets.cs` зашиты по-русски, мимо локализации.

### 3.3 Медиа и тексты песен (`Features/Media`, `Application/Services.cs`) ✔
- **Что:** берёт трек из Windows (GSMTC), рисует волну или спектр по реальному звуку, показывает синхронный текст песни, по желанию красит интерфейс в цвета обложки.
- **Файлы:**
  - `Application/Services.cs` — `MediaService`, `AudioService` (NAudio).
  - Звук: `OutputSpectrum.cs` (loopback + FFT), `AmbientAudio.cs`, `MediaAudioMeter.cs`.
  - Тексты: `LyricsService.cs`, `LyricsProviders.cs` (14 источников), `LyricsRomaji.cs`.
  - Показ текста: `ClosedLyrics.cs`, `LyricsView.cs`.
  - Цвета: `TrackColors.cs`, `CoverPalette.cs`.
- **Настройки:** `MediaUxSettings.cs` (`WaveformSource`, `LyricsEnabled`, `ExcludeBrowserMedia`…), `TrackColorSettings.cs`.
  - Страницы: `SettingsMediaExperience.cs`, `SettingsMediaSources.cs`, `SettingsTrackColors.cs`.
- **Слабые места:**
  - В `LyricsProviders.cs` прямо в коде лежат ключи двух сервисов текстов.
  - Источники — неофициальные API.

### 3.4 Активности и уведомления ✔
- **Что:**
  - Загрузки и копирования (Steam, браузеры, Проводник, обновление MayBi) на острове.
  - Свои уведомления MayBi.
  - По желанию — повтор уведомлений других приложений Windows.
  - История, «отложить», тихие часы.
- **Файлы:**
  - `Features/Activities/ProgressActivities.cs` + источники (`SteamDownloads.cs`, `BrowserDownloads.cs`, `ExplorerFileOperations.cs`).
  - `Application/InternalNotifications.cs`, `NotificationReminders.cs`, `NotificationHistoryStorage.cs`.
  - `Features/Notifications/ExternalNotifications.cs` — опрос раз в 1,5–3 с: неупакованному приложению Windows не даёт событий.
- **Настройки:** `NotificationDelivery` (Notch/Windows/Both/Off), `Notify*`, `ExternalNotifications*`, `QuietHours*`, `ProgressSteam/Browser/Copy`.
  - Страницы: `SettingsNotificationCards.cs`, `SettingsExternalNotifications.cs`, `SettingsNotificationProgress.cs`.

### 3.5 MayDock (`Features/Dock`) ✔
- **Что:** док у края экрана.
  - Закрепы и запущенные приложения, увеличение, превью окон, «джинн», группы, стопки папок.
  - Значки непрочитанного и подпрыгивание.
  - Полноэкранная «Библиотека» приложений с категориями.
- **Файлы:**
  - `MayDockCoordinator.cs` — мозг, сессия на каждый монитор.
  - `MayDockWindow.cs` (+ `.ContextMenus.cs` — меню по ПКМ, `.Options.cs`); `MayDockMenuLook.cs`.
  - `DockAttention.cs` — значки и подпрыгивание.
  - `DockWindowCatalog.cs`, `MayDockPreviewWindow.cs`, `DockGenie*.cs`.
  - `MayDockLibraryWindow*.cs` (≈20 файлов), `MayDockCategorization.cs` + `Assets/maydock-categories.tsv.gz`.
  - `MayDockLibraryHotkey.cs` (Ctrl+Alt+L), `HotCorners.cs` (горячие углы лежат здесь).
- **Связи:** значки идут от наблюдателя уведомлений Windows (`ExternalNotifications.CenterChanged` → `DesktopDock.CenterChanged`). Подпрыгивание — shell hook `HSHELL_FLASH`.
- **Настройки:** `MayDock*` (`MayDockSettings.cs`, `DockPanelOptions.cs`, `MayDockLibrarySettings.cs`), `DockNotificationBadges`, `DockAttentionBounce`.
  - Страницы: `SettingsMayDock.cs`, `SettingsMayDock.Options.cs`, `SettingsDockTabs.cs`, `SettingsDockPlacement.cs`, `SettingsMayDockGenie.cs`, `SettingsLibraryLook.cs`.
- **Не путать:** «часы дока» (`DockClockSettings.cs`, `SettingsDockClock.cs`) относятся к закрытому острову, а не к MayDock.
- **Слабые места:**
  - Файлы больше 1100 строк.
  - 14 `async void` и около 27 пустых `catch`.

### 3.6 MayStage и закреп окон ✔
- **MayStage:** боковая полоса с живыми миниатюрами окон, как Stage Manager.
  - Файлы: `Features/Dock/MayStageWindow*.cs`, `MayStageArrange.cs`, `MayStageSettings.cs`.
  - Создаётся координатором дока.
  - Страница `SettingsMayStage.cs`.
- **«Всегда наверху»:**
  - Файлы: `Features/WindowsShell/WindowPins.cs` (`HWND_TOPMOST` + цветная рамка), `Application/WindowPinSettings.cs`.
  - Пункт меню есть в доке и в MayStage.
  - Закрепы живут только в памяти: после перезапуска сбрасываются. Окна администратора закрепить нельзя.

### 3.7 MayBi Start (`Features/Start`) ✔
- **Что:** капля в углу экрана с персонажем Spark. В панели:
  - поиск по приложениям, настройкам, командам, файлам (Everything) и в вебе;
  - калькулятор, рекомендуемое, связь с телефоном;
  - меню питания с таймером выключения.
  - Может заменять клавишу Win.
- **Файлы:**
  - Окно: `CornerStartWindow.cs` + `CornerStart*.cs`.
  - Поиск: `CornerStartSearch.cs`, `StartUniversalSearch.cs`, `StartSearchServices.cs`.
  - Питание: `StartPower*.cs`.
  - Клавиша Win: `StartKeyHook.cs` + `WindowsStartShell.cs` (недокументированный COM Пуска).
  - Персонаж: `CornerStartSpark.cs`, `CornerStartExpedition.cs`.
- **Настройки:** `StartMenu*`, `StartSearch*`, `StartContent*`, `StartBackground*`, `StartPowerConfirm`.
  - Страницы: `SettingsStartMenu.cs`, `SettingsStartMenuAppearance.cs`, `SettingsStartContent.cs`, `SettingsStartAliases.cs`, `SettingsPetAppearance.cs` (питомец Пуска).
  - Клавиша Win настраивается в `SettingsGeneralWindows.cs`.
- **Слабые места:**
  - Таймер выключения хранится только в памяти ≈.
  - Перехват Win может сломаться после обновления Windows.

### 3.8 Виджеты рабочего стола и мониторинг ✔
- **Свои виджеты** (карточки на рабочем столе из блоков):
  - Файлы: `Application/CustomWidgetSettings.cs` (до 12 карточек, до 4 блоков), `Features/DesktopTools/CustomWidget*.cs`.
  - Ключ настроек называется `CustomIslandWidgets`, хотя это виджеты рабочего стола.
  - Страницы: `SettingsWidgetBuilder.cs`, `SettingsDesktopWidgets.cs`, `CustomWidgetCreationWindow.cs`.
- **Мониторинг** (CPU/GPU/RAM/диск/сеть):
  - Замеры: `Features/System/SystemMonitor.cs`, `HardwareMonitor.cs` (WMI), `GpuPerformanceCounters.cs` (PDH).
  - Общий планировщик замеров: `Features/MayFinder/MayFinderWidgets*.cs`.
  - Булавки у края экрана: `MayFinderEdgeMonitoring*.cs`.
  - Панель на острове: `SystemMonitorOverlay.cs`.
- **Сеть по приложениям:**
  - Служба `MayBi.NetworkCounters`, клиент и установка в `Features/MayFinder/NetworkCounter*.cs`.
  - Считает только TCP.
- **Настройки:** `Monitoring*IntervalSeconds`, `EcoMode`, `MayFinderMonitoring*`.
  - Страницы: `SettingsMonitoringPerformance.cs`, `SettingsMonitoringPlacement.cs`, `SettingsNetworkService.cs`.

### 3.9 Обои и движок обоев (`Features/Wallpapers`) ✔
- **Что:** обои на каждый монитор:
  - картинки (с параллаксом), видео, HTML, сцены Wallpaper Engine;
  - библиотека, плейлист, каталог Steam Workshop;
  - пауза в играх, на полном экране и от батареи;
  - живой экран блокировки.
- **Файлы:**
  - `WallpaperController.cs` — ядро, восстановление после сбоев.
  - Слой под иконками: `DesktopWallpaperLayer.cs` (WorkerW).
  - Видео: `DesktopVideoWindow.cs` — только кодеки Windows, webm/mkv нет.
  - HTML: `DesktopWebWallpaper.cs` → `src/MayBi.WallpaperWeb` (WebView2 офлайн, канал NamedPipe).
  - Сцены: `DesktopSceneWallpaper.cs` + компаньон `tools/workshop-scene-live` (GPL; без звука и мыши); `WorkshopSceneRenderer.cs` — запись сцены в MP4.
  - Workshop: `SteamWorkshop*.cs`.
  - Ротация: `WallpaperRotation.cs`.
  - Экран блокировки: `LiveLockScreen.cs`, `LockScreenFeed.cs`, `LockScreenInjector.cs` (DLL в LogonUI из службы), `native/LockScreenMod`.
- **FFmpeg:** `Application/BundledFFmpeg.cs` — встроенный ZIP, версия закреплена в `tools/ffmpeg/ffmpeg.lock.json`. Им пользуются медиаинструменты, не обои.
- **Настройки:** `Wallpaper*` (`WallpaperSettings.cs`, `WallpaperRotationSettings.cs`).
  - Страница `SettingsWallpapers.cs` (1540 строк) + `SettingsWallpaperParallax.cs`, `SettingsWallpaperPublicCatalog.cs`, `SettingsWallpaperSceneRender.cs`.
  - Галочки экрана блокировки сохраняются сразу, мимо «Применить».

### 3.10 Эффекты, курсоры, шлейф, движение окон, свечение рамки, звуки ✔
- **Эффекты** (`Features/Effects/DesktopEffectsController.cs`): снег, дождь, сакура под окнами.
- **Движение окон** (`WindowMotionController.cs`): «пружинящие» окна.
- **Курсоры** (`Features/Cursors`): схема курсоров MayBi пишется в HKCU и остаётся после выхода.
- **Шлейф** (`CursorTrailController.cs`).
- **Свечение рамки** (`Features/FrameGlow`): 10 пресетов у верхнего края вокруг острова и капсул.
- **Звуки** (`Features/Sounds/UiSounds.cs`, `UiSoundSynth.cs`): 6 синтезированных наборов, файлов нет.
- Страницы: `SettingsEffects.cs`, `SettingsWindowMotion.cs`, `SettingsCursors.cs`, `SettingsCursorTrail.cs`, `SettingsFrameGlow.cs`, `SettingsSounds.cs`.

### 3.11 Интеграция с Windows (`Features/WindowsShell`) ✔
- **Что умеет:**
  - Скрывает панели задач (Ctrl+Alt+B) с аварийным возвратом. Журнал пишется до изменения.
  - Открывает папки в MayFiles или Files вместо Проводника.
  - Перекрашивает Проводник, «Выполнить» и «Параметры».
  - Своё меню рабочего стола, невидимые рамки окон, папка Steam-игр в Проводнике.
- **Файлы:**
  - `WindowsShellController.cs`, `TaskbarVisibilitySession.cs`.
  - Подмена Проводника: `ExplorerRoutingRegistration.cs` + `src/MayBi.ExplorerLauncher`.
  - Стиль Проводника: `ExplorerStyleController.cs`. Привязан к сборке 26300 / UBR 9974: после обновления Windows выключается.
  - `NativeRunDialogController.cs`, `NativeSettingsStylerController.cs`, `DesktopContextMenuHost.cs` (глобальный хук мыши), `WindowBorderController.cs`, `SteamExplorer*.cs`.
  - Нативные помощники: `tools/native-*`, `tools/explorer-system-style`.
- **Настройки:** `WindowsShellSettings.cs` и одноимённые `*Settings.cs`.
  - Основная страница `SettingsGeneralWindows.cs` («Интеграция с Windows»), плюс `SettingsWindowsShell.cs`, `SettingsNativeRunDialog.cs`, `SettingsNativeSettingsStyler.cs`, `SettingsSteamExplorerIntegration.cs`, `SettingsSystemWindowBorders.cs`.

### 3.12 Игровой режим и режимы ✔
- **Игровой режим** (`Features/System/GameBoost.cs`):
  - Пока игра на переднем плане, включает режим игры Windows, план питания «Высокая производительность», «Не беспокоить», высокий приоритет игры, выключает фоновую запись. По желанию ставит на паузу OneDrive, индексацию и обновления, чистит память, закрывает приложения.
  - Перед каждым изменением пишет журнал `GameBoostJournal` и откатывает всё по нему.
  - Распознавание игры: `Application/ForegroundGameDetector.cs` (библиотеки лаунчеров, списки, D3D fullscreen).
  - Старт через 3 с игры, конец через 8 с после выхода. Полноэкранное видео только прячет MayBi.
- **Режимы** (`Features/Tools/MayBiTools.Modes.cs`, `Application/ModeFeaturesSettings.cs`):
  - Профили Работа / Игра / Отдых.
  - Локальные правила: окно, время, питание.
  - Аудиопрофили.
  - «Режим кино» (`VideoModeEnabled` + `VideoHideSurfaces`): прячет MayBi над любым окном.
- **Переименование:** в ветке `test` везде ещё «Cinema mode» / «Режим кино». Строки «Принудительное скрытие» нет.
- **Настройки:** `GameBoost*`, `Mode*`, `LocalModeRules`, `Video*`.
  - Страницы: `SettingsGameBoost.cs` («Производительность»), `SettingsModeMenu.cs`, `SettingsModeFeatures.cs`, `SettingsInteractionFeatures.cs` (раздел «Cinema mode»).
- **Слабые места:**
  - `GameBoostRuntime.Dispose` не отписывается от событий.
  - Пункты, которым нужен админ, тихо пропускаются.
  - Внешний вид игрового режима ещё не переделан под новые настройки (решение владельца от 17 декабря).

### 3.13 Инструменты (`Features/Tools`, класс `MayBiTools`) ✔
- **Запись экрана:**
  - `ScreenRecordingService.cs` (ScreenRecorderLib с тремя патчами `tools/screen-recorder-native`, только H.264).
  - `CaptureNativeBootstrap.cs` — распаковка DLL и защита от падения при выходе (исправлено 18 декабря, тест `Tests/CaptureExitTests.cs`).
  - Выход во время записи может держать окно до 35 с.
- **Снимки и текст:**
  - Скриншоты и редактор: `MayBiTools.Screenshots.cs`, `ScreenshotEditor.cs`.
  - Закреп снимка и мини-плеер: `CaptureFloatingWindows.cs`.
  - OCR (`CaptureOcrService.cs`), QR, перевод через провайдера May Ai.
- **Медиатека и редактор видео:**
  - `MediaWorkspaceWindow.cs`, `MediaTimelineWindow*.cs`, `LocalPhoto/Video/Audio*`.
  - Запускаются **отдельным процессом**.
  - Регистрация как приложения для медиафайлов — `Application/LocalMedia*.cs`.
  - Цвета медиатеки зашиты, тема не учитывается.
- **Продуктивность** (`Features/Productivity`): буфер обмена (DPAPI), полка, заметки, задачи, календарь, «не засыпать», таймеры, помодоро, именованные таймеры. Состояние таймеров хранится в `session.json`.
- **Рабочий стол** (`Features/DesktopTools`): плавающие заметки, приглушение музыки, передача файлов на телефон, раскладки иконок, рабочие пространства.
- **Песочница** (`Features/Sandbox`): свои обои из градиентов и фигур.
- **Страницы:** `SettingsCaptureTools.cs`, `SettingsDesktopTools.cs`, `SettingsSandbox.cs`, `SettingsNewTools.cs` (умные предупреждения), `SettingsOrganizationFeatures.cs` (история, загрузки).

### 3.14 May Ai и питомец Spark (`Features/Assistant`) ✔
- **May Ai:**
  - Чат и голос с провайдером: OpenAI, совместимые с Chat Completions (Ollama, LM Studio), Anthropic, Gemini, Hermes.
  - Голос realtime или локальный (whisper.cpp, Sherpa, Piper). Слово-пробуждение через SAPI.
  - Мост `--widget-mcp` даёт ИИ два инструмента навигации по страницам виджетов.
- **Файлы:**
  - `AssistantRuntime.cs` + partial — это `App.Assistant`.
  - `AssistantModels.cs`, `AssistantKeys.cs` (ключи в Диспетчере учётных данных), `AssistantTransport*.cs`, `AssistantVoiceSession.cs`, `AssistantSpeechWorker.cs`, `AssistantWidgetBridge.cs`.
- **Питомец Spark:**
  - `AssistantOrb*.cs`, `PetReactionPolicy.cs` (`PetCue`), `SparkAccessories.cs`, `UI/Island/PetLiveReactions.cs`, `IslandSparkWalk.cs`, `Application/PetProfiles.cs`.
  - Настройки питомца частично лежат в `ModeFeaturesSettings.cs`.
- **Настройки:** `Pet*` — в `Settings`; настройки ИИ — в отдельном `assistant.json`.
  - Страницы: `AiSettings` в `SettingsWindow.cs` (встраивает `AssistantProviderSettings`), `SettingsPetAppearance.cs`.
- **Слабые места:** `docs/assistant.md`, `hermes.md`, `local-voice.md` ещё говорят «NabyScape» и про старую папку данных.

### 3.15 Трей (`Application/App.TrayMenu.cs`) ✔
- **Пункты:** Настройки, Остров, Start, Run, Проводник, Уведомления. Подменю Island, AI companion, Tools. В Tools есть «Restore Windows taskbars». Последний пункт — Quit.
- Меню сделано на WinForms, поэтому стиль только похож на остальной MayBi.
- Не путать с перехватом чужих значков трея для капсулы (`Features/MayFinder/TrayCapture*`).

### 3.16 Стекло, линза, темы (`Motion`, `Application/ThemePalette.cs`) ✔
- **Файлы:**
  - `Motion/SurfaceMaterial.cs` — общий материал стекла.
  - `Motion/LiquidGlass.cs` — линза: преломление обоев у края. Берёт только файл обоев; если окно перекрывает, становится обычным стеклом; опрос раз в 900 мс.
  - `Motion/IslandGeometry.cs` — контур выреза. `IslandSkins.cs` — стили острова.
  - `Motion/Motion.cs` — пружины; `FramePerformance.cs` — ограничение FPS.
  - Цвета: `Application/ThemePalette.cs` (акцент для каждой поверхности), `GlassTransparency.cs`, `AppearanceThemeSettings.cs` (Glass / Dark / Light / System), `WallpaperTint.cs`.
- **Настройки:** `LiquidGlass*`, `Glass*`, `IslandStyle`, `MayFinderStyle`, `SurfaceAccents`, `ReduceMotion`.
  - Страницы: `SettingsAppearancePage.cs`, `SettingsMaterial.cs`, `SettingsColors.cs`, `SettingsIslandStyle.cs`.
- **Риск:** одновременно действуют несколько систем цвета (тема, стиль острова, палитра стекла, цвета музыки, оттенок обоев). Они могут спорить друг с другом.

### 3.17 Точка приватности, погода, фокус, горячие углы ✔
- **Точка приватности:** `UI/Island/PrivacyDot.cs` + `Application/PrivacyDotPolicy.cs`.
  - Камера — мятная точка, микрофон — оранжевая.
  - Читает реестр CapabilityAccessManager раз в 1,5 с, даже когда остров скрыт.
  - Переключатели в `SettingsLayoutPage.cs`.
- **Погода:** `Features/Weather/WeatherService.cs` (Open-Meteo, кэш, обновление раз в 20–30 мин).
  - Названия городов приходят по-английски.
  - Страница `WeatherSettingsPage` в `SettingsCategories.cs`.
- **Затемнение вокруг активного окна:** `Features/Focus/FocusDimController.cs`, хоткей Ctrl+Alt+F, страница `SettingsFocusDim.cs`.
- **Горячие углы:** `Features/Dock/HotCorners.cs`, по умолчанию выключены. Работают через синтетические нажатия клавиш. Настраиваются на странице MayDock.

---

## 4. Окно настроек (`UI/Settings`)

- **Окно:** `SettingsWindow.cs`. Это partial примерно из 180 файлов, каждая страница — метод в своём файле. ✔
  - Переход между страницами: `Navigate(name)` → `switch` по id.
  - Затем страница фильтрует разделы (`FilterSettingsCategory`), добавляет «Сбросить» и упорядочивает строки.
- **Список страниц, группы и ключевые слова поиска:** `SettingsCategories.cs` (массив `SettingsCategories`). ✔
- **Боковое меню:** `SettingsSidebar.cs`; иконки — `SettingsLayout.cs` и `SettingsHorizontalNavigation.cs`.
- **Поиск:** `SettingsSearch.cs`.
- **Черновик, отмена, сброс:**
  - `SettingsDraft.cs` — сравнение через JSON-снимок, счётчик изменений.
  - `SettingsUndo.cs` (`UndoKeys`), `SettingsReset.cs`, `Application/PreferenceReset.cs`.
  - Кнопки Apply и Cancel — внизу `SettingsWindow.cs`.
- **Превью:**
  - `SettingsPreview*.cs`, `IslandSettingDemo.cs`, `StudioDesktop.cs` / `SettingsDesktopStudio.cs` (рабочий стол с частями MayBi), `ToolSettingsPreview.cs`, `SettingEffectPreview.cs`.
  - Картинки каталога: `Assets/SettingsCatalog`, `Assets/SettingsHome`.
- **Стиль (что лежит в `test`):**
  - Цвета и кисти: `SettingsTheme.cs` (через `MayFinderAppearance`).
  - Контролы: `SettingsControls.cs`, `SettingsArcDial.cs` (дуги), `SettingsSliderWheel.cs`, `SettingsChoiceMenu.cs`.
  - Иконки строк: `SettingsRowIcons.cs`, `UI/Shared/Icons.cs`.
  - Заголовки: `SettingsHome.SpacedTitle`. Общие помощники: `UI/Shared/UI.cs` (`UI.Text`, `UI.Caption`, `UI.CaptionButton`).

### Страницы → метод → файл ✔

| Группа | Страница (id) | Метод | Файл |
|---|---|---|---|
| App | Home «Начните здесь» | `SettingsHome` | `SettingsHome.cs` (+ закрепы `SettingsHomePinnedSettings.cs`) |
| App | Updates | `MayBiUpdatesPage` | `SettingsMayBiReleaseDownload.cs`, `SettingsReleaseHistory.cs` |
| App | Application | `General` | `SettingsGeneral.cs`, `SettingsStartup.cs`, `SettingsBackup.cs`, `SettingsDiagnostics.cs`, `SettingsLanguageAccessibility.cs` |
| App | WindowsIntegration | `WindowsIntegrationSettings` | `SettingsWindowsIntegration.cs`, `SettingsGeneralWindows.cs` |
| App | SettingsWindow (вид окна) | `SettingsWindowAppearancePage` | `SettingsWindowAppearance.cs` |
| App | Notifications | `NotificationCards` | `SettingsNotificationCards.cs` |
| App | Performance | `PerformanceCards` | `SettingsPerformanceCards.cs`, `SettingsGameBoost.cs` |
| Island | Appearance «Вид и цвета» | `AppearancePage` | `SettingsAppearancePage.cs`, `SettingsAppearanceRail.cs`, `SettingsMaterial.cs` |
| Island | IslandPet | `AppearancePage(pet:true)` | `SettingsPetAppearance.cs` |
| Island | Ambience | `AmbiencePage` | `SettingsAmbiencePage.cs`, `SettingsAmbient.cs` |
| Island | Motion | `MotionSettingsNative` | `SettingsGeometryPages.cs` |
| Island | Layout | `LayoutSettingsNative` | `SettingsLayoutPage.cs` |
| Island | Visibility, Controls | `Interactions` | `SettingsWindow.cs`, `SettingsInteractionFeatures.cs` |
| Island | Content, Clipboard | `ContentSettings` | `SettingsWindow.cs`, `SettingsWidgetOrder.cs` |
| Island | ModeFeatures | `ModeFeaturesSettings` | `SettingsModeFeatures.cs` |
| Island | Audio | `AudioSettings` | `SettingsCustomization.cs`, `SettingsMediaExperience.cs` |
| Island | Weather | `WeatherSettingsPage` | `SettingsCategories.cs`, `SettingsWeatherPreview.cs` |
| Island | System | `SystemSettings` | `SettingsCustomization.cs` |
| Start | StartMenu | `StartMenuSettings` | `SettingsStartMenu.cs` |
| Start | StartMenuAppearance | `StartMenuAppearanceSettings` | `SettingsStartMenuAppearance.cs` |
| Start | StartPet | `StartPetSettings` | `SettingsPetAppearance.cs` |
| Start | Launch | `LaunchSettings` | `SettingsWindow.cs` |
| Desktop | MayDock | `MayDockSettingsPage` | `SettingsMayDock.cs` (+ `.Options`, `SettingsDockTabs.cs`) |
| Desktop | MayStage | `MayStageSettingsPage` | `SettingsMayStage.cs` |
| Desktop | WidgetBuilder | `WidgetBuilderSettings` | `SettingsWidgetBuilder.cs` |
| Desktop | MayFinder | `MayFinderSettings` | `SettingsStartMenu.cs`, `SettingsFinderSlot.cs` |
| Desktop | ActivityCapsules, SmartWarnings | `ActivityCapsulesSettings`, `SmartWarningsSettings` | `SettingsNewTools.cs` |
| Desktop | CaptureTools | `CaptureToolsSettings` | `SettingsCaptureTools.cs` |
| Desktop | DesktopTools | `DesktopToolsSettings` | `SettingsDesktopTools.cs` |
| Desktop | OrganizationTools | `OrganizationFeaturesSettings` | `SettingsOrganizationFeatures.cs` |
| Desktop | Wallpapers | `WallpapersSettings` | `SettingsWallpapers.cs` |
| Desktop | Colors | `ColorsSettings` | `SettingsColors.cs` |
| Desktop | Effects | `EffectsSettings` | `SettingsEffects.cs` |
| Desktop | Cursors | `CursorsSettings` | `SettingsCursors.cs` |
| Desktop | FrameGlow | `FrameGlowSettings` | `SettingsFrameGlow.cs` |
| Desktop | Sounds | `SoundsSettings` | `SettingsSounds.cs` |
| Desktop | Sandbox | `SandboxSettings` | `SettingsSandbox.cs` |
| Assistant | AI «May Ai» | `AiSettings` | `SettingsWindow.cs` → `Features/Assistant/AssistantProviderSettings*.cs` |

- **Ещё:** мастер первого запуска — `WelcomeWindow.cs` и `SettingsQuickSetup.cs`. Пресеты — `SettingsPresetsGallery.cs`, `SettingsPresetShare.cs`, `SettingsPresetSchedule.cs`.

### Как добавить настройку (правило проекта) ✔
1. Добавить свойство в `Settings` (файл `*Settings.cs` своей функции) и нормализовать его в `Settings.Normalize`.
2. Зарегистрировать в `Application/PreferenceReset.cs`, `UI/Settings/SettingsUndo.cs` (`UndoKeys`) и `Application/CustomizationProfile.cs`.
3. Добавить значение в `docs/presets/default-preferences.json`.
4. Каждую строку интерфейса писать через `Localization.Text("English")` и добавить русскую запись в `UI/Shared/Russian.json` (≈10,9 тыс. строк).

### Где сейчас дизайн v3 ≈
- Утверждённые макеты: `docs/settings-focus` (`Window.png`, `Contents.png`, `Capsules.png`, `MayDock.png`, `Settings-map.md`). Цвета v3 описаны в `DESIGN.md`.
- В `test` окно настроек ещё в старом стиле. Переделка под v3 лежит в черновиках, в `test` не влиты:
  - **PR #89** `claude/settings-v3-match` — 154 файла: тема, шапка, строки, снимки `settings-shots.yml`, `docs/settings-focus/v3/*`.
  - **PR #85** — главная страница.
  - **PR #71** — передача макетов.
- План страниц и решений владельца ведёт отдельная сессия настроек (файлы проекта `settings-v3/`).

---

## 5. Общие сервисы ✔

| Что | Где |
|---|---|
| Хранение настроек и документов | `Application/StoreDocuments.cs`, `StoreMigration.cs`, `SettingsBackupFile.cs` |
| Пресеты и обмен ими | `Application/SettingsPresets.cs`, `SettingsPresetFile.cs`, `SetupShareLink.cs` (`maybi://`), `PresetSchedule.cs` |
| Локализация (ru, en, es, id) | `UI/Shared/Localization.cs`, `LocalizationCatalog.cs`, `Russian.json`; инструмент `tools/LocalizeUi` |
| Доступность | `UI/Shared/Accessibility.cs` (высокая контрастность, `Announce`, крупный текст); «упростить эффекты» = `ReduceMotion` |
| Темы и стекло | `Application/ThemePalette.cs`, `MayFinderAppearance.cs`, `Motion/SurfaceMaterial.cs`, `UI/Shared/ThemeInk.cs`, `ContextMenuMaterial.cs` |
| Иконки | `UI/Shared/Icons.cs`, `MenuItemIcons.cs`, `UI/Settings/SettingsRowIcons.cs` (линейные, по лицензии Lucide) |
| Журнал и падения | `Store.Log` → `errors.log`, `Application/CrashReports.cs`, `PrivateDiagnostics`, `StartupTrace.cs`, `StallWatch.cs` |
| Связь между процессами | именованные события `Local\MayBi.*` (открыть настройки, выход), NamedPipe (HTML-обои, голос, мост виджетов), службы (`StartupService`, `NetworkCounters`) |
| Уведомления | `App.PostNotice` → `InternalNotifications` (остров, Windows или оба) |
| Подсказки действий | `Application/ActionHints.cs`, `AppActionHints.cs` |
| Аварийное восстановление | `Application/RuntimeRecovery.cs`, `WindowsShell.EmergencyRestore`, журналы `GameBoostJournal` и панелей задач |

---

## 6. Сборка, тесты, CI, выпуск ✔

- **Сборка:** `./build.ps1` (PowerShell).
  - Публикует приложение, собирает FFmpeg, хост сцен и нативных помощников, запускает `--self-test`.
  - `-SkipTests` — только компиляция; `-RunDiagnostics` — изолированные проверки.
  - Нужна Windows и .NET SDK 10.0.403 (`global.json`). В облаке Linux не собирается: только CI на `windows-latest`.
- **Тесты:** `src/MayBi/Tests/*Tests.cs`, общий запуск `SelfTests.cs`. Тесты называются по теме (`MayDock*`, `WindowPinTests`, `PrivacyDotTests`…).
- **Диагностика:** `src/MayBi/Diagnostics/*`. Запуск: `MayBi.exe --isolated-diagnostics --diagnostics <папка> --<часть>-only`. Профиль изолирован, личные данные не трогаются.
- **CI** (`.github/workflows`):
  - `windows.yml` — каждый PR: сборка, тесты, проверка службы автозапуска.
  - `glass-previews.yml`, `lens-previews.yml`, `panel-previews.yml`, `attention-previews.yml` — при изменении своих файлов рисуют PNG-снимки. Снимки выводятся в лог сборки как base64 между строками `PREVIEW-BEGIN` и `PREVIEW-END`: так их можно прочитать через `gh api` без скачивания артефактов.
  - В PR #89 добавляется `settings-shots.yml` для страниц настроек.
- **Выпуск:**
  - Тег `vX.Y.Z` → `release.yml` → `tools/Build-Release.ps1` → черновик в публичном **MayBi-Releases** (секрет `MAYBI_RELEASES_TOKEN`). Описано в `docs/maybi-releases.md`.
  - `docs/RELEASING.md` устарел: там ещё NabyScape.
- **Обновления:**
  - Код: `Application/MayBiReleaseFeed.cs`, `MayBiReleaseIdentity.cs`, `MayBiReleaseDownload.cs`, `MayBiAutoUpdate.cs`, `UpdateHandoff.cs`, `UpdateRecovery.cs`.
  - Берутся **только стабильные** теги `vX.Y.Z` из MayBi-Releases. Пре-релизы и `test-*` обновлятор не видит.
  - Установщик сверяется по SHA-256. Помощник при сбое откатывает установку.
- **Установщик:**
  - Код: `Application/Installer.cs`, `InstallerWindow.cs`, `InstallPaths.cs`. Отдельный набор `tools/SuiteSetup` ставит MayBi вместе с файловым менеджером ≈.
  - Папка по умолчанию `Program Files\MayBi`. Ярлыки в меню Пуск. Удаление — `tools/Uninstall-MayBi.ps1`.
  - Сжатие single-file выключено (`EnableCompressionInSingleFile=false`).
- **Автозапуск:** `Application/WindowsStartupRegistration.cs` (Run или ярлык). Служба `MayBi.StartupService` ставится только вручную скриптом `tools/Install-MayBiStartupService.ps1`, см. `docs/maybi-startup-service.md`.

### Правила работы с репозиторием (из памяти проекта и `AGENTS.md`)
- В `test` вливается **по одному PR**, после зелёной сборки и снимков рядом с макетом. Параллельные вливания заставляют пересобирать всё заново.
- Codex делает механику, дизайн делает Claude (`docs/codex-brief.md`).
- Никогда не открывать окна на экране владельца. MayBi запускается только с `--self-test` или `--isolated-diagnostics`.
- PR #89 (настройки) попадает в `test` только после «да» владельца.

---

## 7. «Что есть / как работает» простыми словами

Короткий список, чтобы сверять идеи с тем, что уже есть. «Есть» значит, что код и настройка в `test` уже существуют.

- **Остров:** закрытый, наведение, клик; поджатие к краю; переход за курсором на другой монитор; капля таймера; OSD громкости; точка камеры и микрофона; уведомления и загрузки на острове. Есть.
- **Музыка:** плеер, волна или спектр, текст песни (14 источников, ромадзи), цвета из обложки, микшер. Есть.
- **Капсулы:** левая (сеть, мониторинг, активности) и правая (пункт управления, трей, колокольчик). Размер и перетаскивание. Есть.
- **Док:** значки уведомлений, подпрыгивание, превью окон, «джинн», группы, стопки папок, библиотека приложений с категориями, свой профиль на каждый монитор. Есть.
- **MayStage, закреп окна поверх с рамкой:** есть. Закреп не переживает перезапуск.
- **Пуск MayBi:** поиск везде, калькулятор, замена клавиши Win, таймер выключения, связь с телефоном, свой фон. Есть.
- **Обои:** картинка с параллаксом, видео, HTML, сцена Wallpaper Engine, Workshop, плейлист, пауза, живой экран блокировки. Есть. Не умеет: webm/mkv, звук и мышь в сценах.
- **Эффекты:** снег, дождь, сакура, пружинящие окна, курсоры MayBi, шлейф, свечение рамки, звуки интерфейса. Есть.
- **Оформление Windows:** скрытие панелей задач, подмена Проводника, перекраска Проводника, «Выполнить» и «Параметров», своё меню рабочего стола, рамки окон. Есть. Перекраска Проводника работает только на одной сборке Windows.
- **Игровой режим и режимы:** бусты с откатом, профили, правила, «Режим кино» (будущее «Принудительное скрытие»). Есть. Вид игрового режима ещё не переделан.
- **Инструменты:** запись экрана, скриншоты, OCR, QR, перевод, закреп снимка, медиатека, редактор видео, буфер обмена, заметки, задачи, календарь, таймеры, помодоро, «не засыпать», передача на телефон, рабочие пространства, песочница обоев. Есть.
- **Виджеты рабочего стола:** конструктор из блоков, булавки мониторинга у края. Есть.
- **May Ai:** чат, голос, пробуждение, несколько провайдеров, навигация по виджетам. Есть, на реальных провайдерах не проверялось.
- **Питомец Spark:** на острове, в Пуске, с реакциями и аксессуарами. Есть.
- **Настройки:** черновик с Apply/Cancel, поиск, отмена, сброс, пресеты (обмен ссылкой и расписание), закрепы на главной, масштаб 65–150%. Есть. Вид v3 пока только в черновых PR.
- **Нет в коде:** «Принудительное скрытие» (есть под именем «Режим кино»); синхронизация календаря; сохранение закрепов окон и таймера выключения после перезапуска.

---

## 8. Известные проблемы и долги (сводно)

1. **Наведение на остров** сразу открывает полный мини-плеер (`TwoStageHover=false` через миграцию). Это расходится с решением «полный плеер по клику».
2. **Ключи API текстов песен** лежат в `Features/Media/LyricsProviders.cs`.
3. **Огромные partial-классы** (`OverlayWindow`, `SettingsWindow`, `MayDockWindow`, `MayDockLibraryWindow`) и плотный код, по нескольку операторов в строке. Проверять правки трудно.
4. **Пустые `catch` и `async void`** в Dock, Start, MayFinder, Launch: ошибки теряются молча.
5. **Хрупкие привязки к Windows:** стиль Проводника (сборка 26300), разбор трея, COM Пуска, моды в explorer.exe, SystemSettings.exe и LogonUI.
6. **Опросы по таймеру:** точка приватности 1,5 с даже при скрытом острове, линза 900 мс, курсор дока 110 мс.
7. **Состояния только в памяти:** закрепы окон, таймер выключения ≈.
8. **Мимо локализации:** русские строки в `MayFinderWidgets.cs`; индонезийские значения «Hemat» и «Maksimal» в данных режимов.
9. **Устаревшие документы:** `docs/RELEASING.md`, `docs/assistant.md`, `hermes.md`, `local-voice.md` (NabyScape).
10. **Курсоры** остаются в реестре после удаления MayBi, деинсталлятор их не возвращает ≈.
11. **Игровой режим:** `GameBoostRuntime.Dispose` не отписывается от событий; пункты, которым нужен админ, тихо пропускаются.
12. **Запись экрана:** выход во время записи может держать окно до 35 с.
