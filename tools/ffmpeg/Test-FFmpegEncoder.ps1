param(
    [Parameter(Mandatory=$true)][string]$Payload,
    [string]$OutputDirectory = ''
)
$ErrorActionPreference = 'Stop'
$runtime = 'win-' + [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
if ($runtime -notin @('win-x64','win-arm64')) { throw 'A supported native Windows host is required.' }
$validation = & (Join-Path $PSScriptRoot 'Test-FFmpegPayload.ps1') -Payload $Payload -Runtime $runtime
if (!$OutputDirectory) { $OutputDirectory = Join-Path ([IO.Path]::GetDirectoryName($validation.Payload)) 'encoder-check' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$runtimeDirectory = Join-Path $OutputDirectory 'runtime'
if (!(Test-Path -LiteralPath $runtimeDirectory)) { Expand-Archive -LiteralPath $validation.Payload -DestinationPath $runtimeDirectory }
else { throw 'Use a fresh encoder-check output directory.' }
$encoder = Join-Path $runtimeDirectory 'ffmpeg.exe'
$log = Join-Path $OutputDirectory 'encode.log'
$output = Join-Path $OutputDirectory 'synthetic-xfade-aac.mp4'
$filter = '[0:v]format=yuv420p,settb=AVTB,setpts=PTS-STARTPTS[v0];[1:v]format=yuv420p,settb=AVTB,setpts=PTS-STARTPTS[v1];[v0][v1]xfade=transition=fade:duration=0.5:offset=1[v];[2:a][3:a]acrossfade=d=0.5[a]'
& $encoder -hide_banner -nostdin -y `
    -f lavfi -i 'testsrc2=size=160x90:rate=30:duration=1.5' `
    -f lavfi -i 'color=blue:size=160x90:rate=30:duration=1.5' `
    -f lavfi -i 'sine=frequency=440:sample_rate=48000:duration=1.5' `
    -f lavfi -i 'sine=frequency=880:sample_rate=48000:duration=1.5' `
    -filter_complex $filter -map '[v]' -map '[a]' -c:v libx264 -preset ultrafast `
    -pix_fmt yuv420p -c:a aac -b:a 96k -movflags +faststart $output 2>&1 | Out-File -LiteralPath $log -Encoding utf8
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $output -PathType Leaf) -or (Get-Item -LiteralPath $output).Length -lt 1000) { throw "FFmpeg synthetic transition export failed; see $log" }
$decodeLog = Join-Path $OutputDirectory 'decode.log'
& $encoder -hide_banner -nostdin -v error -i $output -map 0:v:0 -map 0:a:0 -f null - 2>&1 | Out-File -LiteralPath $decodeLog -Encoding utf8
if ($LASTEXITCODE -ne 0 -or (Get-Item -LiteralPath $decodeLog).Length -gt 3) { throw "FFmpeg failed to decode both synthetic output streams; see $decodeLog" }
$version = & $encoder -hide_banner -version 2>&1 | Out-String -Width 4096
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'version.txt'),$version,[Text.UTF8Encoding]::new($false))
$report = [ordered]@{ status='passed'; runtimeIdentifier=$runtime; payloadSha256=$validation.Sha256; videoEncoder='libx264'; audioEncoder='aac'; filters=@('xfade','acrossfade'); outputBytes=(Get-Item -LiteralPath $output).Length; decodedVideoAndAudio=$true }
[IO.File]::WriteAllText((Join-Path $OutputDirectory 'report.json'),($report | ConvertTo-Json -Depth 4),[Text.UTF8Encoding]::new($false))
[pscustomobject]$report
