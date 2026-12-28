param(
    [Parameter(Mandatory=$true)][string]$Payload,
    [ValidateSet('win-x64','win-arm64')][string]$Runtime = 'win-x64'
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$pin = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'ffmpeg.lock.json') | ConvertFrom-Json
$payloadFile = Get-Item -LiteralPath $Payload
if ($payloadFile.PSIsContainer -or ($payloadFile.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Choose a physical pinned FFmpeg ZIP file.' }
$zip = [IO.Compression.ZipFile]::OpenRead($payloadFile.FullName)
try {
    $manifestEntry = $zip.GetEntry('manifest.json')
    if (!$manifestEntry -or $manifestEntry.Length -gt 1048576) { throw 'The FFmpeg manifest is missing or too large.' }
    $reader = [IO.StreamReader]::new($manifestEntry.Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
    if ($manifest.id -ne $pin.id -or $manifest.runtimeIdentifier -ne $Runtime -or $manifest.upstreamArchiveSha256 -ne $pin.runtimes.$Runtime.sha256) { throw 'The FFmpeg payload does not match the pinned target.' }
    $seen = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($file in $manifest.files) {
        if (!$file.path -or $file.path -match '(^/|\\|:|(^|/)\.\.?(/|$))' -or !$seen.Add($file.path)) { throw 'Unsafe FFmpeg manifest path.' }
        $entry = $zip.GetEntry($file.path)
        if (!$entry -or $entry.Length -ne $file.length) { throw "FFmpeg file length mismatch: $($file.path)" }
        $stream = $entry.Open()
        $algorithm = [Security.Cryptography.SHA256]::Create()
        try { $actual = [BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-','').ToLowerInvariant() } finally { $algorithm.Dispose(); $stream.Dispose() }
        if ($actual -ne $file.sha256) { throw "FFmpeg file checksum mismatch: $($file.path)" }
        if ($file.path -match '\.(exe|dll)$') {
            $stream = $entry.Open()
            $buffer = [IO.MemoryStream]::new()
            try {
                $stream.CopyTo($buffer); $bytes = $buffer.ToArray()
                if ($bytes.Length -lt 64 -or [BitConverter]::ToUInt16($bytes,0) -ne 0x5a4d) { throw 'Invalid FFmpeg PE.' }
                $offset = [BitConverter]::ToInt32($bytes,0x3c)
                $machine = if ($Runtime -eq 'win-arm64') { 0xaa64 } else { 0x8664 }
                if ($offset -lt 64 -or $offset -gt $bytes.Length-6 -or [BitConverter]::ToUInt32($bytes,$offset) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes,$offset+4) -ne $machine) { throw "FFmpeg PE architecture mismatch: $($file.path)" }
            } finally { $stream.Dispose(); $buffer.Dispose() }
        }
    }
    foreach ($required in @('ffmpeg.exe','avcodec-63.dll','avdevice-63.dll','avfilter-12.dll','avformat-63.dll','avutil-61.dll','swresample-7.dll','swscale-10.dll','LICENSE.txt','FFmpeg-NOTICE.txt','SOURCES.json','BUILD-CONFIGURATION.txt')) {
        if (!$seen.Contains($required)) { throw "The FFmpeg package is incomplete: $required" }
    }
    if ($zip.Entries.Count -ne $seen.Count+1) { throw 'Unexpected entries in the FFmpeg package.' }
    if ($manifest.executableSha256 -ne ($manifest.files | Where-Object path -eq 'ffmpeg.exe').sha256) { throw 'FFmpeg executable checksum is inconsistent.' }
} finally { $zip.Dispose() }
[pscustomobject]@{ Payload = $payloadFile.FullName; Sha256 = (Get-FileHash -LiteralPath $payloadFile.FullName -Algorithm SHA256).Hash.ToLowerInvariant(); RuntimeIdentifier = $Runtime; Files = $seen.Count }
