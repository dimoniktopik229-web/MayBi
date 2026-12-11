# Downloads the pinned MayBi scene companion and its corresponding GPL source, verifies both
# against scenehost.lock.json and the source manifest, and returns the verified folder and archive.
# Returns nothing when no package is pinned yet, so builds continue without the scene engine.
param(
    [string]$LockFile = (Join-Path $PSScriptRoot 'scenehost.lock.json'),
    [string]$OutputDirectory = '',
    [switch]$Offline
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
if (!$OutputDirectory) { $OutputDirectory = Join-Path $repo 'outputs/dependencies/scenehost' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$pin = Get-Content -Raw -LiteralPath $LockFile | ConvertFrom-Json
if ([string]::IsNullOrWhiteSpace($pin.runtime.url) -and [string]::IsNullOrWhiteSpace($pin.source.url)) { return }
foreach ($part in @($pin.runtime, $pin.source)) {
    if ($part.url -notmatch '^(https://github\.com/dimoniktopik229-web/MayBi-Releases/releases/download/|file:///)[^\s?#]+$') {
        throw "The pinned SceneHost URL is not a MayBi release asset: $($part.url)"
    }
    if ($part.sha256 -notmatch '^[A-Fa-f0-9]{64}$') { throw "The pinned SceneHost SHA-256 is invalid for $($part.name)." }
    if ($part.name -notmatch '^[A-Za-z0-9._-]+\.zip$') { throw "The pinned SceneHost file name is invalid: $($part.name)" }
}
$downloads = Join-Path $OutputDirectory 'downloads'
New-Item -ItemType Directory -Force -Path $downloads | Out-Null
function Get-Pinned($Part) {
    $destination = Join-Path $downloads (($Part.sha256.ToLowerInvariant().Substring(0,16)) + '-' + $Part.name)
    if (!(Test-Path -LiteralPath $destination -PathType Leaf)) {
        if ($Offline) { throw "The pinned SceneHost cache is incomplete: $($Part.name)" }
        $partial = $destination + '.partial'
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Force }
        & curl.exe --fail --location --retry 2 --silent --show-error --output $partial $Part.url
        if ($LASTEXITCODE -ne 0) { throw "SceneHost download failed: $($Part.name)" }
        Move-Item -LiteralPath $partial -Destination $destination
    }
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $Part.sha256.ToUpperInvariant()) {
        Remove-Item -LiteralPath $destination -Force
        throw "SceneHost SHA-256 mismatch: $($Part.name)"
    }
    return $destination
}
$runtimeArchive = Get-Pinned $pin.runtime
$sourceArchive = Get-Pinned $pin.source
$package = Join-Path $OutputDirectory ($pin.runtime.sha256.ToLowerInvariant().Substring(0,16) + '/SceneHost')
$validate = Join-Path $PSScriptRoot 'Install-MayBi-With-Scenes.ps1'
if (Test-Path -LiteralPath $package) {
    try {
        & $validate -ValidateOnly -SceneHostDirectory $package -SceneHostSourceArchive $sourceArchive
        return [pscustomobject]@{ Directory = $package; SourceArchive = $sourceArchive }
    } catch { Remove-Item -LiteralPath (Split-Path $package -Parent) -Recurse -Force }
}
$staging = $package + '.' + [Guid]::NewGuid().ToString('N')
New-Item -ItemType Directory -Path $staging | Out-Null
try {
    $root = [IO.Path]::GetFullPath($staging) + [IO.Path]::DirectorySeparatorChar
    $zip = [IO.Compression.ZipFile]::OpenRead($runtimeArchive)
    try {
        if ($zip.Entries.Count -eq 0 -or $zip.Entries.Count -gt 4096) { throw 'The SceneHost package has an invalid number of files.' }
        foreach ($entry in $zip.Entries) {
            $name = $entry.FullName.Replace('\', '/')
            if ($name.EndsWith('/')) { continue }
            if ($name.StartsWith('/') -or $name.Contains(':') -or @($name.Split('/') | Where-Object { $_ -in @('', '.', '..') }).Count) {
                throw "The SceneHost package has an unsafe file name: $name"
            }
            $target = [IO.Path]::GetFullPath((Join-Path $staging $name))
            if (!$target.StartsWith($root, [StringComparison]::OrdinalIgnoreCase)) { throw "The SceneHost package has an unsafe file name: $name" }
            New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $target, $false)
        }
    } finally { $zip.Dispose() }
    & $validate -ValidateOnly -SceneHostDirectory $staging -SceneHostSourceArchive $sourceArchive
    New-Item -ItemType Directory -Force -Path (Split-Path $package -Parent) | Out-Null
    Move-Item -LiteralPath $staging -Destination $package
} finally { if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force } }
return [pscustomobject]@{ Directory = $package; SourceArchive = $sourceArchive }
