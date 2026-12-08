param(
    [string]$OutputDirectory = "$PSScriptRoot/bin/native",
    [Alias('SourcePath')][string]$UpstreamSource
)

$ErrorActionPreference = 'Stop'
$commit = '4b3f222a89197b5b3210ff8f417332b02061ff63'
$lfHash = 'E683714985CFD5A1B19521E268D99B595F1979FDF15F34DDB7D314F4EF960FD3'
$crlfHash = '2A4B7134C4462DEE11EB559D5D3BEC3DD33FA7E8E45E97003623C0F9C4DC6650'
$upstreamName = 'modern-run-dialog-ui.wh.cpp'
$output = [IO.Path]::GetFullPath($OutputDirectory)
$build = Join-Path $output ('build-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($build)
$pinnedSource = Join-Path $build $upstreamName
if ($UpstreamSource) {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $UpstreamSource).Path -Destination $pinnedSource
} else {
    Invoke-WebRequest -UseBasicParsing -TimeoutSec 45 -OutFile $pinnedSource -Uri (
        "https://raw.githubusercontent.com/ramensoftware/windhawk-mods/$commit/mods/$upstreamName")
}

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $pinnedSource).Hash
if ($hash -eq $lfHash) {
    $sourceText = [IO.File]::ReadAllText($pinnedSource, [Text.Encoding]::UTF8)
    [IO.File]::WriteAllText($pinnedSource, $sourceText.Replace("`n", "`r`n"), [Text.UTF8Encoding]::new($false))
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $pinnedSource).Hash
}
if ($hash -ne $crlfHash) { throw 'The upstream bytes do not match Modern Run Dialog UI 7.0.1.0.' }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio Build Tools with C++ support are required.' }
$installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools and the Windows SDK with C++/WinRT are required.' }
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$adapter = Join-Path $PSScriptRoot 'RunDialogAdapter.cpp'
$dll = Join-Path $build 'MayBi.NativeRunDialog.dll'
$batch = Join-Path $build 'build-native.cmd'
$libraries = 'dwmapi.lib gdi32.lib user32.lib shell32.lib shlwapi.lib comctl32.lib version.lib imm32.lib comdlg32.lib d2d1.lib dwrite.lib advapi32.lib ole32.lib uuid.lib windowscodecs.lib runtimeobject.lib oleaut32.lib'
$compile = 'cl.exe /nologo /std:c++20 /utf-8 /EHsc /O2 /MT /GS /Gy /guard:cf /LD /DUNICODE /D_UNICODE /DWINVER=0x0A00 /D_WIN32_WINNT=0x0A00 /I. /I"{0}" "{1}" /link /OUT:MayBi.NativeRunDialog.dll /Brepro /OPT:REF /NXCOMPAT /DYNAMICBASE /HIGHENTROPYVA /guard:cf {2}' -f $PSScriptRoot, $adapter, $libraries
$commands = @(
    '@echo off',
    ('call "{0}" >nul' -f $vcvars),
    'if errorlevel 1 exit /b %errorlevel%',
    ('cd /d "{0}"' -f $build),
    $compile,
    'if errorlevel 1 exit /b %errorlevel%',
    'where dumpbin.exe > dumpbin-path.txt'
)
[IO.File]::WriteAllLines($batch, $commands, [Text.Encoding]::Default)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "Native compilation failed ($LASTEXITCODE)." }
$dumpbin = Get-Content -LiteralPath (Join-Path $build 'dumpbin-path.txt') -TotalCount 1
& (Join-Path $PSScriptRoot 'Test-AdapterBinary.ps1') -Dll $dll -Dumpbin $dumpbin | Out-Null

$destination = Join-Path $output 'MayBi.NativeRunDialog.dll'
Copy-Item -LiteralPath $dll -Destination $destination
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'MODERN-RUN-DIALOG-UI-LICENSE.txt') -Destination $output
Get-FileHash -Algorithm SHA256 -LiteralPath $destination
