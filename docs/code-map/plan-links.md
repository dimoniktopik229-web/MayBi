# Связь карты кода с планом настроек

Для каждой части карты (`docs/CODEBASE_MAP.md`, якоря `#mp0…#mp22`) — пункты плана `settings-v3/settings-plan.md` по их кодам и файлы, которые придётся менять.

План на 21 декабря 2026, код — ветка `test`, коммит `c6323f7`. Сам план не менялся.

**Статусы:**
- без пометки — принято;
- **(проверка)** — ждёт ответа владельца (круг 9, К8.2, К8.6);
- **(позже)** — отложено.

Отклонённые пункты не включены. **Уже есть** — в коде уже есть похожая функция, пункт её улучшает.

Части mp0–mp18 идут в том же порядке, что в первой версии карты. Части mp19–mp22 добавлены в конец: Погода, Точка приватности, Трей, Горячие углы и затемнение.

Один пункт может стоять в нескольких частях. Первая часть в списке — главная.

---

## mp0. Ядро
- **Ф3** Почему не сработало: нужен общий журнал «правило → не сработало → причина» за 24 ч. Файлы: новый журнал рядом с `Application/CrashReports.cs` и `PrivateDiagnostics`; записи пишут `VisibilityCoordinator`, `StartupService`, `WeatherService`, `MayBiReleaseFeed`, `AssistantRuntime`.
- **Ф9** Конфликты с программами: проверка раз в день из тика `App.StartupCore`; плашка на Главной (`SettingsHome.cs`).
- **С3** Здоровье MayBi: числа памяти, процессора и запуска. **Уже есть** учёт ресурсов `Features/Tools/MayBiResourceBudget.cs` и `PrivateDiagnostics`, `StartupTrace.cs`.
- **И26** Ctrl + Alt + S открывает настройки с курсором в поиске: хоткей в `App` (по образцу `MayDockLibraryHotkey.cs`), затем `App.ShowSettings` → `SettingsWindow.ShowSettingsSearch`.
- **И33** «Что-то не так?»: проверка частей и отчёт в файл. **Уже есть** отчёты о падениях (`CrashReports.cs`) и `PrivateDiagnostics`; страница «Приложение › Диагностика» (`SettingsDiagnostics.cs`).
- **К8.26** Экран запуска: знак и полоска загрузки. Новое окно в `App.StartupCore` до создания острова.
- **Стр. 32** «Приложение»: а) карточка «О MayBi»; б) копия и восстановление в два шага; в) журнал ошибок. Файлы: `SettingsGeneral.cs`, `SettingsBackup.cs`, `SettingsDiagnostics.cs`, `Application/SettingsBackupFile.cs`.

## mp1. Настройки (данные)
- **О4** Экспорт и импорт всех настроек в файл. **Уже есть** `.maybi-preset` (`Application/SettingsPresetFile.cs`) и `.maybi-backup` (`SettingsBackupFile.cs`); загрузка в черновик — `SettingsDraft.Stage`.
- **Ф2** Снимки по дням: снимок при каждом «Применить», 30 дней. Файлы: `App.ApplySettingsDraft`, `Store` (новый документ), `SettingsHome.cs`.
- **О6** Недавние изменения на Главной с «Отменить». Файлы: `SettingsDraft.ChangeCount`, `SettingsUndo.cs`, `SettingsHome.cs`.
- **Н10** Сброс выборочно, группы карточками. Файлы: `Application/PreferenceReset.cs` (`Categories`), `UI/Settings/SettingsReset.cs`.
- **И14** Сводка перед «Применить». Файлы: `SettingsDraft` (сравнение JSON по ключам), `SettingsWindow.CommitSettings`.
- **И34** May Ai меняет черновик настроек: см. mp16.

## mp2. Окно настроек
- **§1 Общие правила** (шаблон v3, вкладки, превью, фон «Студия», значки строк, слово «остров», строка «Увидишь»). Файлы: ветка PR #89 (`claude/settings-v3-match`), `SettingsTheme.cs`, `SettingsRowIcons.cs`, `SettingsHorizontalNavigation.cs`, `StudioDesktop.cs`.
- **О1** Поиск ведёт к строке; **И13** умный поиск; **К9.22** результаты с путём. Файлы: `SettingsSearch.cs` (`BuildSettingsSearchIndex`), `SettingsCategories.cs` (ключевые слова и разделы), `SettingsSidebar.cs`.
- **Ф1** Команды в поиске (Ctrl + K). Файлы: `SettingsSearch.cs`, запись в `Draft`.
- **О2** Вернуть одну строку; **У3** отмена сразу. Файлы: `SettingsDraft.cs`, `SettingsUndo.cs`, `SettingsChangeFeedback.cs`, `SettingsChangesPill.cs`.
- **О3** Точка в боковом меню; **Н3** состояние группы в меню; **И16** свой порядок групп. Файл: `SettingsSidebar.cs`.
- **О5** Совет под превью. Файлы: `SettingsPreviewCard.cs`, новая настройка «показанные советы».
- **О7** Ctrl + 1…9 по вкладкам. Файл: `SettingsHorizontalNavigation.cs` (`dockTabs`).
- **Ф4** Простые / Все. **Уже есть** режим «Основное / Всё»: `SettingsEssentials.cs`, ключ `SettingsShowAll`.
- **У1** Избранное (до 12 строк на Главной). **Уже есть** закрепы на Главной до 8: `Application/HomePinRegistry.cs`, `SettingsHomePinnedSettings.cs`.
- **У2** Колесо для чисел. Нового нет: `SettingsSliderWheel.cs` только защищает ползунки от случайного колеса. Новый контрол рядом с `SettingsArcDial.cs`.
- **К1** Полупрозрачное окно. **Уже есть** выбор материала окна: `SettingsWindowAppearance.cs`, `Application/SettingsBackdrop.cs`, ключ `SettingsMaterial`.
- **Д3** Живые мелочи (пружина переключателя, едущая черта вкладок). Файлы: `SettingsControls.cs`, `SettingsControlAppearance.cs`, `SettingsHorizontalNavigation.cs`.
- **Ф6** Правка на живом экране = полноэкранный режим превью; **Д1** карта экрана, **Д4** узкое окно **(позже)**. Файлы: `StudioDesktop.cs`, `SettingsDesktopStudio.cs`, `SettingsPreviewStage.cs`.
- **К2** Страница группы целиком. Файлы: `SettingsCategories.cs`, `SettingsHome.cs`, новая страница группы в `Navigate`.
- **Быстрые настройки (позже)**: выбор фона превью и других быстрых вариантов. Файл: `SettingsPreviewVariants.cs`.
- **Ф8** Мастер первого запуска **(позже)**. **Уже есть**: `WelcomeWindow.cs`, `SettingsQuickSetup.cs`, `Application/WelcomeSetup.cs`.
- **Круг 5:**
  - **Н1** Связанные настройки. **Уже есть** зависимости строк `PreviewDependencies.cs`.
  - **Н2** Метка «Новое», **Н4** подсказки клавиш по Ctrl. Файлы: `SettingsSidebar.cs`, `SettingsControls.cs`.
  - **Н7** Пустые экраны с Искрой (+mp16).
  - **Н8** Замок на строке.
  - **Н9** Карточки «Что нового» (+mp18: `SettingsReleaseHistory.cs`).
- **Круг 6:**
  - **И1** Подсветка на превью, **И2** тёмные и светлые обои (+mp11).
  - **И3** Засечка «по умолчанию», **И4** к следующему изменению, **И5** открывать там, где закрыл (сейчас всегда `Navigate("Home")`).
  - **И6** Анимация при наведении, **И7** подсказка о несовместимом, **И8** почему строка выключена (`PreviewDependencies.cs`).
  - **И11** Живой значок строки, **И17** шапка в цветах обоев, **И18** оживающие значки, **И19** плавный переход страниц.
  - **И20** Звуки окна (+mp12: `UiSounds` уже звучит во всех окнах MayBi).
  - **И21** Дорожка показывает итог, **И22** Искра радуется (+mp16), **И23** мягкая загрузка.
  - **И29** Не потерять правки: **уже есть** вопрос «Отбросить?» с двумя ответами (`SettingsWindow.cs`, обработчик `Closing`), нужны три.
  - **И30** По монитору (+mp3, mp7: у дока уже есть профили мониторов).
  - **И31** Все сочетания на одной странице (+mp13).
  - **И32** Окно поверх.
  - **И35** Доступность (`UI/Shared/Accessibility.cs`).
- **Круг 7:** **К7.3** Эксперименты.
- **Круг 8:**
  - **К8.1** Сетка 8 пкс, **К8.3** значки одного почерка (`UI/Shared/Icons.cs`, `SettingsRowIcons.cs`).
  - **К8.4** Крупнее переключатели, **К8.5** наведение и нажатие, **К8.7** чище превью.
  - **К8.2** Три уровня текста **(проверка)**, **К8.6** короткие страницы карточками **(проверка)**.
- **Круг 9 (проверка):** **К9.20** прилипающая шапка, **К9.21** строки по очереди, **К9.22**, **К9.23** капсула «Применить», **К9.24** тонкая прокрутка, **К9.25** свой заголовок окна, **К9.26** пресеты с миниатюрами (`SettingsPresetsGallery.cs`, `SettingsPresetThumbnails.cs`), **К9.27** одна подсказка, **К9.28** окно подтверждения, **К9.30** кольцо фокуса (+mp17).

## mp3. Остров
- **Стр. 1** Положение и размер: **1а** линейка, **1б** показать на моём экране, **1в** готовый размер, **М1** рамка острова на превью, **М2** место картинками. Файлы:
  - страница: `SettingsLayoutPage.cs` (`LayoutSettingsNative`), `GeometrySettingsPreview.cs`;
  - сам остров: `UI/Island/OverlayWindow.cs` (`PositionCore`), `AdaptiveIslandLayout.cs`.
- **Стр. 2** Отображение и скрытие: **2а** превью, **2б** «Увидишь», **2в** свой список программ. Файлы:
  - поджатие: `UI/Island/AutoTuck.cs`, `OverlayWindow.CheckEnvironment`;
  - страница: `SettingsControls.cs` (`VisibilityControls`), `SettingsInteractionFeatures.cs`;
  - список программ: `Application/VisibilityCoordinator.cs` (+mp14).
- **Стр. 3** Управление: **3а** карточки жестов, **3б** занятые сочетания, **3в** проверить жест, **М6** анимированная запись сочетания. Файлы: `SettingsWindow.cs` (`Interactions`), `Features/Interaction/EnhancedInteraction.cs` (хоткеи), `InteractionFeatures.cs` (жесты обложки), `CompactOverlay.cs`.
- **Стр. 18** Виджеты и инструменты: **а** порядок перетаскиванием в превью, **б** вкладки мини-картами, **в** скрытые вкладки. Файлы: `SettingsWindow.cs` (`ContentSettings`), `SettingsWidgetOrder.cs`, `UI/Island/IslandPanelPresentation.cs`.
- **Стр. 21** Часы и система: **а** галерея часов, **б** датчики ПК (+mp10). Файлы: `SettingsCustomization.cs` (`SystemSettings`), `SettingsDockClock.cs`.
- **К7.8** Форма острова (+mp17: `Motion/IslandGeometry.cs`, `IslandSkins.cs`).
- **К7.23** Полка файлов **(позже)**. **Уже есть** `Features/Interaction/DragShelf.cs`, `VisualShelf.cs`.
- **К8.8** Раскрытие одним движением (`OverlayWindow.Reveal`, `Motion/Motion.cs`); **К8.10** ровные цифры (закрытый вид, `LiveActivity`, мини-плеер).
- **К8.20** Карточка уведомления (+mp6: `NotificationBanner.cs`).
- **К9.1** Плеер в острове **(проверка)** (+mp5: `PeekCarousel.ArrangePeekMedia`, `IslandMockupStyle.cs`).
- **И27** Alt + клик открывает настройки элемента (+mp4, mp7): обработчики мыши острова, капсул и дока → `App.ShowSettings(category)`.
- **Ф10** Меню по правой кнопке на острове (+mp13).
- **Починить по карте:** наведение должно показывать компактную карточку, полный плеер — по клику (`CompactOverlay.PreviewActivity`, `ThemePalette.Migrate`).

## mp4. Капсулы (MayFinder)
- **Стр. 10** MayFinder: **а** подсветка капсулы и строки, **б** включение кликом в превью, **в** профили полосы «Работа» и «Игра». Файлы: `SettingsStartMenu.cs` (`MayFinderSettings`), `SettingsFinderSlot.cs`, `SettingsFinderCapsuleSizing.cs`, `StartFinderSettingPreviews.cs`, `Features/MayFinder/MayFinderWindow*.cs`.
- **И43** Свой пункт управления из плиток разного размера. **Уже есть** правая капсула — пункт управления (`MayFinderWindow.RightCapsule.cs`, `MayFinderPanels*.cs`).
- **К7.26** Заряд наушников и мыши. **Уже есть** батарея периферии в правой капсуле (`MayFinderPanels*`, `peripheral-battery.json`); нужен виджет (+mp10).
- **К9.3** Капсула сети плавной линией **(проверка)** (`MayFinderNetwork.cs`, `MayFinderCapsuleVisual.cs`); **К9.5** капсулы выплывают из острова **(проверка)** (`MayFinderCapsulePlacement.cs`).
- **К9.18** «MayFinder на стекле» **(проверка)**: в тексте пункта речь об окне поиска. Поиск живёт в Пуске (mp9). Если имелась в виду всплывающая панель капсулы — `MayFinderWindow` (окно `flyout`).
- **И27**, **Ф10** — см. mp3.

## mp5. Музыка и тексты
- **Стр. 26** Музыка и звук: **а** закрытый и открытый плеер рядом в превью, **б** источник с иконками программ, **в** обложка как фон открытого острова. Файлы: `SettingsCustomization.cs` (`AudioSettings`), `SettingsMediaExperience.cs`, `SettingsMediaSources.cs`, `Application/Services.cs` (`MediaSourceSelection`).
- **Стр. 12** Свечение: **а** цвет из обложки, **б** яркость дугой (+mp17). Файлы: `SettingsAmbiencePage.cs`, `Features/Media/AmbientAudio.cs`, `Motion/IslandAmbient.cs`.
- **К9.1** Плеер в острове **(проверка)**, **К9.2** мягкое свечение **(проверка)** (`AmbientAudio.cs`, `IslandAmbient.cs`).
- **Починить по карте:** закрытый текст песни грузится в обход `LyricsEnabled` (`ClosedLyrics.cs`); источник текста не запоминается.

## mp6. Уведомления и загрузки
- **Стр. 28** Уведомления: **а** «Показать пример», **б** правила по программам с иконками, **в** «Не беспокоить» по расписанию. Файлы:
  - страница: `SettingsNotificationCards.cs`, `SettingsExternalNotifications.cs`;
  - пример уведомления: **уже есть** `App.SendTestNotification`;
  - правила: `Application/InternalNotifications.cs`, `NotificationReminders.cs`;
  - тихие часы: `PremiumPreferences.cs` (сейчас только целые часы).
- **Стр. 25** История и загрузки: **а** место истории и «Очистить», **б** срок хранения. Файлы: `SettingsOrganizationFeatures.cs`, `Application/NotificationHistoryStorage.cs`, `Features/Activities/LocalActivityJournal.cs`, `Features/Tools/MayBiTools.Organization.cs`.
- **К8.20** Карточка уведомления: стиль в острове и отдельная карточка без острова (`UI/Island/NotificationBanner.cs`, `NotificationCenter.cs`).
- **К9.12** История загрузок **(проверка)** (`ProgressIsland.cs`, `ProgressActivities.cs`).
- **К7.19** Кого пропускает «Принудительное скрытие» (+mp14: `NotificationPolicy.Quiet`, `PremiumPreferences.cs`).

## mp7. MayDock
- **Стр. 8** Ярлыки (+mp9). Плитки и папки ярлыков: `SettingsWindow.cs` (`LaunchSettings`), `Features/Launch/AppPicker.cs`.
- **К7.11** Как видно запущенные. **Уже есть** `MayDockIndicator*` (`DockPanelOptions.cs`).
- **К7.12** Группы в доке. **Уже есть** `DockAppGroups.cs`, `MayDockSegmented`.
- **К7.13** Корзина в доке: новая утилитная иконка, `MayDockWindow.cs` (утилиты), `SettingsMayDock.cs`.
- **К7.27** Окна при наведении на док. **Уже есть** `MayDockPreviewWindow.cs`, улучшаем.
- **К8.12** Стеклянная подложка дока. **Уже есть**, улучшаем (`MayDockWindow.cs`, `Motion/SurfaceMaterial.cs`).
- **К8.13** Подпись над значком (`MayDockWindow.cs`, подсказки плиток).
- **К8.14** Мягкий отскок при запуске. **Уже есть** подпрыгивание `DockAttention.cs`.
- **Круг 9 (проверка):** **К9.6** меню дока (`MayDockWindow.ContextMenus.cs`, `MayDockMenuLook.cs`), **К9.7** значки одной формы (`AppIconCache.cs`), **К9.8** соседи расходятся (перетаскивание в `MayDockWindow.cs`), **К9.9** папки с превью (**уже есть** стопки папок `MayDockWindow.AppFolderPreview.cs`).
- **И30** По монитору. **Уже есть** профили мониторов `MayDockDisplayProfiles.cs`.
- **И41** Быстрый просмотр по Пробелу (+mp15).
- **И27**, **Ф10** — см. mp3.

## mp8. MayStage и закреп окон
- **Стр. 9** MayStage: **а** превью с настоящими окнами и группами, **б** размер миниатюр дугой, **в** список исключений (**уже есть** `MayStagePrivateApps`). Файлы: `SettingsMayStage.cs`, `Features/Dock/MayStageWindow*.cs`, `MayStageSettings.cs`.
- **К8.17** Миниатюры окон MayStage: тень, значок и имя (`MayStageWindow.cs`, `MayStageArrange.cs` `StageLook`).
- **К9.19** Группы окон стопкой **(проверка)** (`MayStageWindow.Collections.cs`).
- **И40** Зоны для окон (как FancyZones): ближе всего расстановка `MayStageArrange.cs` и хуки перемещения окон `Features/Effects/WindowMotionController.cs`.

## mp9. Пуск MayBi
- **Стр. 5** Пуск: **а** подсветка раздела на превью, **б** порядок разделов перетаскиванием, **в** источники поиска переключателями. Файлы: `SettingsStartMenu.cs`, `SettingsStartContent.cs`, `SettingsStartSectionsPreview.cs`, `Features/Start/StartUniversalSearch.cs`, `StartSearchServices.cs`.
- **Стр. 6** Внешний вид Пуска: готовые стили (`SettingsStartMenuAppearance.cs`, `StartBackground*`).
- **Стр. 7** Питомец Пуска: «как у острова» или свой, место кликом (+mp16: `SettingsPetAppearance.cs` `StartPetSettings`, `CornerStartSpark.cs`).
- **Стр. 8** Ярлыки: плитки, «Добавить» из установленных, папки-группы (`SettingsWindow.cs` `LaunchSettings`, `Features/Launch/AppCatalog.cs`, `AppPicker.cs`).
- **К8.15** Подсветка совпадения в поиске. В тексте пункта сказано «MayFinder», но поиск — это Пуск (`CornerStartSearch.cs`, `StartUniversalSearch.cs`).
- **К8.16** Разделы Пуска карточками (`CornerStart*.cs`).
- **К9.17** Пуск раскрывается из центра **(проверка)** (анимация раскрытия `CornerStartWindow*.cs`); **К9.18** **(проверка)** — см. mp4.

## mp10. Виджеты и мониторинг
- **Стр. 19** Виджеты: **а** мастер в 3 шага, **б** сетка стола при перетаскивании. Файлы: `SettingsWidgetBuilder.cs`, `CustomWidgetCreationWindow.cs`, `Features/DesktopTools/CustomWidget*.cs`, `Application/CustomWidgetSettings.cs`.
- **Стр. 21б** Выбор датчиков ПК: `Features/MayFinder/MayFinderWidgets*.cs`, `Features/System/HardwareMonitor.cs`.
- **Стр. 29** Умные предупреждения: пороги дугами, «Тихие часы» (+mp15: `SettingsNewTools.cs` `SmartWarningsSettings`, `Features/Tools/MayBiTools.Warnings.cs`).
- **И43** Свой пункт управления: см. mp4. Плитки разного размера — в редакторе виджетов и песочнице.
- **К7.26** Заряд наушников и мыши: см. mp4.
- **К9.4** Панели мониторинга с одинаковыми осями **(проверка)** (`Features/System/SystemMonitorOverlay.cs`, `SystemMonitorView.cs`).

## mp11. Обои
- **Стр. 14** Обои: **а** библиотека плитками с меткой живых, **б** свои обои на каждый монитор (**уже есть** `WallpaperAssignments`), **в** смена по расписанию и времени суток (**уже есть** ротация `WallpaperRotation.cs`). Файлы: `SettingsWallpapers.cs`, `WallpaperCollectionGallery.cs`, `Features/Wallpapers/WallpaperController.cs`.
- **Стр. 15** Редактор обоев: слои и «Отменить/Повторить» (+mp15: `SettingsSandbox.cs`, `Features/Sandbox/SandboxDesign.cs`).
- **И37** Свойства живых обоев в карточке. **Уже есть** свойства сцен через компаньон (`WallpaperSceneHost.cs`).
- **И38** Сайт или видео как обои. **Уже есть** локальные HTML и видео (`DesktopWebWallpaper.cs` + `src/MayBi.WallpaperWeb`); ссылок из интернета нет (офлайн-режим WebView2).
- **К7.15** Недавние и избранные обои. **Уже есть** `WallpaperRotateFavorites`.
- **К8.22** Галерея обоев 16:9 (`WallpaperCollectionGallery.cs`).
- **И2** Превью на тёмных и светлых обоях (+mp2).
- **Д2** Акцент с обоев (+mp17).

## mp12. Эффекты
- **Стр. 13** Подсветка рамки: галерея стилей, «когда не мешать» (`SettingsFrameGlow.cs`, `Features/FrameGlow/FrameGlowLook.cs`).
- **Стр. 16** Эффекты: проигрыш на превью при наведении, метка нагрузки, пауза от батареи (`SettingsEffects.cs`, `Features/Effects/DesktopEffectsController.cs`).
- **Стр. 17** Курсоры: поводить курсором на превью, наборы со всеми состояниями (`SettingsCursors.cs`, `Features/Cursors/CursorArt.cs`).
- **Стр. 27** Звуки: «Прослушать» в каждой строке, общая громкость (`SettingsSounds.cs`, `Features/Sounds/UiSounds.cs`, `UiSoundSynth.cs`).
- **К9.13** Курсоры на твоих обоях **(проверка)**, **К9.14** свет бежит вдоль рамки **(проверка)** (`FrameGlowRibbon.cs`).
- **И20** Звуки окна настроек (+mp2).

## mp13. Интеграция с Windows
- **Стр. 31** Windows: превью только на вкладке оформления, «Вернуть как было в Windows» (`SettingsWindowsIntegration.cs`, `SettingsGeneralWindows.cs`, `WindowsShellController.EmergencyRestore`, `ExplorerRoutingRegistration` с `--restore-default-explorer`).
- **Ф10** Меню по правой кнопке на рабочем столе. **Уже есть** своё меню стола: `Features/WindowsShell/DesktopContextMenuHost.cs`, `DesktopContextMenu.cs`. Для острова, дока и капсул нужны свои меню (+mp3, mp4, mp7).
- **3б** Занятые сочетания и **И31** все сочетания на одной странице: сочетания регистрируются в `EnhancedInteraction.cs`, `MayDockLibraryHotkey.cs`, `FocusDimController.cs`, `WindowsShellController.cs`.
- **Ф9** Конфликты с программами (+mp0).

## mp14. Игровой режим и режимы
- **Принудительное скрытие** (бывший «Режим кино», подтверждено 20.12, id name1). **М3** распознавать умнее (видео во весь экран, плееры в окне, вкладки с видео, игры), **М4** плитки «что включает». Файлы:
  - переименование: `Features/Tools/MayBiTools.Modes.cs` (страница `tools-video`, «Cinema mode»), строки «Режим кино» и «Кинорежим» в `UI/Shared/Russian.json`, `SettingsInteractionFeatures.cs`, `SettingsCategories.cs` (раздел «Cinema mode»), `SettingsScene.cs`;
  - распознавание: `Application/VisibilityCoordinator.cs` (`ManageFullscreen`), `ForegroundGameDetector.cs`, `FullscreenSurfaceVisibility.cs`;
  - ключи: `VideoModeEnabled`, `VideoHideSurfaces`, `VideoQuietNotifications`.
- **К7.19** Кого пропускает скрытие (+mp6).
- **Стр. 2в** Свой список программ, над которыми остров прячется всегда (+mp3).
- **Стр. 34** Производительность и профили: ползунок «красота ↔ скорость», профили карточками. Файлы: `SettingsPerformanceCards.cs`, `SettingsGameBoost.cs`, `SettingsModeMenu.cs`, `SettingsModeFeatures.cs`, `Application/ModeFeaturesSettings.cs` (`ModeProfile`).
- **Ф3** Почему не сработало (+mp0): пример из плана как раз про скрытие над окнами.
- **Починить по карте:** при включённом режиме MayBi на паузе даже без полноэкранного окна; `GamingMode` не смотрит на `GameBoostEnabled`; вид игрового режима ещё не переделан.

## mp15. Инструменты
- **Стр. 22** Буфер обмена: примеры в превью, очистка и закреплённые записи, исключения (`Features/Productivity/Productivity.cs`, `TemporaryClipboard.cs`, `SmartClipboard.cs`, страница в `SettingsWindow.cs` `ContentSettings`).
- **Стр. 23** Экран и текст: пресеты записи, размер файла за минуту (`SettingsCaptureTools.cs`, `Features/Tools/MayBiTools.CaptureExpansion.cs`, `ScreenRecordingService.cs`).
- **Стр. 24** Рабочие инструменты: заметки с сеткой, уровень микрофона при приглушении (`SettingsDesktopTools.cs`, `Features/DesktopTools/FloatingNotes.cs`, `MusicDuckingService.cs`).
- **Стр. 29** Умные предупреждения (+mp10).
- **К7.24** Запись в GIF — улучшаем нынешнюю запись (`ScreenRecordingService.cs` + встроенный FFmpeg `Application/BundledFFmpeg.cs`).
- **К7.30** Действия с выделенным текстом (функции готовы: `SelectedTextService.cs`; +mp16: перевод через провайдера May Ai, как у OCR `CaptureTranslationService.cs`).
- **И41** Быстрый просмотр по Пробелу. **Уже есть** просмотрщики `LocalPhotoViewerWindow.cs`, `LocalVideo*`.
- **Круг 9 (проверка):** **К9.10** подписи ярлыков стола (≈ `Features/DesktopTools/DesktopIconLayouts.cs`), **К9.11** буфер обмена карточками (`VisualClipboard.cs`), **К9.15** умные предупреждения карточкой (`MayBiTools.Warnings.cs`), **К9.16** панель записи (`MayBiTools.Capture.cs`).
- **Стр. 15** Редактор обоев (+mp11).

## mp16. May Ai и Spark
- **Стр. 4** Питомец острова — «Примерочная»:
  - **4а** живые персонажи, **4б** погладить, **4в** сон ночью;
  - **П9** цвет глаз по событиям;
  - **М8** случайный образ;
  - реакции и сценки.
  - Файлы:
    - страница: `SettingsPetAppearance.cs`, `PetAnimationPreview.cs`;
    - питомец: `Features/Assistant/AssistantOrb*.cs`, `SparkAccessories.cs`, `PetReactionPolicy.cs`, `PetSceneEngine.cs`, `Application/PetProfiles.cs`, `UI/Island/PetLiveReactions.cs`.
  - Замечание: в `tools-pet-editor` поле цвета тела не добавляется на страницу.
- **Стр. 7** Питомец Пуска (+mp9).
- **Стр. 30** May Ai: **а** карточка состояния, **б** «Проверить связь», **в** история разговоров. Файлы: `SettingsWindow.cs` (`AiSettings`), `Features/Assistant/AssistantProviderSettings*.cs`, `AssistantSetupOverview.cs`, `AssistantRuntime.cs`.
- **И34** May Ai меняет настройки: новый инструмент рядом с `AssistantWidgetBridge.cs` (сейчас только навигация по виджетам), запись в `SettingsDraft`.
- **К8.21** Тень и переходы Искры (`AssistantOrb.Spark.cs`, `IslandSparkWalk.cs`); **К8.24** окно May Ai как чат — только дизайн (`AssistantView.cs`, `AssistantWindow.cs`).
- **Н7** Пустые экраны с Искрой, **И22** Искра радуется (+mp2); **Н11** знакомство с Искрой **(позже)**.
- **К7.30** Действия с выделенным (+mp15).

## mp17. Стекло и темы
- **Стр. 11** Анимации: «Проиграть», темп, раздельная скорость открытия и закрытия. Файлы: `SettingsGeometryPages.cs` (`MotionSettingsNative`), `Motion/Motion.cs`, ключ `AnimationMs`.
- **Д2** Акцент с обоев. **Уже есть** средний цвет обоев `Application/WallpaperTint.cs`; акцент — `ThemePalette.cs`, страница `SettingsColors.cs`.
- **К7.6** Шрифт MayBi (`SettingsAppearancePage.cs`, раздел «Typography»), **К7.7** глубина теней (`Motion/SurfaceMaterial.cs`), **К7.8** форма острова (+mp3).
- **К8.27** Одни цвета состояний, **К8.29** один темп анимаций (`Motion/Motion.cs`, `SurfaceMotion`).
- **К1** Полупрозрачное окно настроек (+mp2).
- **К9.2** мягкое свечение, **К9.30** кольцо фокуса **(проверка)**.

## mp18. Сборка и выпуск
- **Стр. 33** Обновления: **а** карточка версии с «Что нового», **б** канал обновлений пилюлями, **в** откат на прошлую версию. Файлы:
  - страница: `SettingsMayBiReleaseDownload.cs`, `SettingsReleaseHistory.cs`;
  - выпуски: `Application/MayBiReleaseFeed.cs`, `MayBiReleaseIdentity.cs` (сейчас только стабильные `vX.Y.Z`, канал потребует принимать пре-релизы);
  - откат: `UpdateRecovery.cs`.
- **К8.25** Установщик в стиле MayBi (`Application/InstallerWindow.cs`).
- **Н9** «Что нового» (+mp2).
- **Порядок работ** (§4 плана): код страницы — в ветке PR #89 после одобрения макета; снимки до и после в CI (`settings-shots.yml` в PR #89); в `test` по одному PR.

## mp19. Погода
- **Стр. 20** Погода: **а** поиск города с подсказками (**уже есть** поиск `WeatherService.Search`; города приходят по-английски), **б** превью закрытого острова и панели, **в** предупреждение о дожде за час (почасовой прогноз уже есть). Файлы: `SettingsCategories.cs` (`WeatherSettingsPage`), `SettingsWeatherPreview.cs`, `Features/Weather/*`.

## mp20. Точка приватности
- Отдельных пунктов в плане нет. Связана со стр. 1 «Положение и размер» (переключатели в `SettingsLayoutPage.cs`). Найдено по карте: опрос не останавливается, пока остров скрыт.

## mp21. Трей
- **К8.23** Меню трея в стиле MayBi — только дизайн. Файл: `Application/App.TrayMenu.cs` (сейчас WinForms `ToolStrip`).
- **К9.29** Значок в трее под светлую и тёмную панель **(проверка)** (`App.cs`, `Assets/island.ico`).

## mp22. Горячие углы, затемнение, каталог приложений
- **И44** Горячие углы с удобной настройкой. **Уже есть** `Features/Dock/HotCorners.cs`; настройка сейчас на странице MayDock (`SettingsMayDock.cs`).
- Затемнение вокруг окна (`SettingsFocusDim.cs`) связано со стр. 18 «Виджеты и инструменты» (фокус).
- Каталог приложений (`Features/Launch/AppCatalog.cs`, `AppPicker.cs`) нужен для «Добавить из установленных программ» на стр. 2в, 8б, 13б и 28б.
