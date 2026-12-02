param(
    [string]$Dotnet = 'dotnet',
    [string]$MayBiReleaseRepository = '',
    [string]$OutputDirectory = (Join-Path $PSScriptRoot 'artifacts'),
    [switch]$RunDiagnostics,
    [ValidateSet('win-x64','win-arm64')][string]$Runtime = 'win-x64',
    [Alias('CompileOnly')][switch]$SkipTests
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
if (!$SkipTests) {
    & $Dotnet run --project (Join-Path $PSScriptRoot 'tools/ReleaseFeedTests/ReleaseFeedTests.csproj') -c Release
    if ($LASTEXITCODE -ne 0) { throw 'MayBi release feed tests failed.' }
}
if (!$SkipTests) { & (Join-Path $PSScriptRoot 'tools\Test-SettingsScenes.ps1') }
if (!$SkipTests -and $canExecute) { & (Join-Path $PSScriptRoot 'tools\Test-UninstallPlan.ps1') }
$islandProject = Join-Path $PSScriptRoot 'src\MayBi\MayBi.csproj'
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
$recordingArchitecture = if ($Runtime -eq 'win-arm64') { 'ARM64' } else { 'x64' }
& (Join-Path $PSScriptRoot 'tools\screen-recorder-native\Build-Native.ps1') -Architecture $recordingArchitecture
$counterWorkerPayload = ''
$trayCapturePayload = ''
if ($Runtime -eq 'win-x64') {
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
}
# Leave assemblies file-backed at runtime. ZIP delivery still compresses the download;
# internal bundle compression would decompress the runtime assemblies into private RAM.
& $Dotnet publish $islandProject -c Release -r $Runtime --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=false -p:DebugType=None "-p:MayBiReleaseRepository=$MayBiReleaseRepository" "-p:NetworkCounterWorkerPayload=$counterWorkerPayload" "-p:TrayCaptureNativePayload=$trayCapturePayload" -o $outputPath --nologo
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
foreach ($notice in @('ScreenRecorderLib-LICENSE.txt','QRCoder-LICENSE.txt','ZXing.Net-LICENSE.txt','START-SHELL-APACHE-LICENSE.txt','EVERYTHING-ES-LICENSE.txt','LUCIDE-LICENSE.txt','MANROPE-OFL.txt', 'NAudio-LICENSE.txt', 'System.Speech-LICENSE.txt', 'DOTNET-LICENSE.txt', 'DOTNET-ThirdPartyNotices.txt','ROMAJI-ThirdPartyNotices.txt','LYRICS-LANGUAGE-LICENSE.txt','WINGET-INDEX-LICENSE.txt','WEBVIEW2-LICENSE.txt','WEBVIEW2-NOTICE.txt')) {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "licenses\$notice") -Destination (Join-Path $outputPath $notice) -Force
}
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
