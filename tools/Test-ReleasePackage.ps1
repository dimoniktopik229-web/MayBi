param([Parameter(Mandatory)][string]$OutputDirectory,[switch]$ValidateWinGet)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath($OutputDirectory)
$repo = Split-Path $PSScriptRoot -Parent
$notices = @('LICENSE') + @(Get-ChildItem -LiteralPath (Join-Path $repo 'licenses') -File -Filter '*.txt' | Select-Object -ExpandProperty Name)
$expected=@('MayBi-win-x64-Setup.exe','MayBi-win-x64-Portable.zip','MayBi-win-arm64-Setup.exe','MayBi-win-arm64-Portable.zip','MayBi-Notices.zip')
$sceneSource=Join-Path $root 'MayBi.SceneHost-source.zip'
$withScenes=Test-Path -LiteralPath $sceneSource -PathType Leaf
if ($withScenes) { $expected+='MayBi.SceneHost-source.zip' }
$lines=@(Get-Content -LiteralPath (Join-Path $root 'SHA256SUMS'))
if ($lines.Count -ne $expected.Count) { throw 'Unexpected checksum entries.' }
foreach($name in $expected) {
    $matching=@($lines | Where-Object { $_ -match ('^[a-f0-9]{64}  '+[regex]::Escape($name)+'$') })
    if ($matching.Count -ne 1) { throw "Invalid checksum entry for $name" }
    $actual=(Get-FileHash -LiteralPath (Join-Path $root $name) -Algorithm SHA256).Hash
    if ($actual -ne $matching[0].Substring(0,64)) { throw "Checksum mismatch for $name" }
}
Write-Output "PASS all $($expected.Count) release asset SHA-256 hashes independently recomputed"
function Read-PeMachine([IO.Stream]$Stream) {
    $reader=[IO.BinaryReader]::new($Stream,[Text.Encoding]::UTF8,$true)
    try {
        if ($Stream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D) { throw 'Invalid executable header.' }
        $Stream.Position=0x3C
        $offset=$reader.ReadInt32()
        if ($offset -lt 64 -or $offset -gt $Stream.Length-6) { throw 'Invalid PE header offset.' }
        $Stream.Position=$offset
        if ($reader.ReadUInt32() -ne 0x4550) { throw 'Missing PE signature.' }
        return $reader.ReadUInt16()
    } finally { $reader.Dispose() }
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$manifest=if ($ValidateWinGet) { Get-Content -LiteralPath (Join-Path $root 'winget/BillyNabil.MayBi.installer.yaml') -Raw } else { '' }
foreach($architecture in @('x64','arm64')) {
    $rid="win-$architecture"
    $machine=if($architecture -eq 'arm64'){0xAA64}else{0x8664}
    $setupPath=Join-Path $root "MayBi-$rid-Setup.exe"
    $stream=[IO.File]::OpenRead($setupPath)
    try { if ((Read-PeMachine $stream) -ne $machine) { throw "Wrong setup architecture for $rid." } } finally { $stream.Dispose() }
    $setupHash=(Get-FileHash -LiteralPath $setupPath -Algorithm SHA256).Hash
    $pattern='(?ms)^- Architecture: '+$architecture+'\r?\n  InstallerUrl: [^\r\n]+/MayBi-'+$rid+'-Setup\.exe\r?\n  InstallerSha256: '+$setupHash+'\r?$'
    if ($ValidateWinGet -and $manifest -notmatch $pattern) { throw "WinGet architecture, URL or hash differs for $rid." }
    $zip=[IO.Compression.ZipFile]::OpenRead((Join-Path $root "MayBi-$rid-Portable.zip"))
    try {
        $entry=$zip.GetEntry('MayBi.exe')
        if (!$entry) { throw "Portable archive has no executable: $rid." }
        $memory=[IO.MemoryStream]::new()
        $content=$entry.Open()
        try {
            $content.CopyTo($memory);$memory.Position=0
            if ((Read-PeMachine $memory) -ne $machine) { throw "Wrong portable architecture for $rid." }
            $memory.Position=0;$sha=[Security.Cryptography.SHA256]::Create()
            try { $portableHash=[BitConverter]::ToString($sha.ComputeHash($memory)).Replace('-','') } finally { $sha.Dispose() }
            if ($portableHash -ne $setupHash) { throw "Setup and portable executable differ for $rid." }
        } finally { $content.Dispose();$memory.Dispose() }
    } finally { $zip.Dispose() }
    Write-Output "PASS $rid setup/portable PE architecture, executable identity (WinGet metadata only when explicitly requested)"
}
foreach($name in @('MayBi-win-x64-Portable.zip','MayBi-win-arm64-Portable.zip','MayBi-Notices.zip')) {
    $zip=[IO.Compression.ZipFile]::OpenRead((Join-Path $root $name))
    try {
        foreach($notice in $notices) { if (!$zip.GetEntry($notice)) { throw "Missing $notice in $name" } }
        Write-Output "PASS $name contents and all required notices"
    } finally { $zip.Dispose() }
}
if ($withScenes) {
    # The x64 portable app must carry the same companion that its published source archive describes.
    $check=Join-Path ([IO.Path]::GetTempPath()) ('maybi-release-scenes-'+[Guid]::NewGuid().ToString('N'))
    try {
        Expand-Archive -LiteralPath (Join-Path $root 'MayBi-win-x64-Portable.zip') -DestinationPath $check
        $portableSource=Join-Path $check 'MayBi.SceneHost-source.zip'
        if (!(Test-Path -LiteralPath $portableSource -PathType Leaf) -or (Get-FileHash -LiteralPath $portableSource).Hash -ne (Get-FileHash -LiteralPath $sceneSource).Hash) { throw 'The x64 portable archive lacks the published SceneHost source.' }
        & (Join-Path $repo 'tools/workshop-scene-live/Install-MayBi-With-Scenes.ps1') -ValidateOnly -SceneHostDirectory (Join-Path $check 'SceneHost') -SceneHostSourceArchive $sceneSource
    } finally { Remove-Item -LiteralPath $check -Recurse -Force -ErrorAction SilentlyContinue }
    $zip=[IO.Compression.ZipFile]::OpenRead((Join-Path $root 'MayBi-win-arm64-Portable.zip'))
    try { if (@($zip.Entries | Where-Object { $_.FullName -like 'SceneHost*' }).Count) { throw 'The ARM64 portable archive contains the x64 scene companion.' } } finally { $zip.Dispose() }
    Write-Output 'PASS x64 portable SceneHost matches its published corresponding source'
}
if ($ValidateWinGet) { winget validate --manifest (Join-Path $root 'winget') --disable-interactivity; if ($LASTEXITCODE -ne 0) { throw 'WinGet validation failed.' } }
