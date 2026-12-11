# MayBi

Персональная версия приложения для Windows на основе [BillyNabil/nabyscape](https://github.com/BillyNabil/nabyscape), исходная версия 2.26.1. Авторские права и лицензия MIT сохранены в [LICENSE](LICENSE); сторонние лицензии — в [licenses](licenses/).

- Переносимая сборка: `artifacts/MayBi.exe`. Установщик: `artifacts/MayBi-win-x64-Setup.exe`.
- Русский интерфейс: Настройки → Приложение → Язык и специальные возможности. После сохранения языка перезапустите MayBi. Также доступны English, Español и Bahasa Indonesia.
- Добавленные интеграции ChatGPT и Codex, встроенный браузер, чат Luna и управление голосом питомца удалены. Секундомер восстановлен. Питомцем ChatGPT можно пользоваться самостоятельно.
- Исходный настраиваемый ИИ-помощник приложения сохранён; он независим от подписки ChatGPT.
- Настройки и данные: `%LOCALAPPDATA%\MayBi`; ключи исходного помощника: `MayBi/Assistant/*` в хранилище учётных данных Windows.
- Профили, автозапуск и установка NabyScape/LumaIsland не используются и не переносятся автоматически.
- Настройки → Обновления показывает версии и изменения из [MayBi-Releases](https://github.com/dimoniktopik229-web/MayBi-Releases/releases). Здесь можно скачать проверенный установщик и настроить автоматическую установку.
- Сборка и проверки: `./build.ps1`. Требуется .NET SDK из `global.json`; скрипт также находит пользовательский SDK в `%USERPROFILE%\.dotnet`.

Пуск MayBi — отдельная чёрная капля в углу рабочей области. Настройки → Пуск MayBi: включение, выбор угла, экрана и маленьких приколов. Наведение запускает подмигивание, нажатие раскрывает меню, Esc или нажатие снаружи сворачивает его. Внутри — приветствие по времени суток, раздел «Последнее» с недавними установками, загрузками и файлами, инструменты, поиск и компактная панель системных кнопок. Нажатие на мордочку показывает короткие реплики; при наведении капля подмигивает, моргает или наклоняется. Дополнительные реакции отключаются параметром «Маленькие приколы». Режим уменьшения движения отключает анимацию. Win открывает/закрывает MayBi, Ctrl+Win напрямую открывает системное меню Пуска через оболочку Windows. Остальные сочетания Win передаются системе. Это можно отключить в настройках Пуска. Справа доступны перелистываемые панели телефона и уведомлений с зазором 4 DIP. Карточка телефона показывается только при подтверждённом подключении; изображение устройства берётся из локальной карточки «Связи с телефоном», а состояние подключения не зависит от зеркалирования. Нажатие открывает зеркалирование; существующий сеанс активируется повторно. Панели переключаются стрелками, боковым свайпом, горизонтальным колесом или Shift+колесом. На узком экране боковая панель скрыта. Системные уведомления требуют включения источника и разрешения Windows.

Поиск находит установленные приложения и ярлыки, предлагает веб-поиск через выбранный браузер и поисковик, а также запрашивает файлы у запущенного Everything. Enter открывает первый результат, Ctrl+Enter запускает веб-поиск. Браузеры и Everything.exe выбираются в настройках Пуска. Включён официальный ES 1.1.0.38 (x64/ARM64), лицензия: licenses/EVERYTHING-ES-LICENSE.txt.

Код приложения: `src/MayBi/MayBi.csproj`. Решение: `MayBi.slnx`. Русский словарь встроен в приложение; перевод не требует доступа к сети. Пользовательские заметки, названия файлов, идентификаторы моделей и значения настроек не переводятся.

Ниже сохранено исходное описание NabyScape для справки. Его ссылки на выпуски относятся к оригинальному приложению.

---

<p align="center"><a href="https://nabyscape.vercel.app/"><img src="Assets/showcase/readme-web3-cover.jpg" width="100%" alt="NabyScape: a black and chrome May Ai companion, lime accents and a compact Windows dock."></a></p>

<p align="center"><a href="https://github.com/BillyNabil/nabyscape/releases/latest"><strong>Download for Windows ↗</strong></a> &nbsp; · &nbsp; <a href="https://nabyscape.vercel.app/">Website</a> &nbsp; · &nbsp; <a href="docs/guide.md">User guide</a> &nbsp; · &nbsp; <a href="LICENSE">MIT licensed</a></p>

NabyScape brings music controls, everyday tools and an optional AI companion into one configurable island for Windows.

**Current release: [2.26.1](https://github.com/BillyNabil/nabyscape/releases/tag/v2.26.1).** Windows 10/11 packages are available for x64 and ARM64. Explore the [live website](https://nabyscape.vercel.app/), [release notes](docs/releases/v2.26.1.md) or [website source](website/).

## Your music, within reach

<p align="center"><a href="https://nabyscape.vercel.app/#experience"><img src="Assets/showcase/readme-web3-states.jpg" width="100%" alt="NabyScape in its closed, hover and open states, illustrated with the current web player."></a><br><sub>Illustrative dock states. Original artwork. <a href="https://nabyscape.vercel.app/#experience">Try the interactive demo ↗</a></sub></p>

Choose **Waveform**, **Live lyrics**, **Song title** or **None** for the closed dock. Long lyric lines become readable phrases with gentle crossfades. Live lyrics automatically uses the waveform when lyrics are unavailable, before the first line, or during timestamped instrumental/blank sections, then returns to the next vocal line. Hover keeps the familiar artwork, playback and volume controls. None leaves your music playing while the dock shows idle or your timer.

Playback, seeking, media-source selection, output switching and an app mixer use Windows media/audio support. Automatic lyrics match track title, artist and duration across LRCLIB, BiniLyrics, BetterLyrics and LyricsPlus, skipping detected languages outside English, Japanese and Korean. The compact Lyrics menu also offers 14 manual sources, local LRC import and Original/Japanese Romaji display. Romaji conversion works offline in a short-lived process; generated kanji readings can differ from sung readings. Spotify, YouTube Music and Apple Music sessions can use the same lookup when their player supplies usable metadata and timing. Coverage and sync vary; a compatible session is not a guarantee that a song has lyrics. Import a timed `.lrc` file when needed. No private music-service lyrics API is scraped.

Cover-inspired ambience supports a single color, a blend or your own palette. Tune direction, softness, spread and measured audio response. Idle, None and tucked states stay quiet and black. Reduce Motion is respected.

## Keep the useful things close

<p align="center"><img src="Assets/showcase/readme-web3-tools.jpg" width="100%" alt="Actual NabyScape focus and local notes panels, composed on a dark background."><br><sub>Actual v2.10 app captures · isolated sample content</sub></p>

Timer, work and break sessions, and a separate stopwatch retain their timing through restart and sleep. Weather shows a compact forecast for a city you choose; no location permission is requested.

Notes, Tasks, File shelf, Clipboard, Calendar, Keep awake and Clean links have their own places. Drag widgets into your order. Shelf keeps references to originals. Notes and tasks stay local; clipboard history has its own on/off control and follows your chosen setup.

Clock, battery and system panels are available where Windows and hardware support them. Drag the dock, type a pixel or percentage position, center it, or follow your cursor smoothly between monitors. Closed, hover and open dimensions remain independent.

## Meet May Ai

Connect an API provider, a local compatible server or your own **Hermes Agent**. May Ai handles chat, attachments and optional voice; Hermes manages its agent tools and permissions. API access is not bundled.

- **Chat:** formatted replies, image paste, image/video/PDF attachments and compatible image replies. Capabilities depend on the provider/model.
- **Voice:** realtime providers, automatic local speech packs, external ASR/TTS services or imported model files. Hardware suggestions help choose a pack; install it explicitly, then use it.
- **Hands-free:** optional local wake-word detection. End conversation resumes wake listening when enabled; explicit Stop pauses it.
- **Context:** choose a window or display to share. Screen and microphone access are explicit choices.
- **Connections:** save a provider, load or paste a model ID, and check the connection. API keys stay in Windows Credential Manager.

[AI setup](docs/assistant.md) · [Hermes connection guide](docs/hermes.md) · [Local speech models](docs/local-voice.md)

## Make yourself at home

New-user setup offers **Music / Productivity / AI / Custom**, followed by dock position and widget choices. Skip it or reopen it from **Start here**. Choosing a preset never enables microphone listening, clipboard capture or model downloads.

Settings opens with the essentials of each page; **Show all settings** reveals every option and its help text, and search reaches any setting directly. **Start here** begins with plain tasks such as *Change the look* or *Auto-hide the dock*, then shows which features are Ready or Need setup. **Undo** restores the last saved appearance, layout or widget batch within the Settings window; it does not roll back content, credentials or background permissions.

<p align="center"><img src="Assets/showcase/settings-home-current.png" width="100%" alt="2.26 Settings: Start here with the welcome card, common tasks and icon navigation, captured from an isolated profile"></p>

**Widgets & tools → Feature usage** offers Essentials or Custom and explicit music-integration/download-watcher switches. Hidden pages reduce work, shared audio resources are released when unused, and weather requests cancel after their last consumer leaves. Animation quality follows your existing motion settings. Resource use still depends on active features, hardware and local AI models; there is no fixed RAM guarantee.

The dock runs in one WPF application process, with lazy preview construction and a shallower retained character transform tree. Activity Satellite and the Activities routine builder have been removed; regular shortcuts, Timer/Focus and Keep awake remain. [Runtime changes and measured limits](docs/wpf-performance.md).

## Install & update

[**Open the latest published release →**](https://github.com/BillyNabil/nabyscape/releases/latest)

| Your PC | Installer for Windows 10 / 11 | Portable |
| --- | --- | --- |
| Intel or AMD 64-bit | [Download x64 Setup](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/NabyScape-win-x64-Setup.exe) | [x64 ZIP](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/NabyScape-win-x64-Portable.zip) |
| Windows on ARM | [Download ARM64 Setup](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/NabyScape-win-arm64-Setup.exe) | [ARM64 ZIP](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/NabyScape-win-arm64-Portable.zip) |

The same architecture-specific package targets Windows 10 build 19041 or later and Windows 11; no separate Windows 10 installer is needed. Windows 10 22H2 is recommended over older Windows 10 builds. OS/.NET support follows Microsoft's lifecycle. Windows 11 x64 is locally exercised; physical Windows 10 and native ARM64 execution have not been validated. Native local speech compatibility is separate: managed speech packs require an x64 process with AVX2/FMA; ARM64 can use compatible external speech servers or providers.

New in 2.26.1: alerts appear on the dock as a compact banner with the sender's round icon, a test-notification button, and a notification center that follows your panel size. 2.26 brought a redesigned Settings window that opens with the essentials (Show all settings reveals everything), plain-language tasks on Start here, a notification center behind a bell in the island panel, optional alerts from other apps such as Claude or Telegram, and fixes for drop-downs that hang outside the panel and for tucking above maximized apps. 2.25 added 14 lyrics providers, offline Japanese Romaji, language filtering and a Power plan widget.

The .NET runtime is bundled. Installers are unsigned and install for the current Windows user. [SHA-256 checksums](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/SHA256SUMS) · [Dependency notices](https://github.com/BillyNabil/nabyscape/releases/download/v2.26.1/NabyScape-Notices.zip).

New installs use the Daily Notch appearance. Upgrades preserve preferences and content. The recommended setup follows the selected daily preferences, including live lyrics, clipboard history, download alerts, startup and May Ai. Automatic update checks are on; update downloads follow the snapshot and are off by default. Installation/restart remains explicit. Each feature has its own control. Quit from the tray to exit.

## Your desktop, your data

Notes, tasks, settings and shelf references stay in your Windows profile. Turning clipboard history off clears its stored history. Optional AI, lyrics, weather and update checks contact their configured services. Alerts from other apps are read from Windows only after you turn on **Settings → Notifications → Other apps**, and are kept in memory for the current session. Local speech uses additional RAM/VRAM beyond the dock itself.

[Privacy & compatibility](docs/guide.md#compatibility-and-privacy) · [Production foundations and limits](docs/production-foundations.md)

## See it in motion

[Watch the 29-second app tour →](https://github.com/BillyNabil/nabyscape/releases/download/v2.10.0/NabyScape-demo.mp4) · Silent · v2.10 recording

The film and Focus/Notes captures document the actual **v2.10** app. The dock-state scene is a web illustration; the Settings image is a fresh **2.26** capture. The chrome May Ai is original brand artwork. [Capture provenance](docs/showcase.md) · [Current verification](docs/releases/v2.26.1-verification.md) · [Visual sources](docs/readme-web3-refresh.md).

Подключение телефона и его изображение читаются из локальной карточки «Связи с телефоном» для Windows Start (`LocalState/StartMenu/StartMenuCompanion.json`). Открытое окно зеркалирования для показа панели не требуется. Нажатие на изображение запускает команду экрана телефона из этой карточки; при недоступности карточки используется прежний резервный способ. Содержимое сообщений и уведомлений из карточки не импортируется.

## Build & verify

Use the .NET 10 SDK with Windows desktop support:

```powershell
# Compile, run logic tests, and validate Settings scene coverage
./build.ps1 -OutputDirectory artifacts

# Isolated UI diagnostics; keep personal profiles untouched
./artifacts/NabyScape.exe --diagnostics ./outputs/ui --isolated-diagnostics

# Static website integrity
node tools/check-website.mjs
```

[Build workflow](.github/workflows/windows.yml) · [Source](https://github.com/BillyNabil/nabyscape) · [Report an issue](https://github.com/BillyNabil/nabyscape/issues) · [Third-party notices](licenses/)


Uninstall from **Settings → General → Uninstall NabyScape**, the **Uninstall NabyScape** Start menu shortcut, or Windows Installed apps. Full cleanup is selected by default and removes application-managed models, caches, settings, history and saved API keys. Uncheck it to keep data for reinstalling. Imported files outside NabyScape and shared Windows components stay untouched.

Панели переключаются вкладками или плавным боковым свайпом. История уведомлений находится только в пуске; островок продолжает показывать сообщения при поступлении. Панель таймера питания раскрывается каплей из нижней кнопки внутри пуска (0–1440 минут, с отменой). Таймер действует, пока запущен MayBi; действия с обновлениями показываются, если Windows ожидает перезагрузки.

Анимации пуска ограничены 60 кадрами/с с учётом общего ограничения. Снимки содержимого кэшируются только на время переходов; неизменившаяся карточка телефона и декодированное изображение повторно не загружаются. Изолированный замер: `--diagnostics <папка> --isolated-diagnostics --start-perf-only`. Синтетические кадры и проверка прозрачности иконок: `--start-design-only`.

Активный таймер питания отображается каплей цвета островка с хвостиком к нему. Внутри только цифры; нажатие открывает настройки и отмену. Длительность задаётся целыми секундами, минутами или часами, до 24 часов. Таймер принадлежит приложению и сохраняется при закрытии пуска. Само меню питания раскрывается от кнопки внутрь экрана в зависимости от угла пуска. Изолированная проверка с подменёнными системными действиями: `--diagnostics <папка> --isolated-diagnostics --power-drop-only`. Внешний стресс-тест доступности: `--start-accessibility-stress`.
