# Карта MayBi: что есть и где это в коде

Снято с ветки `test` на коммите `c6323f7` (19 декабря 2026). Пути даны от `src/MayBi`, если не сказано иное.

**Как читать:**
- **✔** — проверено чтением кода, **≈** — выведено по именам, комментариям и заголовкам. Номера строк сверены с кодом на этом коммите; после новых коммитов они сдвигаются, поэтому ищите по имени метода.
- Сначала таблица частей ниже: по ней за минуту видно, где что. Потом раздел нужной части (ссылка `mpN`) и указатель «Где менять» (§5).
- Перед правкой всё равно откройте файл: карта говорит, куда смотреть, а не заменяет код.

**Соседние файлы:**
- [CODEBASE_INDEX.md](CODEBASE_INDEX.md) — все файлы C# с числом строк и типами внутри (`tools/codebase-index.py`).
- [SETTINGS_KEYS.md](SETTINGS_KEYS.md) — все 687 ключей настроек: тип, значение по умолчанию в коде и в пресете, где объявлен, какие файлы окна настроек его правят, какой код его читает (`tools/settings-keys.py`).
- Связь с планом настроек: `plan-links.md` в папке проекта `maybi-map/` — для каждой части список пунктов плана по их кодам.

**Словарь:** **остров** — плашка сверху экрана (`OverlayWindow`). **MayFinder** — левая и правая капсулы по бокам острова, а не поиск. Поиск живёт в **Пуске MayBi**. **«Режим кино»** в коде = будущее **«Принудительное скрытие»**.

<a id="parts"></a>
## Части коротко

| № | Часть | Что делает | Ключевые файлы |
|---|---|---|---|
| [mp0](#mp0) | Ядро | Старт, трей, тик раз в секунду, шина изменений | `Application/App.cs`, `App.TrayMenu.cs` |
| [mp1](#mp1) | Настройки (данные) | Один класс `Settings`, черновик и Apply | `Application/Models.cs` + `*Settings.cs`, `UI/Settings/SettingsDraft.cs`, `docs/presets/default-preferences.json` |
| [mp2](#mp2) | Окно настроек | Страницы, боковое меню, поиск, превью | `UI/Settings/SettingsWindow.cs` (`Navigate`), `SettingsCategories.cs`, `SettingsSidebar.cs`, `SettingsTheme.cs` |
| [mp3](#mp3) | Остров | Закрытый вид, наведение, полная панель, уведомления | `UI/Island/OverlayWindow.cs`, `CompactOverlay.cs`, `PeekCarousel.cs`, `IslandPages.cs` |
| [mp4](#mp4) | Капсулы (MayFinder) | Левая и правая капсулы, пункт управления, трей | `Features/MayFinder/MayFinderWindow*.cs` |
| [mp5](#mp5) | Музыка и тексты | Плеер, волна, текст песни, цвета обложки | `Application/Services.cs`, `Features/Media/*` |
| [mp6](#mp6) | Уведомления и загрузки | Свои и чужие уведомления, прогресс | `Application/InternalNotifications.cs`, `Features/Notifications`, `Features/Activities` |
| [mp7](#mp7) | MayDock | Док, значки, библиотека приложений, горячие углы | `Features/Dock/MayDockCoordinator.cs`, `MayDockWindow*.cs`, `MayDockLibraryWindow*.cs` |
| [mp8](#mp8) | MayStage и закреп окон | Полоса окон, «всегда наверху» | `Features/Dock/MayStageWindow*.cs`, `Features/WindowsShell/WindowPins.cs` |
| [mp9](#mp9) | Пуск MayBi | Капля в углу, поиск, питание, клавиша Win | `Features/Start/CornerStartWindow.cs`, `StartPower*.cs`, `StartKeyHook.cs` |
| [mp10](#mp10) | Виджеты и мониторинг | Карточки рабочего стола, булавки у края, служба сети | `Features/DesktopTools/CustomWidget*.cs`, `Features/MayFinder/MayFinderWidgets*.cs`, `Features/System/SystemMonitor.cs` |
| [mp11](#mp11) | Обои | Картинка, видео, HTML, сцены, экран блокировки | `Features/Wallpapers/WallpaperController.cs`, `src/MayBi.WallpaperWeb`, `native/LockScreenMod` |
| [mp12](#mp12) | Эффекты | Снег и дождь, курсоры, шлейф, окна, свечение, звуки | `Features/Effects`, `Cursors`, `FrameGlow`, `Sounds` |
| [mp13](#mp13) | Интеграция с Windows | Панели задач, Проводник, «Выполнить», «Параметры» | `Features/WindowsShell/*`, `tools/native-*` |
| [mp14](#mp14) | Игровой режим и режимы | Бусты с откатом, профили, «Режим кино» (будущее «Принудительное скрытие») | `Features/System/GameBoost.cs`, `Application/ForegroundGameDetector.cs`, `Features/Tools/MayBiTools.Modes.cs`, `Application/VisibilityCoordinator.cs` |
| [mp15](#mp15) | Инструменты | Запись экрана, OCR, медиатека, буфер, таймеры | `Features/Tools/*`, `Features/Productivity/*` |
| [mp16](#mp16) | May Ai и Spark | Чат и голос, питомец | `Features/Assistant/AssistantRuntime.cs`, `AssistantOrb*.cs` |
| [mp17](#mp17) | Стекло и темы | Материал, линза, цвета | `Motion/SurfaceMaterial.cs`, `Motion/LiquidGlass.cs`, `Application/ThemePalette.cs` |
| [mp18](#mp18) | Сборка и выпуск | `build.ps1`, CI со снимками в логе, выпуск в MayBi-Releases | `.github/workflows/*`, `docs/maybi-releases.md` |
| [mp19](#mp19) | Погода | Прогноз Open-Meteo на острове, в капсуле, в эффектах | `Features/Weather/WeatherService.cs`, `WeatherSchedule.cs`, `WeatherView.cs` |
| [mp20](#mp20) | Точка приватности | Точка камеры и микрофона на острове | `UI/Island/PrivacyDot.cs`, `Application/PrivacyDotPolicy.cs` |
| [mp21](#mp21) | Трей | Значок и меню MayBi в трее | `Application/App.TrayMenu.cs` |
| [mp22](#mp22) | Горячие углы, затемнение, каталог приложений | Действия в углах экрана, затемнение вокруг окна, общий список приложений и иконок | `Features/Dock/HotCorners.cs`, `Features/Focus/FocusDimController.cs`, `Features/Launch/AppCatalog.cs` |

## 1. Обзор

- **Что это:** настольное приложение Windows для оформления ПК. Остров сверху экрана, капсулы по бокам, свой док, свой Пуск, обои (в том числе видео, HTML и сцены Wallpaper Engine), виджеты, эффекты, инструменты (запись экрана, OCR, медиатека), ИИ-помощник May Ai, питомец Spark.
- **Стек:** C# / WPF на .NET 10 (`net10.0-windows10.0.19041.0`), интерфейс собирается в коде, XAML почти нет. WinForms только для `Screen` и значка в трее. Версия в `MayBi.csproj` (сейчас 2.26.7). ✔
- **Размер:** около 190 тыс. строк C#. Самые крупные части: Features (88 тыс.), UI/Settings (38 тыс.), Diagnostics (25 тыс.), Tests (19 тыс.). ✔
- **Проекты** (`src/`): ✔
  - `MayBi` — само приложение: один exe, у которого много ролей по аргументам.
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

- **Корень репозитория:** `build.ps1` (сборка и тесты), `AGENTS.md` (правила для агентов: без окон ошибок, только `--self-test`/`--isolated-diagnostics`), `PRODUCT.md` и `DESIGN.md` (продукт и дизайн), `docs/` (макеты v3 в `docs/settings-focus`, пресеты `docs/presets`), `native/LockScreenMod` (мод экрана блокировки), `tools/` (скрипты и нативные помощники), `supabase/` (одна миграция документов).

### Данные пользователя ✔
Папка `%LOCALAPPDATA%\MayBi`. Главное:
- `settings.json` — все настройки (класс `Settings`, 687 ключей, список в `SETTINGS_KEYS.md`), рядом `settings.schema.json`.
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

## 2. Как части связаны

Граф показывает, кто кого создаёт и кто от кого получает данные. Стрелка `A --> B` значит «A передаёт B данные или вызывает B». Пунктир — косвенная связь через событие.

```mermaid
flowchart LR
  subgraph Core["Ядро"]
    App["App<br/>Application/App.cs"]
    Store[("Store<br/>папка LOCALAPPDATA/MayBi")]
    Settings["Settings + Normalize<br/>Models.cs, *Settings.cs"]
    Vis["VisibilityCoordinator<br/>FullscreenSurfaceVisibility"]
  end
  subgraph SettingsUI["Окно настроек"]
    SW["SettingsWindow"]
    Draft["SettingsDraft"]
  end
  subgraph Data["Источники данных"]
    Media["MediaService / AudioService<br/>GSMTC, NAudio"]
    Lyrics["LyricsService"]
    Notif["InternalNotifications<br/>+ ExternalNotificationWatcher"]
    Progress["ProgressActivities"]
    Mon["MayFinderWidgets<br/>SystemMonitor, HardwareMonitor"]
    Net["NetworkCounters<br/>служба"]
    Weather["WeatherService"]
    Prod["Productivity, Calendar,<br/>таймеры (session.json)"]
  end
  subgraph Surfaces["Поверхности на экране"]
    Island["Остров<br/>OverlayWindow"]
    Caps["Капсулы<br/>MayFinderWindow"]
    Dock["MayDock + Библиотека"]
    Stage["MayStage"]
    Start["Пуск MayBi"]
    Widgets["Виджеты стола<br/>CustomWidgets, булавки"]
    Wall["Обои<br/>WallpaperController"]
    Fx["Эффекты, курсоры,<br/>свечение, звуки"]
  end
  subgraph Sys["Windows и фон"]
    Shell["WindowsShell<br/>панели задач, Проводник"]
    Game["GameBoostRuntime<br/>игровой режим"]
    Modes["Режимы, «Режим кино»<br/>MayBiTools.Modes"]
    Lock["Экран блокировки<br/>LiveLockScreen + служба"]
  end
  Tools["MayBiTools<br/>запись, OCR, медиатека"]
  AI["May Ai + Spark<br/>AssistantRuntime, AssistantOrb"]
  Theme["Стекло и темы<br/>SurfaceMaterial, LiquidGlass, ThemePalette"]

  Store --> Settings --> App
  SW --> Draft -->|Применить| App
  App -.->|SettingsChanged| Island & Caps & Dock & Start & Wall & Fx & Game & Widgets
  App -.->|Updated / RuntimeChange| Island & Caps & Widgets
  Media --> Island & Dock & Widgets & Fx
  Media --> Theme
  Lyrics --> Island
  Notif --> Island
  Notif -->|значки| Dock
  Progress --> Island
  Mon --> Caps & Widgets & Island
  Net --> Mon
  Weather --> Island & Caps & Fx
  Prod --> Island
  Vis -.->|Changed| Island & Caps & Dock & Start & Widgets & Game
  Modes --> Vis
  Game -->|пауза фоновой работы| App
  Wall --> Lock
  Net -.->|хостит| Lock
  Wall -->|кадр обоев| Dock
  Theme --> Island & Caps & Dock & Start
  AI --> Island & Start
  AI -->|перевод OCR| Tools
  Tools --> Island & Caps
  Shell --> Dock
  Island -->|ширина, контур| Caps
```

### Шина событий

| Событие | Кто отдаёт | Кто слушает |
|---|---|---|
| `App.SettingsChanged` | `App.PublishSettingsUpdate` после «Применить» или `ChangeSettings` | почти все контроллеры: остров, капсулы, док, Пуск, обои, эффекты, курсоры, свечение, игровой режим, точка приватности, окно настроек |
| `App.Updated` + `CurrentUpdate` (`RuntimeChange`) | `App.PublishUpdate`: тик 1 с, медиа, звук, таймеры, календарь | остров (`OverlayWindow.Update`), капсулы, виджеты, превью настроек, цвета трека |
| `VisibilityCoordinator.Changed` | WinEvent-хуки активного окна и полного экрана | остров, капсулы, док, Пуск, виджеты, игровой режим |
| `Notifications.Changed` | `InternalNotifications.Post` | остров (метка, баннер, колокольчик), капсулы |
| `ExternalNotifications.CenterChanged` / `Arrived` | наблюдатель уведомлений Windows | значки дока / `App.PostNotice` |
| `Media.Changed`, `Audio.Changed` | GSMTC, NAudio | `App.PublishUpdate` → остров, док, виджеты |
| `Progress.Changed` | `ProgressActivities` | остров (`RefreshProgress`) |
| `WeatherService.Changed` | загрузка погоды | виды погоды, капсула, эффекты, библиотека дока |
| `LyricsService.Changed` | загрузка текста | закрытый текст, панель текста |
| `DesktopLibraryVisibilityChanged` | открытие и закрытие библиотеки дока | капсулы (прячутся) |
| `SystemEvents.DisplaySettingsChanged` | Windows | остров, док, Пуск, обои, затемнение |

## 3. Части подробно

Каждая часть: точки входа, поток данных, ключевые классы и методы, события, настройки, зависимости, баги и риски. Типовые правки собраны в §5.

<a id="mp0"></a>
### mp0. Ядро

*Ядро приложения (`Application/App.cs` и соседи)*

**Точки входа:**
- `Application/App.cs:105` `App.Main`. Здесь exe выбирает роль по аргументам: ссылка `maybi://`, установщик, самопроверка, HTML-обои, голос, мост виджетов, служба сети, медиатека и т. д. (список ролей — в §1). Без аргументов вызывается `new App().Run()`.
- `App.cs:138` `OnStartup` → `StartupCore` (`:202`). Ошибка старта пишется в `errors.log` и отчёт о падении, возвращает панели задач и показывает одно окно (кроме диагностики).
- Один экземпляр: мьютекс `Local\MayBi.Desktop`. Второй запуск сигналит событию `Local\MayBi.OpenSettings` и закрывается. `--exit` сигналит `Local\MayBi.Exit`.

**Поток данных:**
1. Чтение данных: `Store` (`%LOCALAPPDATA%\MayBi`) → `settings.json` → `Settings.Normalize()` → `Localization.Configure`, `Motion.Configure`, `ThemePalette` (`ApplyAppearance`).
2. Сервисы: `Audio`, `Media`, `Productivity`, `Weather`, `Brightness`, `Calendar`, `Awake`, `Assistant`.
3. Окна и контроллеры (порядок в `StartupCore`, строки 265–300): трей → остров `OverlayWindow` → `MayFinderWindow` → `MayBiTools` → `WindowsShellController` → `ExplorerStyleController` → Пуск → док `MayDockCoordinator` → `GameBoostRuntime` → `MayDockLibraryHotkey` → `HotCornerController` → обои и эффекты.
4. Затем: проверка выпусков (`ReleaseFeed`), уведомления других приложений, прогресс загрузок, цвета трека, тик раз в 1 с.
5. Тик (`App.cs:326`):
   - каждую секунду: проверка таймеров и фокуса, сердцебиение уведомлений, «не засыпать»;
   - раз в 2 с: звук и загрузка ЦП, если их кто-то показывает; проверка окружения острова;
   - раз в 10 с: чистка кэшей;
   - раз в 30 с: аксессуары Spark;
   - раз в 60 с: проверка выпуска;
   - каждый тик: погода, затем `PublishUpdate(changed)`.
6. Применение настроек: окно настроек → `App.ApplySettingsDraft` (`App.cs:443`) → сохранение (с откатом службы автозапуска, маршрутов Проводника и стиля операций с файлами) → `ConfigureSettingsRuntime` (`:498`) → `PublishSettingsUpdate` (`:536`) → событие `SettingsChanged` → `PublishUpdate(RuntimeChange.Settings)`.

**Ключевые классы и методы:**
- `Application/App.cs:105` `Main` — роли процесса.
- `Application/App.cs:202` `StartupCore` — порядок создания всего.
- `Application/App.cs:18-100` свойства-сервисы (`Media`, `Audio`, `Productivity`, `Weather`, `Tools`, `DesktopDock`, `MayFinder`, `Wallpapers`…) — к ним обращаются все части через `App.Current` или переданный `app`.
- `Application/App.cs:435` `ChangeSettings` — быстрое сохранение без черновика. Им пользуются страницы инструментов и меню.
- `Application/App.cs:443` `ApplySettingsDraft` — применение черновика из окна настроек.
- `Application/App.cs:536` `PublishSettingsUpdate` — рассылка `SettingsChanged`.
- `Application/App.cs:67` `PostNotice` — единая точка уведомлений MayBi.
- `Application/App.cs:609` `ShowSettings` / `:607` `ShowSettings(category)` — открыть окно настроек на странице.
- `Application/App.cs:623` `OnExit` — сохранение, `Tools.Dispose`, снятие трея.
- `Application/RuntimeUpdates.cs` `RuntimeChange` — флаги изменений (Clock, Media, Audio, System, Countdown, Productivity, Calendar, Settings).
- `Application/RuntimeRecovery.cs` — реакция на сон, разблокировку, смену сети и дисплеев.
- `Application/VisibilityCoordinator.cs`, `FullscreenSurfaceVisibility.cs` — общая видимость над полноэкранными окнами (подробно в части «Игровой режим и режимы»).
- `Application/CrashReports.cs` — отчёты о падениях; `StartupTrace.cs`, `StallWatch.cs` — следы старта и зависаний.
- `Application/App.TrayMenu.cs` — меню трея (часть «Трей»).

**События:**
- Отдаёт:
  - `App.SettingsChanged` — после применения настроек;
  - `App.Updated` с `CurrentUpdate` (`RuntimeChange`) — живые данные;
  - `Notifications.Changed`; `Media.Changed`, `Audio.Changed`, `Productivity.Changed`, `Calendar.Changed`, `Weather.Changed`;
  - `DesktopLibraryVisibilityChanged` (`Application/DesktopLibraryVisibility.cs`).
- Слушает: `DispatcherUnhandledException`, `AppDomain.UnhandledException`, `TaskScheduler.UnobservedTaskException`, события процесса `OpenSettings` и `Exit`, `ReleaseFeed.UpdateAvailable`.

**Настройки:** ядро своих настроек почти не имеет. Особые случаи:
- `UiLanguage` — можно задать аргументом `--language`.
- `AutoStart`, `StartupMode` — применяются с откатом через `StartupService`.
- `ExplorerReplacementEnabled` — сверяется с реестром при старте.
- `PresetScheduleEnabled`, `PresetScheduleRules` — расписание пресетов, таймер раз в минуту (`App.cs:398`).

**Зависимости:** создаёт все части; все части держат ссылку на `App`. Связи между частями почти всегда идут через `App`: свойства-сервисы и события.

**Баги, TODO и риски:**
- ✔ `App` — очень большой partial-класс (`App.cs` 670 строк и ≈20 файлов `App.*.cs` и `*Runtime.cs`). Любой новый контроллер добавляется вручную в `StartupCore` и в `OnExit`.
- ✔ `OnStartup` объявлен как `async void`. Ошибки перехватываются вручную; без этого процесс оставался бы без окон, но с занятым мьютексом (так сказано в комментарии).
- ✔ В режиме диагностики не создаются док, Пуск, оболочка, игровой режим и обои. Снимки этих частей делают отдельные роли `--*-only`.

[↑ к таблице частей](#parts)

<a id="mp1"></a>
### mp1. Настройки (данные)

*Настройки как данные (`Settings`, черновик, пресеты, хранение)*

**Точки входа:**
- `Application/Models.cs:21` `Settings` — один partial-класс.
  - 687 публичных свойств лежат в ≈220 файлах `*Settings.cs` рядом со своими функциями.
  - Полный список с файлами — `docs/SETTINGS_KEYS.md`.
- `Application/Models.cs:145` `Settings.Normalize()` — приводит все значения в допустимые пределы. Вызывает `Normalize*` из файлов частей.
- `Application/StoreDocuments.cs:23` `Store` — чтение и запись документов JSON.

**Поток данных:**
1. Первый запуск: `docs/presets/default-preferences.json` (686 ключей, встроен в exe как `MayBi.DefaultPreferences.json`, `Application/FactoryDefaults.cs`) → `Settings`.
   - Значения в пресете часто отличаются от значений в коде. Новый профиль получает значения из пресета.
2. `Store.Load<Settings>("settings")`:
   - схема в соседнем `settings.schema.json`;
   - миграции в `StoreMigration.cs` и `ThemePalette.Migrate`;
   - восстановление с копий `.migration-v0.bak`, `.backup-original`, `.last-good.bak`;
   - замок `.store-write.lock`.
3. Окно настроек делает `new SettingsDraft(app.Settings)` (`UI/Settings/SettingsDraft.cs:10`) — копию через JSON.
   - Все правки идут в `Draft` (`settingsDraft.Working`).
   - `IsDirty` и `ChangeCount` сравнивают JSON-снимки.
4. «Применить» → `SettingsDraft.ApplyTo` (`:62`) → `App.ApplySettingsDraft` → `Store.Save("settings")`.
   - Перед опасными изменениями сохраняется `preference-backup.json`.
5. Отмена последнего: `SettingsUndo.cs` хранит прошлые значения только для ключей из `UndoKeys` (вид, размеры, виджеты).
6. Сброс: `Application/PreferenceReset.cs` `Categories` — какие ключи сбрасывает каждая страница.
7. Пресеты и обмен:
   - `SettingsPresets.cs` — библиотека пресетов;
   - `SettingsPresetFile.cs` — файл `.maybi-preset`;
   - `SettingsBackupFile.cs` — файл `.maybi-backup`;
   - `SetupShareLink.cs` — ссылка `maybi://`;
   - `PresetSchedule.cs` — расписание пресетов;
   - `CustomizationProfile.cs` — какие ключи входят в «вид».

**Ключевые классы и методы:**
- `Application/Models.cs:145` `Settings.Normalize`.
- `UI/Settings/SettingsDraft.cs:17` конструктор, `:24` `IsDirty`, `:25` `ChangeCount`, `:36` `Stage`, `:62` `ApplyTo`.
- `Application/StoreDocuments.cs:132` `LoadSettingsReadOnly` — для ролей без `App` (медиатека).
- `Application/PreferenceReset.cs:17` `Categories`.
- `UI/Settings/SettingsUndo.cs:12` `UndoKeys`, `:13` `ChangedUndoValues`.
- `Application/CustomizationProfile.cs` `CustomizationKeys`.
- `Application/SettingsPresetFile.cs:13` `.maybi-preset`; `SettingsBackupFile.cs:14` `.maybi-backup`.
- `Application/HomePinRegistry.cs` — закреплённые настройки на Главной (до 8).

**События:** `App.SettingsChanged` после применения. Сам `Settings` событий не отдаёт: части читают `app.Settings` в обработчике.

**Настройки:** 687 ключей, полный список — `docs/SETTINGS_KEYS.md`.

**Зависимости:** читают все. Пишут:
- окно настроек — через черновик;
- страницы инструментов и меню — напрямую с `ChangeSettings()`;
- обои — сохраняют настройки сцен через `persistSceneSettings`.

**Баги, TODO и риски:**
- ✔ Новую настройку нужно добавить в шесть мест (см. [mp2](#mp2), «Как добавить настройку»). Если забыть хотя бы одно, ключ не сбросится, не отменится или не войдёт в пресет.
- ✔ Одни места пишут настройки мимо черновика (`App.ChangeSettings`): страницы инструментов, галочки экрана блокировки на странице обоев, кнопка текста песни. Окно настроек тогда может показать устаревший черновик.
- ✔ Значения в коде и в пресете расходятся (пример: `Width` 228 в коде и 400 в пресете). Смотреть надо оба места; `docs/SETTINGS_KEYS.md` показывает пресет, где он отличается.

[↑ к таблице частей](#parts)

<a id="mp2"></a>
### mp2. Окно настроек

*Окно настроек (`UI/Settings`, класс `SettingsWindow`)*

**Точки входа:**
- `App.ShowSettings()` (`Application/App.cs:609`): двойной клик по трею, пункт меню, повторный запуск exe, `--settings`, ссылки «Открыть настройки» из острова, капсул и инструментов (`ShowSettings(category)` → `OpenCategory`).
- Конструктор `UI/Settings/SettingsWindow.cs:51`:
  - размер 1230 × 750, минимум 660;
  - строит боковое меню, шапку, превью, низ с «Применить» и «Отмена»;
  - открывает Главную (`Navigate("Home")`, `:214`).

**Поток данных:**
1. Боковое меню (`SettingsSidebar.cs`) или поиск (`SettingsSearch.cs`) → `Navigate(id)` (`SettingsWindow.cs:324`).
2. `Navigate`:
   - очищает превью прошлой страницы;
   - вызывает метод страницы через `switch` (`:348-389`, таблица ниже);
   - затем `FilterSettingsCategory` (оставляет разделы страницы из `SettingsCategories`), кнопку «Сбросить» (`PreferenceReset.Categories`), `ApplyEssentialsFilter` (режим «Основное / Всё», `SettingsShowAll`), `OrganizeSettings`.
3. Строки пишут в `Draft`, затем вызывают `Save()` (`:266`). `Save()` обновляет превью и помечает черновик (`draftPending`). В `settings.json` ничего не пишется.
4. «Применить» → `CommitSettings` (`:216`): подтверждение замены Проводника → `app.ApplySettingsDraft` → `SettingsApplied` (`:292`).
5. «Отмена» → `DiscardSettingsDraft` (`:234`). При закрытии с неприменёнными правками окно спрашивает «Отбросить?» (`:206`). Отдельно спрашивает про несохранённого провайдера May Ai.
6. Превью:
   - `RefreshPreview` (`:316`);
   - превью острова и панели — тот же код, что у живого острова (`IslandPanelPresentation`);
   - «стол-студия» с частями MayBi — `StudioDesktop.cs`, `SettingsDesktopStudio.cs`;
   - мини-превью строк — `SettingEffectPreview.cs`, `PreviewSampleHost.cs`;
   - зависимости строк («требует…») — `PreviewDependencies.cs`.

**Ключевые классы и методы:**
- `UI/Settings/SettingsWindow.cs:324` `Navigate`, `:216` `CommitSettings`, `:266` `Save`, `:42` `OpenCategory`.
- `UI/Settings/SettingsCategories.cs:12` `SettingsCategories`: id страницы, название, группа, ключевые слова для поиска, разделы. `:93` `WeatherSettingsPage`.
- `UI/Settings/SettingsSidebar.cs` — боковое меню. `SettingsLayout.cs:15` и `SettingsHorizontalNavigation.cs:253` — иконки страниц.
- `UI/Settings/SettingsSearch.cs:34` `BuildSettingsSearchIndex` — индекс поиска по разделам и строкам.
- `UI/Settings/SettingsEssentials.cs:32` `DetailedCategories`, `:58` `ApplyEssentialsFilter` — «Основное / Всё».
- `UI/Settings/SettingsOrganization.cs:50` `OrganizeSettings` — порядок и группы разделов.
- `UI/Settings/SettingsContentScale.cs:73` — масштаб содержимого 65–150 % (`SettingsContentScale`).
- `UI/Settings/SettingsReset.cs:13` `ResetPreferences`.
- `UI/Settings/SettingsPresetsGallery.cs:82` `OpenPresets`; `SettingsPresetShare.cs`, `SettingsPresetSchedule.cs`.
- `UI/Settings/SettingsHome.cs:29` `SettingsHome`, `SettingsHomePinnedSettings.cs` — Главная и закрепы.
- Контролы:
  - `SettingsControls.cs`, `SettingsArcDial.cs` (дуги), `SettingsChoiceMenu.cs` (+`.xaml`);
  - `SettingsSliderWheel.cs` — защита ползунков от случайной прокрутки колесом;
  - `SettingsRowIcons.cs`;
  - `UI/Shared/UI.cs` (`UI.Text`, `UI.Caption`, `UI.CaptionButton`, `Check`);
  - `SettingsTheme.cs` — кисти.
- `UI/Settings/WelcomeWindow.cs`, `SettingsQuickSetup.cs` — мастер первого запуска.
- `UI/Settings/SettingsWindowAppearance.cs` — вид самого окна (`SettingsMaterial`); `Application/SettingsBackdrop.cs` — нативный материал окна.

**События:**
- Подписки: `app.SettingsChanged` → `SettingsApplied`; `app.Updated` → `UpdateFrameStatus` (часы, ЦП и т. п. в превью). Отписка на `Closed`.
- Своих событий почти нет: `ShortcutDraftChanged` — для редактора сочетаний.

**Настройки:** `SettingsContentScale` (1.0, предел 0,65–1,5), `SettingsShowAll` (false), `SettingsMaterial` (""), `HomePinnedSettings`. Правятся на странице «Окно настроек» и на Главной.

**Зависимости:** читает почти всё: превью берут код у острова, дока, Пуска и капсул. Пишет только в черновик, кроме страниц-исключений (обои, May Ai, сочетания).

**Баги, TODO и риски:**
- ✔ В `test` окно ещё в старом стиле. Вид v3 лежит в черновом PR #89 (154 файла) и PR #85 (Главная). Любая правка окна в `test` конфликтует с ними.
- ✔ `SettingsWindow` — partial примерно из 180 файлов. Одна страница часто разбросана по нескольким файлам (пример: «Музыка» = `SettingsCustomization.cs` + `SettingsWindow.cs` + `SettingsMediaExperience.cs`).
- ✔ Окно всегда открывается на Главной (`Navigate("Home")` в конструкторе), а не на последней странице.
- ✔ При закрытии с правками показывается системное окно OK / Cancel с двумя ответами, а не своё.
- ✔ Страница «Погода» объявлена в `SettingsCategories.cs`, а не в своём файле.
- ≈ Разделы страницы фильтруются по названиям-строкам (`Sections`). Переименование раздела без правки `SettingsCategories` прячет его.

#### Страницы → метод → файл ✔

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

#### Как добавить настройку (правило проекта) ✔
1. Добавить свойство в `Settings` (файл `*Settings.cs` своей функции) и нормализовать его в `Settings.Normalize`.
2. Зарегистрировать в `Application/PreferenceReset.cs`, `UI/Settings/SettingsUndo.cs` (`UndoKeys`) и `Application/CustomizationProfile.cs`.
3. Добавить значение в `docs/presets/default-preferences.json`.
4. Каждую строку интерфейса писать через `Localization.Text("English")` и добавить русскую запись в `UI/Shared/Russian.json` (≈10,9 тыс. строк).

#### Где сейчас дизайн v3 ≈
- Утверждённые макеты: `docs/settings-focus` (`Window.png`, `Contents.png`, `Capsules.png`, `MayDock.png`, `Settings-map.md`). Цвета v3 описаны в `DESIGN.md`.
- В `test` окно настроек ещё в старом стиле. Переделка под v3 лежит в черновиках, в `test` не влиты:
  - **PR #89** `claude/settings-v3-match` — 154 файла: тема, шапка, строки, снимки `settings-shots.yml`, `docs/settings-focus/v3/*`.
  - **PR #85** — главная страница.
  - **PR #71** — передача макетов.
- План страниц и решений владельца ведёт отдельная сессия настроек (файлы проекта `settings-v3/`).

---

[↑ к таблице частей](#parts)

<a id="mp3"></a>
### mp3. Остров

*Остров (`UI/Island`, partial-класс `OverlayWindow`)*

**Точки входа:**
- `Application/App.cs:271` — `overlay=new OverlayWindow(this); MainWindow=overlay; overlay.Show()`. Остров — главное окно процесса. В режиме диагностики создаётся ещё один экземпляр с `DiagnosticRun=true` (`Diagnostics/Diagnostics.cs:1291`).
- Конструктор `UI/Island/OverlayWindow.cs:50` собирает заголовок закрытого вида и вызывает `Initialize*` всех partial-частей: ассистент, подсказки, загрузки, точка приватности, правка дока, Spark, размеры, переход между мониторами, видимость, наведение, живая волна, улучшения, функции взаимодействия, материал, капля таймера.
- Глобальные хоткеи (`RegisterHotKey`, `Features/Interaction/EnhancedInteraction.cs:75` `ConfigureHotkey`): Ctrl+Alt+I — открыть/закрыть, Ctrl+Alt+H — показать/скрыть, Ctrl+Alt+T — поджать. Обрабатываются в `WindowMessage` (`OverlayWindow.cs:90`, сообщение 0x312).
- Внутри окна: Esc закрывает, Ctrl+K открывает команды, колесо (0x20E) листает карточки и вкладки.
- Окно не активируется по клику (`WS_EX_TOOLWINDOW`, ответ `MA_NOACTIVATE` на 0x21). Прозрачные места пропускают мышь (0x84 → `HTTRANSPARENT`).

**Поток данных:**
1. `App.PublishUpdate(RuntimeChange…)` → `app.Updated` → `OverlayWindow.Update` (`OverlayWindow.cs:280`). Флаги разбирает `OverlayUpdatePolicy.cs`. Пока остров скрыт или поджат, обновляется только отклик громкости.
2. Закрытый вид: `SetClosedSummary` выбирает одно из: отклик яркости, внутреннее уведомление, таймер или фокус (`IslandCountdownPolicy`), загрузка, название трека или строка текста песни. Волна рисуется в `LiveActivity.LiveFrame` (`Features/Activities/LiveActivity.cs:234`) через `CompositionTarget.Rendering` и останавливается через 1,2 с тишины.
3. Наведение: `root.MouseEnter` → таймер `hoverDelay` (`HoverDelayMs`) → `PreviewActivity` (`CompactOverlay.cs:113`) → колода карточек `PeekPages` (`PeekCarousel.cs:60`; список берёт `HoverPagePolicy.Pages`; идущие загрузки встают первыми, при перетаскивании файлов добавляется «Файлы»). Уход курсора → `leaveDelay` 300 мс → `Collapse`.
4. При `TwoStageHover=false` сразу выставляется `peekDetailed=true`. Тогда `PeekMediaMockup` (`IslandMockupStyle.cs:84`) рисует полный мини-плеер: обложка 104 px, кнопка play в ряду управления (`ArrangePeekMedia`, `PeekCarousel.cs:247`). При `true` сначала идёт короткая карточка, через `HoverDetailDelayMs` — `PromotePeek` (`PeekCarousel.cs:155`).
5. Клик по заголовку или хоткей → `Reveal` (`OverlayWindow.cs:171`): ленивая сборка тела `BuildBodyContent` (`:121`). При `CompactLayout` — вкладки `BuildCompactBody` / `BuildCompactPage` (`CompactOverlay.cs:153/228`), иначе классические карточки. Размер считают `Dimensions` и `AdaptiveIslandLayout.BodyWidth`. Контур анимирует пружина `SurfaceMotion`. HWND не меняет размер, меняется только альфа-контур.
6. Видимость: `VisibilityCoordinator.Changed` → `SharedEnvironmentChanged` (`EnvironmentWatch.cs:36`). Над полноэкранным окном остров сворачивается. Над игрой прячется целиком (`gameSuppressed`). Затем `CheckEnvironment` (`OverlayWindow.cs:254`) решает, поджать ли остров (`AutoTuckPolicy.ShouldTuck`).
7. Поджатие: `SetTucked` (`AutoTuck.cs:47`) сдвигает `tuckSlide`, на краю остаётся `TuckEdge` px. Наведение на край → `RevealTuckedPreview` (`:86`). При `TuckEdge=0` край проверяет `pointerCheck` каждые 100 мс (`DisplayFollow.cs:82`).
8. Уведомления: `App.cs:296` `Notifications.Changed` → `RefreshNotice` (`NotificationOverlay.cs:30`) → полоска-метка под островом и баннер `ShowNoticeBanner` (`NotificationBanner.cs:27`). Баннер живёт 4–12 с, на время наведения пауза. Клик по баннеру → `OpenNotice`. Колокольчик → `OpenNotificationCenter` (`NotificationCenter.cs:132`).

**Ключевые классы и методы:**
- `UI/Island/OverlayWindow.cs:101` `ApplySettings` — полная переустановка; сначала пробует `ApplyIncrementalSettings` (`OverlaySettings.cs:75`).
- `UI/Island/OverlayWindow.cs:243` `PositionCore` — экран, DPI, `MonitorFollowPolicy.Place` (`DisplayFollow.cs:18`).
- `UI/Island/CompactOverlay.cs:55` `InitializeCompactInteraction` — таймеры наведения, перемотка, разметка мини-плеера.
- `UI/Island/PeekCarousel.cs:143` `PreparePeekDeck`, `:215` `ApplyPeekGeometry` — колода карточек и её высоты.
- `UI/Island/HoverPagePolicy.cs:8` `Pages` — какие карточки есть при наведении (`system` никогда).
- `UI/Island/IslandPanelPresentation.cs:15` `Widgets` / `:19` `PageFor` / `:129` `Navigation` — вкладки панели. Этот же код рисует превью в настройках.
- `UI/Island/AdaptiveIslandLayout.cs:120` `Dimensions` — ширина и высота панели.
- `UI/Island/AutoTuck.cs:27` `ToggleTuck`, `:47` `SetTucked`.
- `UI/Island/DisplayFollow.cs:99` `ResolveFollow`, `:123` `ReflowDisplay` — режим «за курсором» (`DisplayMode="Follow"`).
- `UI/Island/ProgressIsland.cs:73` `RefreshProgress`, `:104` `UpdateProgressStrip` — загрузки и копирования.
- `UI/Island/OverlayFeedback.cs:44` `ShowVolumeFeedback` → `VolumeIndicatorDisplays.Show` (`VolumeIndicatorWindow.cs:46`, скрытие через 2 с).
- `UI/Island/PowerCountdownDrop.cs:132` `SyncPowerCountdown` — «капля» таймера выключения.
- `UI/Island/QuickAccessView.cs:60` `QuickAccessInlineHost` — встроенная сетка инструментов.
- `Features/Interaction/DragShelf.cs:23` `InitializeFileDrop` — файлы, брошенные на остров, уходят в `Productivity.AddFiles`.
- `Features/System/SystemMonitorOverlay.cs:114` `RenderSystemMonitor` — вкладка мониторинга.

**События:**
- Подписки: `app.SettingsChanged` (`ApplySettings`, `ConfigureEnvironmentWatch`, `ConfigureDisplayFollow`, `InvalidateHoverDeck`, `ConfigurePrivacy`, `UpdateClosedLyricsDemand`, `ConfigureVolumeFeedback`); `app.Updated` (`Update`); `SystemEvents.DisplaySettingsChanged`; `VisibilityCoordinator.Changed`; `app.Notifications.Changed`; `app.Progress.Changed` (через `AppProgress.cs:12`); `app.Brightness.Changed`; `PowerTimer.Changed`; `Productivity/Calendar/Awake.Changed`; `WM_DPICHANGED` (0x2E0 → `ReflowDisplay`).
- Таймеры: `hoverDelay` 180 мс, `leaveDelay` 300 мс, `detailDelay` 550 мс, `seekDelay` 140 мс, `activityDismiss` 3,8 с, `bannerTimer` 6 с, `adaptiveResize` 140 мс, `pointerCheck` 100 мс (только «Follow», поджатие с краем 0 или отслеживание курсора ассистентом), `followSlide` 16 мс, `environmentDebounce` 120 мс, `feedbackTick` 80 мс, `privacyTimer` 1,5 с.
- Сам остров отдаёт наружу свойства, а не события: `PaintedWidth`, `MayFinderAnchorWidth`, `Contour`, `IsExpanded`. Их читают капсулы и Пуск.

**Настройки** (код → пресет):
- Размер: `Width` 228→400, `Height` 32→41, `Radius` 16→13, `Preset` "Mac", `DockEdge` "Top", `Horizontal` 50, `Opacity` 1, `AnimationMs` 420→400.
- Панель: `CompactLayout` true, `StatusTabEnabled` true, `PanelWidth` 384→526, `PanelMaxHeight` 408→417, `PanelAutoHeight` true, `PanelNavigationStyle` "Dots"→"Icons", `PanelSwipe` true.
- Наведение: `HoverPeek` true, `TwoStageHover` false, `HoverWidth` 350→447, `HoverHeight` 192→207, `HoverDelayMs` 180, `HoverDetailDelayMs` 550, `SwipeDistance` 48, `HoverFollowsWidgets` true, `HoverViews`.
- Закрытый вид: `ClosedMediaIcon` "Waveform"→"Artwork", `ClosedMediaContent` "Title"→"Waveform".
- Поджатие и видимость: `HideFullscreen` true, `HideMaximized` false→true, `AlwaysTucked` false, `TuckEdge` 6→2, `DisplayMode` ""→"Primary", `FollowMonitorAnimation` true, `FollowMonitorDuration` 360.
- Хоткеи: `HotkeyKey` "I", `VisibilityHotkeyKey` "H", `TuckHotkeyKey` "T", модификаторы "Ctrl+Alt".
- Прочее: `ReactiveFeedback`, `VolumeFeedback`, `BrightnessFeedback` (все true), `VolumeIndicatorStyle` "Seam", `NotificationSeconds` 12→10 (зажат 4–12), `DropReveal` true.
- Где правятся:
  - Наведение — `UI/Settings/SettingsCustomization.cs:60` `HoverControls` (там же переключатель «Two-stage reveal») и `:64` `HoverPageSettings`; оба вызывает `SettingsWindow.cs:529` `Interactions`.
  - Хоткеи — `SettingsWindow.cs:540`.
  - Видимость и поджатие — `SettingsControls.cs:18` `VisibilityControls`, `SettingsInteractionFeatures.cs:11`.
  - Размеры и монитор — `SettingsLayoutPage.cs:62` `LayoutSettingsNative`.
  - Навигация панели — `SettingsAppearancePage.cs`.
  - Закрытый вид — `SettingsWindow.cs:605` `MediaAppearanceSettings`.
  - Уведомления — `SettingsNotificationCards.cs:70`.
  - Громкость — `SettingsControls.cs:28`.

**Зависимости:**
- Остров вызывает: `MediaService`, `AudioService`, `LyricsService`, `Productivity`, `Calendar`, `Notifications`, `Progress`, `PowerTimer`, `VisibilityCoordinator`, `LiquidGlass`, `ThemePalette`, `IslandSurface`/`SurfaceMotion` (`Motion/`), ассистент (`AssistantIsland`), `MayBiTools` (инструменты).
- Остров вызывают: `App` (тик, `RuntimeDisplayChanged`, `SetGameForegroundPaused` → `SetGameVisualPause`); MayFinder (читает `MayFinderAnchorWidth`/`Contour`); `Previews` (`OpenFeaturePage`); трей (`ToggleVisibility`); окно настроек (превью через `IslandPanelPresentation`).

**Баги, TODO и риски:**
- ✔ Наведение сразу открывает полный мини-плеер. `ThemePalette.cs:84` `Migrate` один раз ставит `TwoStageHover=false`, а `CompactOverlay.cs:117` тогда сразу выставляет `peekDetailed=true` и включает `PeekMediaMockup`. Это расходится с решением владельца «наведение — компактно, полный плеер по клику». Переключатель «Two-stage reveal» в настройках есть, но его смысл другой (по задержке, а не по клику).
- ✔ `EnvironmentWatch.cs:11-17,73` — WinEvent-хуки объявлены, но нигде не ставятся. `EnvironmentEvent` не вызывается, `environmentDebounce.Start` нигде нет. Мёртвый код: всё идёт через `VisibilityCoordinator`.
- ✔ `LiveActivity.cs:165` — `liveTick` (250 мс) нигде не запускается. В `Cleanup` его останавливают, а `LiveRunning` читает его состояние. Мёртвый код.
- ✔ `PowerCountdownDrop.cs:147` — если `app.Tools!=null` и таймер равен `app.PowerTimer`, капля сразу закрывается. `Tools` создаётся при старте (`App.cs:277`), поэтому в обычной работе капля не показывается никогда, только в диагностике.
- ✔ `OverlayWindow.cs:101-120` и `OverlaySettings.cs:75-96` — две почти одинаковые ветки применения настроек (полная и частичная). Новую настройку легко добавить только в одну из них.
- ✔ Плотный код в одну строку (`OverlayWindow.cs:91` — вся `WindowMessage` в одной строке). Проверять правки трудно.
- ≈ `PeekSurfaceWidth` (`PeekCarousel.cs:22`) берёт максимум из `HoverWidth` и ширины макета. Ползунок ширины ниже ширины макета ничего не меняет.
- ≈ `Deactivated` → `DismissMediaOrCollapse` (`OverlayWindow.cs:84`): чужое всплывающее окно может закрыть панель.

[↑ к таблице частей](#parts)

<a id="mp4"></a>
### mp4. Капсулы (MayFinder)

*Капсулы MayFinder (левая, правая, панели, трей)*

**Точки входа:**
- `Application/App.cs:276` `MayFinder=new MayFinderWindow(this,overlay,diagnosticMode)` — после острова; `App.cs:277` `MayFinder.AttachTools(Tools)` создаёт капсулу активностей.
- Конструктор `Features/MayFinder/MayFinderWindow.cs:44` создаёт три окна `StableWindow`: `traffic` (левая), `tools` (правая), `flyout` (всплывающая панель), стекло `MayFinderGlass.Attach`, `MayFinderPanels`, `MayFinderWidgets`, перетаскивание `CapsuleDrag`, булавки `InitializeEdgeMonitoring`, `InitializeSmartHide`.
- Внешние входы в панели: `App.OpenNotifications` (`App.cs:60`) → `ShowPanel("notifications")`; `MayBiTools.OpenPage` (`Features/Tools/MayBiTools.cs:125`); кнопка в настройках `SettingsStartMenu.cs:125` → `widget-disk-activity`.
- Трей чужих приложений живёт в **отдельном процессе** `MayBi.exe --tray-observer` (`TrayCaptureBroker.cs:20`, разбор в `App.cs:118`). В процессе интерфейса `TrayCaptureHost.Start` ничего не создаёт и ходит к наблюдателю по каналу `MayBi.TrayObserver.<сессия>`. Установщик гасит наблюдатель `Installer.cs:72` → `StopForUpdate`.

**Поток данных:**
1. `App.SettingsChanged` → `Rebuild` (`MayFinderWindow.cs:58`): применяет стекло, строит левую капсулу `BuildSlot` и правую `MayFinderCapsuleVisual.Right` (язык, трей, колокольчик, пункт управления).
2. Тик `App.Updated` (часы 1 с) → `RefreshRuntime` (`:91`) → `RefreshShell` (`:101`): раскладка клавиатуры окна переднего плана (`GetKeyboardLayout`), точка непрочитанного на колокольчике.
3. Левая капсула: `MayFinderRuntimeRefreshPolicy.Slot` (`MayFinderWindow.Slot.cs:14`) решает, нужен ли перерисовать источник; `RefreshSlot` (`:85`) берёт данные из `Audio`, `Session`, `Media`, `Calendar`, `Weather`, батареи, а сеть — из `Widgets.NetworkRates/NetworkHistory`.
4. Позиция: `Position` (`:285`) берёт якорь острова `MayFinderAnchorWidth`, решает пару мест `MayFinderCapsulePlacement.Place` (обходит остров и каплю таймера `PowerDropPlacement`), затем `CapsuleDrag.Place` подменяет на сохранённую долю `CapsulePositions`.
5. Клик → `ShowPanel(id,invoker)` (`:129`): маршрут `tools*` → `app.Tools.Page`, `language` → `Languages()`, `tray` → `MayFinderTrayView`, `widget*` → `Widgets.Build`, `notifications` → `StartCompanionPanel` (`UseNotificationsOnly`), остальное → `MayFinderPanels.Build` (`wifi/bluetooth/display/sound/microphone/focus/windows/mirror/desktop`, по умолчанию `control`). `tools-activities`/`tools-warnings` открывают настройки.
6. `PositionPopup` (`:232`) ставит панель через `MayFinderPopupPlacement.Place` в пикселях монитора; анимация `MayFinderPopupMotion`; закрытие `HidePanel` (`:265`), клик снаружи `WatchPanelOutside`.
7. Умное скрытие: `VisibilityCoordinator.Changed` → `SharedFinderVisibilityChanged` → `UpdateSmartHide` (`MayFinderSmartHide.cs:89`) сдвигает капсулу вверх `TranslateTransform` до 3 px (`MayFinderHidePolicy.Edge`), если её перекрывает окно или полноэкран.

**Ключевые классы и методы:**
- `Features/MayFinder/MayFinderWindow.cs:129` `MayFinderWindow.ShowPanel` — единый роутер панелей.
- `Features/MayFinder/MayFinderWindow.cs:58` `Rebuild` — пересборка капсул по настройкам.
- `Features/MayFinder/MayFinderWindow.cs:285` `Position` — раскладка капсул у острова.
- `Features/MayFinder/MayFinderWindow.Slot.cs:39` `BuildSlot`, `:85` `RefreshSlot`, `:145` `OpenSlot` — левая капсула.
- `Features/MayFinder/MayFinderWindow.LeftActions.cs:33` `ConfigureLeftInteractions` — клик, двойной клик, колесо (`MayFinderLeftWheel`).
- `Features/MayFinder/MayFinderSlotSettings.cs:10` `MayFinderSlotSettings.Sources` / `Cycle` — список источников слота.
- `Features/MayFinder/MayFinderCapsuleVisual.cs:12` `Left`, `:134` `Right` — вид капсул.
- `Features/MayFinder/MayFinderCapsulePlacement.cs:8` `Place` — подбор позиций пары капсул.
- `Features/MayFinder/CapsuleDrag.cs:9` `CapsuleDrag` — перетаскивание за «ручку», доли в `CapsulePositions`.
- `Features/MayFinder/MayFinderSmartHide.cs:89` `UpdateSmartHide`, `:106` `ApplyCapsuleTuck` — поджатие.
- `Features/MayFinder/MayFinderPanels.cs:44` `Build`, `:79` `Control` — пункт управления (Wi‑Fi, BT, яркость, звук).
- `Features/MayFinder/MayFinderTrayView.cs:16` `MayFinderTrayView`; `MayFinderTrayBackend.cs:44` `Load`, `:60` `Invoke` — список и клики по значкам трея.
- `Features/MayFinder/TrayCaptureHost.cs:274` `TrayCaptureHost`, `:20` `TrayCapturePacket.TryParse` — перехват `Shell_NotifyIcon`.
- `Application/MayFinderAppearance.cs:18` `MayFinderAppearance` (`Palette`, `Card`, `Apply`) — цвета стиля Glass/Dark/Light/System.
- `Application/MayFinderCapsuleSizing.cs:19` `MayFinderCapsuleSizing.Left/Content` — размеры (0 = авто).

**События:**
- Подписки (`MayFinderWindow.cs:48`): `App.SettingsChanged`→`Rebuild`, `App.Updated`→`RefreshRuntime`, `App.DesktopLibraryVisibilityChanged`, `app.Notifications.Changed`→обновить историю, `Widgets.Updated`→`RefreshWidgets`, `island.LocationChanged/SizeChanged/IsVisibleChanged`.
- `VisibilityCoordinator.Changed` (`MayFinderSmartHide.cs:66`), таймеры: `hideDebounce` 110 мс, `traySwitchDelay` 80 мс, `slotClickDelay` = системное время двойного клика.
- Наблюдатель трея: WinEvent 0x8000–0x8001 на все окна (`TrayCaptureHost.cs:365`), `SetTimer` 1 с, повторный опрос значков через 750 мс / 8 с / 30 с.

**Настройки** (по умолчанию):
- `MayFinderStyle="Glass"`, `MayFinderRightCapsuleEnabled=true`, `MayFinderTrafficEnabled=true` (`MayFinderAppearance.cs:9-11`).
- `MayFinderLeftSlot="Network"` (`MayFinderSlotSettings.cs:6`); `CapsuleLeftOrder=["Network","Volume"]`, `CapsuleLeftClick="Open"`, `CapsuleLeftDoubleClick="None"`, `CapsuleLeftWheel="None"`, `CapsulePositions={}` (`ActivityToolsSettings.cs:9-14`).
- `MayFinderLeft/RightCapsuleWidth/Height=0` (лево 108–360, право 140–400, высота 32–72).
- `MayFinderControlsAutoHide=true`, `MayFinderLeftCapsuleAutoHide=true` (`MonitoringPlacementSettings.cs:26-27`).
- Где правятся: `UI/Settings/SettingsStartMenu.cs:14` `MayFinderSettings` (стиль, правая капсула; внутри `FinderSlotSettings`, `FinderCapsuleSizingSettings`), `SettingsAppearanceTheme.cs:8` `ThemeControls` (стиль), `SettingsMonitoringPlacement.cs:31` `FloatingVisibilitySettings` (автоскрытие), порядок и действия левой капсулы — `Features/Tools/MayBiTools.LeftEditor.cs` (страница «Капсулы активностей»). Быстрые булавки на Главной — `HomePinRegistry` (`capsules.*`).

**Зависимости:**
- Вызывает: `OverlayWindow` (якорь, `GameSuppressed`, `MayFinderActivitiesVisible`), `MayFinderWidgets`, `MayBiTools.Page`, `StartCompanionPanel`, `VisibilityCoordinator`, `PowerDropPlacement`, `App.OpenStartFeature`/`ShowSettings`, `WindowsShell.Restore`.
- Вызывают его: `App`, `MayBiTools`, Пуск (`HideStartPanel`), рамка-свечение (`FrameGlowContour`), остров (`RightCapsuleScreenBounds`), настройки.

**Баги, TODO и риски:**
- ✔ Мёртвый код: `finderEvent`, `finderForegroundHook`, `FinderHook/FinderCloak/FinderFrame` в `MayFinderSmartHide.cs:19-21,130-133` нигде не ставятся — скрытие давно идёт через `VisibilityCoordinator`.
- ✔ `ShowWindowsTrayFallback` (`MayFinderWindow.cs:181`) шлёт справку через `App.Notify`, а он всегда ставит вид `"failure"` (`App.cs:618`): при выключенном `NotifyFailures` подсказка пропадает.
- ✔ Шаблон ползунка пункта управления парсится `XamlReader.Parse` при каждом создании (`MayFinderPanels.cs:124`) — лишняя работа при каждом открытии.
- ≈ После ручного перетаскивания (`CapsulePositions`) капсула больше не следует за островом и обходом занятых мест `MayFinderCapsulePlacement` не пользуется — может налезть на остров или каплю таймера.
- ≈ Наблюдатель трея слушает создание/удаление всех окон системы и для каждого зовёт `GetClassName` (`TrayCaptureHost.cs:404`) — постоянная фоновая нагрузка.
- ✔ Разбор пакета трея завязан на раскладку Windows 26300 (`TrayCaptureHost.cs:14`).
- ≈ `MayFinderTrayView` честно не видит значки, зарегистрированные до запуска наблюдателя (комментарий `MayFinderTrayView.cs:86`), предлагает перезапуск Проводника.

[↑ к таблице частей](#parts)

<a id="mp5"></a>
### mp5. Музыка и тексты

*Музыка и тексты песен*

**Точки входа:**
- `Application/App.cs:56` `Lyrics=new()` — один `LyricsService` на процесс.
- `App.cs:316-323` создаёт `MediaService` и `AudioService`, вызывает `Media.Configure` и `Media.SetEnabled(MediaFeaturesWanted)`. `TrackColors=new TrackColorDriver(this)` — `App.cs:317`.
- `App.cs:503` при каждом применении настроек: `Media.Configure`/`SetEnabled`, `Audio.SpectrumEnabled=!GameForegroundPaused && WaveformSource=="Spectrum"`.
- `MediaFeaturesWanted` (`Application/FeatureResources.cs:5`): медиа читается, если включён виджет или карточка «музыка», или свой виджет с блоком музыки, или цвета трека, или свечение рамки от музыки.
- Романизация японского текста запускает тот же exe с ключом `--lyrics-romaji-worker` (`Features/Media/LyricsRomaji.cs:19`, обработчик `LyricsRomajiWorker.Run`, токенизатор Lucene Kuromoji).

**Поток данных:**
1. Windows GSMTC → `MediaService.Initialize` подписывается на `SessionsChanged` и `CurrentSessionChanged` (`Services.cs:115`). `Watch` слушает `PlaybackInfoChanged` всех сессий. При `MediaFollowsPlayback` и выборе «Auto» переключается на приложение, которое начало играть (`AnyPlaybackChanged`, `:101`).
2. `Refresh` (`Services.cs:182`) читает название, исполнителя и обложку (до 10 МБ, уменьшается до 160 px) → `Changed` → `App.PublishUpdate(RuntimeChange.Media)` → остров, док, виджеты.
3. Звук: `AudioService` (NAudio). Громкость и mute — через `OnVolumeNotification`. Пик медиа — `MediaAudioMeter.MediaPeak` (сессии этого приложения). Спектр — `OutputSpectrum`: WASAPI loopback, FFT на 4096 точек, 25 полос в логарифмической шкале, только в памяти.
4. `LiveActivity.LiveFrame` берёт пик и `MediaSpectrum` → волна в закрытом виде, в мини-плеере и в панели.
5. Текст песни: `ClosedLyrics.UpdateClosedLyricsDemand` или `LyricsView.Refresh` вызывают `LyricsService.Load` (`LyricsService.cs:100`). Источник «Automatic» опрашивает парами LRCLIB+BiniLyrics, затем BetterLyrics+LyricsPlus (`LyricsAutomatic.cs:73`). Общий предел 8 с, на один источник 3,5 с. Подходят только английский, японский и корейский тексты. Результат кэшируется, промах запоминается.
6. Закрытый вид каждые 40 мс выбирает строку: `LyricTiming.VocalIndex` с учётом `LyricsOffset`. Панель обновляется каждые 100 мс (`LyricsView.cs:25`).
7. Цвета: `AmbientAudioDriver.CoverColors` → `CoverPalette.Extract` (гистограмма обложки) → `TrackColorDriver.Apply` (`TrackColors.cs:67`) плавно красит акценты острова, капсул, Пуска, дока, меню и, по желанию, обои. После паузы цвета держатся ещё 1,6 с.
8. Микшер: `MixerOverlay.UpdateMixer` — громкость по приложениям и выходам внутри панели острова.

**Ключевые классы и методы:**
- `Application/Services.cs:31` `MediaService` — сессии, выбор, команды (`Command` `:216`, `Seek` `:248`, `Timeline` `:227`).
- `Application/Services.cs:17` `MediaSourceSelection` — выбор «@auto» / «@none» / конкретное приложение.
- `Application/Services.cs:269` `AudioService` — громкость, mute, устройство (`Read` `:336`, `SetVolume` `:358`).
- `Features/Media/OutputSpectrum.cs:12` `SpectrumTransform`, `:78` `OutputSpectrum` — захват loopback и FFT.
- `Features/Media/MediaAudioMeter.cs:53` `MediaPeak` — уровень звука для волны.
- `Features/Media/AmbientAudio.cs:48` `AmbientAudioDriver` — свечение по обложке и ритму, 30 к/с.
- `Features/Media/LyricsService.cs:72` `LyricsService` (`Load` `:100`, `Search` `:165`, `Import` `:237`, `Retry` `:247`).
- `Features/Media/LyricsProviders.cs:15` `Names` — 14 источников; `FetchProvider` содержит адаптеры к ним.
- `Features/Media/LyricsAutomatic.cs:5` `LyricsMetadata` — чистит «(Official Video)», «- Topic», сравнивает длительность в пределах 4 % (от 5 до 12 с).
- `Features/Media/LyricsRomaji.cs:15` `Convert` — вызов отдельного процесса.
- `Features/Media/ClosedLyrics.cs:74` `UpdateClosedLyricsDemand`, `:85` `PaintClosedLyrics`.
- `Features/Media/LyricsView.cs:17` `LyricsView` — текст в панели; `LyricsSourcesControl.cs` — выбор источника, ввод ключа или ссылки на видео.
- `Features/Media/TrackColors.cs:14` `TrackColorDriver`, `CoverPalette.cs:9` `Extract`.

**События:**
- Отдаёт: `MediaService.Changed`, `AudioService.Changed`, `AudioService.EndpointsChanged`, `LyricsService.Changed`, `TrackColorDriver.EngagementChanged` (static).
- Слушает: события GSMTC (`MediaPropertiesChanged`, `PlaybackInfoChanged`, `TimelinePropertiesChanged`); `OnVolumeNotification` и `IMMNotificationClient` (`AudioNotifications.cs`); `app.Updated` (`TrackColorDriver`, `AmbientAudioDriver`, `LyricsView`); `app.SettingsChanged` (`TrackColorDriver.Refresh`, `ClosedLyrics`).
- Таймеры: `closedLyricTick` 40 мс, `LyricsView.tick` 100 мс, `AmbientAudioDriver.timer` 33 мс, `TrackColorDriver.pauseCheck` 1,6 с.

**Настройки** (код → пресет):
- Источник: `MediaIntegrationEnabled` true, `MediaFollowsPlayback` true, `ExcludeBrowserMedia` false, `BrowserMediaPreviews` true.
- Волна: `WaveformSource` "Spectrum" (или "Envelope"), `WaveformSensitivity` 1.35→3 (зажат 0,5–3), `WaveformIdleMotion` true, `LiveActivity` true.
- Текст: `LyricsEnabled` false→true, `LyricsAnimation` "Slide" (Focus/Karaoke), `LyricsTextMode` "Original" (Romaji), `LyricsOffset` 0 (±10 с).
- Цвета трека: `TrackColorsEnabled` false, `TrackColorParts` [Island, Capsules, Dock, Menus], `TrackColorStrength` .7, `TrackColorSource` "Main", `TrackColorStyle` "Vivid", `TrackColorSpeed` "Smooth", `TrackColorKeepWhenPaused` false.
- Свечение: `AlbumAccent` false, `CoverAmbient` true, `AmbientStrength` .2, `ClosedAmbient` true.
- Где правятся: `SettingsCustomization.cs:46` `AudioSettings` → `SettingsWindow.cs:605` `MediaAppearanceSettings`, `SettingsMediaExperience.cs:9` `MediaExperienceSettings`, `SettingsControls.cs:28` `AudioFeedbackSettings`; `SettingsMediaSources.cs:10` `MediaSourceBehavior`; `SettingsTrackColors.cs:35` `TrackColorsCard`; `SettingsAmbiencePage.cs:54` `AmbiencePage`. Кнопка текста в панели сразу меняет `LyricsEnabled` (`LyricsView.cs:148` `ToggleLyrics`).

**Зависимости:**
- Медиа читают: остров (закрытый вид, мини-плеер, панель, микшер), док, свои виджеты (`CustomWidgets.cs:42`), свечение рамки, `ThemePalette` (через `TrackColorDriver.Brush`), обои (`UpdateWallpaper`), питомец.
- Сама часть вызывает: `Store` (лог), ключи ассистента (`IAssistantKeys`) — для пользовательских ключей PaxSenix и Musixmatch, `HttpClient`.

**Баги, TODO и риски:**
- ✔ Поправка к первой карте: `LyricsProviders.cs:16-17` `PaxKey`/`MusixmatchKey` — это не секретные ключи. Это имена ячеек в хранилище ключей (`lyricKeys.Read(LyricsProviders.MusixmatchKey)`, `:60`, `:80`). Свой ключ вводит пользователь.
- ✔ `ClosedLyrics.cs:82` грузит текст с `enabled=true`, даже когда `LyricsEnabled=false`. При `ClosedMediaContent="Lyrics"` запросы в сеть идут в обход общего выключателя текстов.
- ✔ `LyricsService.SelectedSource` живёт только в памяти (`LyricsProviders.cs:25`). Выбранный источник после перезапуска сбрасывается на «Automatic».
- ✔ `Services.cs:214` — строка «Media session unavailable» не проходит через `Localization`.
- ✔ Источники — неофициальные API (lrc.red, boidu.dev, paxsenix, kugou, BiniLyrics). Могут пропасть в любой момент.
- ✔ Закрытый текст опрашивается каждые 40 мс, пока виден (`ClosedLyrics.cs:10`).
- ≈ Несколько систем цвета спорят между собой: `AlbumAccent`, `TrackColors`, `CoverAmbient`, оттенок обоев.
- ≈ Романизация запускает второй процесс MayBi на каждую песню; в долгой сессии это отдельные затраты.

[↑ к таблице частей](#parts)

<a id="mp6"></a>
### mp6. Уведомления и загрузки

*Уведомления и активности (бэкенд)*

**Точки входа:**
- `App.PostNotice` (`Application/App.cs:67`) — единая точка; `App.Notify` (`:618`) = `PostNotice("failure",…)`; `App.SendTestNotification` (`:63`).
- `App.Notifications` = `new InternalNotifications()` (`App.cs:54`); `Notifications.Changed` → `overlay.RefreshNotice` (`App.cs:296`); тик 1 с → `Notifications.Heartbeat` (`App.cs:331`).
- Чужие уведомления: `ExternalNotificationWatcher` создаётся в `App.cs:310`, `Arrived` → `PostNotice("external",…)` (`:312`), `Configure` (`:313`) при включённом `ExternalNotifications`.
- Загрузки/копирование: `App.InitializeProgress` (`Application/AppProgress.cs:9`, вызов `App.cs:315`) → `new ProgressActivities(Dispatcher)`.
- История на диске и журнал активности: `MayBiTools.InitializeOrganizationFeatures` (`Features/Tools/MayBiTools.Organization.cs:14`) → `ConfigureHistory`, `LocalActivityJournal.Configure`.

**Поток данных:**
1. Источник (таймер, игровой режим, обновление, `ProgressCompleted`, `ExternalNotificationWatcher.Poll` раз в 1,5–3 с через `UserNotificationListener`) → `PostNotice`.
2. `InternalNotifications.Post` (`InternalNotifications.cs:78`): фильтр `Enabled(kind)`, слияние повторов чужих (`RecordExternalRepeat`, окно `ExternalNotificationMergeMinutes`), тихие часы `NotificationPolicy.Quiet` → только запись в историю.
3. Маршрут `Route(NotificationDelivery,hidden)`: Notch → очередь острова (до 10), Windows → пузырь трея `tray.ShowBalloonTip` (`App.cs:71`), Both, Off. Загрузки склеиваются за 3 с, по 40 файлов.
4. `Record` пишет `NoticeEntry` в историю (50 строк, новые сверху) → `Publish` → `SaveHistory` (`notification-history.local.json`, если включено) + `Changed`.
5. Остров показывает `Current`; `Heartbeat` → `Tick` снимает через `NotificationSeconds` (пока курсор над уведомлением — держит), `ReleaseDueNotifications` возвращает отложенные (15/30 мин).
6. Центр уведомлений (`StartCompanionPanel`, колокольчик правой капсулы) читает `History`, фильтры `NotificationKindFilter` и `Filter`; `Unread` даёт точку.
7. Прогресс: потоки `Steam` (манифесты `appmanifest_*.acf`, 1 с), `Browser` (`*.crdownload/*.part` + `FileSystemWatcher`, 0,5 с/эко 1,5 с), `Copy` (окно Проводника `OperationStatusWindow` через UIA и WinEvent-хук, 0,3 с пока идёт операция) → `Publish` → `Changed` → `overlay.RefreshProgress`; завершение → `Completed` → `ProgressCompleted` → уведомление «downloads».

**Ключевые классы и методы:**
- `Application/App.cs:67` `App.PostNotice` — вход, звук и реакция питомца.
- `Application/InternalNotifications.cs:78` `InternalNotifications.Post` — фильтр, маршрут, очередь.
- `Application/InternalNotifications.cs:111` `Heartbeat`, `:109` `Tick` — время показа, тихие часы.
- `Application/InternalNotifications.cs:76` `Enabled`, `:77` `Route` — правила видов и доставки.
- `Application/NotificationReminders.cs:39` `Snooze`, `:65` `ReleaseDueNotifications` — «отложить».
- `Application/NotificationReminders.cs:105` `ExternalRepeatPolicy` — склейка повторов.
- `Application/NotificationHistoryStorage.cs:26` `ConfigureHistory`, `:59` `SaveHistory` — файл истории (атомарная запись).
- `Application/PremiumPreferences.cs:47` `NotificationPolicy.Quiet` — режимы, кино-режим, «пауза до», тихие часы.
- `Features/Notifications/ExternalNotifications.cs:51` `ExternalNotificationWatcher` (`Poll`), `:147` `ExternalAppIcons`.
- `Features/Activities/ProgressActivities.cs:147` `ProgressActivities` (`Configure` `:179`, `Publish` `:272`).
- `Features/Activities/SteamDownloads.cs`, `BrowserDownloads.cs`, `ExplorerFileOperations.cs`, `MayBiUrlDownload.cs` — источники.
- `Application/AppProgress.cs:25` `App.ProgressCompleted` — текст уведомления о готовности.
- `Features/Activities/LocalActivityJournal.cs:20` `LocalActivityJournal` — журнал событий (только id видов, до 300).

**События:**
- Поднимает: `InternalNotifications.Changed`; `ExternalNotificationWatcher.Arrived`, `CenterChanged` (бейджи дока), `StatusChanged`; `ProgressActivities.Changed`, `Completed`; `MayBiUrlDownload.Changed`.
- Подписки: `App.SettingsChanged` → `ConfigureProgress`, `OrganizationSettingsChanged`, `ConfigureExternal`; правая капсула и Пуск подписаны на `Notifications.Changed`.
- Таймеры: тик приложения 1 с; `ExternalNotificationWatcher` 1,5 с → 3 с после 20 тихих опросов; фоновые циклы источников прогресса на `SemaphoreSlim` с задержками выше; `Expire` для завершённых строк.

**Настройки** (по умолчанию):
- `NotificationDelivery="Notch"`, `NotifyTimer/Focus/Downloads/Updates/Failures=true` (`Models.cs:23-28`).
- `ExternalNotifications=false`, `ExternalNotificationPopup=true`, `ExternalNotificationText=true`, `ExternalNotificationQuietHours=false`, `ExternalNotificationMuted=[]` (`Models.cs:30-34`), `ExternalNotificationMergeMinutes=5` (0/5/15).
- `NotificationSeconds=12` (4–30), `NotificationAnimation="Lift"`, `QuietHours=false`, `QuietStart=22`, `QuietEnd=7`, `NotificationsSnoozedUntil=null` (`PremiumPreferences.cs:19-24`).
- `PersistNotificationHistory=false`, `NotificationHistoryRetentionDays=7`, `LocalActivityHistory=false`, `LocalActivityRetentionDays=7` (`OrganizationFeatureSettings.cs:7-11`).
- `ProgressSteam/Browser/Copy=true`, `ProgressTiles=false` (`ProgressSettings.cs`).
- Где правятся: `UI/Settings/SettingsNotificationCards.cs:70` `NotificationCards` (+ `AddNotificationExternalEditors` в `SettingsExternalNotifications.cs:14`, превью прогресса `SettingsNotificationProgress.cs`), история и журнал — `SettingsOrganizationFeatures.cs:7`; булавки Главной `notifications.*`.

**Зависимости:**
- Вызывает: остров (`RefreshNotice`, `RefreshProgress`, `NotificationBusy`), трей (пузырь), `Sounds`, питомец (`PetEvent`), `LocalHistoryStorage`, UIA/Shell для Проводника, `UserNotificationListener`.
- Вызывают: почти все части (таймеры, игровой режим, обновления, инструменты, MayDock бейджи), центр уведомлений `StartCompanionPanel`, правая капсула.

**Баги, TODO и риски:**
- ✔ `App.Notify` всегда шлёт вид `"failure"` (`App.cs:618`) — информационные сообщения выключаются вместе с «ошибками» (`NotifyFailures`).
- ✔ «Windows» как доставка — это пузырь значка трея WinForms (`App.cs:71`), а не настоящий тост; пузырь потом попадает в Центр уведомлений, отсюда фильтр `IsOwn` (`ExternalNotifications.cs:19`).
- ✔ `MarkRead` сохраняет, но не поднимает `Changed` (`InternalNotifications.cs:44`) — точка на колокольчике гаснет только со следующим тиком часов.
- ✔ Тихие часы только по целым часам (`QuietStart/End` 0–23, `PremiumPreferences.cs:30`).
- ✔ История на диске настраивается только из `MayBiTools.Organization.cs:30` — без инструментов файл не читается.
- ✔ `OrganizationSettingsChanged` нормализует `App.Settings` прямо в обработчике `SettingsChanged` (`MayBiTools.Organization.cs:27`) без сохранения ≈.
- ≈ Ошибка `Poll` пишется в журнал на каждом опросе (`ExternalNotifications.cs:115`) — при стойкой поломке спам раз в 1,5–3 с.
- ≈ Заголовки загрузок смешаны: `ProgressCompleted` локализует сразу, а склейка в `Record` пишет английский ключ «N downloads ready» (`InternalNotifications.cs:53`).
- ✔ Источник «Копирование» без открытых диалогов ждёт событий WinEvent, но если хук не поставился, опрашивает Проводник каждые 2,5 с (эко 5 с) и без операций (`ExplorerFileOperations.cs:54`, `ProgressActivities.cs:208`).

[↑ к таблице частей](#parts)

<a id="mp7"></a>
### mp7. MayDock

*MayDock (`Features/Dock`)*

**Точки входа:**
- `Application/App.cs:282` — `DesktopDock=new MayDockCoordinator(this)` (не в режиме диагностики). Сразу после Пуска, перед `GameBoostRuntime`.
- `Application/App.cs:283` — `LibraryHotkey=new MayDockLibraryHotkey(this)`: Ctrl+Alt+L через `RegisterHotKey` на скрытом message-only окне, не хук.
- `Application/App.cs:311` — `ExternalNotifications.CenterChanged → DesktopDock.CenterChanged(items)`: значки непрочитанного.
- Подпрыгивание: shell hook `RegisterShellHookWindow` + сообщение `SHELLHOOK`, код `0x8006` (HSHELL_FLASH) в `MayDockCoordinator.ListenForAttention` (`MayDockCoordinator.cs:262`).
- Библиотеку открывают: кнопка/меню дока, хоткей, горячий угол «Library» (`HotCorners.cs:116`).

**Поток данных:**
1. `ConfigureSurfaces` (`MayDockCoordinator.cs:91`) снимает мониторы (`DockDisplaySnapshot.Read`), планирует цели `DockMonitorPlanner.Targets` (`DockMonitorSession.cs:21`). Один «legacy»-сеанс или сеанс на каждый монитор при `MayDockIndependentDisplays`. Создаёт `MayDockWindow`/`MayStageWindow` в `DockMonitorSession`.
2. Ставит WinEvent-хуки: foreground (3), create/destroy/show/hide (0x8000–0x8003), location/name (0x800B–0x800C), cloak/uncloak (0x8017–0x8018), minimize start/end (0x16–0x17).
3. `OnEvent` → `Request()` → debounce 250 мс → `Read()`: `Task.Run(DockWindowCatalog.Read)` (`DockWindowCatalog.cs:49`, EnumWindows, путь процесса, AUMID, монитор). Потом перепроверка `RefreshState` для каждого окна.
4. `UpdateSurfaces` (`:295`): для каждого сеанса `DockProjection.Build(pins, pinMatches, окна, showRunning)` → `MayDockWindow.SetEntries`. Там же `Counts()` (значки) и `flashing` (подпрыгивание).
5. `Evaluate` (`:309`): по `VisibilitySnapshot` решает, показан ли док (`DockPlacement.NormallyVisible`, режимы Smart/Desktop/Always/Hover). Плюс «пробуждение» у края через `CheckReveal`: 150 мс в зоне, уход через 450 мс. Слайд в `DockSurface.SetVisible` (`:683`).
6. Клик по плитке `MayDockWindow.Activate` (`MayDockWindow.cs:660`):
   - 0 окон → запуск или стопка папки (`FolderMenu`, до 16 элементов);
   - 1 окно → `coordinator.SelectWindow` (активировать или свернуть, «джинн»);
   - больше одного → превью `MayDockPreviewWindow` (DWM-миниатюры).

**Ключевые классы и методы:**
- `Features/Dock/MayDockCoordinator.cs:62` `MayDockCoordinator..ctor` — таймеры, подписки, первый `Configure`.
- `Features/Dock/MayDockCoordinator.cs:79` `WakeTick` — опрос курсора 110 мс, только пока панель спрятана.
- `Features/Dock/MayDockCoordinator.cs:180` `Read` — асинхронная инвентаризация окон.
- `Features/Dock/MayDockCoordinator.cs:199` `ResolvePins` — сопоставление закрепов с exe на `ShellWorker`.
- `Features/Dock/MayDockCoordinator.cs:284` `Flash` — подпрыгивание, кроме игры, полного экрана и ReduceMotion.
- `Features/Dock/MayDockCoordinator.cs:384` `SelectWindow` — активация или сворачивание, уведомление при отказе Windows.
- `Features/Dock/MayDockCoordinator.cs:487` `AddPin`/`RemovePin`/`MovePin` — правят `MayDockPins` (не больше 60) и сразу зовут `app.ChangeSettings()`.
- `Features/Dock/DockAttention.cs:21` `DockAttention.Match/Counts` — отправитель уведомления → плитка (AUMID, exe, имя).
- `Features/Dock/MayDockWindow.cs:196` `SetEntries`, `:204` `RebuildIfNeeded`, `:340` `PlaceLayout`, `:568` `UpdateMagnification` — плитки, раскладка, лупа.
- `Features/Dock/MayDockWindow.ContextMenus.cs:21` `BuildWindowMenu`, `:166` `BuildDockMenu` — меню по ПКМ.
- `Features/Dock/MayDockMenuLook.cs:54` `Paint`, `:183` `Header`, `:341` `MediaCard` — вид меню (тона Glass/Dark/Light, XAML `MayDockMenu.xaml`), медиакарточка в меню.
- `Features/Dock/DockGenieAnimation.cs:124` `MinimizeWithDockGenie` — снимок `PrintWindow` вне UI-потока, потом анимация.
- `Features/Dock/MayDockLibraryCoordinator.cs:112` `ReadLibraryCatalogAsync`, `:144` `OpenLibrary` — каталог и окно библиотеки.
- `Features/Dock/MayDockCategorization.cs:77` `Category` / `:83` `Classify`:
  - ручные правки → список известных → путь (Steam, Epic, GOG) → индекс 186 тыс. имён из `Assets/maydock-categories.tsv.gz`;
  - индекс — FNV-хэши, ресурс `MayBi.MayDockCategories`;
  - категории: Games, Applications, Utilities, System, Other.
- `Features/Dock/MayDockLibraryMonitor.cs:20` — `FileSystemWatcher` на меню «Пуск» и рабочих столах (.lnk/.url), debounce 2 с, страховочный опрос раз в 5 мин.

**События:**
- Подписки:
  - `App.SettingsChanged` → `Configure`;
  - `WindowsShell.Changed` → `Configure`;
  - `VisibilityCoordinator.Changed` → `OnVisibility`;
  - `SystemEvents.DisplaySettingsChanged` → `DisplaysChanged` (полная пересборка);
  - `TrackColorDriver.EngagementChanged` → цвет индикаторов по треку (`MayDockWindow.cs:155`).
- Таймеры:
  - `debounce` 250 мс;
  - `refresh` 8 с, только пока панель видна;
  - `wake` 110 мс, только когда нужен «вызов у края»;
  - `previewDelay` = `MayDockPreviewDelayMs` (350), `previewLeave` 320 мс;
  - слайд 1000/FrameLimit мс;
  - монитор библиотеки 2 с / 5 мин.
- Сам поднимает: `app.SetDesktopLibraryVisible` (`Application/DesktopLibraryVisibility.cs:7`) и `app.ChangeSettings()` при правке закрепов из дока.

**Настройки** (`MayDockSettings.cs`, `DockPanelOptions.cs`, `DockGenieAnimation.cs`, `Application/DockAttentionSettings.cs`; эталон — `docs/presets/default-preferences.json`):
- Включение и состав: `MayDockEnabled=true`, `MayDockShowRunning=true`, `MayDockSeparateRunning=true`.
- Размеры и стекло:
  - `MayDockIconSize=46`, `MayDockMagnify=true`, `MayDockMagnification=65`, `MayDockSpacing=5`;
  - `MayDockOpacity=86`, `MayDockCornerRadius=24`.
- Простой: `MayDockIdleOpacity=45`, `MayDockIdleMonochrome=true`.
- Анимации: `MayDockHoverAnimationMs=180`, `MayDockHideAnimationMs=240`.
- Место: `MayDockEdge="Bottom"`, `MayDockVisibility="Smart"`, `MayDockRespectTaskbar=true`, `MayDockMonitor=""`.
- Поведение: `MayDockClickMinimize=true`, `MayDockHoverPreviews=true`, `MayDockPreviewDelayMs=350`, `MayDockFolderStacks=true`, `MayDockFolderHoverPreview=false`.
- Индикаторы: `MayDockIndicatorStyle="Line"` (15/2/100).
- Закрепы: `MayDockPins` = Проводник, Загрузки, Параметры (`DockPinPolicy.Defaults`, `MayDockSettings.cs:78`).
- Мониторы: `MayDockIndependentDisplays=false`, `MayDockDisplayProfiles=[]`.
- Джинн: `MayDockGenieAnimationEnabled=false`, `Style="classic"`, `DurationMs=450`.
- Внимание: `DockNotificationBadges=true`, `DockAttentionBounce=true`.
- Библиотека:
  - `MayDockLibraryEnabled=true`, `AutoRefresh=true`, `Mode="Mine"`, `Columns=7`, `Rows=3`, `IconSize=104`;
  - хоткей: `HotkeyEnabled=true`, `Ctrl+Alt`, `L`.
- Страницы настроек:
  - основная — `UI/Settings/SettingsMayDock.cs:74` `MayDockSettingsPage` (вкладки — `SettingsDockTabs.cs:31`);
  - джинн — `SettingsMayDockGenie.cs:10`;
  - вид библиотеки — `SettingsLibraryLook.cs:17`;
  - превью — `PanelSettingPreviewScene.cs:495`.

**Зависимости:**
- Вызывает:
  - `VisibilityCoordinator`, `WindowPins` (пункт меню), `AppPicker`;
  - `ShellWorker`/`AppIconCache`, `WindowsAppCatalog`, `UiSounds`, `MayFinderGlass`/`LiquidShapeLayer`;
  - `app.OpenStartMenu`, `DockProcessTermination`.
- Его вызывают:
  - `App` (`CenterChanged`, тик через `WindowsShell`), `HotCornerController`, `MayDockLibraryHotkey`;
  - `WindowPins.Toggle` → `RefreshPins`;
  - страницы настроек (превью).

**Баги, TODO и риски:**
- ✔ «Свернуть все окна» с включённым джинном сворачивает не все.
  - Где: `ContextMenus.cs:72` вызывает `Minimize` подряд.
  - Почему: каждый вызов увеличивает `windowActionSequence`. Первый `MinimizeWithDockGenie` после `await TryCaptureAsync` видит чужой sequence и делает `return` до `DockWindowCatalog.Minimize` (`DockGenieAnimation.cs:129-130`). Первое окно остаётся развёрнутым.
- ✔ Закрепы из меню дока пишутся в `Settings` и сразу применяются через `ChangeSettings` (`MayDockCoordinator.cs:492`), мимо черновика окна настроек. Если в это время открыты настройки с несохранённым черновиком, возможна гонка ≈.
- ✔ `DockFiles.Folder` (`DockFiles.cs:32`) берёт первые 256 записей и только потом сортирует. В большой папке «первые 16 по алфавиту» могут не попасть в список.
- ✔ Хоткей библиотеки: одна буква A–Z (`MayDockLibraryPreferences.cs:26`). F-клавиши и цифры недоступны.
- ✔ 14 `async void` (например `ResolvePins` `:199`, `SelectWindow` `:384`, `FolderMenu` `MayDockWindow.cs:727`), 15 пустых `catch`. Ошибки иконок глотаются молча (`MayDockWindow.cs:426`, `:1031`).
- ≈ Каталог приложений сканируют трижды и независимо: библиотека, Пуск и `AppPicker`. Всё идёт через один STA-поток `ShellWorker`, поэтому долгий скан задерживает извлечение иконок дока.
- ✔ Файлы больше 1100 строк: `MayDockWindow.cs` (1121), `MayDockLibraryWindow.cs` (1114).

[↑ к таблице частей](#parts)

<a id="mp8"></a>
### mp8. MayStage и закреп окон

*MayStage и закреп окон*

**Точки входа:**
- MayStage создаёт `MayDockCoordinator.ConfigureSurfaces` (`MayDockCoordinator.cs:111`), когда `MayStageEnabled`. По одному на сеанс-монитор.
- Закреп окон: `Application/App.cs:252` `PinnedWindows=new(this)` (`WindowPins`, не в диагностике).
- Цвет рамки: `Application/App.cs:251` `WindowBorders=new(this)` (только Windows 11, `WindowBorderController.IsSupported`).
- Пункт «Всегда наверху»:
  - меню дока (`MayDockWindow.ContextMenus.cs:74`, подменю для нескольких окон — `:78`);
  - меню карточки MayStage (`MayStageWindow.cs:548`).

**Поток данных:**
1. Координатор дока публикует окна: `UpdateSurfaces` → `MayStageWindow.SetWindows` (`MayStageWindow.cs:348`).
2. `SetWindows`:
   - перечитывает состояние окон;
   - фильтрует по монитору и `MayStageIncludeMinimized`;
   - сохраняет стабильный порядок или `Recent` (MRU);
   - `DockAppearancePolicy.StageOrder` (закрепы и приоритеты) → `Rebuild`.
3. `Rebuild` раскладывает карточки (`CardLayout`, страницы `Paginate`). `UpdateNative` (`:501`) регистрирует DWM-миниатюры `NativeDockThumbnail` (`:16`). Для `MayStagePrivateApps` миниатюры нет.
4. Клик → `SelectTarget` → `coordinator.SelectWindow` → `ConfirmSelection` → `ArrangeAfterSelection` (`MayStageWindow.Arrange.cs:10`): режимы Off, Aside, Center, Fill, отступ `MayStageArrangeGap`, `MayStageArrange.Apply` (`MayStageArrange.cs:84`).
5. Закреп: `WindowPins.Item` → `Toggle` (`WindowPins.cs:73`).
   - Проверка: окно живо и процесс не повышен (`Elevated` через `TokenElevation`).
   - Метка `SetProp("MayBi.WindowPin.Owner")` + `SetWindowPos(HWND_TOPMOST)`.
   - Таймер `Refresh` 350 мс (50 мс без Win11).
6. `Refresh` (`:90`):
   - если окно потеряло TOPMOST или умерло → `Release`;
   - иначе красит рамку `WindowBorderController.PinColor` (DWM `BorderColorAttribute 34`, оригинал хранится для отката);
   - на Win10 — `PinOutline` (отдельное окно-рамка).
   - Бейдж-булавка на плитке дока и карточке MayStage — `WindowPins.Badge()`.

**Ключевые классы и методы:**
- `Features/Dock/MayStageWindow.cs:233` `MayStageWindow..ctor` — `DockSurface` без прозрачности, радиус 7.
- `Features/Dock/MayStageWindow.cs:122` `ObserveForeground`, `:130` `ConfirmSelection` — активная карточка и чип.
- `Features/Dock/MayStageWindow.cs:475` `ActivePreviewToHide` — скрыть превью активного окна (`MayStageHideActive`).
- `Features/Dock/MayStageWindow.cs:543` `WindowMenu`:
  - открыть, свернуть, закреп, группа, раскладка;
  - «оставить в MayDock», вид, настройки, закрыть.
- `Features/Dock/MayStageWindow.Collections.cs:146` `GroupTogether`, `:195` `AppendCollectionMenu` — ручные группы (не больше 64), перетаскивание карточки на карточку.
- `Features/Dock/MayStageWindow.Arrange.cs:39` `CaptureMiddleDown` — действие средней кнопки (`MayStageMiddleClick`).
- `Features/Dock/MayStageArrange.cs:47` `Target` — куда подвинуть окно, чтобы не перекрывать полосу (минимум 320 px свободно).
- `Features/Dock/MayStageArrange.cs:9` `StageLook` — стили карточек Glass/Soft/Framed.
- `Features/WindowsShell/WindowPins.cs:55` `Item` — пункт меню с причиной, если недоступно.
- `Features/WindowsShell/WindowPins.cs:113` `Release` — снять TOPMOST (`HWND_NOTOPMOST`), убрать подсветку и метку.
- `Features/WindowsShell/WindowBorderController.cs:132` `PinColor` / `:147` `UnpinColor` — цвет рамки поверх политики «невидимых рамок».
- `Application/WindowPinSettings.cs:9` `NormalizeWindowPin` — цвет в `#RRGGBB` или `Accent`.

**События:**
- MayStage:
  - получает данные от координатора дока (`SetWindows`, `ObserveForeground`);
  - видимость решает `MayDockCoordinator.Evaluate` (`StageNormallyVisible`);
  - внутри: таймер `collectionHover` (наведение на свёрнутую группу), перетаскивание с захватом мыши.
- `WindowPins`: подписан на `App.SettingsChanged` → `Refresh`. `DispatcherTimer` 350/50 мс работает только пока есть закрепы.
- `WindowBorderController`:
  - WinEvent foreground/destroy/show;
  - `SystemParameters.StaticPropertyChanged`, `SystemEvents.UserPreferenceChanged`.

**Настройки:**
- MayStage (`MayDockSettings.cs:39-48`, `MayStageSettings.cs`):
  - `MayStageEnabled=true`, `MayStageEdge="Right"`, `MayStageVisibility="Smart"`, `MayStageMonitor=""`;
  - `MayStageIncludeMinimized=true`, `MayStageHideActive=true`;
  - `MayStagePreviewSize=200`, `MayStageMaxCards=5`;
  - `MayStageShowWindowTitle=false`, `MayStageLivePreviews=true`;
  - `MayStageGroupByApp=false`, `MayStageCompactStack=false`, `MayStageAutoSize=true`;
  - `MayStageCardStyle="Glass"`, `MayStageHighlightActive=true`, `MayStageTitlesOnHover=false`;
  - `MayStageOrder="Opened"`, `MayStageMiddleClick="None"`;
  - `MayStageArrange="Off"`, `MayStageArrangeGap=16`;
  - `MayStagePrivateApps=[]`, `MayStageGroups=[]`.
- Закреп: `HighlightPinnedWindows=true`, `PinnedWindowColor="Accent"`.
- Всё правится на странице `UI/Settings/SettingsMayStage.cs:11` `MayStageSettingsPage`. Подсветка закрепа — там же, `:45-51`.

**Зависимости:**
- MayStage живёт внутри `MayDockCoordinator`: общий каталог окон, `SelectWindow`, `AddPin`, `OpenStageSettings`.
- Использует `WindowPins`, `DockSelectedCustomizationUi`, `DockAppearancePolicy`.
- `WindowPins` зовёт `DockWindowCatalog` и `app.DesktopDock.RefreshPins()`. Его используют меню дока и MayStage, а также `AttentionPreviewDiagnostics`.

**Баги, TODO и риски:**
- ✔ Закрепы только в памяти. При обычном выходе `Dispose` снимает TOPMOST.
  - При падении окна остаются TOPMOST с меткой.
  - После перезапуска `Item` видит `Top(h)` без записи в `pins` и показывает «уже держит другое приложение»: пункт выключен (`WindowPins.cs:59-61`). Снять закреп из MayBi нельзя.
- ✔ Окна администратора и процессы, чьи права не прочитать (`Elevated==null`), закрепить нельзя (`WindowPinPolicy.Allowed`).
- ✔ `MayStageOrder`, `MayStageArrange`, `MayStageMiddleClick`, `MayStageCompactStack` и группы читаются из глобальных `app.Settings`, а не из профиля монитора. Пример: `MayStageWindow.cs:361`, `MayStageWindow.Arrange.cs:13`.
  - При `MayDockIndependentDisplays` эти параметры общие для всех мониторов, а край и видимость — свои. По комментарию в `MayDockDisplayProfiles.cs:8` так задумано ≈.
- ≈ Если приложение само снимает TOPMOST, `Refresh` (`:98`) молча снимает закреп без сообщения пользователю.
- ✔ `MayStageWindow.cs` — 788 строк. Логика нажатий через нативные `CaptureMouseDown/Up` сложная. Есть отладочный `StageClickTrace`.

[↑ к таблице частей](#parts)

<a id="mp9"></a>
### mp9. Пуск MayBi

*Пуск MayBi (`Features/Start`)*

**Точки входа:**
- `Application/App.cs:282` — `startMenu=new CornerStartWindow(this)`. Показывается, если `StartMenuEnabled`.
- `App.OpenStartMenu` (`App.cs:51`) сам включает Пуск, если он выключен. Его зовут док («Пуск») и трей.
- Клавиша Win: `CornerStartWindow.ConfigureStartKeys` (`CornerStartCompanion.cs:57`) создаёт `StartKeyHook`.
  - `WH_KEYBOARD_LL` на своём потоке (`StartKeyHook.cs:78`), пере-арм раз в 30 с.
  - Одиночный Win → Пуск MayBi, Ctrl+Win → Пуск Windows через недокументированный COM `WindowsStartShell.Show` (`WindowsStartShell.cs:15`). Запасной путь — Ctrl+Esc (`StartKeyHook.cs:162`).
- Таймер питания живёт в `App.PowerTimer` (`App.cs:258`), а не в окне.

**Поток данных:**
1. Клик по капле или Win → `Open` (`CornerStartWindow.cs:109`):
   - `EnsureContent` (`CornerStartAppearance.cs:33`);
   - приветствие, недавние `QueueRecent`;
   - `OutsideClick` для закрытия кликом мимо;
   - анимация `Progress` 360 мс.
2. Ввод в поиск → `QueueSearch` → `LoadSearch` (`CornerStartSearch.cs:66`) после задержки 180 мс. Параллельно:
   - приложения: `WindowsAppCatalog`, кэш на 5 мин;
   - файлы: Everything через встроенный `es.exe` (`StartSearchServices.cs:52`): распаковка в `%LOCALAPPDATA%\MayBi\runtime\everything`, проверка SHA-256, 8 результатов, таймаут 3,5 с.
3. `AppendSearchResults` (`CornerStartSearch.cs:101`) смешивает:
   - приложения `StartAppSearch.Match`;
   - страницы настроек (`StartUniversalSearch.Settings` по `SettingsWindow.BuildSettingsSearchIndex`);
   - команды MayBi (`StartUniversalSearch.Commands`) и фразы-псевдонимы (`MatchAlias`, `CornerStartResultActions.cs:85`);
   - калькулятор (`StartCalculation`), веб-поиск (`StartWebSearch.Url`), файлы.
4. Недавнее: `StartRecent.Read` (`StartRecent.cs:16`) — ярлыки папки Recent и новые приложения за 7 дней. Учитывает переключатели Windows `Start_TrackDocs` и `ShowRecentList`.
5. Питание:
   - `StartPowerView` (`StartPower.cs:80`) — быстрые действия;
   - без `StartPowerConfirm` действие ставится через 5-секундный «откат» (`StartPowerQuick.cs:55`);
   - `StartPowerTimer.Tick` → `StartPower.Execute` (`InitiateShutdown`, `SetSuspendState`, `LockWorkStation`, `ExitWindowsEx`).
6. Видимость: `CheckVisibility` (`CornerStartWindow.cs:268`) по `VisibilityCoordinator`.
   - Игра на мониторе → жёстко скрыть.
   - `StartMenuAutoHide` + покрытие полноэкранным окном → уехать на 64 px.
7. Компаньон: `StartCompanionPanel` (телефон через `PhoneLinkPresence`, уведомления) встаёт рядом с каплей, если хватает ширины (`PositionCompanion`, `CornerStartCompanion.cs:69`).
8. Spark-экспедиция: `ExpeditionTick` (`CornerStartExpedition.cs:181`) — после 15 мин простоя (не чаще раза в 45 мин) или 6–12 мин (короткая, раз в 20 мин) Spark гуляет по окнам. Кадр раз в 40 мс.

**Ключевые классы и методы:**
- `Features/Start/CornerStartWindow.cs:64` ctor — окно-капля, прозрачное, topmost, NoActivate-стиль `0x80`.
- `Features/Start/CornerStartWindow.cs:120` `Collapse` — закрыть и вернуть фокус прежнему окну.
- `Features/Start/CornerStartWindow.cs:235` `ApplySettings` — применить всё; `:245` `MeasureViewport` — размер и монитор.
- `Features/Start/CornerStartWindow.cs:297` `Message` — WM_NCHITTEST по контуру, WM_MOUSEACTIVATE без активации, смена DPI.
- `Features/Start/StartKeyHook.cs:10` `StartKeyPolicy.Process` — распознаёт «голый» Win: аккорды с Win пропускает, Ctrl → Windows.
- `Features/Start/StartKeyHook.cs:118` `Handle` — маскирует Win через VK `0xE8` и `SendInput`. Своё синтетическое нажатие игнорирует.
- `Features/Start/WindowsStartShell.cs:15` `Show` — COM `ILauncher.ShowStartView`, ждёт видимость до 900 мс.
- `Features/Start/CornerStartSearch.cs:79` `LoadAppResults`, `:93` `LoadFileResults`.
- `Features/Start/StartSearchServices.cs:32` `EverythingSearch`; `:17` `StartWebSearch` (Google/Bing/DuckDuckGo/Yandex).
- `Features/Start/StartUniversalSearch.cs:23` — индекс команд, настроек и псевдонимов.
- `Features/Start/StartPower.cs:55` `StartPowerTimer` — `DispatcherTimer` 1 с, сравнивает с `UtcNow`.
- `Features/Start/StartCompanionPanel.cs:16`, `PhoneLinkState.cs:18` (опрос 4 с, пока открыто, иначе 30 с).
- `Features/Start/CornerStartSettings.cs:58` `CornerStartLayout` — угол и позиция.

**События:**
- Подписки:
  - `VisibilityCoordinator.Changed` → `VisibilityChanged` (хук Win на паузе в игре или полном экране);
  - `App.SettingsChanged` → `ApplySettings`;
  - `App.Updated` (тик `RuntimeChange.Clock`, 1 с) → `CheckVisibility` + `ExpeditionTick`;
  - `SystemEvents.DisplaySettingsChanged`;
  - `PhoneLinkPresence.Changed`;
  - `Deactivated` → `CompanionDeactivated` (закрыть при потере фокуса).
- Таймеры:
  - keeper хука 30 с;
  - экспедиция 40 мс;
  - доступность питания 15 с (`StartPower.cs:84`);
  - таймер питания 1 с;
  - Phone Link 4/30 с.
- Поднимает: `RecentItemsChanged`, `app.PetEvent` (Menu, Search, AppLaunch).

**Настройки** (`CornerStartSettings.cs`, `StartContentSettings.cs`, `StartBackgroundSettings.cs`; `StartMenuAutoHide` лежит в `Application/MonitoringPlacementSettings.cs:28`; `PowerTimerAppearance` — в `Features/Assistant/PetReactionPolicy.cs:11`):
- Капля:
  - `StartMenuEnabled=true`, `StartMenuCorner="BottomRight"`, `StartMenuMonitor=""`;
  - `StartMenuWidth/Height=0` (авто);
  - `StartMenuKeepOpen=false`, `StartMenuAutoHide=true`, `StartMenuWinKey=true`;
  - `StartMenuPlayful=true`, `StartMenuIconStyle="Concept10"`, `StartMenuPhonePanel=true`.
- Поиск:
  - `StartSearchEverything=true`, `StartEverythingPath=""`;
  - `StartSearchEngine="Google"`, `StartSearchBrowser=""`, `StartBrowsers=[]`;
  - `StartCommandAliases=[]` (не больше 32), `StartPreferredAppVariants={}`.
- Содержимое:
  - `StartShowGreeting/Pinned/Tools=true`, `StartHideEmpty=true`;
  - `StartContentMode="Recent"`, `StartContentEnabled=true`;
  - `StartRecommendedRows=2`, `StartRecommendedApps/Files=true`.
- Фон: `StartBackgroundPath=""`, `Dim=48`, `Saturation=100`, `Opacity=100`, `Blur=0`, `StartBackdropBlur=0.35`, `Fit="Cover"`.
- Питание: `StartPowerConfirm=false`, `PowerTimerAppearance="Auto"`.
- Страницы настроек:
  - `SettingsStartMenu.cs:41` `StartMenuSettings`;
  - `SettingsStartMenuAppearance.cs:23`;
  - `SettingsStartContent.cs:9` `StartContentOptions`;
  - `SettingsStartAliases.cs:10`;
  - клавиша Win — `SettingsGeneralWindows.cs:27`;
  - питомец — `SettingsPetAppearance.cs`.

**Зависимости:**
- Вызывает:
  - `VisibilityCoordinator`, `MayFinderAppearance`/`MayFinderGlass`;
  - `WindowsAppCatalog`/`ShellWorker`/`AppIconCache`;
  - `SettingsWindow.BuildSettingsSearchIndex`, `app.Tools.OpenPage`, `app.ShowSettings`;
  - `PhoneLinkBridge`, `app.PowerTimer`, `PetIdleInput`, `app.MayFinder.HideStartPanel`.
- Его вызывают: `App`, док (`OpenStart`), трей, диагностика (≈15 сценариев `--*-only`).

**Баги, TODO и риски:**
- ✔ Таймер выключения только в памяти (`App.PowerTimer`): после перезапуска или падения MayBi он теряется.
- ✔ Перехват Win держится на недокументированном COM (`WindowsStartShell`, GUID из RetroBar).
  - Запасной Ctrl+Esc срабатывает, только если сам вызов COM упал (`LastError<0`).
  - Если Пуск Windows открылся, но не сообщил о видимости, ничего не повторяется.
- ✔ Low-level хук Windows может снять без предупреждения. Есть пере-арм раз в 30 с (`StartKeyHook.cs:89`), до него Win может открывать Пуск Windows.
- ✔ `CheckVisibility` на каждом секундном тике зовёт `visibilityCoordinator.Request()` (`CornerStartWindow.cs:271`). Это лишняя работа каждую секунду ≈.
- ✔ 7 `async void` (`QueueRecent`, `RefreshStartBackground`, `OpenWindowsStart`, `LaunchPhone`, …). Есть пустые `catch` в Everything и fallback.
- ✔ Тексты статуса Everything («Everything search unavailable.») приходят строками. Переводятся ли они при выводе — не проверено ≈.
- ≈ Каталог приложений Пуска (`catalogTask`) живёт отдельно от каталога библиотеки дока. Первый поиск после 5 минут снова сканирует всю оболочку.

[↑ к таблице частей](#parts)

<a id="mp10"></a>
### mp10. Виджеты и мониторинг

#### Виджеты рабочего стола, быстрый доступ, булавки Главной

**Точки входа:**
- `MayBiTools.InitializeCustomWidgets` (`Features/DesktopTools/MayBiTools.CustomWidgets.cs:14`), вызов из конструктора `MayBiTools` (`Features/Tools/MayBiTools.cs:113`) → `new CustomWidgets(App)`.
- `CustomWidgets.Reconcile` (`CustomWidgets.cs:28`) на каждый `SettingsChanged` создаёт/закрывает окна `CustomWidgetWindow` (`:86`) по включённым карточкам.
- Конструктор виджетов: `MayBiTools.WidgetBuilderPage` (`MayBiTools.CustomWidgets.cs:17`) — в окне инструментов и в настройках (`UI/Settings/SettingsWidgetBuilder.cs:48` `WidgetBuilderSettings`, страница `WidgetBuilder`); расстановка `CustomWidgetBuilderPlacement.Create`, превью `CustomWidgetBuilderPreview.Card`.
- Быстрый доступ: `QuickAccessCatalog` (`Application/QuickAccessSettings.cs:8`), плитки рисует `UI/Island/QuickAccessView.cs:183`.
- Булавки Главной настроек: `HomePinRegistry.All` (`Application/HomePinRegistry.cs:24`), карточка `UI/Settings/SettingsHomePinnedSettings.cs:12`.

**Поток данных:**
1. `Settings.CustomIslandWidgets` (до 12 карточек, до 4 блоков) → `NormalizeCustomWidgets` чистит id, ширину 160–340, позицию 0–1.
2. `Reconcile` → `CustomWidgetWindow.Configure` (`:110`): подпись из всех полей; при изменении `Build` создаёт `CustomWidgetCard` и контекстное меню (стиль, размер, тип шкалы, видимость, подписи, оттенок).
3. Видимость: `VisibilityCoordinator.Changed` → `Evaluate` (`:273`) → `CustomWidgetVisibility.HiddenReason` (выключен, игра, режим «только рабочий стол/библиотека», перекрыт окном).
4. Спрос на замеры: `UpdateDemand` (`:53`) → `CustomWidgetCatalog.Demand` → `MayFinderWidgets.RegisterCustomWidgetDemand`; погода — `Weather.SetVisible`.
5. Значения: `App.Updated`, `Media.Changed`, `Calendar.Changed`, `Weather.Changed`, `FinderWidgets.Updated` → `Update` → `UpdateValues` → `DisplayValue/MetricValue` (`:216,221`) из `FinderWidgets.EdgeMetrics`.
6. Перетаскивание за заголовок → `DragMove` → `SavePosition` (`:264`): привязка к сетке `MayFinderMonitoringPlacement.ClampAndSnap`, `app.ChangeSettings()`.
7. Быстрый доступ: `QuickAccessTiles` (8 стандартных плиток + новые инструменты выключены) → плитки острова/Пуска → `OpenStartFeature`/`Tools.OpenPage`.

**Ключевые классы и методы:**
- `Application/CustomWidgetSettings.cs:7` `CustomWidgetDefinition` — модель карточки.
- `Application/CustomWidgetSettings.cs:28` `CustomWidgetCatalog` (`Blocks`, `Actions`, `Tints`, `IsHero`, `Demand`).
- `Features/DesktopTools/CustomWidgets.cs:28` `CustomWidgets.Reconcile` — жизненный цикл окон.
- `Features/DesktopTools/CustomWidgets.cs:110` `CustomWidgetWindow.Configure`, `:143` `Build` — сборка и меню.
- `Features/DesktopTools/CustomWidgets.cs:221` `DisplayValue`, `:216` `MetricValue` — значения блоков.
- `Features/DesktopTools/CustomWidgets.cs:255` `Place`, `:264` `SavePosition` — позиция по монитору.
- `Features/DesktopTools/CustomWidgetCard.cs:15` `CustomWidgetCard` (+ `CustomWidgetTasks.cs`, `CustomWidgetBrightness.cs`) — вид блоков, задачи, яркость.
- `Features/DesktopTools/MayBiTools.CustomWidgets.cs:17` `WidgetBuilderPage` — конструктор.
- `Features/DesktopTools/CustomWidgetBuilderPlacement.cs:19` `Create` — расстановка в настройках.
- `Features/DesktopTools/WidgetPresentation.cs` — стили, размеры, режимы видимости.
- `Application/QuickAccessSettings.cs:8` `QuickAccessCatalog`, `:28` `NormalizeQuickAccess`.
- `Application/HomePinRegistry.cs:20` `HomePinRegistry` (`All`, `Normalize`, `Move`, `Limit=8`).

**События:**
- `CustomWidgets` подписывается на `App.SettingsChanged` всегда; на `App.Updated`, `Media.Changed`, `VisibilityCoordinator.Changed`, `App.DesktopLibraryVisibilityChanged`, `Calendar.Changed`, `Weather.Changed`, `FinderWidgets.Updated` — только пока есть хотя бы одно окно (`:39-44`).
- `CustomWidgetWindow.DemandChanged` — когда показалось/скрылось тело (режим «по наведению»).

**Настройки** (по умолчанию):
- `CustomIslandWidgets=[]`. Новая карточка: `Blocks=["clock","cpu","ram"]`, `Tint="Neutral"`, `Width=220`, `Style="Standard"`, `Presentation="Fill"`, `ShowWhen="Always"`, `ShowLabels=true`, `AutoHide=true`, `AnimateFill=true`, `Enabled=true`, `Position={X:.85,Y:.25}`.
- Привязка к сетке берётся у мониторинга: `MayFinderMonitoringSnapToGrid=true`, `MayFinderMonitoringGridSize=16`.
- `QuickAccessTiles` = 8 плиток (`tools-record`, `tools-ocr`, `tools-workspaces`, `tools-note`, `tools-event`, `tools-phone`, `tools-ducking`, `tools`).
- `HomePinnedSettings=[]` (до 8 id).
- Где правятся: `SettingsWidgetBuilder.cs:48`, `SettingsDesktopWidgets.cs`, контекстное меню самой карточки; плитки — `SettingsWidgetOrder.cs`; булавки Главной — `SettingsHomePinnedSettings.cs` (`OpenHomePinsMenu`).

**Зависимости:**
- Вызывает: `MayFinderWidgets` (замеры), `MayFinderAppearance`/`MayFinderGlass` (стекло), `MayFinderMonitoringPlacement` (позиция), `Media`, `Calendar`, `Weather`, `Productivity` (задачи), `DisplayBrightness`, `App.OpenStartFeature`.
- Вызывают: `MayBiTools`, страницы настроек, Пуск/остров (быстрый доступ), Главная настроек (булавки).

**Баги, TODO и риски:**
- ✔ Имя ключа `CustomIslandWidgets`, хотя это виджеты рабочего стола (`CustomWidgetSettings.cs:53`).
- ✔ Закрытие карточки и пункты её меню пишут прямо в `app.Settings` и зовут `app.ChangeSettings()` (`CustomWidgets.cs:147,186,207`) мимо черновика `SettingsDraft` — ≈ открытое окно настроек при «Применить» может вернуть старое значение.
- ✔ «Часы» и «Дата» форматируются текущей культурой Windows, а не языком MayBi (`CustomWidgets.cs:226,234`), «Большая дата» — уже `DisplayCulture` (`:244`).
- ≈ Каждый тик `App.Updated` (1 с) перерисовывает значения всех видимых карточек, даже если поменялись только часы.
- ✔ `HomePinRegistry` — булавки настроек на Главной, а не виджеты; id сериализуются, переименовывать их нельзя (`:23`).
- ≈ Новые инструменты в быстрый доступ добавляются выключенными (`QuickAccessSettings.cs:18-22`) — пользователь их не заметит без редактора.

#### Мониторинг (CPU, RAM, GPU, диск, сеть)

**Точки входа:**
- `MayFinderWidgets` создаётся в конструкторе `MayFinderWindow` (`MayFinderWindow.cs:47`), доступен как `App.FinderWidgets` (`App.cs:47`). Один таймер на всё приложение: `DispatcherTimer` 1 с (`MayFinderWidgets.cs:15`) → `Refresh` (`:99`).
- Потребители регистрируют «спрос»: булавки у края `RegisterEdgeDemand` (`MayFinderEdgeMonitoring.cs:103,296,303`), свои виджеты `RegisterCustomWidgetDemand` (`Features/DesktopTools/CustomWidgets.cs:55`), библиотека дока `RegisterLibraryWidgetDemand` (`Features/Dock/MayDockLibraryWindow.Extras.cs:579`), открытые панели `widget-*`, Пуск (`start`), левая капсула в режиме «Network».
- Игра на переднем плане: `GameForegroundRuntime.cs:10` → `Widgets.SetGamePaused`.
- Сетевая служба: отдельный NativeAOT-проект `src/MayBi.NetworkCounters` (`Program.cs`) запускается как служба Windows `MayBi` (`--service`) или защищённый воркер (`--network-counter-protected-worker`); код общий через ссылки на `NetworkCounterWorker.cs`, `NetworkCounterProtection.cs`, `NetworkCounterServiceHost.cs`. Установка: роли `--network-counter-setup/remove`, `--install-maybi-service`.

**Поток данных:**
1. `Refresh` собирает спрос: видимые представления (`VisibleViews`), булавки/виджеты/библиотека (`MayFinderEdgeDemand`), `SmartRamWarnings`, левая капсула «Network».
2. `MonitoringSchedule.Due` (`Application/MonitoringPerformanceSettings.cs:62`) отбирает потоки, чей интервал (`MonitoringPolicy.Interval`) истёк.
3. `MonitoringWorkGate.TryBegin` — не больше одного замера сразу; замер идёт в `Task.Run`: `SystemMonitor.Capture` (`Features/System/SystemMonitor.cs:29`, `GetSystemTimes`, `GlobalMemoryStatusEx`, диски), `HardwareMonitor.Capture` (GPU через PDH `GpuPerformanceCounters.Query`, запасной путь WMI; датчики LibreHardwareMonitor/OpenHardwareMonitor), `MayFinderAdapters.Capture` (счётчики адаптеров), `MayFinderNetwork.Capture` (TCP по процессам через IP Helper), `MayFinderDiskActivity.Capture`.
4. Результат на UI-потоке → `MonitoringSampleCache.ApplySnapshot/ApplyNetwork` (`MonitoringSampleCache.cs:23,48`): скорость = разница байтов / время, история сети 60 с.
5. `Render` (`MayFinderWidgets.cs:189`) перерисовывает видимые панели; событие `Updated` будит левую капсулу, булавки (`UpdateValues`), свои виджеты и библиотеку дока.
6. Панель на острове (`Features/System/SystemMonitorOverlay.cs:82` `UpdateSystemMonitor`) — **отдельный** потребитель: сама зовёт `SystemMonitor.Capture` не чаще раза в 2 с, когда вкладка видна.

**Ключевые классы и методы:**
- `Features/MayFinder/MayFinderWidgets.cs:99` `MayFinderWidgets.Refresh` — планировщик и опрос.
- `Features/MayFinder/MayFinderWidgets.cs:85` `StreamsForView` — какие потоки нужны какому экрану.
- `Features/MayFinder/MayFinderWidgets.cs:189` `Render` — выбор отрисовки (health, disk, network, start, hub, detail).
- `Features/MayFinder/MonitoringSampleCache.cs:48` `ApplyNetwork` — скорости и сессионные суммы.
- `Application/MonitoringPerformanceSettings.cs:56` `MonitoringSchedule`, `:81` `MonitoringWorkGate` — интервалы и аренда воркера.
- `Features/System/SystemMonitor.cs:29` `SystemMonitor.Capture`, `:91` `Cpu` — CPU/RAM/диски/процессы.
- `Features/System/HardwareMonitor.cs:78` `HardwareMonitor.Capture`, `:91` `Reader.Read` — GPU, модели, датчики, повторы с бэкоффом 5→30 с.
- `Features/System/GpuPerformanceCounters.cs:17` `Query`, `:39` `Open` — PDH вместо WMI.
- `Features/MayFinder/MayFinderEdgeMonitoring.cs:17` `MayFinderEdgeMonitoring` — булавки у края, `:305` `UpdateValues`.
- `Features/MayFinder/MayFinderWidgetsNetwork.cs` — панель «Сеть» (по приложениям, адаптеры).
- `Features/MayFinder/MayFinderNetwork.cs:28` `Capture` — TCP по процессам (только TCP).
- `Features/MayFinder/NetworkCounterAccess.cs:88` `Demand`, `:105` `Request` — запуск воркера счётчиков.
- `Features/MayFinder/NetworkCounterServiceHost.cs:27` `Run` — служба (в ней же поток экрана блокировки).
- `Features/MayFinder/NetworkCounterSetup.cs:54` `PayloadOutdated` — предложение «Обновить службу MayBi».

**События:**
- Поднимает: `MayFinderWidgets.Updated` (`:42`).
- Подписан: `App.SettingsChanged`→`RepaintSettings`; таймер 1 с. Булавки: `App.SettingsChanged`, `App.Updated` (Clock/System/Settings), `widgets.Updated`, `VisibilityCoordinator.Changed`, `SystemEvents.DisplaySettingsChanged` (`MayFinderEdgeMonitoring.cs:49-50`, отписка в `Dispose`).
- Внешние уведомления не трогает. Игровая пауза — через `SetGamePaused`.

**Настройки** (по умолчанию):
- `MonitoringIntervalSeconds=2`; `MonitoringCpu/Ram/Network/DiskIntervalSeconds=0` (= общий); `MonitoringGpuIntervalSeconds=10`; допустимо 1/2/5/10. `EcoMode=false`, `InterfaceRenderMode="Automatic"` (`MonitoringPerformanceSettings.cs:9-17`).
- `MayFinderCpu/Ram/Gpu/NetworkEnabled=true`, `NetworkCountersAutomatic=false` (`MayFinderAppearance.cs:12-16`).
- `MayFinderEdgeCpu/Ram/Gpu/Network/DiskEnabled=false`, `MayFinderEdgeDriveIds=[]`, `MayFinderDiskActivityEnabled=false` (`MayFinderEdgeSettings.cs`).
- Расстановка: `MayFinderMonitoringDirection="Vertical"`, `Joined=false`, `MoveEnabled=false`, `SnapToGrid=true`, `GridSize=16` (8–64), `MonitoringAutoHide=true`, словари `*Overrides`, `MayFinderMonitoringAppearance` (`MonitoringPlacementSettings.cs:18-33`).
- Где правятся: страница MayFinder `SettingsStartMenu.cs:14`, внутри `MonitoringPlacementSettings` (`SettingsMonitoringPlacement.cs:10`), `MonitoringIntervals` (`SettingsMonitoringPerformance.cs:11`), `NetworkServiceSettings` (`SettingsNetworkService.cs:11`), `StartMonitoringSettings` (`SettingsStartMenu.cs:118`). Меню булавки — `MayFinderEdgeMonitoring.Settings.cs`.

**Зависимости:**
- Вызывает: `SystemMonitor`, `HardwareMonitor`, `MayFinderAdapters`, `MayFinderNetwork`, `NetworkCounterAccess`, `MayFinderDiskActivity`, `App.StartMenu` (видим ли Пуск).
- Вызывают: левая капсула, булавки, `CustomWidgets`, библиотека дока, Пуск (`BuildStartWidgets`), «умные предупреждения» о RAM, остров (только `SystemMonitor`/`HardwareMonitor` напрямую).

**Баги, TODO и риски:**
- ✔ Зашитый русский текст мимо локализации: «Измерение…», «Недоступно» (`MayFinderWidgets.cs:202`), «Интернет» (`:204`), «Процессор», «Оперативная память», «Видеокарта» (`:213`).
- ✔ Двойной сбор: панель острова сама снимает `SystemMonitor.Capture` (`SystemMonitorOverlay.cs:96`) и при открытии/закрытии зовёт `HardwareMonitor.ResetSampling` (`:79,89`). Сброс поколения обнуляет базу GPU-дельты общего воркера (`HardwareMonitor.cs` `Read`: `previousGeneration==generation`) — ≈ булавки и виджеты на один замер показывают «нет данных» GPU.
- ✔ `GpuPerformanceCounters.Open` после первой неудачи ставит `failed=true` навсегда (`:49`) — до перезапуска только медленный WMI.
- ≈ Таймер 1 с крутится всегда, даже без потребителей (каждый тик `VisibleViews` и `backgroundCounters.Refresh`).
- ✔ Сеть по приложениям считает только TCP (`MayFinderNetwork.cs:7`): QUIC/UDP (браузеры, игры) не видно.
- ✔ Пустые `catch` в `ReadCpuDetails`/`ReadModules` (`MayFinderWidgets.cs:228`), `SystemMonitor.Capture` — сбой WMI молча даёт пусто.

[↑ к таблице частей](#parts)

<a id="mp11"></a>
### mp11. Обои

*Обои и экран блокировки (`Features/Wallpapers`)*

**Точки входа:**
- `Application/App.cs:285` — в обычном запуске (не диагностика) создаётся `WallpaperController(Settings, Store.Log, runtimeStatusPath: wallpaper-runtime.json, persistSceneSettings: Store.Save)`, сразу `Start()`, подписка на `App.SettingsChanged`.
- `App.cs:286` — `LiveLockScreen(Settings, Wallpapers, log)`; `App.cs:294` — `WallpaperRotation(this, Wallpapers)`.
- Роль `--wallpaper-web-host --pipe <имя> --parent <pid>` (`App.cs:112`) → `DesktopWebWallpaper.RunChild` (`DesktopWebWallpaper.cs:154`): это сам MayBi.exe, WebView2 берётся из библиотеки `src/MayBi.WallpaperWeb` (`WebWallpaperHost`), отдельного exe нет.
- Сцены: внешний `MayBi.SceneHost.exe` / `maybi-scene-live` (`tools/workshop-scene-live`, GPL), путь через `WallpaperSceneHost.Resolve` (`WallpaperSceneHost.cs:19`).
- Экран блокировки Windows: служба `MayBi.NetworkCounters` (LocalSystem) запускает поток `LockScreenInjector.Run` (`Features/MayFinder/NetworkCounterServiceHost.cs:66`), который грузит `MayBi.LockScreen.dll` (`native/LockScreenMod/standalone/MayBiLockScreenHost.cpp`) в `LogonUI.exe`.
- Трей: «Live lock screen» → `LiveLock.Show()` (`App.TrayMenu.cs:59`). Кнопка «Следующие обои» → `WallpaperRotation.Advance()` (`UI/Settings/SettingsWallpapers.cs:1427`).

**Поток данных:**
1. В настройках выбирают запись библиотеки (`WallpaperEntry`, тип по расширению: Image/Video/Web/Engine) и монитор → `WallpaperController.Apply` или `ApplyNativeScene`.
2. Картинка: `WallpaperAppearance.AdjustImage` (кэш яркости/размытия в `wallpaper-image-cache`) → `IDesktopWallpaper` COM (`WallpaperDesktop.ApplyImage`). При параллаксе сверху открывается `DesktopParallaxWallpaper` (3D-сетка по карте глубины, опрос курсора 50 мс).
3. Видео/HTML/сцена: `OpenVideo` создаёт поверхность. Видео — `DesktopVideoWindow` (WPF `MediaPlayer`, кодеки Windows). HTML — `DesktopWebWallpaper` (дочерний процесс, NamedPipe только для текущего пользователя, проверка PID). Сцена — `DesktopSceneWallpaper` + `WorkshopSceneFrames`: процесс отдаёт кадры BGRA в stdout, кадр пишется в `WriteableBitmap`.
4. Поверхность садится в слой WorkerW (`DesktopWallpaperLayer`: `0x052C` в Progman, окно под иконками).
5. Сцена сначала «pending»; первый кадр → `Promote` сохраняет назначение. Старая поверхность держится замороженной до первого кадра новой (`Retire`, до 8 с).
6. `Tick` раз в 1 с: перекрытие окнами (`CoverageForDisplays`, EnumWindows), батарея, блокировка, сон, загрузка ЦП/ГП, ручная пауза → `SetPaused`. Сторож «завис» (12 с без движения) и авто-восстановление 2/5/15/30/60 с, не больше 5 за 10 мин.
7. Экран блокировки: `UpdateLockFeed` пишет режим и кадры в общую память `Local\MayBiLockScreenFeed` (`LockScreenFeed`), флаг `HKCU\Software\MayBi\LockScreen\Enabled`. DLL в LogonUI читает кадры и выставляет «спрос», пока спрос есть, обои не ставятся на паузу из-за блокировки.
8. Свой «живой экран блокировки» (`LiveLockScreen`): после простоя N мин — топмост-окна на каждом мониторе с кадром обоев и часами; клик/клавиша → `LockWorkStation`; кадр отправляется в картинку экрана блокировки Windows (`WallpaperLockScreen.ApplyAsync`, WinRT `LockScreen.SetImageStreamAsync`).

**Ключевые классы и методы:**
- `Features/Wallpapers/WallpaperController.cs:151` `Start` — при запуске поднимает только уже одобренные видео/HTML/сцены и параллакс.
- `WallpaperController.cs:262` `Apply` — проверки, применение на мониторы, `SaveAssignment`.
- `WallpaperController.cs:301` `ApplyNativeScene` — явный выбор своего рендерера сцен вместо Wallpaper Engine.
- `WallpaperController.cs:326` `OpenVideo` — фабрика поверхностей и обработка сбоя.
- `WallpaperController.cs:651` `Tick` — политика пауз, восстановление, повышение сцен.
- `WallpaperController.cs:436` `SceneFailed` — показ обложки/старого кадра и 3 попытки.
- `WallpaperController.cs:194` `UpdateLockFeed`, `:213` `PublishLockSwitch` — мост к моду экрана блокировки.
- `WallpaperDesktop.cs:95` `CoverageForDisplays` — кто закрывает монитор (без оверлеев и cloaked).
- `DesktopWallpaperLayer.cs:15` — окно-хост под иконками.
- `DesktopSceneWallpaper.cs:101` `PresentAsync` — запуск рендерера и показ кадров; `FrameTap` для экрана блокировки.
- `WallpaperRotation.cs:80` `Advance` — следующий из пула (избранное/всё), `Store.Save`.
- `LiveLockScreen.cs:73` `IdleTick`, `:84` `Show`, `:207` `Leave`.
- `LockScreenInjector.cs:57` `Run`, `:225` `Load` — инъекция в LogonUI со счётчиком падений.
- `Application/WallpaperTint.cs:56` `Refresh` — средний цвет картинки рабочего стола Windows для палитры стекла.

**События:**
- Поднимает: `WallpaperController.Changed`, `LiveLockScreen.Changed`, `WallpaperTint.Changed` (статическое).
- Подписан: `App.SettingsChanged` (контроллер, LiveLock, ротация); `SystemEvents.DisplaySettingsChanged/SessionSwitch/PowerModeChanged` только пока есть живые поверхности (`ConfigureMonitoring`, `:760`); `SystemEvents.UserPreferenceChanged` (WallpaperTint).
- Таймеры: контроллер 1 с; ротация 1 мин; LiveLock простой 5 с, часы 1 с, запасное закрытие 3 с; параллакс 50 мс; веб-сторож 500 мс в дочернем процессе; замер нагрузки раз в 2 с.
- `Features/Media/TrackColors.cs:158` вызывает `SetTrackScheme` (цвет песни → `schemecolor` HTML-обоев).

**Настройки** (`Application/WallpaperSettings.cs`, `WallpaperRotationSettings.cs`):
- `WallpaperEnabled=false`, `WallpaperQuality="Balanced"`, `WallpaperFps=30`, `WallpaperSceneResolution="Display"`, `WallpaperPauseFullscreen=true`, `WallpaperPauseMaximized=true`, `WallpaperPauseBattery=false`, `WallpaperPauseBusy=0` (0/70/85/95), `WallpaperPauseLocked=true`, `WallpaperPausePerMonitor=true`.
- Сцены движка (`SceneInput.cs`, `SceneSound.cs`): `WallpaperSceneMusic=true` (звук, песня, обложка), `WallpaperSceneMouse=true` (указатель и нажатия по пустому столу).
- Параллакс: `WallpaperParallaxEnabled=false`, `Style="Depth"`, `Strength=45`, `Smoothness=60`, `Invert=false`, `PauseBattery=true`.
- Блокировка: `WallpaperLiveLockEnabled=false`, `WallpaperLiveLockIdleMinutes=5`, `WallpaperLiveLockSyncFrame=true`, `WallpaperLockModFeed=false`, `WallpaperRestoreLockScreenFrame=true`.
- Ротация: `WallpaperRotate=false`, `WallpaperRotateMinutes=30`, `WallpaperRotateFavorites=true`, `WallpaperRotateShuffle=false`, `WallpaperRotatePauseGames=true`.
- Смена по времени суток и плейлисты: `WallpaperRotateMode=Interval` (`DayParts`), `WallpaperPlaylists`, `WallpaperPlaylist`, `WallpaperMorning/Day/Evening/Night` и часы `…Hour` (`WallpaperRotation.cs`). Звук: `WallpaperVolume=100`, `WallpaperOtherAudio=Keep` (`WallpaperAudio.cs`). Игры: `WallpaperPauseGames`. Размер, теги, возраст: `WallpaperMetadata.Read`.
- Недавние: `WallpaperRecent` (≤24, `WallpaperRecent.cs`), `WallpaperController.Recent/PutBack/ClearRecent`. По ссылке: `PreviewLink/AddLink` (`WallpaperLink.cs`, `LinkPolicy.cs`). Настройки одних обоев на ходу: `Adjust`.
- Данные: `WallpaperLibrary` (≤1000), `WallpaperAssignments`, `WallpaperProfiles`, `WallpaperLockProfiles`, пути `WallpaperEnginePath`, `WallpaperSceneHostPath`, `WallpaperSceneAssetsPath`.
- UI: `UI/Settings/SettingsWallpapers.cs:50` `WallpapersSettings`; плейлист `:1406` `WallpaperPlaylistSettings`; экран блокировки `:1506` `LiveLockSettings`; параллакс `SettingsWallpaperParallax.cs`; каталог `SettingsWallpaperPublicCatalog.cs`; запись сцены `SettingsWallpaperSceneRender.cs`. Порог нагрузки и простой LiveLock сохраняются сразу (`Save()`), мимо «Применить».

**Зависимости:**
- Вызывает: `HardwareMonitor` (ГП), `NetworkCounterSetup`/`NetworkCounterProtection` (служба), `MayDockLibraryWallpaper` (WallpaperTint), `Localization`, Steam (`SteamWorkshop*`, appid 431960).
- Его вызывают: `App` (старт/выход), окно настроек, `MayDockLibraryWindow.Backdrop` (`LibraryBackdrop`), `TrackColorDriver`, `RuntimeRecovery` (`WallpaperLockFrameRecovery`), `AppActionHints` (подсказка «движок сцен не найден»), `GlassTransparency` (через `WallpaperTint`).

**Баги, TODO и риски:**
- ✔ `WallpaperTint` и линза читают только картинку рабочего стола Windows (`MayDockLibraryWallpaper`), а не видео/сцену MayBi: палитра «Wallpaper» и линза не совпадают с живыми обоями (`WallpaperTint.cs:67`).
- ≈ `WallpaperRotation.Advance` и `Promote` (`WallpaperController.cs:742`) пишут `settings.json` напрямую; открытый черновик настроек при «Применить» может вернуть старые `WallpaperAssignments`.
- ≈ `locked` в контроллере обновляется только пока есть подписка на `SessionSwitch`; если поверхности закрылись во время блокировки, новый запуск может остаться на паузе «SessionLocked» (`WallpaperController.cs:763-764`).
- ✔ `EnumWindows` каждую секунду, пока живут обои (`Tick` → `CoverageForDisplays`).
- ✔ Видео только кодеки Windows; HTML/Engine без яркости/размытия; скорость только у видео (`Apply`, `:269-271`).
- ✔ Инъекция DLL в LogonUI из службы LocalSystem: защита — 2 падения подряд или жёсткий сброс → `Disabled=1` (`LockScreenInjector.cs:26-55`). Зависание без падения ловится только через `PendingBoot`.
- ≈ `WallpaperLiveLockSyncFrame` меняет картинку экрана блокировки Windows при каждом показе.
- ✔ Рендерер сцен: GPL, без звука и мыши, смена свойства перезапускает сцену (`tools/workshop-scene-live/README.md`).

[↑ к таблице частей](#parts)

<a id="mp12"></a>
### mp12. Эффекты

*Эффекты рабочего стола: частицы, мягкие окна, курсоры, шлейф, свечение рамки, звуки*

**Точки входа:** все создаются в `Application/App.cs:287-293` (только без диагностики):
- `DesktopEffectsController(this)` → `Features/Effects/DesktopEffectsController.cs`.
- `CursorController(this)` → `Features/Cursors/CursorScheme.cs:127`.
- `CursorTrailController(this)`, `WindowMotionController(this)`, `UiSounds(this)` (без подписки на `SettingsChanged`), `FrameGlowController(this, overlay, MayFinder)`.
- Звуки: глобальный класс-обработчик `ButtonBase.Click`/`MenuItem.Click` (`UiSounds.cs:35-36`); док вызывает `UiSounds.Current?.Play` (`Features/Dock/MayDockWindow.cs:664`); уведомления — `App.cs:74`.

**Поток данных:**
1. Частицы: `DesktopEffectPolicy.Resolve` выбирает вид (явный, «Seasons» по месяцу и широте, «Weather» по погоде не старше 6 ч) → на каждый монитор окно `DesktopEffectsWindow` (прозрачное, сквозное) прямо над окном иконок (`KeepAboveDesktop`) → `DesktopEffectLayer` рисует 3 слоя и крутит их WPF-анимациями 30 fps.
2. Мягкие окна: WinEvent `EVENT_SYSTEM_MOVESIZESTART/END` → замер скорости последних 100 мс → через 35 мс `Begin` → `WindowMotionEngine.Step` на `CompositionTarget.Rendering` → `SetWindowPos` реального окна.
3. Курсоры: `CursorScheme.Sync` → рисует `.cur` (`CursorArt`) в `%LOCALAPPDATA%\MayBi\cursors\<подпись>` → пишет `HKCU\Control Panel\Cursors` + `CursorBaseSize` → `SPI_SETCURSORS`. Резервная копия — `cursor-restore.json`.
4. Шлейф: опрос курсора 25 мс (`GetCursorInfo`, `GetAsyncKeyState`) → при движении `CompositionTarget.Rendering` с ограничением `CursorTrailFrameRate` → `CursorTrailEngine` → топмост-окна на каждый экран.
5. Свечение: геометрия острова/капсул (`FrameGlowShape.Build`) + цвета (`FrameGlowLook.From`: пресет/акцент/обложка/свои) → одно окно под островом (`KeepUnder`), рендер на `CompositionTarget.Rendering` или разовая перерисовка.
6. Звуки: проверка `Hold` (выключено/громкость/тихие часы/игра) → `UiSoundSynth.Render` (синтез, без файлов) → NAudio `WaveOutEvent`, закрывается после простоя.

**Ключевые классы и методы:**
- `Features/Effects/DesktopEffectsController.cs:66` `Tick` — выбор вида, окна, паузы (игра, батарея, перекрытие).
- `DesktopEffectsController.cs:154` `KeepAboveDesktop` — z-порядок над SHELLDLL_DefView.
- `Features/Effects/DesktopEffectLayer.cs:79` `Rebuild`, `:176` `Start` — частицы и анимации.
- `Features/Effects/DesktopEffectPolicy.cs` `Season/Weather/Resolve` — сезоны и погода.
- `Features/Effects/WindowMotionController.cs:56` `SettingsChanged` (хук), `:105` `DragStarted`, `:119` `DragEnded`, `:244` `Frame`.
- `Features/Effects/WindowMotionEngine.cs:179` `Step` — физика 5 стилей.
- `Features/Cursors/CursorScheme.cs:75` `Sync`, `:83` `Apply`, `:112` `Restore`.
- `Features/Cursors/CursorTrailController.cs:71` `CheckPolicy`, `:141` `Frame`.
- `Features/FrameGlow/FrameGlowController.cs:57` `SettingsChanged`, `:125` `CheckPolicy`, `:194` `Draw`, `:221` `Rebuild`.
- `Features/FrameGlow/FrameGlowLook.cs:17` `FrameGlowPresets.All` — 10 пресетов.
- `Features/Sounds/UiSounds.cs:66` `Play`, `:82` `Clicked`; `UiSoundSynth.cs:68` `Render`.

**События:**
- Подписаны на `App.SettingsChanged`: частицы, курсоры, шлейф, окна, свечение. `UiSounds` читает настройки при каждом звуке.
- `SystemEvents.DisplaySettingsChanged`: частицы, шлейф, свечение (пересоздают окна).
- Свечение: `island.LocationChanged/SizeChanged/IsVisibleChanged`, `FrameGlowContourChanged`, `FrameGlowTuckChanged`, то же у капсул; `App.Updated` с `RuntimeChange.Media` (новая песня → новые цвета).
- WinEvent-хук `0x000A-0x000B` вне процесса (мягкие окна).
- Таймеры: частицы 1,5 с; окна политика 2 с; шлейф 25 мс + политика 1 с; свечение политика 1 с + `watch` 250 мс; топмост-подтягивание раз в 2 с (шлейф, свечение).

**Настройки:**
- `DesktopEffectsSettings.cs`: `DesktopEffect="None"`, `Intensity=50`, `Speed=100`, `Size=100`, `Wind=0`, `PauseCovered=true`, `PauseBattery=true`, `PauseGames=true`. UI: `UI/Settings/SettingsEffects.cs:16` `EffectsSettings`.
- `WindowMotionSettings.cs`: `WindowMotionEnabled=false`, `Style="Spring"` (Spring/Jelly/Landing/Throw/Magnet), `Strength=100`, `Bounce=50`, `EdgeBounce=true`, `PauseGames=true`, `PauseFullscreen=true`, `PauseBattery=false`. UI: `SettingsWindowMotion.cs:17` `WindowMotionSection` (внутри страницы «Эффекты», `SettingsEffects.cs:138`).
- `CursorSettings.cs`: `CursorStyle="Windows"` (Classic, Rounded, Slim, North, Kite, Quill, Bold), `CursorPalette="Glass"` (Glass, Peach, Lilac, Frost, Graphite, Accent, Sakura, Mint), `CursorSize=32` (16–128), `CursorShadow=true`. UI: `SettingsCursors.cs:19` `CursorsSettings`.
- `CursorTrailSettings.cs`: `CursorTrailEnabled=false`, `Preset="Neon"` (21 пресет), `Color=""`, `Length=100`, `Size=100`, `Opacity=90`, `Density=100`, `Click="Preset"`, `FrameRate=60`, `PauseGames=true`, `PauseFullscreen=true`, `PauseBattery=false`, `HideFromCapture=false`. UI: `SettingsCursorTrail.cs:21` (внутри «Курсоров», `SettingsCursors.cs:155`).
- `FrameGlowSettings.cs`: `FrameGlowEnabled=false`, `Preset="Aurora"`, `ColorSource="Preset"`, `Color1="#7C5CFF"`, `Color2="#22D3EE"`, `Edge=true`, `Island=true`, `LeftCapsule/RightCapsule/Activities=false`, `EdgeSpan=100`, `Brightness=80`, `Size=100`, `Line=100`, `Speed=100`, `Music=true`, `FrameRate=30`, `PauseGames=true`, `PauseFullscreen=true`, `StillOnBattery=true`, `HideFromCapture=false`. UI: `SettingsFrameGlow.cs:20`.
- `UiSoundSettings.cs`: `UiSoundsEnabled=false`, `UiSoundPack="Soft"` (Soft, Glass, Wood, Bubble, Retro, Whisper), `UiSoundVolume=45`, `Click/Toggle/Notification/DockLaunch/DockSwitch=true`, `FollowQuiet=true`, `PauseGames=true`. UI: `SettingsSounds.cs:20`.

**Зависимости:**
- Вызывают: `WallpaperDesktop` (мониторы и перекрытие для частиц), `app.Weather`, `app.GameForegroundPaused`, `app.GameBoost`, `Motion.Enabled`, `Accessibility.HighContrast`, `ThemePalette.Accent` (курсоры, шлейф), `TrackColorDriver`/обложка (свечение), `NotificationPolicy.Quiet` (звуки), NAudio.
- Их вызывают: `App`, страницы настроек (превью), `MayDockWindow` (звуки), `OverlayWindow` (контур для свечения).

**Баги, TODO и риски:**
- ✔ Схема курсоров остаётся после выхода MayBi: `Restore` вызывается только при выборе «Windows» (`CursorScheme.cs:79`); в удалении (`Uninstall-MayBi.ps1`, установщик) `cursor-restore.json` не используется — после удаления курсоры MayBi могут остаться.
- ✔ `UiSounds` не подписан на `SettingsChanged`; это нормально, но `Dispose` закрывает общий плеер для всех (`UiSounds.cs:94`).
- ≈ Свечение: `watch` 250 мс ставит `dirty` и перерисовывает, даже когда ничего не движется (`FrameGlowController.cs:310-315`) — лишняя нагрузка в покое.
- ≈ Свечение подписывается на окно активностей один раз в `Listen`; если оно создаётся позже, его движение не отслеживается (`:76`, `:88-93`).
- ≈ Полноэкранные прозрачные окна (`AllowsTransparency`) у частиц и шлейфа на каждом мониторе — программная композиция WPF, заметно на 4K.
- ≈ «Пауза в полноэкранном» у мягких окон проверяет тот же `GameForegroundPaused`, что и игры (`WindowMotionController.cs:83`) — отдельной проверки нет.
- ≈ Мягкие окна не двигают окна с повышенными правами (UIPI), ошибка не видна.
- ≈ Шлейф и `LiveLockScreen` оба подтягивают себя наверх; шлейф может оказаться над «живым экраном блокировки».

[↑ к таблице частей](#parts)

<a id="mp13"></a>
### mp13. Интеграция с Windows

*Интеграция с Windows (`Features/WindowsShell`)*

**Точки входа:**
- `App.cs:251-255`: `WindowBorderController` (если поддерживается), `PinnedWindows` (`WindowPins.cs`), `InitializeNativeRunDialog`, `InitializeNativeSettingsStyler`, `InitializeSteamExplorer`.
- `App.cs:273` `ConfigureDesktopContextMenu` (`Application/AppDesktopContextMenu.cs`), `App.cs:275` `SyncMayFilesOperationStyle`, `App.cs:278` `WindowsShellController`, `App.cs:279` `ExplorerStyleController`.
- `App.cs:243-245` при старте сверяет `ExplorerReplacementEnabled` с реестром (`ResolveSavedPreference`).
- Горячая клавиша `Ctrl+Alt+B` через `RegisterHotKey` (не хук), сообщение `TaskbarCreated`.
- `src/MayBi.ExplorerLauncher/Program.cs` — брокер, на который указывают ассоциации Folder/Directory/Drive и Win+E; `--restore-default-explorer` откатывает их.
- Аварийный возврат панелей: `App.cs:149`, `:159` `WindowsShell?.EmergencyRestore()`; трей «Restore Windows taskbars» (`App.TrayMenu.cs:60`).
- Роль `--remove-steam-explorer-registration` (`App.SteamExplorer.cs`).

**Поток данных:**
1. Скрытие панелей: «Применить» → `WindowsShellController.Configure` регистрирует клавишу и сразу прячет панели `TaskbarVisibilitySession.SetHidden(true)` → `ShowWindow(SW_HIDE)` всех `Shell_TrayWnd`/`Shell_SecondaryTrayWnd` explorer.exe. Перед этим список пишется в `windows-taskbar-recovery.json` (`WindowsTaskbarLease`). Каждую секунду `Refresh` прячет новые панели; при смене процесса Explorer — `ShellChanged`.
2. Замена Проводника: `PersistExplorerRouting` (`App.cs:553`) → `ExplorerRoutingTransaction.TryEnable` под мьютексом `Local\MayBi.ExplorerRoutingRegistration`: журнал `HKCU\Software\MayBi\ExplorerRouting`, перезапись `HKCU\Software\Classes\{Folder,Directory,Drive}\shell\{open,explore}\command` и CLSID Win+E на лаунчер → `SHChangeNotify`. Лаунчер читает цель из журнала и запускает MayFiles/Files/Explorer (`ExplorerShellCommand.Dispatch`), выделение передаёт `MayBi.ExplorerSelection.exe`.
3. Стиль Проводника: `ExplorerStyleController.Configure` (включён и нет замены) → распаковка `MayBi.ExplorerStyle.exe` + `lvt_tap_x64.dll` (XAML-tap) → процесс-помощник со статусом в stdout; работает только на сборке 26300 UBR 9974 x64.
4. «Выполнить»: `NativeRunDialogController` следит за explorer (WinEvent `OBJECT_DESTROY..SHOW` + таймер 750 мс) → `SetWindowsHookEx(WH_CALLWNDPROC)` с `MayBi.NativeRunDialog.dll` (распакована в профиль по хешу) в поток диалога. Своё окно — `RunDialogWindow` (`App.RunDialog.cs`).
5. «Параметры»: `NativeSettingsStylerController` ловит показ `SystemSettings.exe` (WinEvent `OBJECT_SHOW`, таймер 2 с) → хук `MayBiSettingsStylerHook` из `MayBi.NativeSettingsStyler.dll`.
6. Меню рабочего стола: отдельный STA-поток с низкоуровневым хуком мыши `WH_MOUSE_LL` (`DesktopContextMenuHost.cs:51`); правый клик по списку иконок → своё меню `DesktopContextMenu`; Shift+правый клик оставляет меню Windows.
7. Рамки окон: WinEvent foreground и show/destroy → `DwmSetWindowAttribute(DWMWA_BORDER_COLOR)` (`WindowBorderController`), исходный цвет хранится в свойстве окна.
8. Steam-игры в Проводнике: `SteamExplorerIntegration.Reconcile` в фоне → папка-библиотека и CLSID в `HKCU\Software\Classes\CLSID\…` с журналом (`SteamExplorerRegistration`).

**Ключевые классы и методы:**
- `Features/WindowsShell/WindowsShellController.cs:42` `Configure`, `:95` `Toggle`, `:109` `EmergencyRestore`, `:113` `Tick`.
- `TaskbarVisibilitySession.cs` `SetHidden/Refresh/Restore` — владение панелями, сверка PID и времени старта.
- `NativeTaskbarWindows.cs:24` — `SW_SHOWNA/SW_HIDE`.
- `ExplorerRoutingRegistration.cs:50` `ExplorerRoutingTransaction`, `:70` `TryEnable`, `:129` `TryDisable`, `:311` `Execute`.
- `Application/App.cs:553` `PersistExplorerRouting`, `:582` `RestoreWindowsExplorer`.
- `Application/ExplorerShellCommand.cs` `Dispatch/ProviderProcess/NormalizeProvider`; `Application/ExplorerLaunch.cs` `TryStart/TryStartProvider`.
- `ExplorerStyleController.cs:62` `Configure`, `:129` `StartSessionAsync`, `:299-305` проверка сборки.
- `NativeRunDialogController.cs:90` `OnSettingsChanged`; `NativeSettingsStylerController.cs:64` `OnSettingsChanged`.
- `DesktopContextMenuHost.cs:32` конструктор (поток + хук).
- `WindowBorderController.cs:63` `OnSettingsChanged`, `:132` `PinColor` (цвет рамки закреплённого окна).
- `FileOperationStyleRegistration.cs` `Persist/Sync` — флаг `HKCU\Software\MayBi\WindowsIntegration\FileOperationStyleEnabled` для MayFiles.
- `App.SteamExplorer.cs` `QueueSteamExplorerIfChanged/RefreshSteamExplorerAsync`.

**События:**
- Подписаны на `App.SettingsChanged`: `WindowsShellController`, `ExplorerStyleController`, `NativeRunDialogController`, `NativeSettingsStylerController`, `WindowBorderController`, Steam-интеграция. Меню рабочего стола и операции с файлами переключаются в `ApplySettingsDraft` (`App.cs:463`, `:501`).
- `WindowsShellController.Changed`; сообщения `WM_HOTKEY` (0x0312) и `TaskbarCreated`.
- WinEvent-хуки: «Выполнить» (только PID explorer), «Параметры» (все процессы, `OBJECT_SHOW`), рамки (foreground, show/destroy).
- Таймеры: панели 1 с; «Выполнить» 750 мс; «Параметры» 2 с; меню рабочего стола 100 мс (успокоение курсора).

**Настройки:**
- `WindowsShellSettings.cs`: `WindowsTaskbarHideEnabled=false`, `WindowsTaskbarHotkeyModifiers="Ctrl+Alt"`, `WindowsTaskbarHotkeyKey="B"`, `DesktopContextMenuEnabled=false`, `ExplorerStyleEnabled=false`, `InvisibleWindowBordersEnabled=false`, `InvisibleWindowBordersSpecialWindows=false`, `MayFilesOperationStyleEnabled=false`, `ExplorerReplacementEnabled=false`, `FileManagerProvider="MayFiles"` (MayFiles/Files/Explorer).
- `NativeRunDialogSettings.cs`: `NativeRunDialogEnabled=false`, `Layout="classic"`, `Theme="windows_blur"`, `Width="default"`, `CustomBackground=""`, `CustomCornerRadius=-1`.
- `NativeSettingsStylerSettings.cs`: `SettingsStylerEnabled=false`, `SettingsStylerTheme=DefaultTitle`.
- `SteamExplorerSettings.cs`: `SteamExplorerEnabled=false`, `Layout="steam"`, `Position="aboveThisPC"`, `IconStyle="icon"`, `ExcludedAppIds="228980"`, `ShowRecent=true` (30 дней), `ShowNeverPlayed=true`, `ShowStale=true` (6 мес), `ShowBiggest=true` (10), `ShowUpdates=true`, `CleanupOnDisable=true`.
- UI: страница `WindowsIntegration` → `SettingsWindowsIntegration.cs:55`; переключатели `SettingsGeneralWindows.cs:15` `AddGeneralWindowsControls`, замена Проводника `:140`; `SettingsNativeRunDialog.cs:43`, `SettingsNativeSettingsStyler.cs:22`, `SettingsSteamExplorerIntegration.cs:14`, `SettingsSystemWindowBorders.cs:10`, `SettingsWindowsAppearance.cs:10`; также мастер `WelcomeWindow.cs:99` и `SettingsQuickSetup.cs:428`.

**Зависимости:**
- Вызывает: реестр HKCU, `OfficialUpdates.IsAutomaticInstallPath` (замена только у установленной копии), MayFiles/Files, Steam, нативные DLL из ресурсов, `MessageBox` подтверждения замены (`App.cs:546`).
- Его вызывают: `App` (старт, выход, аварийный обработчик), трей, настройки, MayStage/док (`WindowBorders.PinColor`, `PinnedWindows`), установщик (`ExplorerRoutingRegistration.MaintainAfterInstall`, `ExplorerLauncherPayload.cs:15`).

**Баги, TODO и риски:**
- ✔ Включение скрытия панелей прячет их сразу при «Применить» и при каждом старте (`Configure`, `:65`) — не по первому нажатию клавиши.
- ✔ Стиль Проводника жёстко привязан к сборке 26300 / UBR 9974: после любого обновления Windows молча недоступен (`ExplorerStyleController.cs:299-305`).
- ✔ Инъекция DLL в explorer.exe и SystemSettings.exe через `SetWindowsHookEx`: падение DLL роняет Проводник/Параметры; есть `rejectedShell/rejectedWindow`, но нет счётчика падений как у экрана блокировки.
- ✔ Глобальный `WH_MOUSE_LL` хук: если поток подвиснет, Windows снимает хук по таймауту, меню перестаёт работать без сообщения.
- ✔ Скрытые панели при падении процесса возвращает только `EmergencyRestore` или журнал при следующем старте; при «убийстве» процесса панели остаются скрытыми до перезапуска MayBi/Explorer.
- ≈ Замена Проводника не трогает диалоги файлов, виртуальные папки и явный запуск explorer.exe (комментарий `ExplorerRoutingRegistration.cs:54-58`).
- ≈ Курсоры, ассоциации, CLSID Steam, флаг операций — все в HKCU; удаление полагается на каждое своё «отключить».

[↑ к таблице частей](#parts)

<a id="mp14"></a>
### mp14. Игровой режим и режимы

*Игровой режим, режимы и скрытие («Cinema mode» / VideoMode → будущее «Принудительное скрытие»)*

**Точки входа:**
- `Application/App.cs:282` создаёт `GameBoostRuntime` (только вне режима диагностики). Свойство `App.GameBoost` (`App.cs:46`).
- `VisibilityCoordinator.For(app)` (`Application/VisibilityCoordinator.cs:55`) — ленивый синглтон на `App`. Первый вызов создаёт хуки WinEvent: смена активного окна (3), перемещение (0x800B), сворачивание (0x16–0x17), строка 80.
- Режимы: `MayBiTools.InitializeModeFeatures` (`Features/Tools/MayBiTools.Modes.cs:23`), его вызывает `App.cs:309` → `Tools.InitializeExpandedFeatures()`.
- Включение «Gaming» в шапке настроек: `UI/Settings/SettingsModeMenu.cs:128` `SetGamingMode` ставит `EcoMode`, `GameBoostEnabled` и `HideFullscreen`.
- Горячих клавиш нет. «Режим кино» включается вручную в инструменте `tools-video` или локальным правилом `VideoOn`/`VideoOff`.

**Поток данных:**
1. Хук WinEvent → `VisibilityCoordinator.OnEvent` → `Request()` → `VisibilityDecisionPump` склеивает события в один вызов `Capture()` с приоритетом Render (`VisibilityCoordinator.cs:92`).
2. `Capture` определяет внешнее активное окно, его рамку и монитор и спрашивает `ForegroundGameDetector.IsGame` (`ForegroundGameDetector.cs:154`). Детектор отвечает из кэша, а проверку запускает в фоне (`Probe` → `Read`, 168/190).
3. `ManageFullscreen` (108): окно «управляемое», если включён режим кино с `VideoHideSurfaces` (тогда любое подходящее окно) или если `HideFullscreen` и окно без заголовка закрывает весь экран.
4. `Publish` (121) вызывает `App.SetGameForegroundPaused(...)` (`GameForegroundRuntime.cs:6`): пауза спектра, фонового звука, прогресса, анимаций острова и виджетов MayFinder. Затем `Changed`, затем `FullscreenSurfaceVisibility.Apply`.
5. `FullscreenSurfaceVisibility.Apply` (`FullscreenSurfaceVisibility.cs:107`) скрывает через DWM-cloak (атрибут 13) зарегистрированные окна на этом мониторе и делает их прозрачными для мыши (`WS_EX_TRANSPARENT`). Пока экран «управляемый», таймер 80 мс следит за курсором. Если курсор задерживается в «зоне пробуждения» у края дольше 160 мс, окна возвращаются. Через 450 мс после ухода курсора они снова прячутся (`TrackPointer`, 149).
6. `GameBoostRuntime.Changed` (`GameBoost.cs:246`): если `GameBoostPolicy.Starts` (`GameBoostSettings.cs:72`) разрешает, через 3 с вызывается `Start` → `GameBoost.Begin` (журнал на диск перед каждым шагом). Через 8 с после ухода игры вызывается `End` → `Restore` и сводка в острове `app.PostNotice`.
7. Локальные правила: `EvaluateModeRules` (`MayBiTools.Modes.cs:64`) срабатывает раз в минуту, при смене активного окна и при смене питания. Первое подходящее правило применяет профиль, аудиопрофиль или режим кино.

**Ключевые классы и методы:**
- `Features/System/GameBoost.cs:94` `GameBoost.Begin` — реестр, план питания, приоритет, службы, OneDrive, закрытие приложений.
- `Features/System/GameBoost.cs:163` `GameBoost.Restore` — откат в обратном порядке, сбой одного шага не останавливает остальные.
- `Features/System/GameBoost.cs:88` `GameBoost.Recover` — откат по журналу `game-boost-restore` после падения.
- `Features/System/GameBoost.cs:223` `GameBoostRuntime.Playing` — решение, считать ли окно игрой.
- `Features/System/GameBoost.cs:266` `GameBoostRuntime.End` — откат, снятие паузы, уведомление.
- `Features/System/GameBoost.cs:351` `WindowsGameBoostSystem` — реальные вызовы Windows (powrprof, ServiceController, SPI, NtSetSystemInformation).
- `Application/ForegroundGameDetector.cs:55` `ForegroundGamePolicy.Reason` — библиотеки лаунчеров, KnownGames, Unreal/Unity/SDK, D3D fullscreen.
- `Application/ForegroundGameDetector.cs:86` `GameBarGames` — список игр Xbox Game Bar из реестра, обновляется раз в 5 мин.
- `Application/VisibilityCoordinator.cs:108` `ManageFullscreen` — само «принудительное скрытие».
- `Application/FullscreenSurfaceVisibility.cs:63` `Register` — какие окна прячутся (остров `EnvironmentWatch.cs:30`, капля таймера `PowerCountdownMaterial.cs:33`, капсулы `MayFinderGlass.cs:91`, подложки `NativeSurfaceBackdrop.cs:79`).
- `Features/Tools/MayBiTools.Modes.cs:93` `SetVideoMode` — включает и выключает режим кино, ставит правила на паузу на 30 мин.
- `Features/Tools/MayBiTools.Modes.cs:87` `ApplyModeProfile` и `ModeSnapshot.ApplyWithUndo` (`ModeFeaturesSettings.cs:60`).
- `Features/Tools/MayBiTools.Modes.cs:188` `ModeVideoPage` — страница «Cinema mode».
- `UI/Settings/SettingsGameBoost.cs:15` `GameBoostGroups`, `:208` `GameBoostStatus` — карточка «Сейчас идёт / Последняя игра».

**События:**
- Выпускает: `GameBoostRuntime.SessionChanged` (GameBoost.cs), `VisibilityCoordinator.Changed`, `FullscreenSurfaceVisibility.SurfaceChanged` (статическое).
- Подписки `GameBoostRuntime`: `VisibilityCoordinator.Changed`, `App.SettingsChanged`, `App.Exit`; таймеры `settle` 3 с и `leave` 8 с.
- Подписки `VisibilityCoordinator`: WinEvent-хуки, `App.SettingsChanged`, `App.Exit`.
- Таймеры детектора: перепроверка через 5 с, а через 2 мин жизни процесса или при вердикте «игра» — 30 с. До двух повторов через 2 с.
- Подписки режимов: `App.Updated` (минутный такт), `App.SettingsChanged`, `VisibilityCoordinator.Changed`, `SystemEvents.PowerModeChanged`.

**Настройки:**
- `Application/GameBoostSettings.cs`:
  - `GameBoostEnabled=false`.
  - Включены по умолчанию: `GameBoostWindowsGameMode`, `NoBackgroundRecording`, `HighPerformancePower`, `DoNotDisturb`, `HighPriority`, `StopMayBiMotion`, `IslandNotice`.
  - Выключены по умолчанию: `NoTransparency`, `NoPointerPrecision`, `PauseOneDrive`, `PauseIndexing`, `PauseUpdates`, `TrimStandby`, `CloseApps`.
  - Списки: `GameBoostApps=[]`, `GameBoostGames=[]`, `GameBoostNever` (браузеры и плееры).
  - `GameBoostScope="Any"`.
- `Application/ModeFeaturesSettings.cs`:
  - `VideoModeEnabled=false`, `VideoHideSurfaces=true`, `VideoQuietNotifications=true`.
  - `LocalRulesEnabled=false`, `LocalModeRules`, `LocalAudioProfiles`.
  - `ModeProfiles` (Work/Game/Rest), `ActiveModeProfile=""`.
  - `AdaptiveContrast="Auto"`, `ContextSuggestionsEnabled=false`.
- `Application/Models.cs:101`: `HideFullscreen=true`.
- Где правятся:
  - Страница «Производительность»: `SettingsGameBoost.cs` `AddGameBoostEditors` (46).
  - «Видимость»: `SettingsInteractionFeatures.cs:18`, раздел «Cinema mode» через `ToolSettingsHost`.
  - Профили и правила: `SettingsModeFeatures.cs:8`.
  - Переключатель режима: `SettingsModeMenu.cs`.

**Зависимости:**
- Вызывает: `App.SetGameForegroundPaused`, `App.PostNotice`, `Store`, `AudioMixer` (аудиопрофили), `App.Audio`.
- Вызывают его: остров (`OverlayWindow.cs:261`, `EnvironmentWatch.cs:32`), Dock (`MayDockCoordinator.cs:69`), Start (`CornerStartWindow.cs:66`), MayFinder (`MayFinderSmartHide.cs:66`, `MayFinderEdgeMonitoring.cs:44`), заметки и виджеты (`FloatingNotes.cs:54`, `CustomWidgets.cs:24`), учёт использования (`MayBiTools.ForegroundUsage.cs:19`).
- Тихие уведомления: `NotificationPolicy.Quiet` (`PremiumPreferences.cs:49`).

**Баги, TODO и риски:**
- ✔ `GameBoostRuntime.Dispose` (`GameBoost.cs:343`) не отписывается от `visibility.Changed` и `app.SettingsChanged` (подписки на строках 213–214).
- ✔ `StopService` ждёт остановку службы до 10 с (`GameBoost.cs:390`). `Begin` идёт из тика UI-таймера, поэтому с правами админа интерфейс может замереть до 20 с.
- ✔ Пункты, которым нужен админ, только добавляют заметку в `Notes` (`GameBoost.cs:157`, `:146`). Их видно лишь в карточке настроек и в сводке.
- ≈ `CloseApp` вызывает `CloseMainWindow`. Если в приложении есть несохранённые данные, оно покажет диалог, а MayBi посчитает его закрытым.
- ≈ `ForegroundGameDetector.Read` (190): у процессов с правами админа или античитом `MainModule` бросает исключение. Тогда игра не распознаётся, даже если она в списке Game Bar.
- ✔ Пока включён режим кино, MayBi всегда на паузе, даже без полноэкранного окна (`VisibilityCoordinator.cs:125`, `GameBoost.cs:272`).
- ✔ Пока экран «управляемый», таймер 80 мс перебирает `app.Windows` и `Screen.AllScreens` (`FullscreenSurfaceVisibility.cs:87`).
- ✔ `GamingMode => EcoMode && HideFullscreen` (`SettingsModeMenu.cs:126`) не смотрит на `GameBoostEnabled`.
- ✔ Значения «Hemat» и «Maksimal» (индонезийские) в `ModeSnapshot` и `ModeProfile` (`ModeFeaturesSettings.cs:65,72`).
- ✔ Переименования ещё нет: строки «Cinema mode», `tools-video`, `VideoMode*` (`MayBiTools.Modes.cs:22,191`).

[↑ к таблице частей](#parts)

<a id="mp15"></a>
### mp15. Инструменты

#### Инструменты захвата

**Точки входа:**
- Страницы инструментов: `MayBiTools.Page(id)` (`Features/Tools/MayBiTools.cs:127`):
  - `tools-record`, `tools-ocr` → `CapturePage` (`MayBiTools.Capture.cs:35`);
  - `tools-screenshot` → `ScreenshotPage` (`MayBiTools.Screenshots.cs:22`);
  - `tools-pin`, `tools-mini-player` → `CaptureExpansionPage` (`MayBiTools.CaptureExpansion.cs:20`).
- Где показываются: панель MayFinder (`MayFinderWindow.cs:146`), быстрый доступ на острове (`UI/Island/QuickAccessView.cs:251`), настройки.
- Горячих клавиш для захвата нет.
- `CaptureNativeBootstrap.Initialize` — `[ModuleInitializer]`, работает при загрузке сборки (`CaptureNativeBootstrap.cs:28`).

**Поток данных:**
1. Выбор источника: `CaptureRegionPicker.Pick` (`CaptureRegionPicker.cs:26`, окно на каждый монитор), дисплей `ScreenRecordingService.Displays` или окно `ScreenRecordingService.Windows` (`ScreenRecordingService.cs:43–44`).
2. `StartRecording` (`MayBiTools.Capture.cs:218`):
   - путь сохранения: диалог или автосохранение в `Видео\MayBi`;
   - отсчёт 3 с, его показывает активность `record` в капсуле;
   - `ScreenRecordingService.Start` (49).
3. `Begin` (71) → `CreateOptions` (99): WGC-источники, H.264 через ScreenRecorderLib (Media Foundation), запись в собственный `FileStream`. При ошибке повтор в режиме совместимости: 720p, 30 fps, программное кодирование.
4. Таймер 1 с `CaptureTick` → `UpdateCaptureState` (279) публикует время записи в капсулу. Раз в 2 с `SampleRecordingSpace` (`MayBiTools.RecordingSpace.cs:30`) оценивает место на диске и шлёт предупреждение `PostNotice`.
5. `StopRecording` (270) → `Stop` (174, ждёт до 2 мин), закладки `RecordingBookmarks.Save` (сохраняются рядом как `*.maybi-bookmarks.json`), статус «Video saved».
6. Скриншот: `ScreenshotImage.Capture`/`CaptureWindow` (`ScreenshotEditor.cs:34/41`) → `ScreenshotEditorWindow` (161) → `Render` (63), где закраска заменяет пиксели.
7. OCR: `CaptureOcrService.CaptureAndRecognize` (`CaptureOcrService.cs:23`) через Windows.Media.Ocr. Перевод (`OcrTranslationPanel`, `CaptureExpansion.cs:71`) идёт через провайдера May Ai только по кнопке.
8. Закреп снимка: `PinnedSnapshotWindow` (`CaptureFloatingWindows.cs:36`). Мини-плеер открывается отдельным процессом через `LocalMediaRegistration.LaunchViewer`.

**Ключевые классы и методы:**
- `Features/Tools/ScreenRecordingService.cs:49` `Start` / `:174` `Stop` / `:209` `Dispose` — жизненный цикл нативной записи.
- `Features/Tools/ScreenRecordingService.cs:99` `CreateOptions` — источники, качество, битрейт, звук.
- `Features/Tools/CaptureNativeBootstrap.cs:85` `Resolve` — распаковка `ScreenRecorderLib.dll` из ресурса с проверкой SHA-256.
- `Features/Tools/CaptureNativeBootstrap.cs:55` `DrainComponentUninitializers` — защита от падения при выходе.
- `Features/Tools/MayBiTools.Capture.cs:81` `RecordingPage`, `:292` `OcrPage`, `:323` `RecognizeRegion`.
- `Features/Tools/MayBiTools.CaptureExpansion.cs:31` `ExpandedRecordingOptions`, `:121` `ScreenPinPage`, `:173` `TrackCaptureWindow` (не больше 6 плавающих окон).
- `Features/Tools/RecordingSpace.cs:25` `RecordingSpaceTracker.Observe` — оценка оставшегося времени записи.
- `Features/Tools/RecordingBookmarks.cs:20/28` `Save`/`Read`; закладки ставятся в `MayBiTools.Capture.cs:170`, читаются плеером в `CaptureFloatingWindows.cs:405`.
- `Features/Tools/MayBiTools.MicrophoneProbe.cs:93` `StartMicrophoneProbe` — пробная запись микрофона.
- `Features/Tools/CaptureQr.cs:22/35` `Create`/`Read`, окна `:64`, `:157`.
- `Features/Tools/CaptureTranslationService.cs:11` `Translate`.

**События:**
- Выпускает: `captureUiChanged` (частное, обновляет все открытые страницы), `MayBiTools.Changed`; активность `record` в `MayBiActivityRegistry`.
- Подписки: колбэки ScreenRecorderLib (`OnStatusChanged`, `OnRecordingComplete`, `OnRecordingFailed`), таймер `captureTimer` 1 с, `AppDomain.ProcessExit`, `AssemblyLoadContext.Resolving`, `assistant.Changed` в панели перевода.

**Настройки:**
- `Features/Tools/CaptureToolsSettings.cs`: `CaptureRecordingFolder=""`, `AutoSave=false`, `720p=false`, `Fps=30`, `Countdown=3`, `SystemAudio=false`, `Microphone=false`, `CaptureOcrLanguage="auto"`.
- `Features/Tools/Settings.CaptureExpansion.cs`: `CaptureQuality=85`, `BitrateMbps=0`, `Codec="H264"`, `SystemEndpoint=""`, `MicrophoneEndpoint=""`, `MaximumHeight=0`, `RecordingReserveMiB=512`, `WarningMinutes=2`, `MicrophoneProbeSeconds=3`, `EraseMicrophoneProbeOnClose=true`.
- Где правятся:
  - `UI/Settings/SettingsCaptureTools.cs:12` `CaptureToolsSettings` — через черновик.
  - Расширенные опции в самом инструменте — `ExpandedRecordingOptions`, пишут прямо в `App.Settings`.

**Зависимости:**
- Вызывает: ScreenRecorderLib, Windows OCR, `AssistantTransport` и `AssistantKeys` (перевод), `LocalMediaRegistration`, `App.PostNotice`, `App.MayFinder.HidePanel`.
- Вызывают его: MayFinder, `QuickAccessView`, контекстные подсказки (`ContextSuggestions`), тест выхода `Tests/CaptureExitTests.cs`.

**Баги, TODO и риски:**
- ✔ Выход во время записи держит UI до 35 с (`ScreenRecordingService.cs:214`). `Stop` может ждать 2 мин (191).
- ✔ После тайм-аута `Stop` блок `finally` → `Release` всё равно освобождает нативный рекордер (195), хотя комментарий обещает держать его до колбэка.
- ✔ Число в `CaptureRecordingCountdown` не используется: всё, кроме 0, превращается в 3 с (`MayBiTools.Capture.cs:236`).
- ✔ Расширенные опции записи сохраняются сразу через `CaptureSave` → `App.ChangeSettings` (`MayBiTools.Capture.cs:80`), минуя черновик и кнопку «Отмена» окна настроек.
- ≈ Защита при выходе читает закрытое поле `AppDomain.ProcessExit` через reflection (`CaptureNativeBootstrap.cs:24`). Может тихо перестать работать после обновления .NET; сейчас это ловит тест `CaptureExitTests`.
- ✔ Конструктор `LocalMiniPlayerWindow` занимает около 1200 строк (`CaptureFloatingWindows.cs:77–1295`), его трудно проверять.
- ✔ Кодек только H.264; H.265 и AV1 не предлагаются (`CaptureExpansion.cs:44`).

#### Медиатека и редакторы, продуктивность, инструменты стола, песочница, ядро MayBiTools

**Точки входа:**
- `App.cs:110` `LocalMediaRegistration.TryHandle(args)` запускает отдельный процесс на свой собственный `Application`:
  - `--media-library` → `MediaWorkspaceWindow`;
  - `--view-media` / `--open-media` → `LocalPhotoViewerWindow` или `LocalMiniPlayerWindow`;
  - `--remove-media-registration` — снимает регистрацию.
- `App.cs:523` `LocalMediaRegistration.Sync` — регистрация в «Приложениях по умолчанию». `Installer.cs:133` `MaintainAfterInstall`.
- `App.cs:277` `new MayBiTools(this)`: внутри `InitializeEventTools`, `InitializeWarningTools`, `InitializeCaptureTools`, `InitializeDesktopTools`. `App.cs:309` `InitializeExpandedFeatures`.
- `App.cs:259` `Productivity=new(Store,...)` и слушатель буфера обмена.
- Песочница: `SettingsWindow.cs:380` → `SandboxSettings`.

**Поток данных:**
1. Медиатека: `LaunchWorkspace` (`LocalMediaRegistration.cs:95`) запускает новый процесс `MayBi.exe --media-library`. `MediaWorkspaceWindow` (`MediaWorkspaceWindow.cs:53`) читает `%LOCALAPPDATA%\MayBi\media-library.json` через `MediaLibraryCatalog` (файл-замок, до 20 000 элементов).
2. Сканирование папки: `ScanFolder` (`MediaLibraryCatalog.cs:173`) идёт пакетами через Channel. Воспроизведение: `RecordPlayback` → `MarkPlayed`.
3. Редактор видео: `MediaTimelineWindow` (`MediaTimelineWindow.cs:109`) встраивается в плеер (`AttachToPlayer`, 80). Экспорт: `BundledFFmpeg.GetPathAsync` (`MediaTimelineWindow.Commands.cs:209`) → `MediaTimelineRenderedExport.WriteAsync` (253).
4. Инструменты: `MayBiTools.Page` выбирает страницу по id и оформляет её (`ApplyInlineAppearance` или `MayFinderAppearance.Apply`). `ToolPageNavigation` не даёт фоновой задаче вернуть страницу, которую пользователь уже закрыл.
5. Активности (запись, таймеры, события, загрузки) → `PublishActivity` → `MayBiActivityRegistry` → капсула активности.
6. Продуктивность: буфер обмена (`AddClipboardFormatListener`, `Productivity.cs:203`) → `Clips` с шифрованием DPAPI → `productivity.json`. Таймеры → `session.json`, тик 1 с в `App` (`CompleteTimers`).
7. Приглушение музыки: `MusicDuckingService.Configure` (`MusicDuckingService.cs:97`) запускает фоновый цикл раз в 100 мс: пик микрофона → `DuckingPolicy.Step` → громкость выбранных приложений.
8. На телефон: `PhoneFileTransfer` открывает HTTP на случайном порту с токеном из 32 байт и пускает только частные адреса. `PhoneUploadSession` принимает файлы с телефона.

**Ключевые классы и методы:**
- `Features/Tools/MayBiTools.cs:127` `Page`, `:132` `allEntries` (список инструментов), `:24` `ToolPageNavigation`, `:48` `MayBiActivityRegistry`.
- `Application/LocalMediaRegistration.cs:140` `TryHandle`, `:19` `Sync`, `:204` `ForwardDisabledMedia`.
- `Application/LocalMediaAssociation.cs:71` `Register`, `:103` `Remove` — ключи реестра HKCU.
- `Features/Tools/MediaLibraryCatalog.cs:270` `Mutate`, `:288` `AcquireLease` — запись в каталог из нескольких процессов.
- `Features/Tools/MediaWorkspaceWindow.cs:303` `RenderLibrary`, `:498` `OpenEditor`.
- `Features/Tools/LocalPhotoViewerWindow.cs`, `LocalVideo*` (экспорт, субтитры, эквалайзер, трансляция).
- `Features/Productivity/Productivity.cs:93` `ProductivityService` (задачи, полка, буфер, заметка).
- `Features/Productivity/NamedTimers.cs:95` `App.TryStartNamedTimer`, `:126` `CompleteTimers`.
- `Features/Productivity/TemporaryClipboard.cs:31` `BeginTemporaryClipboard`.
- `Features/DesktopTools/MayBiTools.Desktop.cs:53` `DesktopPage` (workspaces / note / ducking / phone).
- `Features/DesktopTools/WorkspaceService.cs:58/102` `Capture`/`Restore` (`workspaces.json`).
- `Features/DesktopTools/FloatingNotes.cs:37` `FloatingNotesService` (сохранение 450 мс, таймер срока жизни).
- `Features/Sandbox/SandboxDesign.cs:83` `Build`, `:137` `Export` (PNG в `sandbox/`).

**События:**
- Выпускает: `MayBiTools.Changed`, `ProductivityService.Changed`, `MusicDuckingService.Changed` (из фонового потока), `PhoneFileTransfer.Changed`, `FloatingNotesService.Changed`.
- Подписки: `App.SettingsChanged` → `DesktopSettingsChanged` (перенастраивает приглушение), `App.PowerTimer.Changed`, `App.Updated` (учёт использования), `assistant.Changed`.
- Таймеры: заметки 450 мс и до 60 с, загрузка на телефон 1 с, приглушение 100 мс (`Task.Delay`).

**Настройки:**
- `Application/LocalMediaSettings.cs`: `LocalMediaRegistrationEnabled=false`, `StartExpanded=false`, `KeepOnTop=false`, `AutoPlay=true`, `RewindSeconds=5`, `ForwardSeconds=5`, `MenuColor="#242527"`, `MenuSelection="#40464B"`. Правятся в `SettingsGeneralWindows.cs:36–43`.
- `Features/DesktopTools/DesktopToolsSettings.cs`:
  - `FloatingNoteEnabled=true`, `FloatingNoteAutoHide=false`, `FloatingNoteSnapToGrid=true`;
  - `MusicDuckingEnabled=false`, `MusicDuckingPercent=25`, `MusicDuckingTransitionMs=350`, `MusicDuckingApps=[]`;
  - `PhoneTransferExpiryMinutes=10`.
  - Правятся в `SettingsDesktopTools.cs:8`.
- Продуктивность: `ClipboardHistory` (`Models.cs:77`), `ClipboardTemporaryMinutes=10`, `ClipboardTemporaryClearOnLock=true` (`TemporaryClipboard.cs:13`).
- Песочница: отдельный файл `sandbox/design.json` (`SandboxDesign`: `Background="Gradient"`, `Angle=120`, `Vignette=35`, `Effect="None"`), страница `SettingsSandbox.cs:24`.

**Зависимости:**
- Вызывает: `BundledFFmpeg`, `AudioMixer`, NAudio, `MayFinderDesktop` (вид рабочего стола), `Store`.
- Вызывают его: MayFinder, остров (`QuickAccessView`, `VisualTasks`, `VisualClipboard`), `SettingsModeFeatures.LazyToolSettings`, `SettingsWallpapers.cs:1237` (кнопка «Создать» → песочница).
- Раскладки иконок живут не в инструментах, а в панели MayFinder: `MayFinderPanels.cs:40`.

**Баги, TODO и риски:**
- ✔ Цвета медиатеки зашиты в код (`MediaWorkspaceWindow.cs:44–49`), тема не учитывается.
- ✔ `async void PickFolder` (`MediaWorkspaceWindow.cs:459`): ошибка после `await` уронит процесс медиатеки.
- ✔ Песочница пишет `design.json` через `File.WriteAllText` без атомарной замены и молча проглатывает ошибки чтения (`SandboxDesign.cs:38–47`).
- ≈ Приглушение каждые 100 мс берёт пик микрофона и полный снимок микшера (`MusicDuckingService.cs:129`) — постоянная нагрузка, пока функция включена.
- ≈ Передача на телефон идёт по обычному HTTP в локальной сети. Слушатель на `IPAddress.Any` может вызвать запрос брандмауэра Windows.
- ✔ Регистрация медиа работает только из пути установки (`OfficialUpdates.IsAutomaticInstallPath`, `LocalMediaRegistration.cs:21`). Из портативной копии переключатель ничего не делает.
- ✔ У медиатеки свой процесс и свой `Application` без `App.Current`, поэтому живые изменения настроек туда не доходят.

[↑ к таблице частей](#parts)

<a id="mp16"></a>
### mp16. May Ai и Spark

*May Ai и питомец Spark*

**Точки входа:**
- `App.cs:264` `Assistant=new(this, keys)`. `App.cs:295` подписывает трей на `Assistant.Changed` и вызывает `StartBackgroundFeatures` (мост виджетов и слово-пробуждение).
- Роли процесса:
  - `App.cs:125` `--speech-worker <pipe>` → `AssistantSpeechWorker.Run` (синтез речи в отдельном процессе);
  - `App.cs:126` `--widget-mcp` → `AssistantWidgetBridge.RunStdio` (MCP по stdio → именованный канал `MayBi.WidgetPages.<SID>`).
- Окна:
  - чат на острове `AssistantIsland.cs:151` (`new AssistantView(app,true,...)`);
  - отдельное окно `AssistantApp.cs:12` `ShowAssistantWindow`;
  - провайдеры `ShowAssistantProviders`;
  - трей «Open AI companion».
- Питомец: `OverlayWindow.InitializePetReactions` (`UI/Island/PetLiveReactions.cs:11`), `InitializeIslandSparkWalk` (`IslandSparkWalk.cs:27`), иконка Пуска `CornerStartIcon.cs:44` → `CornerStartSpark`.

**Поток данных:**
1. Настройки ИИ: `assistant.json` (`AssistantOptions`). Ключи лежат в Диспетчере учётных данных под именем `MayBi/Assistant/<id>` (`AssistantKeys.cs:29`).
2. Чат: `AssistantRuntime.Send` (`AssistantRuntime.cs:151`):
   - копия провайдера и инструменты виджетов (`ChatWidgetTools`);
   - снимок экрана, если выбран источник и модель видит изображения;
   - `Conversation.Send` → `AssistantTransport.Complete` (`AssistantTransport.cs`, протоколы ChatCompletions / Responses / Anthropic / Gemini, бэкенд Hermes).
3. Голос в реальном времени: `AssistantVoiceSession` (WebSocket OpenAI Realtime или Gemini Live, `AssistantVoiceSession.cs:38`).
4. Локальный голос: `LocalAssistantVoice`:
   - распознавание речи: whisper-server по HTTP на localhost или нативный Sherpa (`Recognize`, `AssistantLocalVoice.cs:110`);
   - ответ: `LocalReply`;
   - синтез: `AssistantSpeechWorker` (отдельный процесс), Windows SAPI или локальный HTTP TTS (`Synthesize`, 139).
5. Слово-пробуждение: `AssistantWakeWord.Start` (SAPI-грамматика с фразой и вариантами) → `WakeDetected` → `StartVoice`.
6. Питомец: события `App.PetEvent(PetCue)` приходят из Пуска (`Menu`, `Search`, `AppLaunch`), острова (`Drag`), загрузок, уведомлений и таймеров. Дальше `OverlayWindow.PetCueArrived` → `TryPetCue` → `PetReactionPolicy.Accept` (вероятность и перерыв) → `AssistantOrb.PlayPetCue` → `PetSceneEngine`.
7. Каждую секунду `PetClockTick` смотрит на ЦП, бездействие (`GetLastInputInfo`), музыку и смену минуты. Отсюда сцены `CpuPeak`, `IdlePlay` (у Spark это прогулка по острову), `Sneeze`, `Bubbles`, `Stretch`, `Jail`.

**Ключевые классы и методы:**
- `Features/Assistant/AssistantRuntime.cs:151` `Send`, `:178` `StartVoice`, `:207` `LocalReply`, `:226` `StopSession`.
- `Features/Assistant/AssistantTransport.cs:41` `CreateHandler` (разрешает только публичные адреса и localhost), `:66` `ValidateEndpoint`.
- `Features/Assistant/AssistantVoiceSession.cs:93` `Start` — WebSocket-сессия.
- `Features/Assistant/AssistantLocalVoice.cs:78` `LocalAssistantVoice.Start`.
- `Features/Assistant/AssistantWakeRuntime.cs:20` `StartBackgroundFeatures`, `:62` `ArmWake`.
- `Features/Assistant/AssistantWidgetTools.cs:41` `WidgetTools`, `:49` `ExecuteWidgetTool` — только `naby_list_widget_pages` и `naby_navigate_widget`.
- `Features/Assistant/AssistantSpeechInstall.cs` — загрузка whisper.cpp 1.8.7, Sherpa, голосов в `local-speech/`.
- `Features/Assistant/AssistantProviderSettings.cs:28` — интерфейс провайдеров, встроен в `SettingsWindow.cs:46` `AiSettings`.
- `Features/Assistant/AssistantOrb.cs:13` `AssistantOrb` (рисование персонажей и мигание); `AssistantOrb.Spark.cs:31` `DrawSpark`; `PetSceneEngine.cs:31` `StartPetScene`.
- `Features/Assistant/PetReactionPolicy.cs:23` `Accept`, `:52` `PetEventSampler.Sample`.
- `UI/Island/PetLiveReactions.cs:33` `TryPetCue`; `IslandSparkWalk.cs:42` `TryPlayIslandSparkWalk`.
- `Application/PetProfiles.cs:45` `SelectPetCharacter` — хранит отдельный профиль для каждого персонажа.

**События:**
- Выпускает: `AssistantRuntime.Changed` и `VisualChanged`; `App.PetReaction` (`PetReactionPolicy.cs:78`).
- Подписки: `Speech.Changed`, `Desktop.SourceClosed`, события голосовой сессии (`Transcript`, `Status`, `Level`, `ToolCall`, `Phase`, `Caption`), SAPI `SpeechRecognized`.
- Подписки острова: `app.PetReaction`, `app.Updated` (`PetClockTick`, раз в 1 с), `app.SettingsChanged`.
- Таймеры: `screenTimer` 5 с (кадр экрана в голосе), `blinkTimer` 1,6–3,9 с в каждом `AssistantOrb`, прогулка Spark 16 мс, `App.cs:343` раз в 30 с `RefreshSparkAccessories`.

**Настройки:**
- ИИ (`assistant.json`, `AssistantModels.cs:31`): `Enabled=true`, `IslandCharacter=true`, `WidgetNavigation=true`, `VoiceBargeIn=false`, `WakeWord{Enabled=false, Phrase="Hey May Ai", Confidence=.72}`.
- Локальный голос `AssistantLocalVoiceOptions`: `AsrUrl=http://127.0.0.1:8080/`, `TtsUrl=http://127.0.0.1:8880/v1/`, `Sensitivity=.018`, `SilenceMs=800`, `StreamReplies=true`.
- Сохраняется сразу через `app.Store.Save("assistant")`, без черновика.
- Питомец (`Settings`):
  - `PetCharacter="Spark"` (варианты Spark, Orb, Cat, Ghost);
  - `PetLiveReactions=true`, `PetRareReactions=true`, `PetReactionChance=15`, `PetReactionCooldownSeconds=90`;
  - `PetSparkFollowPointer=true`, `PetSparkIdleMotion=true`;
  - `PetSparkAccessories=true`, `PetSparkAccessoryMode="Auto"`;
  - `PetBodyColor="#23262D"`, `PetEditorMood="Calm"`, `PetProfiles`.
- Где правится питомец: `SettingsAppearancePage.cs:258` `AddPetEditors` (страница IslandPet), `SettingsPetAppearance.cs:18` (маскот Пуска), инструмент `tools-pet-editor` (`MayBiTools.Modes.cs:273`).

**Зависимости:**
- Вызывает: остров (`App.NavigateAssistantWidget`), `Desktop` (захват экрана), NAudio, System.Speech, Диспетчер учётных данных, `Store`.
- Вызывают его: трей, перевод OCR (`CaptureExpansion.cs:71`), остров, `RuntimeRecovery.cs`, таймеры (`PetCountdownLifecycle.cs`, `NamedTimers.cs:100,130`), Пуск, загрузки (`MayBiTools.UrlDownloads.cs`).

**Баги, TODO и риски:**
- ✔ В системной подсказке модели написано «Your name is MayBi» (`AssistantRuntime.cs:168`), а продукт называется May Ai. Инструменты называются `naby_*` (`AssistantWidgetTools.cs:44`), это старое имя. Переименование сломает уже настроенные Hermes и MCP.
- ✔ Ollama и LM Studio на другом ПК в локальной сети не подключить: разрешены только публичные адреса и localhost (`AssistantTransport.cs:52,75`).
- ✔ Мост виджетов создаётся при включении, но при выключении ИИ не закрывается (`AssistantWakeRuntime.cs:25`). Вызовы при этом отклоняются в `ExecuteWidgetTool`.
- ✔ User-Agent загрузчика речи зашит как `MayBi/2.20.0` (`AssistantSpeechInstall.cs:30`), а версия приложения 2.26.7.
- ✔ В инструменте `tools-pet-editor` поле цвета тела создаётся, но не добавляется на страницу (`MayBiTools.Modes.cs:293`).
- ≈ `docs/local-voice.md` и сохраняемый шаблон сервера речи ещё называют файл `naby-local-asr.py`.

[↑ к таблице частей](#parts)

<a id="mp17"></a>
### mp17. Стекло и темы

*Стекло, линза и темы (`Motion`, `Application/ThemePalette.cs` и др.)*

**Точки входа:**
- `App.cs:248` `UI.ResourceBrush("Accent", ThemePalette.LiveAccentBrush(Island))` + `ApplyAppearance()` (`Application/AppearanceRuntime.cs:6`): `ThemeInk.Register`, подписки на `ThemeInk.Changed` и `WallpaperTint.Changed`, `ThemeInk.Configure`, `UI.ApplyControlTheme`.
- `App.cs:250` `Motion.Configure(Settings)`; повторно в `UI/Island/OverlaySettings.cs:82` и `OverlayWindow.cs:109`.
- `UI/Island/OverlayWindow.cs:69` `LiquidGlass.Attach(app)`.
- Нативная подложка: `new NativeSurfaceBackdrop(hwnd, …)` в `UI/Island/OverlayMaterial.cs:117`, `Features/MayFinder/MayFinderGlass.cs:150`, `UI/Shared/ContextMenuMaterial.cs:188`, `UI/Island/PowerCountdownMaterial.cs:77`, `MayFinderDevicePicker.cs:157`.
- Линзу запускают сами поверхности в `OnRender`: `SurfaceBorder` (`Motion/SurfaceMaterial.cs:157`), `IslandSurface` (`Motion/IslandGeometry.cs:102`), `LiquidShapeLayer` (`Motion/LiquidGlass.cs:569`).

**Поток данных:**
1. Тема: настройка `MayFinderStyle` (Glass/Dark/Light/System — это общая тема, несмотря на имя) → `ThemeInk.Configure` → `IsLight` (для System — `HKCU\…\Personalize\AppsUseLightTheme`).
2. Светлая тема делается перекраской: классовый обработчик `Loaded` для всех `FrameworkElement` (`ThemeInk.Register`) заменяет локальные кисти через `Remap`, только внутри областей с `Tone.Light`; исходные кисти хранятся в `StateProperty`.
3. Материал поверхностей: `MayFinderAppearance.Palette` выбирает кисть (`SurfaceMaterial.Glass/Dark/Light/GlassLens/GlassTile`) → `GlassTransparency.Apply` меняет альфу по `GlassOpacity` и оттенок по `GlassPalette` (Neutral/Original/Warm/Custom/Wallpaper ← `WallpaperTint`). Кэш по исходной кисти, без накопления альфы.
4. Размытие за окном: `NativeSurfaceBackdrop` — Windows.UI.Composition `CompositionBackdropBrush` с геометрическим клипом в отдельном HWND под окном (только Windows 11), восстановление — `NativeBackdropRecovery`.
5. Линза: `LiquidGlass.Render` → если окно перекрыто, обычное стекло; иначе картинка рабочего стола монитора (`MayDockLibraryWallpaper.LoadAsync`, кэш по монитору) → `Bend` на ЦП (преломление у края, цветная кайма) → `BitmapSource` рисуется поверхностью. Сторож 900 мс перерисовывает при смене перекрытия; движение окна → повтор через 180 мс.
6. Акценты: `ThemePalette.Accent(surface)` — свой цвет поверхности из `SurfaceAccents` или общий; `LiveAccent` подменяет цветом песни через `TrackColorDriver.Brush`.
7. Остров: `IslandSurface` рисует контур (`IslandGeometry`), скин (`IslandSkins.Paint`: Classic/Obsidian/Graphite/Midnight/Halo), цветовую полосу обложки (`IslandAmbient`/`AmbientPaint`).
8. Анимации: `Motion.To/Fade/Enter/Button`, пружины `SurfaceMotion`, `VisibilityTransition.Go` (длительность = `AnimationMs`), лимит кадров `FrameLimitFor` (профиль Hemat/Auto/Maksimal, батарея, ЦП>85 %).

**Ключевые классы и методы:**
- `UI/Shared/ThemeInk.cs:55` `Configure`, `:66` `Recompute`, `:71` `Register`, `:80` `Refresh`, `:130` `Remap`.
- `Application/AppearanceRuntime.cs:19` `AppearanceChanged` — при смене тона поднимает `App.SettingsChanged` и `RuntimeChange.Settings`.
- `Application/MayFinderAppearance.cs:36` `For(draft)` / `Palette` — кисти темы для черновика и живого приложения; `:62` `Apply(root)`.
- `Application/GlassTransparency.cs:65` `Apply`, `Tone`, `PaletteKey`, `NativeOpacity`.
- `Application/ThemePalette.cs:24` `Accent`, `:46` `LiveAccent`, `SetOwn`, `Migrate`.
- `Motion/SurfaceMaterial.cs:10` кисти материалов; `SurfaceBorder` (`:58`) — карточка с бликом и линзой.
- `Motion/LiquidGlass.cs:54` `Track`, `:111` `Watch`, `:194` `Attach`, `:329` `Bend`, `:491` `Occluded`.
- `Motion/NativeSurfaceBackdrop.cs:16` — композиционная подложка.
- `Motion/IslandSkins.cs:93` `Paint`; `Motion/IslandGeometry.cs:102` `IslandSurface.OnRender`.
- `Motion/Motion.cs:22` `Configure` (Enabled/SimplifyEffects/Duration).
- `Motion/FramePerformance.cs:57` `FrameLimitFor`; `Motion/VisibilityTransition.cs:32` `Go`.
- `Application/AppearanceThemeSettings.cs:26` `IslandPalette` — цвет закрытого острова.

**События:**
- Поднимают: `ThemeInk.Changed`, `WallpaperTint.Changed`, через них `App.SettingsChanged` (`AppearanceRuntime.cs:25`).
- Подписаны: `SystemEvents.UserPreferenceChanged` (ThemeInk — General/Color/VisualStyle; LiquidGlass и WallpaperTint — Desktop/General), `SystemEvents.DisplaySettingsChanged` (LiquidGlass), `App.SettingsChanged` (`LiquidGlass.Attach` — перерисовка по подписи настроек), `Window.LocationChanged` у окон с линзой.
- Таймеры: линза 900 мс + «успокоение» 180 мс; `WallpaperTint` перечитывает не чаще раза в 30 с при обращении.

**Настройки:**
- `MayFinderStyle="Glass"` (тема), `IslandStyle="Classic"`, `ContextMenuStyle="Classic"`, `CollapsedSameColor=null`, `CollapsedBackground="#000000"`, `CollapsedOpacity=1`, `Background="#000000"`, `Accent="#FFFFFF"`, `UiAccent=SettingsTheme.DefaultAccent`, `SurfaceAccents={}`.
- `GlassOpacity=.65`, `GlassPalette="Neutral"`, `GlassTintColor="#909090"`, `GlassTintStrength=.65`.
- `LiquidGlass=false`, `LiquidGlassDock/Island/Capsules/Finder=true`, `LiquidGlassStrength=60`, `LiquidGlassTint=22`; линза выключается при `EcoMode`, упрощённых эффектах и высоком контрасте.
- `ReduceMotion=false`, `AnimationMs=420`, `InteractionMotion="Subtle"`, `Performance="Auto"`, `Opacity=1`, `TrackColorsEnabled=false`, наборы `AppearancePacks`/`PreviousAppearance`.
- UI: «Вид и цвета» `SettingsAppearancePage.cs:140` `AppearancePage` (линза `:213-215`), рейка превью `SettingsAppearanceRail.cs:59` (`LensDemo` `:397`), тема `SettingsAppearanceTheme.cs:8` `ThemeControls`, материал `SettingsMaterial.cs:93` `MaterialControls`, «Цвета» `SettingsColors.cs:24` `ColorsSettings` (`SurfaceRow` `:136`), скины `SettingsIslandStyle.cs:14` `IslandStyleEditor`.

**Зависимости:**
- Вызывает: `MayDockLibraryWallpaper` (картинка рабочего стола), `WallpaperTint`, `TrackColorDriver`, `MonitoringPolicy.SimplifyEffects`, `Accessibility`, Windows.UI.Composition, DWM.
- Его вызывают: остров, капсулы MayFinder, док, Пуск, меню, окно настроек (`SettingsTheme` через `MayFinderAppearance`), курсоры и шлейф (`ThemePalette.Accent`), свечение рамки.

**Баги, TODO и риски:**
- ✔ Линза гнёт картинку рабочего стола Windows, а не видео/сцену MayBi: при живых обоях преломление показывает другой кадр (`LiquidGlass.cs:250`).
- ✔ `Bend` считается на UI-потоке внутри `OnRender` (`LiquidGlass.cs:176`): попиксельный цикл на каждую новую позицию/размер; смягчено задержкой 160–180 мс.
- ✔ Любая смена тона (Windows сменила режим, изменился `WallpaperTint` при палитре Wallpaper) вызывает общий `App.SettingsChanged` (`AppearanceRuntime.cs:25`) — перезапускает логику всех подписчиков (обои, эффекты, курсоры, оболочка).
- ✔ Имя `MayFinderStyle` означает тему всего приложения — путаница при правках.
- ✔ Светлая тема — перекраска локальных кистей; кисти из стилей, привязок и анимаций (`IsExpression/IsAnimated`) не меняются (`ThemeInk.cs:118`), отсюда «тёмные пятна» в Light.
- ✔ Несколько систем цвета одновременно: тема, скин острова, `GlassPalette`, `SurfaceAccents`, цвет песни, `WallpaperTint`, `CollapsedBackground`, наборы `AppearancePacks`.
- ≈ `NativeSurfaceBackdrop` только Windows 11 (`>=22000`); на Windows 10 исключение и запасной вид.

[↑ к таблице частей](#parts)

<a id="mp18"></a>
### mp18. Сборка и выпуск

*Сборка, тесты и выпуск*

**Точки входа:**
- `build.ps1` — публикация, FFmpeg, хост сцен, нативные помощники, затем `MayBi.exe --self-test`.
  - Флаги: `-SkipTests` (только компиляция), `-RunDiagnostics`, `-Runtime win-x64|win-arm64`.
- `.github/workflows/windows.yml` — на каждый PR и пуш в `main`: `build.ps1`, проверка службы автозапуска через планировщик и диспетчер служб, артефакт сборки.
- `.github/workflows/{glass,lens,panel,attention}-previews.yml` — запускаются, если PR трогает свои файлы:
  1. собирают приложение;
  2. запускают `--isolated-diagnostics --diagnostics <папка> --<что>-preview-only`;
  3. выводят PNG в лог как base64 между `PREVIEW-BEGIN` и `PREVIEW-END`;
  4. загружают артефакт.
- `.github/workflows/release.yml` — тег `vX.Y.Z` → `tools/Build-Release.ps1` → черновик выпуска в **MayBi-Releases**.

**Поток данных:**
1. Код → PR в `test` → `windows.yml` (и превью, если затронуты их файлы).
2. Снимки читаются без скачивания артефактов: `gh api` → лог задания → склеить строки `PREVIEW|` → base64 → PNG.
3. Выпуск: номер версии в `MayBi.csproj` → тег → `Build-Release.ps1` (x64 и ARM64, самопроверка, хэши, манифест WinGet) → черновик в MayBi-Releases → владелец публикует.
4. Установленный MayBi:
   1. `MayBiReleaseFeed` раз в 60 тиков смотрит только стабильные теги `vX.Y.Z`;
   2. `MayBiReleaseDownload` скачивает установщик и сверяет SHA-256, версию и архитектуру;
   3. `UpdateHandoff` дожидается выхода MayBi, ставит `--silent --launch` и при сбое откатывает (`UpdateRecovery`).

**Ключевые классы и методы:**
- `build.ps1` — параметры в первых 15 строках.
- `src/MayBi/Tests/SelfTests.cs` — общий запуск логических тестов. Тесты лежат в `Tests/*Tests.cs`.
- `src/MayBi/Diagnostics/Diagnostics.cs` — изолированные проверки и снимки, ≈130 флагов `--*-only`.
- `Application/MayBiReleaseFeed.cs`, `MayBiReleaseIdentity.cs:30` (фильтр тега `^v\d+\.\d+\.\d+$`, без черновиков и пре-релизов), `MayBiReleaseDownload.cs`, `MayBiAutoUpdate.cs`, `UpdateHandoff.cs`, `UpdateRecovery.cs`, `OfficialUpdates.cs`.
- `Application/Installer.cs:17` `Run` (`--install`, `--silent`, `--install-dir`, `--launch`), `InstallerWindow.cs`, `InstallPaths.cs` (по умолчанию `Program Files\MayBi`, папка обязательно называется MayBi).
- `Application/WindowsStartupRegistration.cs` — автозапуск через Run или ярлык. `src/MayBi.StartupService` + `tools/Install-MayBiStartupService.ps1` — служба, только ручная установка.
- `tools/Uninstall-MayBi.ps1` — удаление; встроен в exe.
- `tools/QuietErrors` — отключает окна ошибок .NET при запусках агентов (`AGENTS.md`).
- `tools/codebase-index.py`, `tools/settings-keys.py` — обновление `docs/CODEBASE_INDEX.md` и `docs/SETTINGS_KEYS.md`.

**События:** CI-события GitHub; в приложении — `ReleaseFeed.UpdateAvailable` → уведомление островка «Доступно обновление».

**Настройки:** обновления — `Application/OfficialUpdates.cs` и страница `SettingsMayBiReleaseDownload.cs`. Автозапуск — `AutoStart`, `StartupMode` (страница «Приложение», `SettingsStartup.cs`).

**Зависимости:** сборка тянет `tools/ffmpeg`, `tools/workshop-scene-live`, `tools/screen-recorder-native`, `tools/native-*`, `src/MayBi.StartupService`, `src/MayBi.NetworkCounters`.

**Баги, TODO и риски:**
- ✔ В облаке Linux не собирается. Проверка идёт только в CI на `windows-latest`, и сборка занимает до 20 мин.
- ✔ Пре-релизы и теги `test-*` обновлятор не видит (`MayBiReleaseIdentity.cs:30`). Тестовую сборку можно поставить только вручную.
- ✔ Порядок выпуска описан в `docs/maybi-releases.md`.
- ✔ Сжатие single-file выключено (`EnableCompressionInSingleFile=false`), поэтому установщик большой.
- ✔ Правило проекта: в `test` вливается по одному PR, после зелёной сборки и снимков рядом с макетом.

#### Правила работы с репозиторием (из памяти проекта и `AGENTS.md`)
- В `test` вливается **по одному PR**, после зелёной сборки и снимков рядом с макетом. Параллельные вливания заставляют пересобирать всё заново.
- Codex делает механику, дизайн делает Claude (`docs/codex-brief.md`).
- Никогда не открывать окна на экране владельца. MayBi запускается только с `--self-test` или `--isolated-diagnostics`.
- PR #89 (настройки) попадает в `test` только после «да» владельца.

---

[↑ к таблице частей](#parts)

<a id="mp19"></a>
### mp19. Погода

*Погода (`Features/Weather`)*

**Точки входа:**
- `Application/App.cs:261` — `Weather=new(Store,…)`. Кэш читается из `Store` (`"weather"`).
- Опрос: `App.WeatherTick` (`Features/Weather/WeatherRefresh.cs:17`) из тика 1 с (`App.cs:344`), не чаще раза в 15 с. Сразу после применения настроек — `WeatherTick(true)` (`App.cs:539`).
- После сна, разблокировки или появления сети — `Weather.Nudge` (`Application/RuntimeRecovery.cs:108`).
- Показ:
  - карточка наведения `WeatherGlance` (`UI/Island/ExtraHoverViews.cs:15`);
  - инструмент или страница `WeatherView` (`Productivity/UtilityOverlay.cs:24`);
  - левая капсула (`MayFinderWindow.Slot.cs:36`);
  - эффект рабочего стола (`DesktopEffectPolicy.cs:21`);
  - библиотека дока; аксессуары Spark;
  - страница настроек `SettingsCategories.cs:93` `WeatherSettingsPage`.

**Поток данных:**
1. Пользователь ищет город → `WeatherService.Search` (`WeatherService.cs:113`) → геокодер Open-Meteo (`language=en`). В настройки сохраняются `WeatherCity`, `WeatherLatitude`, `WeatherLongitude`.
2. `WeatherNeed` (`WeatherRefresh.cs:15`): Visible, если какой-то вид на экране; Background, если погода где-то включена (`WeatherInUse`) и остров не скрыт; иначе None.
3. `Tick` → `WeatherSchedule.Due` (`WeatherSchedule.cs:23`). Свежесть: 20 мин, пока погоду видно; 30 мин в фоне. Если пользователь не трогал ПК 30 мин, фоновые запросы останавливаются. После ошибок пауза растёт: 1, 2, 4… до 30 мин. Между попытками не меньше 1 мин.
4. `Download` (`:141`) → прогноз Open-Meteo: текущая погода, по часам и по дням. Таймаут 15 с, ответ до 1 МБ. Снимок сохраняется в `Store` → `Changed`.
5. Виды подписаны на `Changed` и рисуют `WeatherSummary` (кратко) или `WeatherView` (полностью) с `WeatherArtwork`/`WeatherAtmosphere`/`WeatherSky`/`WeatherTrend`.
6. Смена °C/°F пересчитывает сохранённый снимок без сети (`InUnits`, `:75`).

**Ключевые классы и методы:**
- `Features/Weather/WeatherService.cs:40` `WeatherService` — кэш, расписание, загрузка.
- `Features/Weather/WeatherService.cs:102` `Tick`, `:122` `Get`, `:131` `Start`, `:160` `Parse`, `:180` `Condition` (код WMO → текст).
- `Features/Weather/WeatherSchedule.cs:13` `WeatherSchedule` — `Due`, `Retry`, `Status`, `Upcoming`.
- `Features/Weather/WeatherRefresh.cs:13` `App.WeatherInUse`, `:15` `WeatherNeed`.
- `Features/Weather/WeatherView.cs:13` `WeatherView` (`Render` `:255`, `SaveLocation` `:216`, `ChangeUnits` `:154`).
- `Features/Weather/WeatherSummary.cs:12` `WeatherSummary` — компактная сводка для наведения и капсулы.
- `Features/Weather/WeatherArtwork.cs:11` `ConditionAsset` — код погоды → картинка (sun, overcast…).
- `Features/Weather/WeatherAtmosphere.cs:9` — анимированное небо.
- `UI/Island/ExtraHoverViews.cs:60` `WeatherGlance` — карточка наведения.

**События:**
- Отдаёт `WeatherService.Changed` (`:61`).
- Слушают его: `WeatherView`, `WeatherGlance`, слот MayFinder, эффекты рабочего стола, библиотека дока.
- Сама часть опирается на тик `App` (1 с, троттлинг 15 с), `RuntimeRecovery` (`PowerModeChanged`, `NetworkAvailabilityChanged`, смена сессии) и `GetLastInputInfo` для «пользователь отошёл».

**Настройки:**
- `WeatherCity` "", `WeatherLatitude`/`WeatherLongitude` null, `WeatherUnits` "Celsius" (`Application/FlexibleExperience.cs:18-21`).
- Включённость погоды задают: инструмент или виджет `weather` (в пресете виджет `weather` включён), карточка наведения `weather`, `MayFinderLeftSlot="Weather"`, `DesktopEffect="Weather"`.
- Правка: `UI/Settings/SettingsCategories.cs:93` `WeatherSettingsPage` (внутри — `WeatherView` в режиме настройки).

**Зависимости:**
- Вызывает: `Store` (кэш, лог), `HttpClient`, `Localization`.
- Её вызывают: остров (наведение и инструмент), MayFinder, `DesktopEffectsController`, `MayDockLibraryWindow.Extras`, `CustomWidgets`, `SparkAccessories`, `SettingsFeatureStatus`/`SettingsEffects`.

**Баги, TODO и риски:**
- ✔ `WeatherService.cs:116` — названия городов запрашиваются с `language=en`, поэтому приходят по-английски для любого языка интерфейса.
- ✔ `WeatherService.cs:112` — `Refresh` глотает все исключения (`catch(Exception){}`). Ошибка видна только по счётчику `Failures`.
- ✔ Если город не выбран (`Key==""`), погода нигде не грузится. Карточка и капсула показывают пустое состояние; в пресете виджет при этом включён.
- ≈ `WeatherNeed` смотрит только на `overlay.UserHidden`. Остров, спрятанный над игрой (`gameSuppressed`), фоновое обновление не останавливает.
- ≈ Условия погоды переводятся через `Localization.Text` по английским ключам. Если ключа нет в словаре, текст останется английским.

[↑ к таблице частей](#parts)

<a id="mp20"></a>
### mp20. Точка приватности

*Точка приватности (камера и микрофон)*

**Точки входа:**
- `UI/Island/OverlayWindow.cs:67` → `InitializePrivacyDot(header)` (`UI/Island/PrivacyDot.cs:25`). Точки добавляются в заголовок закрытого острова поверх правого края (`Margin -11`, `ZIndex 200`), отдельной колонки не занимают.
- Запуск: на `Loaded` и при каждом `app.SettingsChanged` вызывается `ConfigurePrivacy` (`:42`).

**Поток данных:**
1. `privacyTimer` каждые 1,5 с → `ReadDevices` (`PrivacyDot.cs:55`, `async void`). Чтение реестра идёт в `Task.Run`.
2. `DeviceSamples` (`:71`) читает `HKCU\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam` и, если включено, `\microphone`, включая ветку `NonPackaged`. Берутся значения `LastUsedTimeStart`/`LastUsedTimeStop`.
3. `PrivacyDotPolicy.Active` (`Application/PrivacyDotPolicy.cs:38`): активно то, у чего `Start>0` и `Stop==0`. Записи группируются по ключу; имя приложения берётся из пути exe или имени пакета (`Name`, `:25`).
4. `ShowDevices` (`PrivacyDot.cs:99`): точка камеры — цвет пресета «Mint», микрофона — «Sunset» (`ColorFor`, `:44`). Размер 8×8, у стиля Graphite скругление 2. Плавное появление 180 мс.
5. Подсказка при наведении — список «Приложение · Камера/Микрофон» с иконкой exe (`AppIconCache`). Наведение на точки останавливает `hoverDelay`, чтобы не открывался мини-плеер.

**Ключевые классы и методы:**
- `UI/Island/PrivacyDot.cs:18` `privacyTimer` — опрос раз в 1500 мс, приоритет Background.
- `UI/Island/PrivacyDot.cs:25` `InitializePrivacyDot` — разметка и подписки.
- `UI/Island/PrivacyDot.cs:42` `ConfigurePrivacy` — запуск или остановка по настройкам.
- `UI/Island/PrivacyDot.cs:55` `ReadDevices` — фоновое чтение, защита от гонок через `privacyVersion`.
- `UI/Island/PrivacyDot.cs:71` `DeviceSamples` — разбор реестра.
- `UI/Island/PrivacyDot.cs:99` `ShowDevices` — точки, подсказка, имя для экранного диктора.
- `UI/Island/PrivacyDot.cs:39` `DiagnosticDevices` — превью без реестра (диагностика и настройки).
- `Application/PrivacyDotPolicy.cs:8` `DeviceUsage`, `:9` `DeviceUser.Executable`, `:23` `PrivacyDotPolicy`.
- `Application/PrivacyDotSettings.cs:5-6` — две настройки.

**События:**
- Подписки: `app.SettingsChanged` → `ConfigurePrivacy` (отписка на `Closed`); `Loaded`; `privacyDots.MouseEnter`; `compact.MouseMove`.
- Таймер `privacyTimer` 1,5 с. Своих событий не отдаёт.

**Настройки:**
- `PrivacyDotEnabled` true, `PrivacyDotMicrophone` true (в коде и пресете одинаково).
- Правка: `UI/Settings/SettingsLayoutPage.cs:83-85` в `LayoutSettingsNative`: переключатели «Camera and microphone indicator» и «Show for microphone». Второй неактивен, если выключен первый.

**Зависимости:**
- Вызывает: `FrameGlowPresets` (цвета), `MayFinderAppearance` (вид подсказки), `AppIconCache`, `Icons`, `Accessibility.HighContrast`.
- Её вызывают только остров и диагностика (`DiagnosticDevices`).

**Баги, TODO и риски:**
- ✔ Опрос раз в 1,5 с идёт всегда, пока настройка включена: и когда остров поджат, скрыт пользователем или спрятан над игрой. `IsVisibleChanged` и `gameSuppressed` таймер не трогают (`PrivacyDot.cs:42-53`).
- ✔ Точки живут в заголовке закрытого вида. При наведении и в открытой панели заголовок гаснет (`compact` Opacity→0, `CompactOverlay.cs:118`), и индикатор пропадает. При поджатии он уезжает вместе с островом.
- ✔ `ReadDevices` — `async void` с `try/finally` без `catch`. Ошибка вне отфильтрованных (`Inaccessible`) уйдёт в обработчик необработанных исключений.
- ✔ Цвета привязаны к пресетам свечения рамки «Mint»/«Sunset» (`PrivacyDotPolicy.cs:45`). Переименование пресета сломает точку (`!.Value`).
- ≈ Читается только HKCU. Системные службы и приложения других пользователей не видны.
- ≈ Если приложение упало и не записало `LastUsedTimeStop`, точка может «залипнуть» до следующего использования устройства.

[↑ к таблице частей](#parts)

<a id="mp21"></a>
### mp21. Трей

*Трей (`Application/App.TrayMenu.cs`)*

**Точки входа:**
- `App.cs:269` создаёт `NotifyIcon` («MayBi»; невидим в режиме диагностики). `App.cs:270`: `ContextMenuStrip=CreateTrayMenu()`, двойной щелчок открывает настройки. При выходе значок прячется и меню освобождается (`App.cs:659–661`).

**Поток данных:**
1. `CreateTrayMenu` (`App.TrayMenu.cs:18`) один раз собирает пункты.
2. Текст каждого пункта проходит через `Localization.Text`. Иконка — векторная `Icons.Create`, отрисованная в Bitmap 32×32 (`RasterizeIcon`, 102).
3. Перед открытием меню и подменю ИИ `RefreshWake` обновляет пункт слова-пробуждения.
4. Клик → `Dispatcher.Invoke(run)`.
5. Цвета берёт `TrayMenuRenderer` (129): высокий контраст, стиль `ContextMenuStyle=="Glass"` (кисти `MayFinderAppearance`) или светлая и тёмная схемы по `ThemeInk.IsLight`.

**Ключевые классы и методы:**
- `Application/App.TrayMenu.cs:18` `App.CreateTrayMenu` — состав меню.
- `:68` `TrayContextMenu` (`CreateItem` 79, `CreateGroup` 92) — кэш иконок.
- `:129` `TrayMenuRenderer` — рисует фон, выделение со скруглением, разделители, перекрашивает иконки матрицей цвета.
- Пункты: Settings, Open island, MayBi Start, MayBi Run, File Explorer, Notifications.
- Подменю Island: Hide/show, Tuck, Move & resize.
- Подменю AI companion: Open, Pause/Resume wake word, Stop all microphones.
- Подменю Tools: Command bar, MayDock settings, Send test notification, Live lock screen, Restore Windows taskbars.
- Последний пункт: Quit.

**События:**
- `menu.Opening` и `companion.DropDownOpening` → `RefreshWake`.
- `tray.DoubleClick` → `ShowSettings`.
- `Assistant.Changed` → `RefreshAssistantTray` (`App.cs:365`). Этот метод обновляет только состояние для диагностики, само меню не трогает.

**Настройки:** `ContextMenuStyle` (Glass или нет), тема и высокий контраст. Своих настроек у трея нет.

**Зависимости:**
- Вызывает: `Assistant`, `overlay`, `ShowSettings`, `OpenStartMenu`, `OpenRunDialog`, `OpenExplorer`, `OpenNotifications`, `LiveLock`, `WindowsShell.Restore`, `Quit`.
- Не путать с перехватом чужих значков трея для капсулы: `Features/MayFinder/TrayCapture*`.

**Баги, TODO и риски:**
- ✔ Меню строится один раз (`App.cs:270`). После смены языка тексты остаются старыми до перезапуска; обновляется только пункт пробуждения.
- ✔ Меню сделано на WinForms ToolStrip, стекла и размытия нет, только непрозрачная заливка (комментарий в 141).
- ✔ Нет пунктов для игрового режима, «Принудительного скрытия» и записи экрана.
- ≈ «Restore Windows taskbars» стоит в Tools без подтверждения.

[↑ к таблице частей](#parts)

<a id="mp22"></a>
### mp22. Горячие углы, затемнение, каталог приложений

*Горячие углы, затемнение вокруг окна, каталог приложений*

**Точки входа:**
- Горячие углы: `Application/App.cs:284` `HotCorners=new HotCornerController(this)`. Таймер работает только при `HotCornersEnabled`.
- Затемнение: `Application/App.cs:291` `FocusDim=new FocusDimController(this)` + `SettingsChanged+=FocusDim.SettingsChanged`.
  - Хоткей Ctrl+Alt+F (`RegisterHotKey`, `FocusDimController.cs:242`).
  - Кнопка «Dim other windows» в фокус-сессии (`Features/Productivity/CountdownView.cs:65`).
  - Включение фокус-сессией (`FocusDimWithTimer`).
- Каталог приложений `WindowsAppCatalog` вызывают из трёх мест:
  - `MayDockLibraryCoordinator.cs:118`;
  - `CornerStartSearch.cs:85`;
  - `AppPicker` (`Features/Launch/AppPicker.cs:32`). Сам `AppPicker` открывают док (`MayDockCoordinator.cs:509`), библиотека (`MayDockLibraryWindow.cs:1002`) и настройки (`SettingsMayDock.cs:201`, `SettingsWindow.cs:581`).

**Поток данных:**
1. Углы: таймер 120 мс → `GetCursorPos` → `HotCornerPolicy.Detect` (`HotCorners.cs:48`). Учитывается только внешний угол всего рабочего стола: там, где мониторы стыкуются, угла нет.
2. Срабатывание после `HotCornerDelayMs`, если:
   - не нажаты ЛКМ и ПКМ;
   - при `HotCornersPauseInFullscreen` нет `SHQueryUserNotificationState` 2/3/4 (занят, D3D на весь экран, презентация).
3. `Run` (`:112`): Library → `DesktopDock.OpenLibrary()`. Остальные действия — синтетический Win+D/Tab/N/A через `keybd_event`, Lock — `LockWorkStation`.
4. Затемнение: `Refresh` (`FocusDimController.cs:95`) → `FocusDimPolicy.Wanted` → пауза (`GameForegroundPaused`/`GameBoost`, своя проверка полного экрана) → `Resolve` (верхний видимый владелец активного окна; оболочка — «держать», рабочий стол — «снять») → `Apply`.
5. `FocusDimDisplay.Show` (`:325`): два слоистых click-through окна на монитор. Затемнение ставится под активное окно (`PlaceBelow`), старое гаснет, новое проявляется (`FocusDimFadeMs`).
6. Каталог: `DiscoverAsync` (`AppCatalog.cs:62`) на STA-потоке `ShellWorker`:
   - `shell:AppsFolder` (AUMID);
   - .lnk/.url из меню «Пуск» (рекурсивно) и рабочих столов;
   - `Normalize` (дубли по `Identity`);
   - для одноимённых вариантов — exe и версия через `WorkspaceService.MatchExecutable`.
7. Иконки: `AppIconCache.GetAsync` (`AppIconCache.cs:24`) → `Cached`: не больше 256 записей FIFO, промахи живут 3 мин; извлечение тоже на `ShellWorker`.

**Ключевые классы и методы:**
- `Features/Dock/HotCorners.cs:26` `HotCornerPolicy` (`Actions`, `Normalize`, `Detect`); `:66` `HotCornerController`; `:90` `Tick`; `:106` `Busy`; `:128` `Chord`.
- `Features/Focus/FocusDimController.cs:60` `Toggle` — вкл/выкл. Выключение во время фокус-сессии «откладывает» до следующей сессии (`snoozedRun`).
- `Features/Focus/FocusDimController.cs:115` `Resolve`, `:153` `Apply`, `:170` `Stop`, `:212` `FullscreenForeground`.
- `Features/Focus/FocusDimController.cs:304` `FocusDimDisplay`, `:350` `FocusDimShade` — окно-затемнение (`WS_EX_LAYERED|TRANSPARENT|NOACTIVATE|TOOLWINDOW`, `SetWindowDisplayAffinity` для скрытия от захвата).
- `Application/FocusDimSettings.cs:45` `FocusDimPolicy` — цвета, альфа, `Classify`, `Wanted`, `PauseReason`.
- `Features/Launch/AppCatalog.cs:20` `ShellWorker.Run` — один STA-поток, семафор: все вызовы оболочки по очереди.
- `Features/Launch/AppCatalog.cs:57` `ValidAppId`, `:58` `Normalize`, `:97` `Scan`.
- `Features/Launch/AppIconCache.cs:40` `Cached`, `:58` `NotificationIcon` (иконки для значков дока).
- `Features/Launch/AppPicker.cs:21` `AppPicker` — окно выбора: виртуализированный список, фильтр по подстроке.
- `Features/Launch/PackageAppIcon.cs` — иконки пакетов MSIX.

**События:**
- `HotCornerController`: `App.SettingsChanged` → `Configure`, `DispatcherTimer` 120 мс (только при включённой функции).
- `FocusDimController`:
  - `App.SettingsChanged` (подписка в `App.cs:291`);
  - `App.Updated` (`RuntimeChange.Countdown`/`Settings`);
  - `SystemEvents.DisplaySettingsChanged` (пересоздать затемнения);
  - WinEvent `0x0003–0x0017`: реагирует на foreground и minimize start/end, хук снимается при «Off»;
  - опрос 400 мс, пока включено вручную или режим «с таймером»;
  - сам поднимает `app.PublishUpdate(RuntimeChange.Countdown)` и `app.ChangeSettings()`.
- Каталог событий не поднимает. Его обновляет `MayDockLibraryMonitor` (2 с / 5 мин).

**Настройки:**
- Углы (`HotCorners.cs:13`):
  - `HotCornersEnabled=false`, `HotCornersPauseInFullscreen=true`;
  - `HotCornerTopLeft="TaskView"`, `TopRight="Library"`, `BottomLeft="None"`, `BottomRight="ShowDesktop"`;
  - `HotCornerDelayMs=400` (0–2000), `HotCornerSize=6` (2–40).
  - Нормализация в `MayDockLibraryPreferences.cs:23`. Правятся в `SettingsMayDock.cs:282`.
- Затемнение (`Application/FocusDimSettings.cs`):
  - `FocusDimEnabled=false`, `FocusDimWithTimer=false`;
  - `FocusDimStrength=55` (10–90), `FocusDimStyle="Black"` (Black/Graphite/Night/Warm/Accent), `FocusDimFadeMs=260` (0–800);
  - `FocusDimAllDisplays=true`, `FocusDimPauseGames=true`, `FocusDimPauseFullscreen=true`, `FocusDimHideFromCapture=false`;
  - хоткей: `FocusDimHotkeyEnabled=true`, `Ctrl+Alt`, `F`.
  - Страница `UI/Settings/SettingsFocusDim.cs:17` `FocusDimSettings`, встроена в «Фокус-сессии» (`SettingsWindow.cs:555`).
- У каталога своих настроек нет. Косвенно влияют `MayDockLibraryAutoRefresh` и `MayDockLibrarySearchAllApps`.

**Зависимости:**
- Углы зовут `DesktopDock.OpenLibrary` и Win-сочетания. Синтетический Win помечен как injected, поэтому `StartKeyHook` его пропускает и Пуск MayBi не открывается ✔ (`StartKeyHook.cs:129`).
- Затемнение зависит от:
  - `app.Session.Focus` (фокус-сессии), `GameForegroundPaused`, `GameBoost`;
  - `CursorController.Accent` (цвет Accent), `HotkeyPolicy.ConflictTarget`.
- Каталог используют док, библиотека, Пуск и настройки. `ShellWorker` к тому же общий с `ResolvePins`, `ResolveSenderTargets` и `WindowsStartShell`.

**Баги, TODO и риски:**
- ✔ Углы и затемнение определяют «полный экран» каждый по-своему (`SHQueryUserNotificationState`, своя проверка прямоугольника), а не через `VisibilityCoordinator`. Поэтому они могут расходиться с островом и доком ≈.
- ✔ Таймер углов опрашивает курсор каждые 120 мс всегда, когда функция включена, даже если курсор стоит. Док такой опрос пропускает (`MayDockCoordinator.WakeTick`).
- ✔ Затемнение: опрос 400 мс продолжается и в паузе (игра, полный экран), если `FocusDimEnabled` (`FocusDimController.cs:100`). В игре это лишняя работа ≈.
- ✔ Монитор затемнения (`FocusDimDisplay.Monitor`) вычисляется один раз при создании. Обновление идёт только через `DisplaySettingsChanged`.
- ✔ `ShellWorker` — один поток на всё. Зависший вызов оболочки (иконка с медленного диска, `ExtendedProperty`) блокирует все остальные: иконки дока, каталог, COM Пуска. Отмена проверяется только до начала работы (`AppCatalog.cs:43`).
- ✔ `AppPicker.Filter` (`AppPicker.cs:48`): строки «No installed apps were found…» и «No installed apps match your search.» не проходят через `Localization.Text`. Если общего авто-перевода нет, в русском интерфейсе они останутся по-английски ≈.
- ≈ `keybd_event` устарел. Если физический Win удерживается во время срабатывания угла, сочетание может смешаться.

[↑ к таблице частей](#parts)

## 4. Общие сервисы ✔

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
## 5. Где менять: указатель задач

Типовые правки и куда идти. Номер части ведёт к её подробному разделу.

**[mp0. Ядро](#mp0)**
- Чтобы добавить новый контроллер или часть → создать его в `App.StartupCore` (вне диагностики, если он меняет Windows), освободить в `App.OnExit`, подписать на `SettingsChanged`.
- Чтобы добавить роль процесса (`--что-то`) → `App.Main`, до `new App()`.
- Чтобы поменять частоту фоновой работы → тик в `App.StartupCore` (`counter%N`).
- Чтобы показать уведомление MayBi → `App.PostNotice(new InternalNotice(kind, …))`.

**[mp1. Настройки (данные)](#mp1)**
- Чтобы добавить настройку → свойство в `*Settings.cs` своей части, `Settings.Normalize`, `PreferenceReset.Categories`, `SettingsUndo.UndoKeys` (если это вид), `CustomizationProfile.cs`, `docs/presets/default-preferences.json`, строки в `UI/Shared/Russian.json`.
- Чтобы поменять значение по умолчанию → код и пресет `default-preferences.json`: новый профиль берёт значение из пресета.
- Чтобы перенести старое значение при обновлении → `ThemePalette.Migrate` или `StoreMigration.cs`.
- Чтобы ключ попадал в пресеты и обмен ссылкой → `CustomizationProfile.cs`, `SettingsPresetFile.cs`.

**[mp2. Окно настроек](#mp2)**
- Чтобы добавить страницу → запись в `SettingsCategories.cs`, ветка в `SettingsWindow.Navigate`, иконки в `SettingsLayout.cs` и `SettingsHorizontalNavigation.cs`, метод страницы в своём файле, ключи сброса в `PreferenceReset.Categories`.
- Чтобы раздел находился поиском → его название в `Sections` страницы (`SettingsCategories.cs`) и индекс `SettingsSearch.BuildSettingsSearchIndex`.
- Чтобы поменять цвета и кисти окна → `SettingsTheme.cs` и `Application/MayFinderAppearance.cs`. Вид v3 — в ветке PR #89.
- Чтобы поменять «Применить» и «Отмена» → `SettingsWindow.CommitSettings`, `DiscardSettingsDraft`, `App.ApplySettingsDraft`.
- Чтобы окно открывалось на последней странице → конструктор `SettingsWindow` (сейчас `Navigate("Home")`).
- Чтобы добавить превью строки → `SettingEffectPreview.cs`, `PreviewSampleHost.cs`. Превью острова берёт код из `IslandPanelPresentation`.
- Чтобы спрятать строку в режиме «Основное» → `SettingsEssentials.cs` `EssentialSetting`.

**[mp3. Остров](#mp3)**

- Чтобы наведение показывало только компактную карточку, а полный плеер открывался по клику → `CompactOverlay.cs` `PreviewActivity` (строка `peekDetailed=…`) и `PeekCarousel.cs` `PromotePeek`/`SelectPeek`. Убрать сброс в `ThemePalette.cs` `Migrate`.
- Чтобы поменять вид мини-плеера в наведении → `PeekCarousel.cs` `ArrangePeekMedia`, `IslandMockupStyle.cs`.
- Чтобы поменять задержки наведения и ухода → `Models.cs` (`HoverDelayMs`), `CompactOverlay.cs:32` (`leaveDelay` 300 мс зашит в код).
- Чтобы добавить карточку наведения → `HoverPagePolicy.Ids`, `ExtraHoverViews.cs` (фабрика), `IslandPanelPresentation.HoverName`.
- Чтобы добавить вкладку панели → `IslandPanelPresentation.PageFor/PageName`, `CompactOverlay.cs` `BuildCompactPage`, `AdaptiveIslandLayout.BodyWidth`.
- Чтобы поменять поджатие → `AutoTuck.cs` `SetTucked`/`AutoTuckPolicy`, решение принимается в `OverlayWindow.cs` `CheckEnvironment`.
- Чтобы поменять баннер уведомления → `NotificationBanner.cs` `ShowNoticeBanner`, длительность в `BannerSeconds`.
- Чтобы поменять OSD громкости → `VolumeIndicatorVisual.cs` (вид), `VolumeIndicatorWindow.cs` `VolumeIndicatorPlacement` (место).
- Чтобы добавить новую настройку острова → свойство в `*Settings.cs`, обе ветки (`OverlayWindow.ApplySettings` и `OverlaySettings.ApplyIncrementalSettings`, плюс сравнение в `OverlaySettingsState.Capture`), ключ в пресете.

**[mp4. Капсулы (MayFinder)](#mp4)**

- Чтобы добавить источник левой капсулы → `MayFinderSlotSettings.Sources/Caption`, `MayFinderWindow.Slot.cs` `RefreshSlot` + `OpenSlot`, `MayFinderRuntimeRefreshPolicy.Slot`.
- Чтобы добавить кнопку в правую капсулу → `MayFinderCapsuleVisual.Right` и `MayFinderWindow.Rebuild` (`sources[...]`), подсветка в `MarkRightCapsule`.
- Чтобы добавить новую панель → `MayFinderPanels.Build` (switch) + `Family`/`parent` в `ShowPanel` + `PanelTitle`.
- Чтобы поменять плитки пункта управления → `MayFinderPanels.Control`.
- Чтобы поменять отступы/место капсул → `MayFinderCapsulePlacement.Place`, `PowerDropPlacement.MayFinderOffset`.
- Чтобы поменять поджатие (порог, анимацию) → `MayFinderHidePolicy` и `ApplyCapsuleTuck`.
- Чтобы поменять цвета стилей → `MayFinderAppearance.Palette`.
- Чтобы поменять размер/положение всплывающей панели → `MayFinderPopupPlacement.Place`, ширина 286 в `ShowPanel`/`PositionPopup`.

**[mp5. Музыка и тексты](#mp5)**

- Чтобы добавить источник текстов → `LyricsProviders.Names` + ветка в `FetchProvider`, строка в `LyricsSourcesControl.cs`.
- Чтобы поменять порядок автопоиска или языки → `LyricsAutomatic.cs` `FindAutomatic`, `LyricsLanguage.Allowed`.
- Чтобы запомнить выбранный источник → новая настройка + присваивание `SelectedSource` в `App.ApplySettings`.
- Чтобы закрытый текст слушался `LyricsEnabled` → `ClosedLyrics.cs` `WantsClosedLyrics`.
- Чтобы поменять вид волны → `LiveActivity.cs` `ActivityVisual.DrawFrame`, `SpectrumPresentation.cs`.
- Чтобы поменять анимацию строки в закрытом виде → `ClosedLyrics.cs` `SetClosedSummary`/`RefreshLyricMarquee`.
- Чтобы добавить часть интерфейса, которую красят цвета трека → `TrackColors.cs` `Surfaces` и `TrackColorPolicy`.
- Чтобы исключить ещё приложения из медиа → `MediaPreviewPolicy.AllowSession`.

**[mp6. Уведомления и загрузки](#mp6)**

- Чтобы добавить новый вид уведомления → `InternalNotifications.Enabled` (+ флаг `Notify*` в `Models.cs`), `NotificationKindFilter` при нужном фильтре, звук в `App.PostNotice`.
- Чтобы поменять доставку → `InternalNotifications.Route` и вызов `windows` в `App.PostNotice`.
- Чтобы поменять время показа и поведение очереди → `Tick`/`Heartbeat`/`Enqueue` (лимит 10).
- Чтобы сделать тихие часы с минутами → `PremiumPreferences.cs` (`QuietStart/End`) и `NotificationPolicy.Quiet`.
- Чтобы поменять «отложить» (15/30 мин) → `NotificationReminders.Snooze`.
- Чтобы изменить размер истории → `HistoryLimit=50`, файл — `NotificationHistoryStorage.SaveHistory`.
- Чтобы добавить источник прогресса → новый `ProgressSource`, цикл `Start` в `ProgressActivities.Configure`, флаг в `ProgressSettings.cs`, текст в `AppProgress.ProgressCompleted`.
- Чтобы поменять частоту опроса чужих уведомлений → `ExternalNotificationWatcher.Pace`.

**[mp7. MayDock](#mp7)**

- Чтобы изменить вид плитки или индикатора → `MayDockWindow.cs` `DockTile` (`:919`, ctor `:961`, `Update`).
- Чтобы изменить меню по ПКМ → `MayDockWindow.ContextMenus.cs` `BuildWindowMenu`/`BuildDockMenu`; цвета и глифы → `MayDockMenuLook.cs` `Tone`/`glyphs`.
- Чтобы изменить правила «когда док виден» → `MayDockSettings.cs` `DockPlacement.NormallyVisible` (`:139`) и `MayDockCoordinator.CheckReveal` (`:344`).
- Чтобы изменить скорость реакции на окна → `MayDockCoordinator` ctor: `debounce`/`refresh`/`wake`.
- Чтобы изменить значки или подпрыгивание → `DockAttention.cs` `Match`/`Counts`, `MayDockCoordinator.Flash`, `MayDockWindow.DockTile.Bounce`.
- Чтобы добавить категорию или поправить классификацию → `MayDockCategorization.cs` `Known()`/`Classify` (+ `Categories`).
- Чтобы добавить новую настройку дока для каждого монитора → свойство в `MayDockSettings.cs` + `IMayDockSurfaceSettings` (`MayDockDisplayProfiles.cs:10`) + профиль + `SettingsMayDock.cs`.
- Чтобы изменить джинн → `DockGenieGeometry.cs` `Slice`/`Ease`, `DockGenieRenderer.Draw`.

**[mp8. MayStage и закреп окон](#mp8)**

- Чтобы изменить вид карточки → `MayStageArrange.cs` `StageLook` + `MayStageWindow.cs` `CardLayout`/`StageCard`.
- Чтобы изменить порядок окон → `MayStageWindow.SetWindows` / `RecentOrder` и `DockAppearancePolicy.StageOrder`.
- Чтобы добавить пункт в меню карточки → `MayStageWindow.WindowMenu` (`:543`).
- Чтобы изменить раскладку окна рядом с полосой → `MayStageArrange.Target`/`FreeArea`.
- Чтобы изменить, когда полоса видна → `DockPlacement.StageNormallyVisible` (`MayDockSettings.cs:148`).
- Чтобы сохранять закрепы между запусками → `WindowPins` (сейчас только `WindowPinPolicy.owned` в памяти) + новая настройка рядом с `WindowPinSettings.cs`.
- Чтобы изменить цвет или толщину подсветки закрепа → `WindowPins.Refresh` / `PinOutline.Follow` (`:164`), `WindowBorderController.PinColor`.
- Чтобы сделать порядок MayStage своим для каждого монитора → свойство в `IMayDockSurfaceSettings` и замена `app.Settings` на `SurfaceSettings`.

**[mp9. Пуск MayBi](#mp9)**

- Чтобы изменить форму или цвет капли → `CornerStartVisual.cs` (`ContentMargin`, `Viewport`, `Color`) и `CornerStartWindow.Paint`.
- Чтобы изменить скорость открытия и закрытия → `CornerStartWindow.Open`/`Collapse` (360/240 мс в `Animate`).
- Чтобы добавить команду MayBi в поиск → `StartUniversalSearch.Commands` + обработчик в `CornerStartResultActions.cs`.
- Чтобы добавить поисковик → `StartWebSearch.Engines`/`Url` (`StartSearchServices.cs:19`).
- Чтобы изменить выдачу файлов → `EverythingSearch.QueryInfo` (`-n 8`, таймаут).
- Чтобы изменить правила клавиши Win → `StartKeyPolicy.Process`; когда хук на паузе → `StartKeyPolicy.SuspendFor`.
- Чтобы изменить действия питания или откат → `StartPower.Execute`/`Flags`, `StartPowerQuick.UndoSeconds`.
- Чтобы изменить частоту и сценарии Spark-прогулки → `CornerStartWindow.ExpeditionTick` (900/360 с, 45/20 мин) и `StartExpeditionChoreography`.
- Чтобы добавить настройку Пуска → `CornerStartSettings.cs` + `NormalizeStartMenu` + страница `SettingsStartMenu*.cs`.

**[mp10. Виджеты и мониторинг](#mp10)**

- Чтобы добавить новый блок виджета → `CustomWidgetCatalog.Blocks` (+`Demand`, `IsHero`), `CustomWidgetWindow.DisplayValue/MetricValue`, вид в `CustomWidgetCard`.
- Чтобы добавить действие по клику → `CustomWidgetCatalog.Actions` и обработчик `open` в `CustomWidgetWindow.Build`.
- Чтобы поменять стили/размеры → `WidgetPresentation` (`CustomStyles`, `Sizes`, `DesktopWidth`).
- Чтобы поменять правила скрытия → `CustomWidgetVisibility.HiddenReason` и `CustomWidgetWindow.Evaluate`.
- Чтобы поменять лимиты (12 карточек, 4 блока) → `NormalizeCustomWidgets`/`NormalizeBlocks` и проверка в `WidgetBuilderPage`.
- Чтобы добавить плитку быстрого доступа → `QuickAccessCatalog.TileIds` (или новый инструмент в `MayBiTools.Entries`).
- Чтобы добавить булавку на Главную → новая запись в `HomePinRegistry.All`.
- Чтобы добавить новую метрику → `MonitoringStream` (+бит), `MonitoringSchedule`, `MayFinderWidgets.Refresh` (сбор), `MonitoringSampleCache`, `Render`, `MayFinderEdgeDemand`.
- Чтобы поменять частоту → `MonitoringPolicy.Seconds/Interval` и умолчания в `MonitoringPerformanceSettings.cs`.
- Чтобы поменять вид панели метрики → `MayFinderWidgetsDetail*.cs` (`RenderMetricDetail`), хаб — `MayFinderWidgetsHub.cs`.
- Чтобы поменять вид булавок → `MayFinderEdgeMonitoring.cs` `BuildPins`/`PinPreview`, меню — `.Settings.cs`/`.MenuVisuals.cs`.
- Чтобы исправить строки → `MayFinderWidgets.Value/ShortLabel/Label` через `Localization.Text`.
- Чтобы перевести панель острова на общий кэш → `SystemMonitorOverlay.UpdateSystemMonitor` читать `App.FinderWidgets.LatestMonitoringSnapshot`.
- Чтобы изменить работу службы счётчиков → `NetworkCounterServiceHost.RunLoop`, права — `NetworkCounterProtection`.

**[mp11. Обои](#mp11)**

- Чтобы изменить причины паузы → `WallpaperController.cs` `Tick`/`PauseForPolicy` (`:674`).
- Чтобы добавить тип обоев → `WallpaperLibraryService.Kind`, `IWallpaperDesktop` + `WallpaperDesktop.Create*`, ветка в `OpenVideo`.
- Чтобы поменять вид «живого экрана блокировки» (часы, подсказка) → `LiveLockScreen.cs` `CreateWindow`.
- Чтобы менять число попыток или задержки восстановления → `WallpaperController.RecoveryDelays`, `StallLimit`, `HandoffLimit` (`:41-44`).
- Чтобы поменять варианты ротации → `Settings.WallpaperRotateChoices`, `WallpaperRotationPolicy.Pool/Next`.
- Чтобы изменить формат общей памяти экрана блокировки → `LockScreenFeed.cs` (константы смещений) и одновременно `native/LockScreenMod`.
- Чтобы линза/тинт видели живые обои → `WallpaperTint.Refresh` и `LiquidGlass.For` брать кадр из `WallpaperController.LibraryBackdrop`.
- Новая настройка → `WallpaperSettings.cs` + `NormalizeWallpapers`, `PreferenceReset` («Wallpapers»), `SettingsUndo`, `default-preferences.json`, `Russian.json`.

**[mp12. Эффекты](#mp12)**

- Чтобы добавить вид частиц → `DesktopEffectLayer.Draws`, `Travel`, `Draw`, `Settings.DesktopEffectKinds`.
- Чтобы поменять сезоны/погоду → `DesktopEffectPolicy.Season/Weather`.
- Чтобы добавить стиль мягких окон → `WindowMotionStyles.All` + ветка в `WindowMotionEngine`.
- Чтобы добавить форму/палитру курсора → `CursorArt.Shapes/Palettes`; восстановление при удалении → `CursorScheme.Restore` из установщика.
- Чтобы добавить пресет шлейфа → `CursorTrailPresets.All`.
- Чтобы добавить пресет свечения → `FrameGlowPresets.All`; тайминги паузы → `FrameGlowController.CheckPolicy`.
- Чтобы добавить звуковой набор или событие → `UiSoundPacks.All`, `UiSoundEvents`, `UiSoundSynth.Render`.

**[mp13. Интеграция с Windows](#mp13)**

- Чтобы изменить клавишу/модификаторы скрытия панелей → `WindowsShellSettings.cs` `NormalizeWindowsShell`, `WindowsShellHotkeyPolicy`.
- Чтобы не прятать панели сразу при включении → `WindowsShellController.Configure` (убрать `SetHidden(true)` на `:65`).
- Чтобы добавить файловый менеджер → `ExplorerShellCommand.NormalizeProvider/ProviderProcess`, `ExplorerLaunch.IsProviderAvailable`.
- Чтобы расширить список перехватываемых ассоциаций → `ExplorerRoutingTransaction.CommandPaths`.
- Чтобы поддержать новую сборку Windows для стиля Проводника → `ExplorerStyleController` проверка на `:299` + нативный `tools/explorer-system-style`.
- Чтобы поменять пункты меню рабочего стола → `DesktopContextMenu.cs`, `DesktopContextMenuCommands.cs`.
- Чтобы поменять темы «Выполнить»/«Параметров» → `NativeRunDialogSettings.cs`, `NativeSettingsStylerSettings.cs` + `tools/native-run-dialog`, `tools/native-settings-styler`.
- Чтобы поменять раскладку Steam-папки → `SteamExplorerLibrary.cs`, `SteamExplorerIntegratedLibrary.cs`, `SteamExplorerRegistration.BuildPlan`.

**[mp14. Игровой режим и режимы](#mp14)**

- Чтобы переименовать в «Принудительное скрытие» → строки в `MayBiTools.Modes.cs` `ModeVideoPage`/`ModeFeatureEntries`, `SettingsInteractionFeatures.cs:18`, `SettingsIllustrations.cs:33`, `SettingsTileArt.cs:60`, `GeneralSettingsPreview.cs:27,44,569`, плюс `UI/Shared/Russian.json`.
- Чтобы изменить, что именно прячется → `FullscreenSurfaceVisibility.Register` у нужного окна.
- Чтобы изменить зону и задержки появления у края → `FullscreenWakePolicy.Zone` и `TrackPointer` (160/450 мс).
- Чтобы изменить задержки старта и конца игры → поля `settle`/`leave` в `GameBoostRuntime` (`GameBoost.cs:201`).
- Чтобы добавить новый «буст» → свойство в `GameBoostSettings.cs`, шаг в `GameBoost.Begin` с записью в журнал, откат в `Restore`, строка в `SettingsGameBoost.GameBoostGroups`.
- Чтобы изменить распознавание игр → `ForegroundGamePolicy.Reason` и наборы `NotGames`/`Launchers`/`KnownGames`.
- Чтобы изменить, что ставится на паузу → `App.SetGameForegroundPaused`.
- Чтобы добавить действие правила → `LocalModeRule.Normalize`, `LocalRulePolicy.Valid`, `switch` в `EvaluateModeRules`, выбор в `ModeRulesPage`.

**[mp15. Инструменты](#mp15)**

- Чтобы изменить вид страницы записи → `MayBiTools.Capture.cs` `RecordingPage`.
- Чтобы изменить параметры кодека и битрейта → `ScreenRecordingService.CreateOptions` и выбор в `ExpandedRecordingOptions`.
- Чтобы добавить горячую клавишу записи или скриншота → новый вызов `StartRecording`/`ScreenshotPage` из системы горячих клавиш острова (сейчас нет).
- Чтобы изменить отсчёт → цикл в `StartRecording` (236) и выбор в `SettingsCaptureTools`.
- Чтобы изменить предупреждение о месте → `RecordingSpaceTracker.Observe`, `SampleRecordingSpace`.
- Чтобы изменить редактор скриншотов → `ScreenshotEditorWindow`, `ScreenshotImage.Render`.
- Чтобы изменить выбор области → `CaptureRegionPicker.RegionWindow.Draw`.
- Чтобы изменить перевод → `OcrTranslationPanel`, `CaptureTranslationService.Translate`.
- Чтобы добавить инструмент → кортеж в `allEntries` (`MayBiTools.cs:132`), ветку в `Page` (129) или в нужный `*Page(id)`, строку в `Russian.json`.
- Чтобы изменить вид медиатеки → кисти и `BuildTop`/`RenderLibrary` в `MediaWorkspaceWindow.cs`.
- Чтобы добавить формат → `LocalMediaRegistration.SupportedExtensions`, `MediaLibraryCatalog.VideoExtensions`, `LocalAudioQueue.Extensions`.
- Чтобы изменить экспорт видео → `MediaTimelineRenderedExport`, `MediaTransitionExport`.
- Чтобы изменить приглушение → `DuckingPolicy.Step`, интервал в `MusicDuckingService.Configure`.
- Чтобы изменить срок ссылки и страницы для телефона → `PhoneTransferPages.cs`, `PhoneFileTransfer`.
- Чтобы изменить песочницу → `SandboxDesign.Build`/`Shape`, страница `SettingsSandbox.cs`.
- Чтобы изменить таймеры → `NamedTimerSchedule`, `CountdownView.cs`, `NamedTimersView.cs`.

**[mp16. May Ai и Spark](#mp16)**

- Чтобы изменить имя и подсказку модели → строки `context` и `instructions` в `AssistantRuntime.Send`/`LocalReply`, значение по умолчанию `AssistantOptions.Instructions`.
- Чтобы добавить протокол провайдера → `AssistantTransport` (маршрут 112, тело 346, разбор ответа 368), список в `AssistantProviderCatalog.cs`.
- Чтобы разрешить провайдеров в локальной сети → `AssistantTransport.ValidateEndpoint` и `CreateHandler`.
- Чтобы изменить вид чата → `AssistantView.cs`, `AssistantChatPresentation.cs`, `AssistantTheme.xaml`.
- Чтобы добавить реакцию питомца → значение в `PetCue`, вызов `App.PetEvent`, правило в `PetReactionPolicy`, рисунок в `AssistantOrb.Spark.cs`/`DesktopScenes.cs`/`PetSceneEngine.SceneFrame`.
- Чтобы изменить частоту реакций → `PetReactionPolicy.Accept`, значения по умолчанию в `PetReactionPolicy.cs:7–10`.
- Чтобы добавить аксессуар Spark → `SparkAccessories.cs` (Ids, When), `SparkAccessoryArt*.cs`.
- Чтобы изменить прогулку Spark → `IslandSparkWalk.cs` `RenderIslandSparkWalk`.

**[mp17. Стекло и темы](#mp17)**

- Чтобы поменять цвета стекла/тёмной/светлой поверхности → `Motion/SurfaceMaterial.cs` (статические кисти) и `MayFinderAppearance.Palette`.
- Чтобы добавить палитру стекла → `GlassTransparency.NormalizePalette` + `Tone`.
- Чтобы изменить силу или форму линзы → `LiquidGlass.Bend`, `LensShape`, `DrawRim`; частоту проверки перекрытия → `Track` (900 мс).
- Чтобы линза брала живые обои → `LiquidGlass.For` (источник `Backdrop`).
- Чтобы добавить скин острова → `IslandSkins.Ids/Captions/Descriptions`, `Base`, `Paint`.
- Чтобы добавить поверхность с отдельным акцентом → `ThemeSurface` enum + `ThemePalette.IsSurfaceName` + строка в `SettingsColors.SurfaceRow`.
- Чтобы изменить скорость анимаций или лимиты FPS → `Motion.Configure`, `OverlayWindow.FrameLimitFor`.
- Чтобы элемент правильно перекрашивался в Light → поставить `ThemeInk.SetTone(root, Tone.Light)` или `Tone.Fixed`, кисть задавать локально.

**[mp18. Сборка и выпуск](#mp18)**
- Чтобы снимать в CI новую часть → workflow по образцу `lens-previews.yml` и флаг `--*-preview-only` в `Diagnostics/Diagnostics.cs`.
- Чтобы добавить тест → `Tests/<Тема>Tests.cs` и вызов в `Tests/SelfTests.cs`.
- Чтобы выпустить версию → номер в `MayBi.csproj`, тег `vX.Y.Z` (`docs/maybi-releases.md`).
- Чтобы обновить указатели карты → `python3 tools/codebase-index.py src docs/CODEBASE_INDEX.md` и `python3 tools/settings-keys.py src/MayBi docs/SETTINGS_KEYS.md`.

**[mp19. Погода](#mp19)**

- Чтобы города приходили на языке интерфейса → `WeatherService.Search`: подставить `language=` по `Localization`.
- Чтобы поменять частоту обновления → `WeatherSchedule.Fresh/Background/Stale`.
- Чтобы поменять вид карточки наведения → `WeatherSummary.cs` (compact) и `ExtraHoverViews.cs` `WeatherGlance`.
- Чтобы поменять полную страницу → `WeatherView.cs` `RenderCurrent`/`RenderHours`/`RenderDays`.
- Чтобы добавить поле прогноза (УФ, давление) → URL в `Download`, разбор в `Parse`, поле в `WeatherSnapshot`/`WeatherHour`.
- Чтобы новое место показа считало погоду «используемой» → `WeatherRefresh.cs` `WeatherInUse`.
- Чтобы поменять картинки погоды → `WeatherArtwork.ConditionAsset`, `WeatherAtmosphere`.

**[mp20. Точка приватности](#mp20)**

- Чтобы остановить опрос, пока остров не виден → `PrivacyDot.cs` `ConfigurePrivacy` + подписка на `IsVisibleChanged` / `SetGameVisualPause`.
- Чтобы показывать точку и в наведении или панели → перенести `privacyDots` из `header` в `visuals` (`InitializePrivacyDot`) или дублировать в `peekPanel`.
- Чтобы поменять цвета и форму → `PrivacyDotPolicy.ColorFor`, `ShowDevices.Dot`.
- Чтобы поменять частоту → `privacyTimer.Interval` (`PrivacyDot.cs:18`).
- Чтобы добавить устройство (например, геолокацию) → `DeviceSamples` (`ConsentStore\location`) + флаг в `DeviceUsage`/`DeviceUser`.
- Чтобы добавить настройку → `PrivacyDotSettings.cs`, ключ в пресете, переключатель в `SettingsLayoutPage.cs` (`editors[...]`).

**[mp21. Трей](#mp21)**

- Чтобы добавить или убрать пункт → `CreateTrayMenu`: `Command(...)` или `menu.CreateGroup(...)`, плюс строка в `Russian.json`.
- Чтобы пункты обновлялись при смене языка → пересоздавать `tray.ContextMenuStrip` в обработчике `App.SettingsChanged` (освободить старое меню, как в `App.cs:660`).
- Чтобы изменить цвета → `TrayMenuRenderer.Colors` (Dark/Light/GlassColors).
- Чтобы изменить скругление и отступы → `OnRenderMenuItemBackground` (радиус 9/4), `CreateItem` (Padding).
- Чтобы добавить переключатель с галочкой (например, «Принудительное скрытие») → `ToolStripMenuItem.Checked`, обновлять в `menu.Opening` так же, как `RefreshWake`.

**[mp22. Горячие углы, затемнение, каталог приложений](#mp22)**

- Чтобы добавить действие углу → `HotCornerPolicy.Actions` + `case` в `HotCornerController.Run` + подпись в `SettingsMayDock.cs:285`.
- Чтобы изменить размер зоны или задержку → `HotCornerPolicy.Normalize` (границы) и значения по умолчанию в `HotCorners.cs:13`.
- Чтобы перевести углы на общие правила полного экрана → `HotCornerController.Busy` → `VisibilityCoordinator.For(app).Current`.
- Чтобы добавить цвет затемнения → `Settings.FocusDimStyles` + `FocusDimPolicy.ShadeColor`/`StyleTitles`.
- Чтобы изменить, какое окно остаётся светлым → `FocusDimController.Resolve` и `FocusDimPolicy.Classify`.
- Чтобы изменить плавность → `FocusDimDisplay.Show` / `FocusDimShade.FadeTo`.
- Чтобы добавить источник приложений в каталог → `WindowsAppCatalog.ShortcutSources`/`DiscoverAsync` (и `MayDockLibraryMonitor` подхватит те же папки).
- Чтобы изменить кэш иконок → `AppIconCache.Cached` (256, `NegativeTtlMs`).
- Чтобы завести общий кэш каталога для дока, Пуска и выбора приложений → новый сервис в `Features/Launch` вместо трёх `new WindowsAppCatalog()`.

## 6. «Что есть / как работает» простыми словами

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
- **Настройки:** черновик с «Применить» и «Отмена», поиск, отмена последнего, сброс по странице, режим «Основное / Всё», пресеты (файл `.maybi-preset`, резервная копия `.maybi-backup`, ссылка `maybi://`, расписание), закрепы на Главной (до 8), масштаб 65–150 %, защита ползунков от случайного колеса, вопрос «Отбросить?» при закрытии. Есть. Вид v3 пока только в черновых PR.
- **Нет в коде:** «Принудительное скрытие» (есть под именем «Режим кино»); синхронизация календаря; сохранение закрепов окон и таймера выключения после перезапуска; колесо для чисел (У2); открытие окна настроек на последней странице; запоминание выбранного источника текста песни.

---
- **Уже есть, хотя похоже на новые идеи плана:** меню MayBi по правой кнопке на столе (`DesktopContextMenuHost`), горячие углы, группы и разделители в доке (`MayDockAppGroups`, `MayDockSegmented`), индикаторы запущенных (`MayDockIndicator*`), превью окон при наведении на док, подпрыгивание значка, полка файлов на острове (`DragShelf`), заряд наушников и мыши в правой капсуле, свой профиль дока на каждом мониторе, избранные обои в ротации, средний цвет обоев (`WallpaperTint`), материал окна настроек (`SettingsMaterial`), звуки интерфейса во всех окнах MayBi, просмотрщик фото и видео.

## 7. Известные проблемы и долги (сводно)

Самое важное. Полный список с номерами строк — в блоке «Баги, TODO и риски» каждой части.

1. **Наведение на остров** сразу открывает полный мини-плеер. `ThemePalette.Migrate` ставит `TwoStageHover=false`, а `CompactOverlay.PreviewActivity` тогда сразу включает подробный вид. Это расходится с решением «полный плеер по клику». [mp3](#mp3)
2. **«Принудительное скрытие»** в коде пока называется «Cinema mode» / «Режим кино» (`VideoModeEnabled`, `VideoHideSurfaces`, страница инструмента `tools-video`). Пока режим включён, MayBi держит фоновую работу на паузе даже без полноэкранного окна. [mp14](#mp14)
3. **Капля таймера выключения** в обычной работе не показывается: `PowerCountdownDrop.SyncPowerCountdown` закрывает её, когда существует `app.Tools`. [mp3](#mp3)
4. **Текст песни в закрытом острове** грузится в обход выключателя `LyricsEnabled` (`ClosedLyrics.cs`). Выбранный источник текста не запоминается после перезапуска. [mp5](#mp5)
5. **Запись мимо черновика:** часть правок сразу пишется через `App.ChangeSettings`, без «Применить». Это закрепы дока, карточки виджетов, опции записи экрана, галочки экрана блокировки, кнопка текста песни. Открытое окно настроек при этом может держать устаревший черновик. [mp1](#mp1)
6. **Мёртвый код:** WinEvent-хуки в `UI/Island/EnvironmentWatch.cs` и `Features/MayFinder/MayFinderSmartHide.cs`, таймер `liveTick` в `LiveActivity.cs`. Всё это давно заменил `VisibilityCoordinator`. [mp3](#mp3), [mp4](#mp4)
7. **Уведомления:** `App.Notify` всегда шлёт вид `failure`, поэтому обычные сообщения выключаются вместе с ошибками. Доставка «Windows» — это пузырь значка трея, а не настоящий тост. Тихие часы задаются только целыми часами. [mp6](#mp6)
8. **Цвета спорят между собой:** тема, стиль острова, палитра стекла, акценты поверхностей, цвета трека, оттенок обоев. Линза и `WallpaperTint` знают только картинку рабочего стола Windows, а не видео и сцены MayBi. Имя `MayFinderStyle` на деле означает тему всего приложения. [mp17](#mp17)
9. **Хрупкие привязки к Windows:**
   - стиль Проводника работает только на сборке 26300 / UBR 9974;
   - разбор трея привязан к той же сборке;
   - перехват Win держится на недокументированном COM;
   - DLL внедряются в explorer.exe, SystemSettings.exe и LogonUI.
   [mp13](#mp13), [mp4](#mp4), [mp9](#mp9), [mp11](#mp11)
10. **Опросы по таймеру:**
    - точка приватности — раз в 1,5 с, даже когда остров скрыт;
    - горячие углы — раз в 120 мс;
    - затемнение — раз в 400 мс, даже в паузе;
    - `EnumWindows` обоев — раз в 1 с;
    - текст песни в закрытом острове — раз в 40 мс;
    - экран под полноэкранным окном — раз в 80 мс.
11. **Состояния только в памяти:** закрепы окон, таймер выключения, выбранный источник текста песни.
12. **Игровой режим:** `GameBoostRuntime.Dispose` не отписывается от событий. Остановка служб может держать интерфейс до 10 с. Пункты, которым нужен админ, тихо пропускаются. `GamingMode` в меню режима не смотрит на `GameBoostEnabled`. [mp14](#mp14)
13. **Запись экрана:** выход во время записи держит интерфейс до 35 с. Число секунд обратного отсчёта не используется (всегда 3 с). [mp15](#mp15)
14. **Мимо локализации:**
    - русские строки зашиты в `MayFinderWidgets.cs`;
    - английские — в `AppPicker.cs` и `Services.cs`;
    - города погоды приходят по-английски;
    - «Hemat» и «Maksimal» в данных режимов;
    - часы виджетов форматируются по языку Windows, а не MayBi.
15. **Крупные partial-классы и плотный код** (`OverlayWindow`, `SettingsWindow`, `MayDockWindow`, `MayDockLibraryWindow`, `LocalMiniPlayerWindow` с конструктором ≈1200 строк). Много пустых `catch` и `async void` в Dock, Start, MayFinder и Launch.
16. **May Ai:**
    - в подсказке модели написано «Your name is MayBi»;
    - Ollama и LM Studio на другом ПК в сети не подключить;
    - мост виджетов не закрывается при выключении ИИ;
    - User-Agent загрузчика речи зашит как старая версия.
    [mp16](#mp16)
17. **Курсоры** остаются в реестре после выхода и удаления MayBi. Деинсталлятор их не возвращает. [mp12](#mp12)
18. **Старые имена:** инструменты `naby_*` для Hermes/MCP и файл `naby-local-asr.py`.
19. **Поправка к прошлой версии карты:** `PaxKey` и `MusixmatchKey` в `LyricsProviders.cs` — не ключи API, а имена ячеек в хранилище, куда пользователь вводит свой ключ.
