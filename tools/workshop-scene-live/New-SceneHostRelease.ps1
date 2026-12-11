# Run on the build PC once the companion is built. Validates the SceneHost folder against its
# corresponding source archive, writes the two release assets and pins them in scenehost.lock.json.
# Uploading stays a separate, deliberate step: the printed gh command creates a public prerelease.
param(
    [Parameter(Mandatory)][string]$SceneHostDirectory,
    [Parameter(Mandatory)][string]$SceneHostSourceArchive,
    [Parameter(Mandatory)][ValidatePattern('^scenehost-[0-9]+\.[0-9]+\.[0-9]+(-maybi\.[0-9]+)?$')][string]$Tag,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Repository = 'dimoniktopik229-web/MayBi-Releases',
    [string]$LockFile = (Join-Path $PSScriptRoot 'scenehost.lock.json'),
    [string]$DownloadBase = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$output = [IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Use a new output folder for the SceneHost release assets.' }
$package = (Get-Item -LiteralPath $SceneHostDirectory).FullName
& (Join-Path $PSScriptRoot 'Install-MayBi-With-Scenes.ps1') -ValidateOnly -SceneHostDirectory $package -SceneHostSourceArchive $SceneHostSourceArchive
New-Item -ItemType Directory -Path $output | Out-Null
$runtimeName = 'MayBi.SceneHost-win-x64.zip'
$sourceName = 'MayBi.SceneHost-source.zip'
$runtimeZip = Join-Path $output $runtimeName
$archive = [IO.Compression.ZipFile]::Open($runtimeZip, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($file in Get-ChildItem -LiteralPath $package -File -Recurse -Force | Sort-Object FullName) {
        $relative = $file.FullName.Substring($package.Length).TrimStart('\', '/').Replace('\', '/')
        # The source archive and the installer's ownership list are not part of the runtime package.
        if ($relative -notmatch '/' -and ($file.Extension -eq '.zip' -or $file.Name -eq '.maybi-scene-host')) { continue }
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $relative, [IO.Compression.CompressionLevel]::Optimal)
    }
} finally { $archive.Dispose() }
Copy-Item -LiteralPath $SceneHostSourceArchive -Destination (Join-Path $output $sourceName)
if (!$DownloadBase) { $DownloadBase = "https://github.com/$Repository/releases/download/$Tag" }
$pin = Get-Content -Raw -LiteralPath $LockFile | ConvertFrom-Json
$pin.version = $Tag
foreach ($pair in @(@($pin.runtime, $runtimeName), @($pin.source, $sourceName))) {
    $pair[0].name = $pair[1]
    $pair[0].url = "$DownloadBase/$($pair[1])"
    $pair[0].sha256 = (Get-FileHash -LiteralPath (Join-Path $output $pair[1]) -Algorithm SHA256).Hash.ToLowerInvariant()
}
[IO.File]::WriteAllText($LockFile, ($pin | ConvertTo-Json -Depth 4) + "`n", [Text.UTF8Encoding]::new($false))
foreach ($name in @($runtimeName, $sourceName)) {
    $size = (Get-Item -LiteralPath (Join-Path $output $name)).Length
    Write-Output ('{0}  {1:N0} bytes  {2}' -f $name, $size, (Get-FileHash -LiteralPath (Join-Path $output $name) -Algorithm SHA256).Hash.ToLowerInvariant())
}
Write-Output "Pinned $Tag in $LockFile."
Write-Output 'Upload (a public prerelease, so the MayBi updater never offers it as an app update):'
Write-Output "gh release create $Tag --repo $Repository --prerelease --title `"MayBi SceneHost $Tag`" --notes `"GPL-2.0 scene companion and its corresponding source.`" `"$runtimeZip`" `"$(Join-Path $output $sourceName)`""
