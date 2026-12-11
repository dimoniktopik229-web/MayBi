# File Operation Styler 1.5.0 preview

DigART's original GDI+ renderer runs in a separate x64 process with one synthetic transfer. The corresponding source archive and GPL-3.0 license should accompany the executable. This preview leaves Explorer and file operations alone. The Explorer integration would also need the original private Shell32 and DirectUI operation callbacks before a tile is created.

- [Official Windhawk source](https://github.com/ramensoftware/windhawk-mods/blob/d5d46c28be37d43df9d5903ed858bd142ac84730/mods/file-operation-styler.wh.cpp)
- [Author source and license](https://github.com/digart11/File-Operation-Styler/tree/b49ad3350988ca865be2210158301c1845d8c3a7)

```powershell
./tools/native-file-operation/Build-Native.ps1 -OutputDirectory <directory>
./tools/native-file-operation/Test-Preview.ps1 -Preview <directory>/MayBi.FileOperationPreview.exe
```

Visual Studio Build Tools x64 and the Windows SDK are required. For offline builds, pass `-UpstreamSource` and `-UpstreamLicense`. When rebuilding from the source archive, pass the unpacked `file-operation-styler.wh.cpp` and `FILE-OPERATION-STYLER-GPL-3.0.txt`.

Start the preview with a redirected standard-input pipe. Use the original setting keys with one `key<TAB>value` line per value in UTF-8, followed by `apply` and a newline. Each successful frame replaces the previous settings with author defaults plus the given values. A broken pipe closes the preview. Pass `--verify-config` for a headless settings check. Space pauses or resumes the sample, Enter expands the details, Delete cancels the sample, and Escape closes the preview.
