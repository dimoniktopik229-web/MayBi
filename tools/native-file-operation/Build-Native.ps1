param(
    [string]$OutputDirectory = "$PSScriptRoot/bin/native",
    [string]$UpstreamSource,
    [string]$UpstreamLicense
)

$ErrorActionPreference = 'Stop'
$authorCommit = 'b49ad3350988ca865be2210158301c1845d8c3a7'
$sourceName = 'file-operation-styler.wh.cpp'
$licenseName = 'FILE-OPERATION-STYLER-GPL-3.0.txt'
$upstream = "https://raw.githubusercontent.com/digart11/File-Operation-Styler/$authorCommit"
$output = [IO.Path]::GetFullPath($OutputDirectory)
$build = Join-Path $output ('build-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($build)

function Get-PinnedFile([string]$LocalFile, [string]$RemoteFile, [string]$Name, [string]$Sha256) {
    $destination = Join-Path $build $Name
    if ($LocalFile) {
        Copy-Item -LiteralPath (Resolve-Path -LiteralPath $LocalFile).Path -Destination $destination
    } else {
        Invoke-WebRequest -UseBasicParsing -TimeoutSec 45 -Uri "$upstream/$RemoteFile" -OutFile $destination
    }
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $Sha256) {
        throw "The upstream bytes do not match File Operation Styler 1.5.0 ($Name)."
    }
}

Get-PinnedFile $UpstreamSource $sourceName $sourceName '030A63CEFBD28BEE13F5E47921EAB8663D1C26BEF8FEE222AD3DB8E2A43B07EE'
Get-PinnedFile $UpstreamLicense 'LICENSE' $licenseName '8B1BA204BB69A0ADE2BFCF65EF294A920F6BB361B317DBA43C7EF29D96332B9B'

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio Build Tools with C++ support are required.' }
$installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools and the Windows SDK are required.' }
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$adapter = Join-Path $PSScriptRoot 'FileOperationPreview.cpp'
$name = 'MayBi.FileOperationPreview.exe'
$batch = Join-Path $build 'build-native.cmd'
$libraries = 'gdi32.lib gdiplus.lib user32.lib shell32.lib shlwapi.lib comctl32.lib uxtheme.lib advapi32.lib ole32.lib'
$compile = 'cl.exe /nologo /std:c++20 /utf-8 /EHsc /O2 /MT /GS /Gy /guard:cf /DUNICODE /D_UNICODE /DWINVER=0x0A00 /D_WIN32_WINNT=0x0A00 /I. /I"{0}" "{1}" /link /OUT:{2} /SUBSYSTEM:WINDOWS /ENTRY:mainCRTStartup /Brepro /OPT:REF /NXCOMPAT /DYNAMICBASE /HIGHENTROPYVA /guard:cf {3}' -f $PSScriptRoot, $adapter, $name, $libraries
$commands = @(
    '@echo off',
    ('call "{0}" >nul' -f $vcvars),
    'if errorlevel 1 exit /b %errorlevel%',
    ('cd /d "{0}"' -f $build),
    $compile,
    'if errorlevel 1 exit /b %errorlevel%',
    ('dumpbin.exe /headers /imports {0} > preview-pe.txt' -f $name)
)
[IO.File]::WriteAllLines($batch, $commands, [Text.Encoding]::Default)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "The preview compilation failed ($LASTEXITCODE)." }
$report = Get-Content -LiteralPath (Join-Path $build 'preview-pe.txt') -Raw
if ($report -notmatch '8664 machine \(x64\)' -or $report -match '\b(SetWindowsHookEx\w*|WriteProcessMemory|CreateRemoteThread\w*)\b') {
    throw 'The preview image did not satisfy the x64 standalone import check.'
}

$destination = Join-Path $output $name
Copy-Item -LiteralPath (Join-Path $build $name) -Destination $destination
Copy-Item -LiteralPath (Join-Path $build $licenseName) -Destination $output
$sourceArchive = Join-Path $output 'MayBi.FileOperationPreview-1.5.0-source.zip'
$bundle = @(
    (Join-Path $build $sourceName), (Join-Path $build $licenseName), $adapter,
    (Join-Path $PSScriptRoot 'windhawk_utils.h'), $PSCommandPath,
    (Join-Path $PSScriptRoot 'Test-Preview.ps1'), (Join-Path $PSScriptRoot 'README.md')
)
Compress-Archive -LiteralPath $bundle -DestinationPath $sourceArchive -Force
Get-FileHash -Algorithm SHA256 -LiteralPath $destination, $sourceArchive
