# Builds MayBi.LockScreen.dll: MayBi's lock screen mod hosted without Windhawk.
param([string]$OutputDirectory = "$PSScriptRoot/bin/native")
$ErrorActionPreference = 'Stop'
$vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
$installation = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools are required.' }
$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $output | Out-Null
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$source = Join-Path $PSScriptRoot 'MayBiLockScreenHost.cpp'
$dll = Join-Path $output 'MayBi.LockScreen.dll'
$implib = Join-Path $output 'MayBi.LockScreen.lib'
$libs = 'ole32.lib oleaut32.lib runtimeobject.lib mfplat.lib mfreadwrite.lib mfuuid.lib winmm.lib uuid.lib d3d11.lib gdi32.lib user32.lib shell32.lib uxtheme.lib advapi32.lib windowsapp.lib'
$cl = 'cl.exe /nologo /std:c++20 /EHsc /permissive- /bigobj /utf-8 /W3 /O2 /MT /GS /guard:cf /LD /DUNICODE /D_UNICODE /DNDEBUG /D_CRT_SECURE_NO_WARNINGS "{0}" /Fo"{1}\\" /link /OUT:"{2}" /IMPLIB:"{3}" /NXCOMPAT /DYNAMICBASE /guard:cf {4}' -f $source,$output,$dll,$implib,$libs
$command = '@echo off' + "`r`n" + ('call "{0}" >nul' -f $vcvars) + "`r`n" + $cl + "`r`n"
$batch = Join-Path $output 'build-native.cmd'
[IO.File]::WriteAllText($batch, $command, [Text.Encoding]::ASCII)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "Lock screen host compilation failed: $LASTEXITCODE" }
Get-FileHash -Algorithm SHA256 -LiteralPath $dll
