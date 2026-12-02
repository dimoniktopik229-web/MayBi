param(
    [ValidateSet('x64','ARM64')][string]$Architecture = 'x64',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'bin'),
    [string]$WorkDirectory = (Join-Path $PSScriptRoot '../../outputs/recording-native')
)
$ErrorActionPreference = 'Stop'
$commit = '646383234187efd3854e6b1069612b80c3ab9981'
$work = [IO.Path]::GetFullPath($WorkDirectory)
$output = Join-Path ([IO.Path]::GetFullPath($OutputDirectory)) $Architecture
$patch = Join-Path $PSScriptRoot 'source-ready.patch'
$wgcPatch = Join-Path $PSScriptRoot 'wgc-first-frame.patch'
$audioStopPatch = Join-Path $PSScriptRoot 'audio-stop.patch'
$stamp = $commit + ':' + (Get-FileHash -LiteralPath $patch -Algorithm SHA256).Hash + ':' + (Get-FileHash -LiteralPath $wgcPatch -Algorithm SHA256).Hash + ':' + (Get-FileHash -LiteralPath $audioStopPatch -Algorithm SHA256).Hash + ':' + (Get-FileHash -LiteralPath $PSCommandPath -Algorithm SHA256).Hash
$dll = Join-Path $output 'ScreenRecorderLib.dll'
$stampPath = Join-Path $output 'source-ready.stamp'
function Has-StartupGate([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return $false }
    $bytes = [IO.File]::ReadAllBytes($Path)
    $aligned = [Text.Encoding]::Unicode.GetString($bytes)
    $unaligned = [Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
    foreach ($marker in @('Timed out waiting for the selected capture sources.', 'Recording resources released; reporting completion')) {
        if (!$aligned.Contains($marker) -and !$unaligned.Contains($marker)) { return $false }
    }
    return $true
}
if ((Test-Path -LiteralPath $dll) -and (Test-Path -LiteralPath $stampPath) -and [IO.File]::ReadAllText($stampPath) -eq $stamp -and (Has-StartupGate $dll)) {
    Write-Output "Using source-ready ScreenRecorderLib ($Architecture)."
    return
}
New-Item -ItemType Directory -Force -Path $work,$output | Out-Null
function Download-Checked([string]$Uri,[string]$Path,[string]$Hash) {
    if (!(Test-Path -LiteralPath $Path) -or (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) {
        Invoke-WebRequest -Uri $Uri -OutFile $Path
    }
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne $Hash) { throw "Downloaded dependency checksum failed: $Path" }
}
$archive = Join-Path $work 'source.zip'
$references = Join-Path $work 'net48.zip'
Download-Checked "https://codeload.github.com/sskodje/ScreenRecorderLib/zip/$commit" $archive '6BB971BAA236DB6374E218B0220074963A19FABA5B5AF6D5FF60FE0D22C4B581'
Download-Checked 'https://api.nuget.org/v3-flatcontainer/microsoft.netframework.referenceassemblies.net48/1.0.3/microsoft.netframework.referenceassemblies.net48.1.0.3.nupkg' $references '8A7E348538E7EB91351696911689F49E3D4F63F8BAB517432BBE159B8B1104A2'
Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $work 'source') -Force
Expand-Archive -LiteralPath $references -DestinationPath (Join-Path $work 'net48') -Force
$source = Join-Path $work "source/ScreenRecorderLib-$commit"
# This extracted directory lives under the MayBi checkout. Give it its own git
# boundary: without one, git apply can resolve the parent repository and skip
# paths below an ignored outputs directory while still returning success.
& git -C $source init --quiet
if ($LASTEXITCODE -ne 0) { throw 'Unable to isolate the native source patch workspace.' }
foreach ($sourcePatch in @($patch,$wgcPatch,$audioStopPatch)) {
    & git -C $source apply --check $sourcePatch
    if ($LASTEXITCODE -ne 0) { throw 'Pinned native source does not match the startup patch.' }
    & git -C $source apply $sourcePatch
    if ($LASTEXITCODE -ne 0) { throw 'Native startup patch failed.' }
}
$patchedSource = [IO.File]::ReadAllText((Join-Path $source 'ScreenRecorderLibNative/RecordingManager.cpp'))
if (!$patchedSource.Contains('const ULONGLONG startupDeadline = GetTickCount64() + 10000;') -or !$patchedSource.Contains('Timed out waiting for the selected capture sources.')) {
    throw 'Native startup patch was not present in the actual compilation source.'
}
$patchedWgc = [IO.File]::ReadAllText((Join-Path $source 'ScreenRecorderLibNative/WindowsGraphicsCapture.cpp'))
if (!$patchedWgc.Contains('MayBi: this frame was consumed even though its initial size')) { throw 'The static-window first-frame patch was not applied.' }
$patchedWasapi = [IO.File]::ReadAllText((Join-Path $source 'ScreenRecorderLibNative/WASAPICapture.cpp'))
if (!$patchedWasapi.Contains('Observe shutdown between packets') -or !$patchedWasapi.Contains('memset(bufferData.get(), 0, size);') -or !$patchedSource.Contains('Recording resources released; reporting completion')) { throw 'The audio stop and lifecycle patch was not applied.' }
$vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
$installation = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$installation) { throw 'MSVC C++/CLI and ATL build tools are required for screen recording.' }
$msbuild = Join-Path $installation 'MSBuild/Current/Bin/MSBuild.exe'
$toolset = if (Test-Path -LiteralPath (Join-Path $installation 'MSBuild/Microsoft/VC/v180/Platforms/x64/PlatformToolsets/v145')) { 'v145' } else { 'v143' }
$referenceRoot = Join-Path $work 'net48/build/'
$referenceFramework = Join-Path $referenceRoot '.NETFramework/v4.8'
$compiler = Get-ChildItem (Join-Path $installation 'VC/Tools/MSVC') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$atl = Join-Path $compiler.FullName 'atlmfc'
if (!(Test-Path -LiteralPath (Join-Path $atl 'include/atlbase.h'))) {
    if ($toolset -ne 'v145') { throw 'Install the matching ATL component in MSVC Build Tools.' }
    # These build-only payloads are pinned official VS installer packages. They
    # stay in the workspace; no elevated installer or machine change is needed.
    $payloads = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'atl-payloads.json') -Raw | ConvertFrom-Json
    foreach ($payload in $payloads | Where-Object { $_.id -match '\.Headers\.' -or $_.id -match ('.' + $Architecture + '.base$') }) {
        $payloadArchive = Join-Path $work ($payload.id + '.zip')
        Download-Checked $payload.uri $payloadArchive $payload.sha256
        Expand-Archive -LiteralPath $payloadArchive -DestinationPath (Join-Path $work 'atl') -Force
    }
    $atl = Join-Path $work 'atl/Contents/VC/Tools/MSVC/14.51.36231/atlmfc'
}
$previousCompilerOptions = $env:_CL_
$previousLinkOptions = $env:LINK
$netfxImport = Join-Path $work "netfx-lib/$Architecture"
if ($Architecture -eq 'x64') {
    $sdkCab = Join-Path $work 'sdk_tools48.cab'
    Download-Checked 'https://download.visualstudio.microsoft.com/download/pr/33ce7103-7284-4a6b-9efc-a889c13bdcbb/131fa7cd8d661a151a13077a4bed21a4d187c5070b223c28fcf1a2bd1243d817/sdk_tools48.cab' $sdkCab '131fa7cd8d661a151a13077a4bed21a4d187c5070b223c28fcf1a2bd1243d817'
    New-Item -ItemType Directory -Force -Path $netfxImport | Out-Null
    & expand.exe '-F:SDK_netfx_libs_amd64_mscoree.lib_F' $sdkCab $netfxImport | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Unable to extract the official .NET Framework SDK import library.' }
    Copy-Item -LiteralPath (Join-Path $netfxImport 'SDK_netfx_libs_amd64_mscoree.lib_F') -Destination (Join-Path $netfxImport 'mscoree.lib') -Force
}
try {
    # v145 diagnoses the upstream C++17 coroutine compatibility path.
    $env:_CL_ = "$previousCompilerOptions /D_SILENCE_EXPERIMENTAL_COROUTINE_DEPRECATION_WARNINGS /I`"$atl/include`""
    $env:LINK = "$previousLinkOptions /LIBPATH:`"$atl/lib/$Architecture`" /LIBPATH:`"$netfxImport`""
    & $msbuild (Join-Path $source 'ScreenRecorderLib/ScreenRecorderLib.vcxproj') /m /t:Build /p:Configuration=Release "/p:Platform=$Architecture" "/p:PlatformToolset=$toolset" "/p:TargetFrameworkRootPath=$referenceRoot" "/p:FrameworkPathOverride=$referenceFramework" /p:TargetFrameworkVersion=v4.8 /v:minimal /nologo
    if ($LASTEXITCODE -ne 0) { throw 'Source-ready ScreenRecorderLib compilation failed. C++/CLI, ATL and Windows SDK are required.' }
} finally { $env:_CL_ = $previousCompilerOptions; $env:LINK = $previousLinkOptions }
$built = Join-Path $source "ScreenRecorderLib/bin/$Architecture/Release/ScreenRecorderLib.dll"
if (!(Test-Path -LiteralPath $built)) { throw "Native recording output is missing: $built" }
if (!(Has-StartupGate $built)) { throw 'Compiled recording DLL does not contain the source-ready startup gate.' }
Copy-Item -LiteralPath $built -Destination $dll -Force
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination (Join-Path $output 'ScreenRecorderLib-LICENSE.txt') -Force
[IO.File]::WriteAllText($stampPath,$stamp)
Get-FileHash -LiteralPath $dll -Algorithm SHA256
