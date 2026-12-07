# Modern Run Dialog UI for MayBi

The x64 adapter applies caotu2005's original Modern Run Dialog UI 7.0.1.0 to the existing Windows Run window. The Windows shell owns the dialog and its lifetime. The adapter validates the interactive `explorer.exe` process, window thread, dialog class and original Run control IDs before calling the author renderer. [Pinned upstream source](https://github.com/ramensoftware/windhawk-mods/blob/4b3f222a89197b5b3210ff8f417332b02061ff63/mods/modern-run-dialog-ui.wh.cpp)

```powershell
./tools/native-run-dialog/Build-Native.ps1 -OutputDirectory <directory>
```

Build requires Visual Studio Build Tools with MSVC x64 and the Windows SDK C++/WinRT headers. `-UpstreamSource` accepts a downloaded copy for offline builds. The official LF file and the CRLF copy have separately pinned hashes. Compilation consumes the verified CRLF file. The output contains `MayBi.NativeRunDialog.dll` and the MIT notice, which must accompany distribution. The build checks the x64 format, the single `MayBiRunDialogHook` export, and the runtime DLL dependencies without loading the payload.

The controller installs a thread-specific `WH_CALLWNDPROC` hook on a verified native Run window. Send the registered `MayBi.NativeRun.Apply.v1`, `MayBi.NativeRun.Reload.v1`, and `MayBi.NativeRun.Reset.v1` messages with zero `WPARAM` and `LPARAM`. Nonzero `MayBi.NativeRun.Applied.v1` marks a successful attachment. Reset calls the author's teardown to close the styled window. The next native open shows the stock dialog when the controller has disabled the hook. The adapter also clears the marker on destruction.

The controller should retain its hook until the dialog closes or the marker has cleared. Explorer keeps the runtime DLL mapped until the Explorer process exits so that any surviving native subclass and menu callbacks remain valid if the controller exits unexpectedly. Use a versioned runtime copy if the installed package needs to update or uninstall while Explorer is running. [Microsoft documentation for the thread hook](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-setwindowshookexw)

The adapter reads `Layout`, `Theme`, `Width` and `CustomBackground` as strings from `HKCU\Software\MayBi\WindowsIntegration\ModernRunDialog`. `CustomCornerRadius` is a DWORD with `-1` for the theme default and `0` to `28` for a custom radius. The `Preview`-prefixed values apply only to the exact dialog designated by the `PreviewWindow` QWORD. The author stores command history in the `AuthorData` subkey and icons in `%LOCALAPPDATA%\MayBi\ModernRunDialog`. The author settings action is hidden because MayBi exposes the appearance controls in its own settings.
