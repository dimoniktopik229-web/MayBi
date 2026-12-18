param(
    [string]$OutputDirectory = '',
    [switch]$CollectDependencies,
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$OutputDirectory) { $OutputDirectory = Join-Path $repo 'outputs/dependencies/ffmpeg/corresponding-source' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$pin = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'ffmpeg.lock.json') | ConvertFrom-Json
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
foreach ($item in @(@{ Name='ffmpeg-source.zip'; Pin=$pin.source },@{ Name='build-scripts.zip'; Pin=$pin.buildScripts })) {
    $destination = Join-Path $OutputDirectory $item.Name
    if ((Test-Path -LiteralPath $destination -PathType Leaf) -and !$Offline -and (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $item.Pin.sha256) {
        Remove-Item -LiteralPath $destination -Force
    }
    if (!(Test-Path -LiteralPath $destination -PathType Leaf)) {
        if ($Offline) { throw "Missing pinned corresponding source archive: $($item.Name)" }
        & curl.exe --fail --location --retry 2 --silent --show-error --output $destination $item.Pin.url
        if ($LASTEXITCODE -ne 0) { throw 'Corresponding source download failed.' }
    }
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $item.Pin.sha256) { throw "Corresponding source SHA256 mismatch: $($item.Name)" }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ffmpeg.lock.json'),(Join-Path $PSScriptRoot 'README.md'),(Join-Path $repo 'licenses/FFmpeg-NOTICE.txt') -Destination $OutputDirectory -Force
if ($CollectDependencies) {
    if ($Offline) { throw 'The upstream dependency collection requires network access.' }
    if (!(Get-Command bash -ErrorAction SilentlyContinue) -or !(Get-Command docker -ErrorAction SilentlyContinue)) { throw 'Install and configure Bash and Docker before collecting the distributor dependency source cache. No tools are installed automatically.' }
    & docker info --format '{{.ServerVersion}}'
    if ($LASTEXITCODE -ne 0) { throw 'Docker is unavailable.' }
    $buildDirectory = Join-Path $OutputDirectory 'build'
    if (!(Test-Path -LiteralPath $buildDirectory)) { Expand-Archive -LiteralPath (Join-Path $OutputDirectory 'build-scripts.zip') -DestinationPath $buildDirectory }
    $sourceRoot = Join-Path $buildDirectory ('FFmpeg-Builds-' + $pin.buildScripts.commit)
    Push-Location -LiteralPath $sourceRoot
    try {
        # The pinned upstream script retrieves each exact recipe/revision, including
        # custom downloads and git submodules. Retain its .cache/downloads directory.
        & bash ./download.sh
        if ($LASTEXITCODE -ne 0) { throw 'The upstream dependency source collection is incomplete.' }
    } finally { Pop-Location }
    $cache = Join-Path $sourceRoot '.cache/downloads'
    $records = @(Get-ChildItem -LiteralPath $cache -File -Filter '*.tar.xz' | Where-Object { !($_.Attributes -band [IO.FileAttributes]::ReparsePoint) } | Sort-Object Name | ForEach-Object { [ordered]@{ name=$_.Name; sha256=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); length=$_.Length } })
    if ($records.Count -eq 0) { throw 'No dependency source archives were retained.' }
    [IO.File]::WriteAllText((Join-Path $OutputDirectory 'dependency-source-checksums.json'),($records | ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
}
Write-Output "Pinned FFmpeg and build-script source archives verified: $OutputDirectory"
Write-Output 'Dependency license/notice completeness and correspondence to the distributed binaries still require review before public redistribution.'
