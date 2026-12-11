param([Parameter(Mandatory)][string]$Tag,[string]$Dotnet='dotnet',[string]$MayBiReleaseRepository='',[string]$OutputDirectory,[Alias('CompileOnly')][switch]$SkipTests)
$ErrorActionPreference='Stop'
if ($Tag -notmatch '^v\d+\.\d+\.\d+$') { throw 'Expected tag vMAJOR.MINOR.PATCH.' }
if ($MayBiReleaseRepository -notmatch '^[A-Za-z0-9][A-Za-z0-9-]{0,38}/[A-Za-z0-9][A-Za-z0-9._-]{0,99}$' -or $MayBiReleaseRepository -ieq 'BillyNabil/nabyscape') { throw 'A separate MayBi release repository is required.' }
$repo=Split-Path $PSScriptRoot -Parent
if ([string]::IsNullOrEmpty($OutputDirectory)) { $OutputDirectory = Join-Path $repo 'release-output' }
[xml]$project = Get-Content -LiteralPath (Join-Path $repo 'src\MayBi\MayBi.csproj') -Raw
$versionNodes = $project.SelectNodes('/Project/PropertyGroup/Version')
if ($versionNodes.Count -ne 1) { throw 'Expected one Version property in MayBi.csproj.' }
$expectedTag = 'v' + $versionNodes[0].InnerText.Trim()
if ($Tag -cne $expectedTag) { throw "Release tag $Tag does not match project version $expectedTag." }
$output=[IO.Path]::GetFullPath($OutputDirectory)
if (Test-Path -LiteralPath $output) { throw 'Release output must be a new empty path; never reuse prior assets.' }
New-Item -ItemType Directory -Path $output | Out-Null
& $Dotnet clean (Join-Path $repo 'src\MayBi\MayBi.csproj') -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Clean failed.' }
$notices = @('LICENSE') + @(Get-ChildItem -LiteralPath (Join-Path $repo 'licenses') -File -Filter '*.txt' | Select-Object -ExpandProperty Name)
$assets=@()
foreach($rid in @('win-x64','win-arm64')) {
    $publish=Join-Path $output "publish/$rid"
    & (Join-Path $repo 'build.ps1') -Dotnet $Dotnet -MayBiReleaseRepository $MayBiReleaseRepository -OutputDirectory $publish -Runtime $rid -SkipTests:$SkipTests
    if ($LASTEXITCODE -ne 0) { throw "Build checks failed for $rid." }
    $setup=Join-Path $output "MayBi-$rid-Setup.exe"
    Copy-Item -LiteralPath (Join-Path $publish "MayBi-$rid-Setup.exe") -Destination $setup
    # Installed MayBi 2.26.x refuses setups above 512 MB (newer builds accept 1 GB); keep this cap until the 1 GB build is widely installed.
    if ((Get-Item -LiteralPath $setup).Length -gt 512MB) { throw "MayBi-$rid-Setup.exe is larger than the 512 MB the updater accepts." }
    $portable=Join-Path $output "MayBi-$rid-Portable.zip"
    $files=@((Join-Path $publish 'MayBi.exe'))+@($notices | ForEach-Object { Join-Path $publish $_ })
    $sceneHost=Join-Path $publish 'SceneHost'
    if (Test-Path -LiteralPath $sceneHost -PathType Container) {
        # GPL companion: the portable app finds it in SceneHost\, and its corresponding source ships with every copy.
        $sceneSource=Join-Path $publish 'MayBi.SceneHost-source.zip'
        if (!(Test-Path -LiteralPath $sceneSource -PathType Leaf)) { throw 'A release with the scene engine needs its corresponding source archive.' }
        $files+=@($sceneHost,$sceneSource)
        $releaseSceneSource=Join-Path $output 'MayBi.SceneHost-source.zip'
        if (!(Test-Path -LiteralPath $releaseSceneSource)) { Copy-Item -LiteralPath $sceneSource -Destination $releaseSceneSource; $assets+=$releaseSceneSource }
    }
    Compress-Archive -LiteralPath $files -DestinationPath $portable
    $assets+=@($setup,$portable)
}
$noticeZip=Join-Path $output 'MayBi-Notices.zip'
Compress-Archive -LiteralPath @($notices | ForEach-Object { Join-Path $publish $_ }) -DestinationPath $noticeZip
$assets+=$noticeZip
$assets | ForEach-Object { ((Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash.ToLowerInvariant())+'  '+[IO.Path]::GetFileName($_) } | Set-Content -LiteralPath (Join-Path $output 'SHA256SUMS') -Encoding ascii
& (Join-Path $PSScriptRoot 'Test-ReleasePackage.ps1') -OutputDirectory $output
Write-Output "Release package validation passed: $output (SkipTests=$SkipTests; cross-architecture binaries are never executed)."
