param(
    [ValidateSet('win-x64','win-arm64')][string]$Runtime = 'win-x64',
    [string]$OutputDirectory = '',
    [string]$CacheDirectory = '',
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$OutputDirectory) { $OutputDirectory = Join-Path $repo "outputs/dependencies/ffmpeg/$Runtime" }
if (!$CacheDirectory) { $CacheDirectory = Join-Path $repo 'outputs/dependencies/ffmpeg/downloads' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$CacheDirectory = [IO.Path]::GetFullPath($CacheDirectory)
$pin = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'ffmpeg.lock.json') | ConvertFrom-Json
$runtimePin = $pin.runtimes.$Runtime
New-Item -ItemType Directory -Force -Path $OutputDirectory,$CacheDirectory | Out-Null
function Get-PinnedArchive([string]$Url,[string]$Hash,[string]$Name) {
    $destination = Join-Path $CacheDirectory $Name
    # A cache left by an earlier pin is replaced by the archive the current pin names.
    if ((Test-Path -LiteralPath $destination -PathType Leaf) -and !$Offline -and (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $Hash) {
        Remove-Item -LiteralPath $destination -Force
    }
    if (!(Test-Path -LiteralPath $destination -PathType Leaf)) {
        if ($Offline) { throw "The pinned FFmpeg cache is incomplete: $Name" }
        & curl.exe --fail --location --retry 3 --retry-all-errors --silent --show-error --output $destination $Url
        if ($LASTEXITCODE -ne 0) { throw "FFmpeg download failed: $Name ($Url)" }
    }
    $actual = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
    if ($actual -ne $Hash) { throw "FFmpeg SHA256 mismatch: $Name (expected $($Hash.ToLowerInvariant()), got $($actual.ToLowerInvariant()))" }
    return $destination
}
function Write-Utf8([string]$Path,[string]$Text) {
    [IO.File]::WriteAllText($Path,($Text -replace "`r?`n","`r`n"),[Text.UTF8Encoding]::new($false))
}
function Get-PeMachine([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    $reader = [IO.BinaryReader]::new($stream)
    try {
        if ($stream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D) { throw "Invalid FFmpeg PE: $Path" }
        $stream.Position = 0x3c
        $offset = $reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt $stream.Length-6) { throw "Invalid FFmpeg PE offset: $Path" }
        $stream.Position = $offset
        if ($reader.ReadUInt32() -ne 0x4550) { throw "Invalid FFmpeg PE signature: $Path" }
        return $reader.ReadUInt16()
    } finally { $reader.Dispose(); $stream.Dispose() }
}
$archive = Get-PinnedArchive $runtimePin.url $runtimePin.sha256 "ffmpeg-$Runtime-upstream.zip"
$sourceArchive = Get-PinnedArchive $pin.source.url $pin.source.sha256 'ffmpeg-source.zip'
$buildArchive = Get-PinnedArchive $pin.buildScripts.url $pin.buildScripts.sha256 'build-scripts.zip'
$work = Join-Path $OutputDirectory ('prepare-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
$stage = Join-Path $work 'payload'
New-Item -ItemType Directory -Path $stage,(Join-Path $stage 'licenses') | Out-Null
try {
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $work 'upstream')
    $upstream = @(Get-ChildItem -LiteralPath (Join-Path $work 'upstream') -Directory)
    if ($upstream.Count -ne 1) { throw 'Unexpected FFmpeg archive layout.' }
    $bin = Join-Path $upstream[0].FullName 'bin'
    $runtimeFiles = @((Get-Item -LiteralPath (Join-Path $bin 'ffmpeg.exe'))) + @(Get-ChildItem -LiteralPath $bin -File -Filter '*.dll')
    $expectedMachine = if ($Runtime -eq 'win-arm64') { 0xAA64 } else { 0x8664 }
    foreach ($file in $runtimeFiles) {
        if ((Get-PeMachine $file.FullName) -ne $expectedMachine) { throw "FFmpeg architecture mismatch: $($file.Name)" }
        Copy-Item -LiteralPath $file.FullName -Destination $stage
    }
    foreach ($required in @('ffmpeg.exe','avcodec-63.dll','avdevice-63.dll','avfilter-12.dll','avformat-63.dll','avutil-61.dll','swresample-7.dll','swscale-10.dll')) {
        if (!(Test-Path -LiteralPath (Join-Path $stage $required) -PathType Leaf)) { throw "Missing FFmpeg runtime file: $required" }
    }
    Copy-Item -LiteralPath (Join-Path $upstream[0].FullName 'LICENSE.txt') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $repo 'licenses/FFmpeg-NOTICE.txt') -Destination $stage
    Expand-Archive -LiteralPath $sourceArchive -DestinationPath (Join-Path $work 'source')
    $ffmpegSource = @(Get-ChildItem -LiteralPath (Join-Path $work 'source') -Directory)[0].FullName
    foreach ($license in (Get-ChildItem -LiteralPath $ffmpegSource -File | Where-Object { $_.Name -match '^(COPYING|LICENSE)' })) {
        Copy-Item -LiteralPath $license.FullName -Destination (Join-Path $stage 'licenses')
    }
    Expand-Archive -LiteralPath $buildArchive -DestinationPath (Join-Path $work 'build')
    $buildSource = @(Get-ChildItem -LiteralPath (Join-Path $work 'build') -Directory)[0].FullName
    Copy-Item -LiteralPath (Join-Path $buildSource 'LICENSE') -Destination (Join-Path $stage 'licenses/FFmpeg-Builds-MIT.txt')
    $dependencies = @(Get-ChildItem -LiteralPath (Join-Path $buildSource 'scripts.d') -File -Recurse -Filter '*.sh' | Sort-Object FullName | ForEach-Object {
        $script = Get-Content -Raw -LiteralPath $_.FullName
        $repoMatch = [regex]::Match($script,'(?m)^SCRIPT_REPO="([^"]+)"')
        $commitMatch = [regex]::Match($script,'(?m)^SCRIPT_COMMIT="([^"]+)"')
        [ordered]@{ script = $_.FullName.Substring($buildSource.Length+1).Replace('\','/'); repository = $repoMatch.Groups[1].Value; revision = $commitMatch.Groups[1].Value; customDownload = $script.Contains('ffbuild_dockerdl()') }
    })
    $sourceInfo = [ordered]@{ lock = $pin; dependencyRecipes = $dependencies; sourceCollectionComplete = $false }
    Write-Utf8 (Join-Path $stage 'SOURCES.json') ($sourceInfo | ConvertTo-Json -Depth 12)
    $hostRid = 'win-' + [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
    if ($hostRid -eq $Runtime) {
        $configuration = & (Join-Path $stage 'ffmpeg.exe') -hide_banner -version 2>&1 | Out-String -Width 4096
        if ($LASTEXITCODE -ne 0 -or $configuration -notmatch [regex]::Escape($pin.version) -or $configuration -notmatch '--enable-libx264' -or $configuration -notmatch '--enable-gpl' -or $configuration -match '--enable-nonfree') { throw 'Unexpected FFmpeg version/configuration.' }
        Write-Utf8 (Join-Path $stage 'BUILD-CONFIGURATION.txt') $configuration
    } else {
        # The matching target's docs contain the configuration generated by configure.
        $html = Get-Content -Raw -LiteralPath (Join-Path $upstream[0].FullName 'doc/ffmpeg.html')
        $configuration = [regex]::Match($html,'(?s)FFmpeg configuration:.*?(?=</p>|</div>)').Value
        Write-Utf8 (Join-Path $stage 'BUILD-CONFIGURATION.txt') ("Native PE architecture verified; not executed on $hostRid. Build: $($pin.version). Recipe: ./build.sh $($runtimePin.target) gpl-shared 9.1`r`n" + $configuration)
    }
    $files = @(Get-ChildItem -LiteralPath $stage -File -Recurse | Sort-Object FullName | ForEach-Object { [ordered]@{ path = $_.FullName.Substring($stage.Length+1).Replace('\','/'); sha256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); length = $_.Length } })
    $manifest = [ordered]@{ id = $pin.id; runtimeIdentifier = $Runtime; executableSha256 = (Get-FileHash -LiteralPath (Join-Path $stage 'ffmpeg.exe') -Algorithm SHA256).Hash.ToLowerInvariant(); upstreamArchiveSha256 = $runtimePin.sha256; files = $files }
    Write-Utf8 (Join-Path $stage 'manifest.json') ($manifest | ConvertTo-Json -Depth 6)
    $payload = Join-Path $OutputDirectory 'MayBi.FFmpeg.zip'
    $temporaryPayload = Join-Path $work 'MayBi.FFmpeg.zip'
    $stream = [IO.File]::Open($temporaryPayload,[IO.FileMode]::CreateNew)
    $zip = [IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in (Get-ChildItem -LiteralPath $stage -File -Recurse | Sort-Object FullName)) {
            $relative = $file.FullName.Substring($stage.Length+1).Replace('\','/')
            $entry = $zip.CreateEntry($relative,[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $inputStream = [IO.File]::OpenRead($file.FullName)
            $outputStream = $entry.Open()
            try { $inputStream.CopyTo($outputStream) } finally { $inputStream.Dispose(); $outputStream.Dispose() }
        }
    } finally { $zip.Dispose(); $stream.Dispose() }
    Copy-Item -LiteralPath $temporaryPayload -Destination $payload -Force
    $sourceDestination = Join-Path $OutputDirectory 'source'
    New-Item -ItemType Directory -Path $sourceDestination -Force | Out-Null
    Copy-Item -LiteralPath $sourceArchive,$buildArchive -Destination $sourceDestination -Force
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ffmpeg.lock.json') -Destination $OutputDirectory -Force
    $hash = (Get-FileHash -LiteralPath $payload -Algorithm SHA256).Hash.ToLowerInvariant()
    Write-Utf8 (Join-Path $OutputDirectory 'MayBi.FFmpeg.sha256') "$hash  MayBi.FFmpeg.zip`r`n"
    [pscustomobject]@{ Payload = $payload; Sha256 = $hash; RuntimeIdentifier = $Runtime; Size = (Get-Item -LiteralPath $payload).Length }
} finally {
    # A freshly generated absolute child of the known output directory only.
    $resolvedWork = [IO.Path]::GetFullPath($work)
    if (!$resolvedWork.StartsWith($OutputDirectory.TrimEnd('\') + '\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Unsafe FFmpeg temporary directory.' }
    Remove-Item -LiteralPath $resolvedWork -Recurse -Force
}
