# Оформление штатного Проводника MayBi

Нативный компонент применяется к проверенной сборке Windows 11 x64 26300.9974 в тёмной теме без высокой контрастности. MayBi включает его по явному выбору в «Приложение → Интеграция с Windows». Помощник открывает отдельную сессию диагностики для окна Проводника. Хозяин рабочего стола и панели задач не входит в текущий охват. Один процесс Проводника получает одну активную сессию. Возврат оформления, закрытие MayBi и смена Windows на несовместимую тему закрывают сессию после восстановления.

Исходный код стилей и жизненного цикла находится в ExplorerStyleHost.cpp и lvt-explorer.patch. Патч рассчитан на [исходный архив LVT 0.5.2](https://codeload.github.com/asklar/lvt/zip/refs/tags/v0.5.2). Нужны Visual Studio Build Tools 2026 с C++, Windows SDK 10.0.26100 и подготовленные зависимости.

| Каталог в DependencyDirectory | Входные данные |
| --- | --- |
| wil-1.0.260126.7/include | [WIL 1.0.260126.7](https://github.com/microsoft/wil/releases/tag/v1.0.260126.7) |
| json-3.12.0/include/nlohmann/json.hpp | [JSON for Modern C++ 3.12.0](https://github.com/nlohmann/json/tree/v3.12.0/single_include/nlohmann) |
| wasdk/lib/uap10.0 | WinMD из [Windows App SDK 1.5.240607001](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/1.5.240607001) |

Скрипт собирает обе части в выбранный каталог. Укажите этот каталог аргументом `-ExplorerStyleNativeDirectory` при сборке MayBi. Пара будет встроена в один исполняемый файл.

```powershell
./tools/explorer-system-style/Build-Native.ps1 -LvtArchive $lvtArchive -DependencyDirectory $dependencies -OutputDirectory $nativeOutput
./build.ps1 -Runtime win-x64 -ExplorerStyleNativeDirectory $nativeOutput
```

Приёмка проходит в отдельном окне штатного Проводника с синтетическими файлами и в изолированном профиле настроек MayBi. На других сборках Windows настройка показывает недоступность. Лицензии компонентов сохранены в licenses/LVT-EXPLORER-STYLE-LICENSE.txt.
