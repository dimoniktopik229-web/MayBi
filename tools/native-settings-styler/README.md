# Правила оформления «Параметров» Windows 11

MayBi показывает авторские примеры девяти пресетов Windows 11 Settings Styler 1.2.1. Выбор в превью действует до закрытия окна настроек. Исходники и скриншоты открываются по ссылкам на зафиксированную ревизию руководства.

Автономный инструмент извлекает исходные правила в JSON и проверяет структуру YAML и JSON с пользовательскими правилами. Селекторы, элементы XAML и значения сохраняются как строки в исходном порядке. Для импорта YAML используйте Python 3.10 или новее и PyYAML из requirements.txt. Для извлечения из C++ и чтения JSON достаточно стандартной библиотеки Python.

```powershell
python -m pip install -r tools/native-settings-styler/requirements.txt
python tools/native-settings-styler/settings_themes.py extract windows-11-settings-styler.wh.cpp settings-presets.json
python tools/native-settings-styler/settings_themes.py import "Translucent Seamless.yaml" seamless-rules.json
```

Для извлечения используйте [точный исходник мода 1.2.1](https://raw.githubusercontent.com/ramensoftware/windhawk-mods/ecb4b86d0e225b72c8b04ba636c260554129fefa/mods/windows-11-settings-styler.wh.cpp). SHA-256 исходника с окончаниями LF имеет значение `0f83fd190adc2089e068b517694fbe180bb4e81be89d688f5a165718c7b9be2e`. Для YAML используйте блок для текстового импорта из руководства. Выходной файл должен иметь новое имя.

В зафиксированном пресете Translucent Seamless 36 селекторов, 3 константы и 32 переменные ресурсов. Содержимое всех трёх списков совпало с [YAML автора](https://github.com/ramensoftware/windows-11-settings-styling-guide/blob/370c0f54a8fea462178461b0578955d975263997/Themes/Translucent%20Seamless/README.md). Разработка мода принадлежит m417z, лицензия GNU GPL v3. Пресет создал ArvindSaini978 на основе Translucent Settings 11 от Link Vegas. Лицензия относится к извлечённым правилам. [Исходник и уведомление о лицензии](https://github.com/ramensoftware/windhawk-mods/blob/ecb4b86d0e225b72c8b04ba636c260554129fefa/mods/windows-11-settings-styler.wh.cpp) · [Текст GNU GPL v3](https://www.gnu.org/licenses/gpl-3.0.html)

## Проверка применения через Win+I

Интеграция с настоящим окном «Параметры» остаётся непроверенной. Установленный пакет `windows.immersivecontrolpanel` 10.0.8.1000 объявляет `SystemSettings.exe` с точкой входа `AppObject.EntryPoint` и без опции нескольких экземпляров. Официальный запуск через `ms-settings:` даёт активацию приложения, а отдельный процесс для повторного запуска требует явной поддержки в манифесте UWP. [Запуск «Параметров»](https://learn.microsoft.com/en-us/windows/apps/develop/launch/launch-settings) · [Активация экземпляров UWP](https://learn.microsoft.com/en-us/windows/uwp/launch-resume/multi-instance-uwp)

Автор исходного мода описывает сбой диагностики композиции при одновременной работе нескольких потоков интерфейса. Слежение через `AdviseVisualTreeChange` включает эту диагностику для всего процесса даже при изменении элементов только в одном окне. Для дальнейшей проверки подходит отдельный сеанс в тестовом профиле с обычным XAML-диспетчером из `IXamlDiagnostics`. В нём нужно проверить доступ к дереву элементов, открытие нескольких разделов и точный возврат изменённых локальных свойств. [Описание сбоя автором](https://github.com/ramensoftware/windhawk-mods/blob/ecb4b86d0e225b72c8b04ba636c260554129fefa/mods/windows-11-settings-styler.wh.cpp#L2768-L2777) · [Интерфейс XAML Diagnostics](https://learn.microsoft.com/en-us/windows/win32/api/xamlom/nn-xamlom-ixamldiagnostics)

## Воспроизведение проверки данных

Сохраните исходник мода и [Markdown с авторским YAML](https://raw.githubusercontent.com/ramensoftware/windows-11-settings-styling-guide/370c0f54a8fea462178461b0578955d975263997/Themes/Translucent%20Seamless/README.md), затем укажите пути для проверки всех девяти пресетов и полного совпадения YAML.

```powershell
$env:MAYBI_SETTINGS_STYLER_SOURCE = 'C:\...\windows-11-settings-styler.wh.cpp'
$env:MAYBI_SETTINGS_STYLER_GUIDE = 'C:\...\Translucent Seamless.md'
python -B -m unittest discover -s tools/native-settings-styler -v
```
