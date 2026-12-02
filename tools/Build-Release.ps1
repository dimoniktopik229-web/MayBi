param([Parameter(Mandatory)][string]$Tag,[string]$Dotnet='dotnet',[string]$MayBiReleaseRepository='',[string]$OutputDirectory,[Alias('CompileOnly')][switch]$SkipTests)
$ErrorActionPreference='Stop'
if ($Tag -notmatch '^v\d+\.\d+\.\d+$') { throw 'Expected tag vMAJOR.MINOR.PATCH.' }
if ($MayBiReleaseRepository -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9._-]{0,99}$' -or $MayBiReleaseRepository -ieq 'BillyNabil/nabyscape') { throw 'A separate MayBi release repository is required.' }
$repo=Split-Path $PSScriptRoot -Parent
if ([string]::IsNullOrEmpty($OutputDirectory)) { $OutputDirectory = Join-Path $repo 'release-output' }
[xml]$project=Get-Content -LiteralPath (Join-Path $repo 'src\MayBi\MayBi.csproj')
if ($Tag.Substring(1) -ne $project.Project.PropertyGroup.Version) { throw 'Tag must match project version.' }
$output=[IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Release output must be a new empty path; never reuse prior assets.' }
New-Item -ItemType Directory -Path $output | Out-Null
& $Dotnet clean (Join-Path $repo 'src\MayBi\MayBi.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Clean failed.' }
$notices=@('LICENSE','LUCIDE-LICENSE.txt','MANROPE-OFL.txt','NAudio-LICENSE.txt','System.Speech-LICENSE.txt','DOTNET-LICENSE.txt','DOTNET-ThirdPartyNotices.txt','ROMAJI-ThirdPartyNotices.txt','LYRICS-LANGUAGE-LICENSE.txt','WINGET-INDEX-LICENSE.txt','WEBVIEW2-LICENSE.txt','WEBVIEW2-NOTICE.txt')
$assets=@()
foreach($rid in @('win-x64','win-arm64')) {
    $publish=Join-Path $output "publish/$rid"
    & (Join-Path $repo 'build.ps1') -Dotnet $Dotnet -MayBiReleaseRepository $MayBiReleaseRepository -OutputDirectory $publish -Runtime $rid -SkipTests:$SkipTests
    if ($LASTEXITCODE -ne 0) { throw "Build checks failed for $rid." }
    $setup=Join-Path $output "MayBi-$rid-Setup.exe"
    Copy-Item -LiteralPath (Join-Path $publish "MayBi-$rid-Setup.exe") -Destination $setup
    $portable=Join-Path $output "MayBi-$rid-Portable.zip"
    $files=@((Join-Path $publish 'MayBi.exe'))+@($notices | ForEach-Object { Join-Path $publish $_ })
    Compress-Archive -LiteralPath $files -DestinationPath $portable
    $assets+=@($setup,$portable)
}
$noticeZip=Join-Path $output 'MayBi-Notices.zip'
Compress-Archive -LiteralPath @($notices | ForEach-Object { Join-Path $publish $_ }) -DestinationPath $noticeZip
$assets+=$noticeZip
$assets | ForEach-Object { ((Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant())+'  '+[IO.Path]::GetFileName($_) } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS') -Encoding ascii
& (Join-Path $PSScriptRoot 'Test-ReleasePackage.ps1') -OutputDirectory $output
Write-Output "Release package validation passed: $output (SkipTests=$SkipTests; cross-architecture binaries are never executed)."
