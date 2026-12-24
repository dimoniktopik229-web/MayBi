# Автономный рендер веб-обоев

Отдельная WPF/.NET 10 библиотека, не использующая настройки, учётные записи или профиль MayBi. Запускать в отдельном процессе на потоке STA с работающим Dispatcher. Корневое окно рабочего стола выбирает вызывающая сторона; библиотека создаёт только дочерний HwndSource.

API:

```csharp
using var host = await WebWallpaperHost.StartAsync(parentHwnd, projectDirectory,
    "index.html", dedicatedDataDirectory, width, height, cancellationToken);
host.Error += message => Log(message);
await host.ApplyPropertiesAsync("{\"accent\":{\"value\":\"#ffaa33\"}}");
await host.SetPausedAsync(true);
await host.SetVolumeAsync(0.25); // 0..1
host.Resize(width, height);
```

`StartAsync`, `Resize` и `Dispose` вызываются на одном STA Dispatcher. Остальные методы сами переходят на него. `StartAsync` завершается после успешной навигации или выбрасывает исключение; максимальное ожидание навигации 25 секунд. `Error` сообщает об аварии процесса WebView2. Профиль создаётся в уникальном подкаталоге `session-*`, InPrivate, без SSO. После завершения отдельного процесса владелец может удалить этот каталог. Профиль должен находиться вне проекта.

Веб-страница загружается с фиктивного HTTPS origin `https://wallpaper.local`. Реального HTTP-сервера и virtual-host mapping нет. Каждый разрешённый ответ создаётся приложением из выбранного каталога. Разрешены относительные HTML/CSS/JS, изображения, аудио/видео, шрифты, GLSL, WASM и GLTF/GLB/BIN. Ресурс ограничен 64 MiB. Проверяются нормализованный путь, reparse points во всех предках и окончательный путь открытого файлового дескриптора. Junction/symlink проекты нужно скопировать в обычный каталог на D.

CSP разрешает только локальные ресурсы; локальный fetch нужен для WebGL. Запросы всех source kinds перехватываются, прочие origin, file URI, POST и неизвестные типы получают 403. Навигация за пределы начального документа, фреймы, popup, загрузки, разрешения, внешний protocol handler, браузерные диалоги, DevTools, host objects и web messaging отключены. Worker/SharedWorker и peer transports отключены; CSP запрещает workers и frames. WebView2 дополнительно запускается без DNS-разрешения и background networking. Это политика содержимого браузера, а не отдельная сетевая песочница ОС; изоляция процесса и его жизненный цикл относятся к владельцу процесса.

Совместимость Wallpaper Engine: `wallpaperPropertyListener.applyUserProperties`, `setPaused`, дополнительный `setVolume` с диапазоном 0..100. События `maybi-properties` и `maybi-pause` доступны обычным HTML-проектам. Пауза останавливает CSS/Web Animations, requestAnimationFrame и HTML media; произвольные setInterval/собственные движки обязаны соблюдать `setPaused`. Это не приостановка всего процесса. Громкость меняет HTML media и отправляет callback; самостоятельный Web Audio движок должен соблюдать callback. Сетевые проекты, workers, iframe, DRM и бинарные scene-проекты WPE не поддерживаются.

## Обои по ссылке

`WebWallpaperHost.StartLinkAsync(parentHwnd, link, dataDirectory, …)` открывает сайт или видео из интернета. Адрес сначала проходит `LinkPolicy.Parse`: только `http` и `https`, без логина в адресе; `site.com/page` значит `https`. Видео с YouTube играет во встроенном плеере на своей странице без кнопок, адрес видеофайла растягивается по `SetLookAsync(…, placement)`.

Что странице нельзя: компьютер пользователя и домашняя сеть (правила `LinkPolicy.ResolverRules`, действуют и на WebSocket; исключение только для адреса, который ввёл сам пользователь), другие окна, загрузки, разрешения, диалоги, вход, внешние программы, уход на другой сайт после загрузки. Мышь и клавиши она не получает. Имя сайта, которое DNS направляет в домашнюю сеть, эти правила не ловят. Профиль временный (InPrivate): вход на сайтах не сохраняется.

Пауза останавливает видео, анимации, таймеры и скрипты страницы (`Page.setWebLifecycleState`), картинка остаётся. Громкость меняется у видео и звука HTML, у самодельного Web Audio есть только «есть звук» и «нет звука». `SetLookAsync` кладёт поверх страницы затемнение и размытие, поэтому стили сайта не мешают; работает и для локальных проектов. `CaptureAsync` сохраняет картинку страницы. Сбой загрузки приходит текстом `link:<причина>`, `LinkPolicy.Temporary` отличает «нет сети» от «нет такой страницы».

Проверка: `MayBi.exe --isolated-diagnostics --diagnostics <папка> --link-wallpaper-only`, в облаке `web-wallpaper-checks.yml`.

Проверка без изменения рабочего стола пользователя:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/MayBi.WallpaperWeb/Probe/Probe.csproj -- 'D:\path\probe-output'
```

Probe использует отдельное окно за экраном, синтетические HTML/CSS/JS и WebGL. Проверяет реальный WebView2, confinement, размер ресурсов, отсутствие host bridges, запрет внешних/file запросов и workers, callbacks, CSS pause/resume и локальный fetch. Если в `fixture/linked` подготовлен junction, дополнительно проверяет его запрет. Пишет `result.json` и `webgl-preview.png`.

Проверено 02.12.2026: stable SDK 1.0.4370.26, установленный runtime 158.0.4370.45. Источники: [NuGet](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4370.26), [Microsoft local content](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/working-with-local-content), [Microsoft frame filters](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/frames). Лицензия SDK и уведомления сохранены рядом; при упаковке их необходимо включить в сторонние уведомления установщика.
