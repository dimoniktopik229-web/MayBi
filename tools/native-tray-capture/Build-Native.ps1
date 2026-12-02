param([string]$OutputDirectory = "$PSScriptRoot/bin/native")
$ErrorActionPreference = 'Stop'
$vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
$installation = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools are required.' }
$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $output | Out-Null
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$source = Join-Path $PSScriptRoot 'TrayCaptureHook.cpp'
$menuSource = Join-Path $PSScriptRoot 'TrayContextMenu.cpp'
$dll = Join-Path $output 'MayBi.TrayCapture.Native.dll'
$obj = Join-Path $output 'TrayCaptureHook.obj'
$implib = Join-Path $output 'MayBi.TrayCapture.Native.lib'
$command = '@echo off' + "`r`n" + ('call "{0}" >nul' -f $vcvars) + "`r`n" + ('cl.exe /nologo /std:c++20 /W4 /WX /O2 /MT /GS /guard:cf /LD /DUNICODE /D_UNICODE "{0}" "{4}" /Fo"{5}\\" /link /OUT:"{2}" /IMPLIB:"{3}" /NXCOMPAT /DYNAMICBASE /guard:cf user32.lib advapi32.lib ole32.lib oleaut32.lib shell32.lib' -f $source,$obj,$dll,$implib,$menuSource,$output) + "`r`n"
$batch = Join-Path $output 'build-native.cmd'
[IO.File]::WriteAllText($batch, $command, [Text.Encoding]::ASCII)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "Native compilation failed: $LASTEXITCODE" }
Get-FileHash -Algorithm SHA256 -LiteralPath $dll
