param(
    [string]$OutputDirectory = "$PSScriptRoot/bin/native",
    [Alias('SourcePath')][string]$UpstreamSource,
    [string]$WinUIPackage,
    [string]$WebView2Package
)

$ErrorActionPreference = 'Stop'
$commit = 'ecb4b86d0e225b72c8b04ba636c260554129fefa'
$lfHash = '0F83FD190ADC2089E068B517694FBE180BB4E81BE89D688F5A165718C7B9BE2E'
$crlfHash = 'F80EAF444CD20D4153A02A5B23ACC9D00BA4899993253D9D0A215FC9F4E5EEB4'
$upstreamName = 'windows-11-settings-styler.wh.cpp'
$winUiVersion = '2.8.7'
$winUiHash = '79207B10FE243EB1A8DCDC29BECEBA2F472F145ED31F147F7AE3F43B0659C9F7'
$winUiEntry = 'lib/uap10.0/Microsoft.UI.Xaml.winmd'
# Declared dependency of Microsoft.UI.Xaml 2.8.7; its metadata names WebView2 types.
$webViewVersion = '1.0.2849.39'
$webViewHash = '099EC21F62E0E29EF9D9A991D096421EFB256BDFDB64984216395736043560FD'
$webViewEntry = 'lib/Microsoft.Web.WebView2.Core.winmd'
$licenseName = 'WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt'
$sourceArchiveName = 'MayBi.NativeSettingsStyler-1.2.1-source.zip'
$output = [IO.Path]::GetFullPath($OutputDirectory)
$build = Join-Path $output ('build-' + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($build)
$pinnedSource = Join-Path $build $upstreamName

# Invoke-WebRequest in Windows PowerShell 5.1 can leave a cut-off file without an error. curl reports it
# and continues from where it stopped. The caller still checks the pinned hash.
function Get-NuGetPackage([string]$Id, [string]$Version, [string]$Path) {
    $uri = "https://api.nuget.org/v3-flatcontainer/$Id/$Version/$Id.$Version.nupkg"
    & curl.exe --silent --show-error --fail --location --retry 8 --retry-all-errors --continue-at - --max-time 900 --output $Path $uri
    if ($LASTEXITCODE -ne 0) { throw "Could not download $Id $Version (curl $LASTEXITCODE)." }
}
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
if ($hash -ne $crlfHash) { throw 'The upstream bytes do not match Windows 11 Settings Styler 1.2.1.' }

# The author source includes the Windhawk-bundled WinUI 2 projection. Generate the same C++/WinRT
# namespace from the pinned Microsoft.UI.Xaml metadata. The headers are used only while compiling.
$winUiPackagePath = Join-Path $build 'microsoft.ui.xaml.nupkg'
if ($WinUIPackage) {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $WinUIPackage).Path -Destination $winUiPackagePath
} else {
    Get-NuGetPackage 'microsoft.ui.xaml' $winUiVersion $winUiPackagePath
}
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $winUiPackagePath).Hash -ne $winUiHash) {
    throw "The package bytes do not match Microsoft.UI.Xaml $winUiVersion."
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$winmd = Join-Path $build 'Microsoft.UI.Xaml.winmd'
$package = [IO.Compression.ZipFile]::OpenRead($winUiPackagePath)
try {
    $entry = $package.GetEntry($winUiEntry)
    if (!$entry) { throw "Microsoft.UI.Xaml $winUiVersion does not contain $winUiEntry." }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $winmd, $true)
} finally { $package.Dispose() }

$webViewPackagePath = Join-Path $build 'microsoft.web.webview2.nupkg'
if ($WebView2Package) {
    Copy-Item -LiteralPath (Resolve-Path -LiteralPath $WebView2Package).Path -Destination $webViewPackagePath
} else {
    Get-NuGetPackage 'microsoft.web.webview2' $webViewVersion $webViewPackagePath
}
if ((Get-FileHash -Algorithm SHA256 -LiteralPath $webViewPackagePath).Hash -ne $webViewHash) {
    throw "The package bytes do not match Microsoft.Web.WebView2 $webViewVersion."
}
$webViewWinmd = Join-Path $build 'Microsoft.Web.WebView2.Core.winmd'
$package = [IO.Compression.ZipFile]::OpenRead($webViewPackagePath)
try {
    $entry = $package.GetEntry($webViewEntry)
    if (!$entry) { throw "Microsoft.Web.WebView2 $webViewVersion does not contain $webViewEntry." }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $webViewWinmd, $true)
} finally { $package.Dispose() }

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Visual Studio Build Tools with C++ support are required.' }
$installation = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'Installed MSVC x64 tools and the Windows SDK with C++/WinRT are required.' }
$vcvars = Join-Path $installation 'VC/Auxiliary/Build/vcvars64.bat'
$adapter = Join-Path $PSScriptRoot 'SettingsStylerAdapter.cpp'
$dll = Join-Path $build 'MayBi.NativeSettingsStyler.dll'
$batch = Join-Path $build 'build-native.cmd'
$projection = Join-Path $build 'winui'
$libraries = 'dwmapi.lib gdi32.lib user32.lib shell32.lib shlwapi.lib comctl32.lib version.lib imm32.lib comdlg32.lib d2d1.lib dwrite.lib advapi32.lib ole32.lib uuid.lib windowscodecs.lib runtimeobject.lib oleaut32.lib'
$generate = 'cppwinrt.exe -in "{0}" -in "{2}" -ref sdk -out "{1}"' -f $winmd, $projection, $webViewWinmd
$compile = 'cl.exe /nologo /std:c++20 /utf-8 /EHsc /bigobj /O2 /MT /GS /Gy /guard:cf /LD /DUNICODE /D_UNICODE /DWINVER=0x0A00 /D_WIN32_WINNT=0x0A00 /I. /I"{0}" /I"{1}" "{2}" /link /OUT:MayBi.NativeSettingsStyler.dll /Brepro /OPT:REF /NXCOMPAT /DYNAMICBASE /HIGHENTROPYVA /guard:cf {3}' -f $PSScriptRoot, $projection, $adapter, $libraries
$commands = @(
    '@echo off',
    ('call "{0}" >nul' -f $vcvars),
    'if errorlevel 1 exit /b %errorlevel%',
    ('cd /d "{0}"' -f $build),
    $generate,
    'if errorlevel 1 exit /b %errorlevel%',
    $compile,
    'if errorlevel 1 exit /b %errorlevel%',
    'where dumpbin.exe > dumpbin-path.txt'
)
[IO.File]::WriteAllLines($batch, $commands, [Text.Encoding]::Default)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "Native compilation failed ($LASTEXITCODE)." }
$dumpbin = Get-Content -LiteralPath (Join-Path $build 'dumpbin-path.txt') -TotalCount 1
& (Join-Path $PSScriptRoot 'Test-AdapterBinary.ps1') -Dll $dll -Dumpbin $dumpbin | Out-Null

$destination = Join-Path $output 'MayBi.NativeSettingsStyler.dll'
Copy-Item -LiteralPath $dll -Destination $destination
Copy-Item -LiteralPath (Join-Path $PSScriptRoot $licenseName) -Destination $output

# GPL-3.0 corresponding source: the verified author file, the adapter, the API replacement and the build scripts.
$sourceArchive = Join-Path $output $sourceArchiveName
$bundle = @(
    $pinnedSource, (Join-Path $PSScriptRoot $licenseName), $adapter,
    (Join-Path $PSScriptRoot 'windhawk_utils.h'), $PSCommandPath,
    (Join-Path $PSScriptRoot 'Test-AdapterBinary.ps1'), (Join-Path $PSScriptRoot 'README.md')
)
Compress-Archive -LiteralPath $bundle -DestinationPath $sourceArchive -Force
Get-FileHash -Algorithm SHA256 -LiteralPath $destination, $sourceArchive
