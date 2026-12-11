# Offline checks for the SceneHost release flow: pack -> pin -> download -> verify.
# Uses a synthetic companion; nothing here is executed or uploaded.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$tools = $PSScriptRoot
if (& (Join-Path $tools 'Prepare-SceneHost.ps1') -OutputDirectory (Join-Path ([IO.Path]::GetTempPath()) ('maybi-scene-none-' + [Guid]::NewGuid().ToString('N')))) {
    $pinned = Get-Content -Raw -LiteralPath (Join-Path $tools 'scenehost.lock.json') | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace($pinned.runtime.url)) { throw 'An empty SceneHost pin produced a package.' }
}
$root = Join-Path ([IO.Path]::GetTempPath()) ('maybi-scene-test-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $root | Out-Null
function Expect-Failure([scriptblock]$Action, [string]$Message) {
    try { & $Action } catch { return }
    throw $Message
}
try {
    $package = Join-Path $root 'SceneHost'
    New-Item -ItemType Directory -Path $package | Out-Null
    $names = @('MayBi.SceneHost.exe','avcodec-62.dll','avformat-62.dll','avutil-60.dll','libc++.dll','libunwind.dll','swresample-6.dll','swscale-9.dll','LICENSE-GPL.txt','THIRD-PARTY-NOTICES.md')
    $hashes = [ordered]@{}
    foreach ($name in $names) {
        $path = Join-Path $package $name
        [IO.File]::WriteAllText($path, "Synthetic $name")
        $hashes[$name] = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    }
    $source = Join-Path $root 'MayBi.SceneHost-source.zip'
    $zip = [IO.Compression.ZipFile]::Open($source, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $entries = @{ 'source-manifest.json' = (@{ runtimeFiles = $hashes } | ConvertTo-Json -Depth 3) }
        foreach ($path in @('companion/main.cpp','companion/CMakeLists.txt','companion/LICENSE-GPL-2.0.txt','engine/CMakeLists.txt',
            'scripts/bootstrap-native.py','REBUILD-MayBi.SceneHost.md','.deps/ffmpeg-lgpl21/sources/ffmpeg/COPYING.LGPLv2.1',
            '.deps/ffmpeg-lgpl21/sources/dav1d/COPYING')) { $entries[$path] = "Synthetic $path" }
        foreach ($entry in $entries.GetEnumerator()) {
            $writer = [IO.StreamWriter]::new($zip.CreateEntry('MayBi.SceneHost-source/' + $entry.Key).Open())
            try { $writer.Write($entry.Value) } finally { $writer.Dispose() }
        }
    } finally { $zip.Dispose() }

    $lock = Join-Path $root 'scenehost.lock.json'
    Copy-Item -LiteralPath (Join-Path $tools 'scenehost.lock.json') -Destination $lock
    $assets = Join-Path $root 'assets'
    $base = 'file:///' + $assets.Replace('\', '/')
    & (Join-Path $tools 'New-SceneHostRelease.ps1') -SceneHostDirectory $package -SceneHostSourceArchive $source -Tag 'scenehost-2.1.2-maybi.1' -OutputDirectory $assets -LockFile $lock -DownloadBase $base | Out-Null
    $pin = Get-Content -Raw -LiteralPath $lock | ConvertFrom-Json
    if ($pin.version -ne 'scenehost-2.1.2-maybi.1' -or $pin.runtime.sha256 -notmatch '^[a-f0-9]{64}$') { throw 'The SceneHost release did not pin its assets.' }

    $prepared = & (Join-Path $tools 'Prepare-SceneHost.ps1') -LockFile $lock -OutputDirectory (Join-Path $root 'prepared')
    foreach ($name in $names) {
        if ((Get-FileHash -LiteralPath (Join-Path $prepared.Directory $name) -Algorithm SHA256).Hash -ne $hashes[$name]) { throw "The prepared SceneHost differs: $name" }
    }
    if ((Get-FileHash -LiteralPath $prepared.SourceArchive -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash) { throw 'The prepared SceneHost source differs.' }
    $again = & (Join-Path $tools 'Prepare-SceneHost.ps1') -LockFile $lock -OutputDirectory (Join-Path $root 'prepared') -Offline
    if ($again.Directory -ne $prepared.Directory) { throw 'A verified SceneHost cache was not reused.' }

    $tampered = Join-Path $root 'tampered.lock.json'
    $pin.runtime.sha256 = ('0' * 64)
    [IO.File]::WriteAllText($tampered, ($pin | ConvertTo-Json -Depth 4))
    Expect-Failure { & (Join-Path $tools 'Prepare-SceneHost.ps1') -LockFile $tampered -OutputDirectory (Join-Path $root 'tampered') } 'A SceneHost package with the wrong SHA-256 was accepted.'

    $pin = Get-Content -Raw -LiteralPath $lock | ConvertFrom-Json
    $pin.runtime.url = 'https://example.com/MayBi.SceneHost-win-x64.zip'
    [IO.File]::WriteAllText($tampered, ($pin | ConvertTo-Json -Depth 4))
    Expect-Failure { & (Join-Path $tools 'Prepare-SceneHost.ps1') -LockFile $tampered -OutputDirectory (Join-Path $root 'foreign') } 'A SceneHost package from another site was accepted.'

    [IO.File]::WriteAllText((Join-Path $package 'avcodec-62.dll'), 'Changed after the source was archived')
    Expect-Failure { & (Join-Path $tools 'New-SceneHostRelease.ps1') -SceneHostDirectory $package -SceneHostSourceArchive $source -Tag 'scenehost-2.1.2-maybi.2' -OutputDirectory (Join-Path $root 'mismatch') -LockFile $lock } 'A SceneHost build that differs from its source manifest was packed.'
    Write-Output 'PASS SceneHost packaging: pinned assets verified, cache reused, wrong hash, foreign URL and source mismatch rejected'
} finally { Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue }
