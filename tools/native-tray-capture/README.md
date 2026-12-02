# Пассивный захват регистрации значков: native proof

Этот каталог содержит маленькую x64 DLL, независимый C# transport и отдельный
синтетический приёмник. Сам proof не запускает MayBi, не подключается к Explorer,
не вызывает callbacks реальных приложений и не меняет панель задач Windows.

Запуск из корня репозитория:

```powershell
./tools/native-tray-capture/Test-Synthetic.ps1 -IsolatedDiagnostics
```

Нужны уже установленные MSVC Build Tools x64, Windows SDK и пользовательский
.NET 10 SDK. Установки инструментов скрипт не выполняет. Отдельная сборка DLL:

```powershell
./tools/native-tray-capture/Build-Native.ps1
```

Результат: `bin/native/MayBi.TrayCapture.Native.dll`, экспорты
`extern "C" LRESULT CALLBACK MayBiTrayReturnHook(int, WPARAM, LPARAM)` и
`MayBiShowRegisteredTrayMenu`. Второй вызывается только обычным процессом MayBi:
он получает identity выбранной регистрации и связывает её свежий публичный
`Shell_NotifyIconGetRect` с единственным существующим UIA-значком текущего Explorer.
Сопоставление требует взаимного вхождения центров прямоугольников и близких
размеров; перед действием identity и границы проверяются снова. Сохранённый
tooltip и текущие названия не передаются, не используются как authority и не
логируются. Затем вызывается документированный `IUIAutomationElement3.ShowContextMenu`.
Не создаёт и не показывает панель задач или системный overflow, не угадывает
callback/version уже зарегистрированных приложений. При отсутствии доступного
значка или неоднозначной геометрии отказывает. Search можно повторить один раз
после UIA stale/timeout в пределах общего deadline, обязательно заново выбрав
единственный элемент. Вызов меню никогда не повторяется, даже после timeout:
provider мог уже выполнить действие. Результат содержит лишь числовые stage,
HRESULT, attempts и matches. Сам observer остаётся пассивным.
Сборка использует `/MT /O2 /GS /guard:cf /NXCOMPAT /DYNAMICBASE /W4 /WX`.
Ожидаются PE32+ machine 0x8664, CFG, NX, ASLR и security cookie; зависимости —
USER32, ADVAPI32, KERNEL32, OLE32, OLEAUT32, SHELL32. SHA256 конкретного бинарника печатается сборкой
и итоговым JSON proof; повторная линковка может менять timestamp и hash.

Синтетические проверки геометрии и bounded-retry policy (без окон, подключения
к Explorer или вызовов реальных приложений):

```powershell
./tools/native-tray-capture/Test-MenuPolicy.ps1 -IsolatedDiagnostics
```

Если provider не предоставляет меню или скрытый overflow ещё не создан,
MayBi предлагает явную кнопку «Показать панель задач Windows». Только её нажатие
использует существующий механизм восстановления панели; пользователь открывает
настоящее меню нужного значка сам. Это не выдаётся за успешно открытое app menu.

## Границы наблюдения

`SetWindowsHookExW(WH_CALLWNDPROCRET=12, export, module, exactTargetThread)`
устанавливает documented hook одного потока. Он получает `CWPRETSTRUCT` после
WndProc, рассматривает только `WM_COPYDATA` для точного ожидаемого HWND, копирует
ограниченный числовой префикс и фактический `lResult`, затем всегда возвращает
`CallNextHookEx`. Hook не изменяет MSG, payload, указатели или результат WndProc.
Отрицательный hook code проходит прямо в `CallNextHookEx`.

Принимаются только `dwData=1`, длина 32..1048576 включительно, magic 0x34753423,
operation 0..4, `cbSize>=24`, ненулевой owner. Префикс совпадает с существующим
MayBi `TrayCapturePacket`: HWND/UID/flags/callback, optional version по offset808
и GUID по offset944. GUID требует минимум960 байт, SETVERSION — минимум812.
HWND префикса — знаковое 32-битное поле даже в x64 процессе. Не копируются текст,
tooltip, HICON, пиксели, opaque extensions, данные других сообщений или чужая
private memory. Никаких keyboard/global hooks, app callback sends или команд IPC.

Документирован сам Win32 hook. Формат Shell NotifyIcon wire packet не является
публичным контрактом Microsoft и может меняться между версиями Windows. Этот
proof проверяет текущий ограниченный формат на собственном приёмнике; он сам
по себе не доказывает совместимость будущих версий Explorer.

## Канал и lifetime

Родитель создаёт ровно два named object:

- `Local\MayBi.TrayCapture.<targetPid>.<targetTid>` — 24704 bytes mapping;
- тот же путь + `.Wake` — auto-reset event.

Protected DACL разрешает доступ только SID текущего пользователя и SYSTEM.
Любой уже существующий mapping/event отвергается: чужой канал не очищается и
не переиспользуется. Канал в текущей session, без cross-user/global namespace.
Родитель проверяет native x64 и отсутствие elevation у себя и target до LoadLibrary.
DLL также отвергает elevated parent/target; её нельзя использовать из elevated
службы счётчиков. В DllMain отсутствует работа: соединение открывается лениво при
подходящем сообщении и закрывается в `__finally` до возврата из каждого callback.

Перед записью DLL сверяет magic/version/размеры/capacity, active, собственные
PID/TID, точный HWND и его PID/TID, target creation FILETIME, живой parent с
совпадающим PID/creation FILETIME. Жизнь parent проверяется wait с timeout0.
Нет idle polling, блокирующих ожиданий или мьютексов внутри hook. Имена и header
не задают DLL пути, команды, запускаемые процессы или произвольные операции.

Дополнительно каждый record содержит capture-time stamp владельца: публичные
`GetWindowThreadProcessId`, `OpenProcess(QUERY_LIMITED_INFORMATION|SYNCHRONIZE)`,
`GetProcessTimes`, повтор PID/TID и wait0. Недоступный/уже умерший owner даёт
`OwnerValid=false` и нулевой stamp; числовой record всё равно передаётся, чтобы
consumer мог удалить сомнительную identity. DELETE также передаётся независимо
от accepted и stamp.

## ABI v2, little endian, alignment8

Canonical native layout — `TrayCaptureProtocol.h`, C# mirror — explicit-layout
структуры в `NativeTrayCaptureClient.cs`. Header128, Record96, capacity256,
records идут непосредственно после header. Reserved bytes при создании нулевые.

| Header offset | Тип | Поле |
|---:|---|---|
| 0 | uint32 | Magic=0x4D425443 |
| 4 | uint32 | Version=2 |
| 8,12,16 | uint32 | HeaderSize=128, RecordSize=96, Capacity=256 |
| 24,28,32 | uint32 | ParentPid, TargetPid, TargetTid |
| 40 | uint64 | TargetHwnd |
| 48,56 | uint64 | ParentCreated, TargetCreated — FILETIME |
| 64 | int64 atomic | Published write sequence, initially0 |
| 72 | int32 atomic | Active, initially1; parent sets0 on detach |

| Record offset | Тип | Поле |
|---:|---|---|
| 0 | int64 atomic | Commit sequence |
| 8 | int64 | Actual target WndProc LRESULT |
| 16 | int64 | Owner HWND, sign extended from wire int32 |
| 24,28,32,36 | uint32 | Operation, UID, flags, callback message |
| 40,44 | uint32 | Version, HasVersion (0/1) |
| 48 | GUID16 | Icon GUID, or zeros |
| 64,68 | uint32 | OwnerPid, OwnerTid |
| 72 | uint64 | OwnerCreated FILETIME |
| 80 | uint32 | OwnerValid (0/1) |
| 84..95 | bytes12 | Reserved zeros |

Единственный writer — target thread. Он инвалидирует commit sequence выбранного
slot (0), пишет фиксированный record, публикует sequence через Interlocked,
затем публикует header write sequence и сигналит event. Reader проверяет sequence
до и после копирования. Переполнение256/пропуск/частичный slot не возвращают
частичный batch: consumer получает empty batch с `gap=true` и обязан полностью
очистить cache. Затем допустимы только свежие регистрации.

## API для MayBi Host

```csharp
var client = NativeTrayCaptureClient.Attach(exactHwnd, absoluteDllPath,
    (IReadOnlyList<NativeTrayRecord> records, bool gap) => { /* queue only */ });
```

Canonical файл можно подключить через Compile Link; нужны AllowUnsafeBlocks=true
и Windows x64. Все using указаны явно. `NativeTrayRecord` содержит Sequence,
Result, Owner, Operation, Uid, Flags, Callback, nullable Version, IconGuid,
OwnerPid, OwnerTid, OwnerCreated и OwnerValid. Result передаётся без преобразования
в bool; accepted определяется как `Result!=0` уже в cache policy.

Callback выполняется потоком ThreadPool, сериализован gate родительского reader.
Он должен быстро поставить bounded batch в очередь/control window и возвратиться;
не следует ждать UI, attach/detach или произвольные операции внутри callback.
Target process exit отслеживается отдельным RegisterWait по process handle и
вызывает `(empty,true)` без polling. Dispose отключает active, снимает hook,
отменяет registered waits, освобождает mapping/event/module/process handles.
Метод C# `Poll()` читает тот же канал под тем же reader gate. Host вызывает его
перед отправкой контекстного действия и периодически, чтобы уже опубликованные
DELETE/SETVERSION не зависели от задержки ThreadPool wake. Метод не посылает
сообщения Explorer и не изменяет DLL или ABI.

Consumer обязан сверить свежий owner PID/TID/creation с captured stamp до
добавления в cache, сохранить свежий class и повторить lifetime/identity check
перед dispatch. `OwnerValid=false` инвалидирует эту identity; DELETE удаляет её
даже при rejected result. Accessibility EVENT_OBJECT_DESTROY служит поводом
проверить HWND: живая точная stamp сохраняется, подтверждённо исчезнувшая или
изменившаяся удаляется. Неудачная проверка не разрешает dispatch и не уничтожает
ранее принятый протокол. Аналогично единичный неуспешный поиск Shell_TrayWnd
не снимает живое соединение; смена подтверждённого HWND/PID/creation/class
очищает cache и меняет epoch.

Очередь Host ограничена 8192 записями, а не количеством коротких партий. При
настоящем переполнении cache очищается на явной границе gap, затем обрабатывается
сохранённая текущая партия. Восстановить протокол могут только принятые поля
после этой границы. Неприменённая партия и применение партии блокируют lookup;
перед dispatch Host сначала читает и применяет доступные записи.

Win32 не предоставляет generation для повторно созданного HWND внутри того же
процесса/потока с тем же class; точное совпадение этих полей не доказывает
отсутствие такого быстрого повторного использования. Без heartbeat невозможно доказать обнаружение внешнего тихого
удаления hook, если новых сообщений нет. Этот transport не обещает такую
диагностику. Он не восстанавливает прошлые регистрации: attach наблюдает только
новые сообщения. Не нужно рассылать TaskbarCreated или перезапускать реальные
приложения ради заполнения cache.

## Фактически выполненный proof

На Windows x64 запускались реальная DLL, `SetWindowsHookExW(12)` и второй
собственный процесс с двумя скрытыми окнами `MayBi.TraySyntheticReceiver`.
Проверки подтверждают actual DLL module load; accepted/rejected ADD/MODIFY/
SETVERSION4/DELETE; captured owner PID/TID/FILETIME; GUID; сохранение положительного,
нулевого и отрицательного LRESULT; границы32 и1MiB; отбрасывание HWND/kind/magic/
length/operation/size/owner/GUID/version/header/lifetime mismatch; deterministic
overflow после513 сообщений; fresh recovery; unhook; полное освобождение mapping
и event; повторное подключение; event-driven target exit. Последний результат
и SHA сохранены в `proof-result.json`.

Проверка реального Explorer, устойчивости при смене taskbar HWND и открытия
native menus — отдельная стадия интеграции, не часть synthetic proof.

## Проверенные первичные источники

- [SetWindowsHookExW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowshookexw): WH_CALLWNDPROCRET=12, post-WndProc observation, thread-specific scope, bitness and DLL requirements.
- [HOOKPROC / CallWndRetProc](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nc-winuser-hookproc): CWPRETSTRUCT и обязательный chain pass-through при negative code.
- [WM_COPYDATA](https://learn.microsoft.com/en-us/windows/win32/dataxchg/wm-copydata): read-only lifetime during message processing, TRUE/FALSE result convention.
- [DLL best practices](https://learn.microsoft.com/en-us/windows/win32/dlls/dynamic-link-library-best-practices): минимальный DllMain и отложенная инициализация.
