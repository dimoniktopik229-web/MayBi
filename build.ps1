param(
    [string]$Dotnet = 'dotnet',
    [string]$MayBiReleaseRepository = '',
    [string]$ExplorerStyleNativeDirectory = '',
    [string]$NativeRunDialogPayload = '',
    [string]$NativeSettingsStylerDirectory = '',
    [string]$NativeFileOperationPreviewDirectory = '',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts'),
    [switch]$RunDiagnostics,
    [ValidateSet('win-x64','win-arm64')][string]$Runtime = 'win-x64',
    [Alias('CompileOnly')][switch]$SkipTests,
    [string]$SceneHostDirectory = '',
    [string]$SceneHostSourceArchive = '',
    [string]$BundledFFmpegPayload = ''
)
$ErrorActionPreference = 'Stop'
if ($Dotnet -eq 'dotnet') {
    $userDotnet = Join-Path $env:USERPROFILE '.dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $userDotnet) { $Dotnet = $userDotnet }
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
if ($SkipTests -and $RunDiagnostics) { throw 'CompileOnly/SkipTests cannot be combined with RunDiagnostics.' }
$hostArchitecture = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
$canExecute = $Runtime -eq "win-$hostArchitecture"
if ($RunDiagnostics -and !$canExecute) { throw 'Diagnostics require a host matching the target architecture.' }
if (!$BundledFFmpegPayload) {
    $cachedFFmpegPayload = Join-Path $PSScriptRoot "outputs/dependencies/ffmpeg/$Runtime/MayBi.FFmpeg.zip"
    $cachedFFmpegLock = Join-Path $PSScriptRoot "outputs/dependencies/ffmpeg/$Runtime/ffmpeg.lock.json"
    $pinnedFFmpegId = (Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'tools/ffmpeg/ffmpeg.lock.json') | ConvertFrom-Json).id
    # A payload prepared for an earlier pin is rebuilt instead of failing validation.
    $cachedFFmpegCurrent = (Test-Path -LiteralPath $cachedFFmpegPayload -PathType Leaf) -and (Test-Path -LiteralPath $cachedFFmpegLock -PathType Leaf) -and ((Get-Content -Raw -LiteralPath $cachedFFmpegLock | ConvertFrom-Json).id -eq $pinnedFFmpegId)
    if ($cachedFFmpegCurrent) { $BundledFFmpegPayload = $cachedFFmpegPayload }
    else {
        $ffmpegPackage = & (Join-Path $PSScriptRoot 'tools/ffmpeg/Prepare-FFmpeg.ps1') -Runtime $Runtime
        $BundledFFmpegPayload = $ffmpegPackage.Payload
    }
}
$ffmpegValidation = & (Join-Path $PSScriptRoot 'tools/ffmpeg/Test-FFmpegPayload.ps1') -Payload $BundledFFmpegPayload -Runtime $Runtime
$bundledFFmpegHash = $ffmpegValidation.Sha256
$sceneHostPackage = $null
$sceneSourcePackage = $null
# A scene companion kept beside the repository goes into every local x64 build.
$autoSceneHost = $false
$localSceneHost = if ($env:MAYBI_SCENE_HOST) { $env:MAYBI_SCENE_HOST } else { Join-Path (Split-Path $PSScriptRoot -Parent) 'MayBi-SceneHost' }
if (!$SceneHostDirectory -and $Runtime -eq 'win-x64' -and (Test-Path -LiteralPath (Join-Path $localSceneHost 'MayBi.SceneHost.exe') -PathType Leaf)) {
    $SceneHostDirectory = $localSceneHost
    $autoSceneHost = $true
}
# A local companion may keep its corresponding source beside it (or name it in MAYBI_SCENE_HOST_SOURCE).
if ($autoSceneHost -and !$SceneHostSourceArchive) {
    $localSource = if ($env:MAYBI_SCENE_HOST_SOURCE) { $env:MAYBI_SCENE_HOST_SOURCE } else {
        @((Join-Path $localSceneHost 'MayBi.SceneHost-source.zip'), (Join-Path (Split-Path $localSceneHost -Parent) 'MayBi.SceneHost-source.zip')) |
            Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
    if ($localSource) { $SceneHostSourceArchive = $localSource }
}
# Otherwise use the companion pinned in tools/workshop-scene-live/scenehost.lock.json (CI and release builds).
if (!$SceneHostDirectory -and $Runtime -eq 'win-x64') {
    $pinnedSceneHost = & (Join-Path $PSScriptRoot 'tools/workshop-scene-live/Prepare-SceneHost.ps1')
    if ($pinnedSceneHost) {
        $SceneHostDirectory = $pinnedSceneHost.Directory
        if (!$SceneHostSourceArchive) { $SceneHostSourceArchive = $pinnedSceneHost.SourceArchive }
        $autoSceneHost = $true
    }
}
if ($SceneHostDirectory) {
    if ($Runtime -ne 'win-x64') { throw 'The validated MayBi scene companion runs on x64.' }
    $sceneHostPackage = Get-Item -LiteralPath $SceneHostDirectory
    if (!$sceneHostPackage.PSIsContainer -or ($sceneHostPackage.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Choose a MayBi scene host package folder.'
    }
    foreach ($file in @('MayBi.SceneHost.exe','avcodec-62.dll','avformat-62.dll','avutil-60.dll','libc++.dll','libunwind.dll','swresample-6.dll','swscale-9.dll','LICENSE-GPL.txt','THIRD-PARTY-NOTICES.md')) {
        if (!(Test-Path -LiteralPath (Join-Path $sceneHostPackage.FullName $file) -PathType Leaf)) { throw "The MayBi scene host package is incomplete: $file" }
    }
    if (Get-ChildItem -LiteralPath $sceneHostPackage.FullName -Force -Recurse | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) {
        throw 'The scene host package contains a linked file or folder.'
    }
}
if ($SceneHostSourceArchive) {
    if (!$sceneHostPackage) { throw 'A SceneHost source archive requires its runtime package directory.' }
    $sceneSetupScript = Join-Path $PSScriptRoot 'tools/workshop-scene-live/Install-MayBi-With-Scenes.ps1'
    & $sceneSetupScript -ValidateOnly -SceneHostDirectory $sceneHostPackage.FullName -SceneHostSourceArchive $SceneHostSourceArchive
    $sceneSourcePackage = Get-Item -LiteralPath $SceneHostSourceArchive
}
if (!$SkipTests) {
    & $Dotnet run --project (Join-Path $PSScriptRoot 'tools/ReleaseFeedTests/ReleaseFeedTests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'MayBi release feed tests failed.' }
}
if (!$SkipTests) { & (Join-Path $PSScriptRoot 'tools\Test-SettingsScenes.ps1') }
if (!$SkipTests) { & (Join-Path $PSScriptRoot 'tools\workshop-scene-live\Test-SceneHostPackaging.ps1') }
# The setup carries the companion; the installer puts it in <app>\SceneHost, where MayBi finds it.
$sceneHostPayload = ''
if ($sceneHostPackage) {
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $payloadDirectory = Join-Path $PSScriptRoot 'outputs\scene-host-payload\win-x64'
    New-Item -ItemType Directory -Force -Path $payloadDirectory | Out-Null
    $sceneHostPayload = Join-Path $payloadDirectory 'MayBi.SceneHost.zip'
    if (Test-Path -LiteralPath $sceneHostPayload) { Remove-Item -LiteralPath $sceneHostPayload -Force }
    $payloadArchive = [IO.Compression.ZipFile]::Open($sceneHostPayload, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem -LiteralPath $sceneHostPackage.FullName -File -Recurse -Force | Sort-Object FullName) {
            $relative = $file.FullName.Substring($sceneHostPackage.FullName.Length).TrimStart('\', '/').Replace('\', '/')
            if ($relative -notmatch '/' -and ($file.Extension -eq '.zip' -or $file.Name -eq '.maybi-scene-host')) { continue }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($payloadArchive, $file.FullName, $relative, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $payloadArchive.Dispose() }
}
if (!$SkipTests -and $canExecute) { & (Join-Path $PSScriptRoot 'tools\Test-UninstallPlan.ps1') }
$islandProject = Join-Path $PSScriptRoot 'src\MayBi\MayBi.csproj'
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
$recordingArchitecture = if ($Runtime -eq 'win-arm64') { 'ARM64' } else { 'x64' }
& (Join-Path $PSScriptRoot 'tools\screen-recorder-native\Build-Native.ps1') -Architecture $recordingArchitecture
$explorerSelectionDirectory = Join-Path $PSScriptRoot "outputs\shell-selection-native\$Runtime"
& (Join-Path $PSScriptRoot 'tools\shell-selection\Build-Native.ps1') -Architecture $recordingArchitecture -OutputDirectory $explorerSelectionDirectory
if ($LASTEXITCODE -ne 0) { throw 'MayBi Shell selection bridge compilation failed.' }
$explorerSelectionPayload = Join-Path $explorerSelectionDirectory 'MayBi.ExplorerSelection.exe'
if (!(Test-Path -LiteralPath $explorerSelectionPayload -PathType Leaf)) { throw 'MayBi Shell selection bridge payload is missing.' }
$explorerLauncherProject = Join-Path $PSScriptRoot 'src\MayBi.ExplorerLauncher\MayBi.ExplorerLauncher.csproj'
$explorerLauncherPublish = Join-Path $PSScriptRoot "outputs\explorer-launcher-native\$Runtime"
& $Dotnet publish $explorerLauncherProject -c Release -r $Runtime -o $explorerLauncherPublish --nologo
if ($LASTEXITCODE -ne 0) { throw 'MayBi File Explorer launcher compilation failed.' }
$explorerLauncherPayload = Join-Path $explorerLauncherPublish 'MayBi.ExplorerLauncher.exe'
if (!(Test-Path -LiteralPath $explorerLauncherPayload -PathType Leaf)) { throw 'MayBi File Explorer launcher payload is missing.' }
$counterWorkerPayload = ''
$trayCapturePayload = ''
$lockScreenPayload = ''
$startupServicePublish = Join-Path $PSScriptRoot "outputs\startup-service-staging\$Runtime"
# Native AOT: one small executable, no bundled .NET runtime (the self-contained bundle it replaced was 71 MB).
& $Dotnet publish (Join-Path $PSScriptRoot 'src\MayBi.StartupService\MayBi.StartupService.csproj') -c Release -r $Runtime -o $startupServicePublish --nologo
if ($LASTEXITCODE -ne 0) { throw 'MayBi startup service payload compilation failed.' }
$startupServicePayload = Join-Path $startupServicePublish 'MayBi.StartupService.exe'
if ($canExecute) {
    & $startupServicePayload --self-test
    if ($LASTEXITCODE -ne 0) { throw 'MayBi startup service policy checks failed.' }
}
if ($Runtime -eq 'win-x64') {
    if (!$NativeRunDialogPayload) {
        try {
            $runDialogDirectory = Join-Path $PSScriptRoot 'outputs\native-run-dialog\win-x64'
            & (Join-Path $PSScriptRoot 'tools\native-run-dialog\Build-Native.ps1') -OutputDirectory $runDialogDirectory
            $NativeRunDialogPayload = Join-Path $runDialogDirectory 'MayBi.NativeRunDialog.dll'
            if (!(Test-Path -LiteralPath $NativeRunDialogPayload -PathType Leaf)) { throw 'Windows Run dialog payload is missing.' }
        } catch {
            $NativeRunDialogPayload = ''
            Write-Warning ("Native Windows Run styling is unavailable in this build. " + $_.Exception.Message)
        }
    }
    if (!$NativeSettingsStylerDirectory) {
        try {
            $settingsStylerDirectory = Join-Path $PSScriptRoot 'outputs\native-settings-styler\win-x64'
            & (Join-Path $PSScriptRoot 'tools\native-settings-styler\Build-Native.ps1') -OutputDirectory $settingsStylerDirectory
            foreach ($name in 'MayBi.NativeSettingsStyler.dll','WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt','MayBi.NativeSettingsStyler-1.2.1-source.zip') {
                if (!(Test-Path -LiteralPath (Join-Path $settingsStylerDirectory $name) -PathType Leaf)) { throw "Windows Settings styling file is missing: $name" }
            }
            $NativeSettingsStylerDirectory = $settingsStylerDirectory
        } catch {
            $NativeSettingsStylerDirectory = ''
            Write-Warning ("Native Windows Settings styling is unavailable in this build. " + $_.Exception.Message)
        }
    }
    if (!$NativeFileOperationPreviewDirectory) {
        try {
            $operationPreview = Join-Path $PSScriptRoot 'outputs\native-file-operation\win-x64'
            & (Join-Path $PSScriptRoot 'tools\native-file-operation\Build-Native.ps1') -OutputDirectory $operationPreview
            $NativeFileOperationPreviewDirectory = $operationPreview
        } catch {
            Write-Warning ("The File Operation Styler preview is unavailable. " + $_.Exception.Message)
        }
    }
    $counterProject = Join-Path $PSScriptRoot 'src\MayBi.NetworkCounters\MayBi.NetworkCounters.csproj'
    $counterPublish = Join-Path $PSScriptRoot 'outputs\network-counter-native\publish'
    & $Dotnet publish $counterProject -c Release -r win-x64 -o $counterPublish --nologo
    if ($LASTEXITCODE -eq 0) { $counterWorkerPayload = Join-Path $counterPublish 'MayBi.NetworkCounters.exe' }
    else { Write-Warning 'Automatic TCP helper is unavailable in this build; ordinary MayBi and explicit interactive counter access remain available.' }
    try {
        $trayCaptureDirectory = Join-Path $PSScriptRoot 'tools\native-tray-capture\bin\native'
        & (Join-Path $PSScriptRoot 'tools\native-tray-capture\Build-Native.ps1') -OutputDirectory $trayCaptureDirectory
        if ($LASTEXITCODE -ne 0) { throw 'Native tray observer compilation failed.' }
        $trayCapturePayload = Join-Path $trayCaptureDirectory 'MayBi.TrayCapture.Native.dll'
        if (!(Test-Path -LiteralPath $trayCapturePayload)) { throw 'Native tray observer payload is missing.' }
    } catch {
        $trayCapturePayload = ''
        Write-Warning 'Native tray context capture is unavailable in this build; ordinary MayBi remains available. No compiler is installed automatically.'
    }
    try {
        $lockScreenDirectory = Join-Path $PSScriptRoot 'outputs\native-lock-screen\win-x64'
        & (Join-Path $PSScriptRoot 'native\LockScreenMod\standalone\Build-Native.ps1') -OutputDirectory $lockScreenDirectory
        $lockScreenPayload = Join-Path $lockScreenDirectory 'MayBi.LockScreen.dll'
        if (!(Test-Path -LiteralPath $lockScreenPayload)) { throw 'Lock screen host payload is missing.' }
    } catch {
        $lockScreenPayload = ''
        Write-Warning ('MayBi lock screen host is unavailable in this build. ' + $_.Exception.Message)
    }
}
# Leave assemblies file-backed at runtime. ZIP delivery still compresses the download;
# internal bundle compression would decompress the runtime assemblies into private RAM.
& $Dotnet publish $islandProject -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -p:DebugType=None "-p:MayBiReleaseRepository=$MayBiReleaseRepository" "-p:NetworkCounterWorkerPayload=$counterWorkerPayload" "-p:StartupServicePayload=$startupServicePayload" "-p:TrayCaptureNativePayload=$trayCapturePayload" "-p:LockScreenNativePayload=$lockScreenPayload" "-p:NativeRunDialogPayload=$NativeRunDialogPayload" "-p:NativeSettingsStylerDirectory=$NativeSettingsStylerDirectory" "-p:NativeFileOperationPreviewDirectory=$NativeFileOperationPreviewDirectory" "-p:ExplorerStyleNativeDirectory=$ExplorerStyleNativeDirectory" "-p:ExplorerLauncherPayload=$explorerLauncherPayload" "-p:ExplorerSelectionPayload=$explorerSelectionPayload" "-p:BundledFFmpegPayload=$BundledFFmpegPayload" "-p:BundledFFmpegPayloadSha256=$bundledFFmpegHash" "-p:SceneHostPayload=$sceneHostPayload" -o $outputPath --nologo
if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
$executable = Join-Path $outputPath 'MayBi.exe'
$peStream=[IO.File]::OpenRead($executable)
$peReader=[IO.BinaryReader]::new($peStream)
try {
    if ($peStream.Length -lt 64 -or $peReader.ReadUInt16() -ne 0x5A4D) { throw 'Invalid published executable.' }
    $peStream.Position=0x3C;$peOffset=$peReader.ReadInt32()
    if ($peOffset -lt 64 -or $peOffset -gt $peStream.Length-6) { throw 'Invalid published PE header.' }
    $peStream.Position=$peOffset
    $expectedMachine=if($Runtime -eq 'win-arm64'){0xAA64}else{0x8664}
    if ($peReader.ReadUInt32() -ne 0x4550 -or $peReader.ReadUInt16() -ne $expectedMachine) { throw "Published executable does not match $Runtime." }
} finally { $peReader.Dispose();$peStream.Dispose() }
Copy-Item -LiteralPath $executable -Destination (Join-Path $outputPath "MayBi-$Runtime-Setup.exe") -Force
# Retain the local build alias; official release assets always use the RID-qualified name.
Copy-Item -LiteralPath $executable -Destination (Join-Path $outputPath 'MayBi-Setup.exe') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'LICENSE') -Destination (Join-Path $outputPath 'LICENSE') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'tools/steam-explorer/STEAM-GAMES-IN-EXPLORER-LICENSE.txt') -Destination $outputPath
if ($NativeFileOperationPreviewDirectory) {
    foreach ($name in 'FILE-OPERATION-STYLER-GPL-3.0.txt','MayBi.FileOperationPreview-1.5.0-source.zip') {
        Copy-Item -LiteralPath (Join-Path $NativeFileOperationPreviewDirectory $name) -Destination $outputPath
    }
}
if ($NativeSettingsStylerDirectory) {
    foreach ($name in 'WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt','MayBi.NativeSettingsStyler-1.2.1-source.zip') {
        Copy-Item -LiteralPath (Join-Path $NativeSettingsStylerDirectory $name) -Destination $outputPath
    }
}
foreach ($notice in (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'licenses') -File -Filter '*.txt')) {
    Copy-Item -LiteralPath $notice.FullName -Destination $outputPath -Force
}
if ($sceneHostPackage) {
    # Keep the optional GPL scene companion as a separate component with its notices.
    # A local install can pass this directory to MayBi-Setup.exe with --scene-host-dir.
    $publishedSceneHost = Join-Path $outputPath 'SceneHost'
    if ($sceneHostPackage.FullName -ne $publishedSceneHost) {
        if (!(Test-Path -LiteralPath $publishedSceneHost)) { Copy-Item -LiteralPath $sceneHostPackage.FullName -Destination $publishedSceneHost -Recurse }
        elseif (!$autoSceneHost) { throw 'Use a fresh output folder for a separate scene companion package.' }
    }
}
if ($sceneSourcePackage) {
    $publishedSceneSource = Join-Path $outputPath 'MayBi.SceneHost-source.zip'
    if ($sceneSourcePackage.FullName -ne $publishedSceneSource) {
        Copy-Item -LiteralPath $sceneSourcePackage.FullName -Destination $publishedSceneSource
    }
    Copy-Item -LiteralPath $sceneSetupScript -Destination $outputPath
}
# Show what the setup is made of, so a size change is visible in every build log.
try { & (Join-Path $PSScriptRoot 'tools\Get-PackageSizeReport.ps1') -Executable $executable -SceneHostDirectory (Join-Path $outputPath 'SceneHost') }
catch { Write-Warning ('The package size report is unavailable. ' + $_.Exception.Message) }
if (!$SkipTests -and $canExecute) {
    $testProcess = Start-Process -FilePath $executable -ArgumentList @('--self-test', '--report', ('"' + (Join-Path $outputPath 'unit-report.txt') + '"')) -WindowStyle Hidden -PassThru -Wait
    if ($testProcess.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $outputPath 'unit-report.txt') -ErrorAction SilentlyContinue | Where-Object { $_ -like 'FAIL  *' -or $_ -like 'RESULT:*' } | Write-Output
        throw 'Logic tests failed. See unit-report.txt.'
    }
} else { Write-Output "Runtime checks not executed for $Runtime (SkipTests=$SkipTests; native host=$hostArchitecture)." }
if ($RunDiagnostics) {
    $diagnosticPath = Join-Path $outputPath 'diagnostics'
    $diagnosticStarted = [DateTime]::UtcNow
    $diagnosticProcess = Start-Process -FilePath $executable -ArgumentList @('--isolated-diagnostics','--diagnostics', ('"' + $diagnosticPath + '"')) -WindowStyle Hidden -PassThru -Wait
    if ($diagnosticProcess.ExitCode -ne 0) { throw 'Integration checks failed. Read diagnostics\integration-report.txt.' }
    $diagnosticReport = Join-Path $diagnosticPath 'integration-report.txt'
    if (!(Test-Path -LiteralPath $diagnosticReport) -or (Get-Item -LiteralPath $diagnosticReport).LastWriteTimeUtc -lt $diagnosticStarted.AddSeconds(-1)) { throw 'Diagnostics did not produce a fresh report. Close other MayBi instances and try again.' }
}
Write-Output "Completed: $outputPath"
