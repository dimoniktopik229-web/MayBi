param([switch]$IsolatedDiagnostics)
$ErrorActionPreference = 'Stop'
if (!$IsolatedDiagnostics) { throw 'Requires -IsolatedDiagnostics; this test uses only synthetic rectangles and HRESULTs.' }
$vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
$installation = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools are required.' }
$output = Join-Path $PSScriptRoot 'bin/menu-policy'
New-Item -ItemType Directory -Force -Path $output | Out-Null
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$source = Join-Path $PSScriptRoot 'TrayContextPolicyTests.cpp'
$executable = Join-Path $output 'TrayContextPolicyTests.exe'
$objectFile = Join-Path $output 'TrayContextPolicyTests.obj'
$batch = Join-Path $output 'test-menu-policy.cmd'
$command = '@echo off' + "`r`n" + ('call "{0}" >nul' -f $vcvars) + "`r`n" + ('cl.exe /nologo /std:c++20 /W4 /WX /O2 /MT /EHsc "{0}" /Fo"{1}" /Fe"{2}" /link user32.lib' -f $source,$objectFile,$executable) + "`r`n"
[IO.File]::WriteAllText($batch,$command,[Text.Encoding]::ASCII)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw 'Synthetic menu policy compilation failed.' }
& $executable
if ($LASTEXITCODE -ne 0) { throw 'Synthetic menu policy checks failed.' }
