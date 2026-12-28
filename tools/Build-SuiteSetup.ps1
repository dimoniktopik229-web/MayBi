param(
    [Parameter(Mandatory)][string]$MayBiExecutable,
    [Parameter(Mandatory)][string]$MayBiSha256,
    [Parameter(Mandatory)][string]$SceneHostDirectory,
    [Parameter(Mandatory)][string]$SceneHostSha256,
    [Parameter(Mandatory)][string]$MayFilesPackage,
    [Parameter(Mandatory)][string]$MayFilesSha256,
    [Parameter(Mandatory)][string]$MayFilesCertificate,
    [Parameter(Mandatory)][string]$MayFilesSourceDirectory,
    [Parameter(Mandatory)][string]$WindowsAppRuntimePackage,
    [Parameter(Mandatory)][string]$WorkingDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Dotnet = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$working = [IO.Path]::GetFullPath($WorkingDirectory)
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ((Test-Path -LiteralPath $output) -or (Test-Path -LiteralPath $working)) {
    throw 'Use new working and output folders for the setup.'
}
function Verify([string]$Path, [string]$ExpectedHash) {
    $actual = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
    if ($actual -ine $ExpectedHash) { throw "Unexpected SHA-256 for $Path" }
}
function VerifyPackage([string]$Path, [string]$Name, [string]$Version, [string]$Publisher) {
    $archive = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $entry = $archive.GetEntry('AppxManifest.xml')
        if (!$entry) { throw "No MSIX manifest in $Path" }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { [xml]$xml = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $identity = $xml.Package.Identity
        if ($identity.Name -cne $Name -or $identity.Version -cne $Version -or
            $identity.ProcessorArchitecture -cne 'x64' -or $identity.Publisher -cne $Publisher) {
            throw "Unexpected package identity in $Path"
        }
    } finally { $archive.Dispose() }
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($signature.Status -ne 'Valid' -or !$signature.SignerCertificate) {
        throw "Signature verification failed for $Path"
    }
    return $signature.SignerCertificate
}
$maybi = (Resolve-Path -LiteralPath $MayBiExecutable).Path
$scene = (Resolve-Path -LiteralPath $SceneHostDirectory).Path
$mayFiles = (Resolve-Path -LiteralPath $MayFilesPackage).Path
$runtime = (Resolve-Path -LiteralPath $WindowsAppRuntimePackage).Path
$certificatePath = (Resolve-Path -LiteralPath $MayFilesCertificate).Path
Verify $maybi $MayBiSha256
Verify (Join-Path $scene 'MayBi.SceneHost.exe') $SceneHostSha256
Verify $mayFiles $MayFilesSha256
$publisher = VerifyPackage $mayFiles 'MayFiles' '4.3.5.11' 'CN=MayFiles'
$runtimeSigner = VerifyPackage $runtime 'Microsoft.WindowsAppRuntime.2' '2.7.0.0' 'CN=Microsoft Corporation, O=Microsoft Corporation, L=Redmond, S=Washington, C=US'
if ($runtimeSigner.Subject -notmatch '(?:^|, )O=Microsoft Corporation(?:,|$)') { throw 'Unexpected runtime signer.' }
$certificate = [Security.Cryptography.X509Certificates.X509Certificate2]::new($certificatePath)
try {
    if ($certificate.Thumbprint -ne $publisher.Thumbprint) { throw 'The public certificate does not match MayFiles.' }
} finally { $certificate.Dispose() }

[void][IO.Directory]::CreateDirectory($working)
$payload = Join-Path $working 'payload.zip'
$manifest = [ordered]@{}
$archive = [IO.Compression.ZipFile]::Open($payload,[IO.Compression.ZipArchiveMode]::Create)
try {
    function AddMember([string]$Source, [string]$Target) {
        $item = Get-Item -LiteralPath $Source
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected bundle input: $Source"
        }
        if ($manifest.Contains($Target)) { throw "Duplicate bundle entry: $Target" }
        $manifest[$Target] = (Get-FileHash -LiteralPath $item.FullName -Algorithm SHA256).Hash
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $item.FullName, $Target, [IO.Compression.CompressionLevel]::Optimal)
    }
    AddMember $maybi 'MayBi-win-x64-Setup.exe'
    AddMember $mayFiles 'MayFiles-4.3.5.11-x64.msix'
    AddMember $certificatePath 'MayFiles-local-signing.cer'
    AddMember $runtime 'Microsoft.WindowsAppRuntime.2-x64.msix'
    foreach ($notice in @('LICENSE-MIT','LICENSE-MPL')) {
        AddMember (Join-Path $MayFilesSourceDirectory $notice) "MayFiles-notices/$notice"
    }
    foreach ($name in @('MayBi.SceneHost.exe','avcodec-62.dll','avformat-62.dll','avutil-60.dll','libc++.dll',
        'libunwind.dll','swresample-6.dll','swscale-9.dll','LICENSE-GPL.txt','THIRD-PARTY-NOTICES.md','source/source-bundle.json')) {
        if (!(Test-Path -LiteralPath (Join-Path $scene $name) -PathType Leaf)) { throw "Missing SceneHost file: $name" }
    }
    if ((Get-Item -LiteralPath $scene).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'SceneHost is a reparse point.' }
    foreach ($entry in Get-ChildItem -LiteralPath $scene -Force -Recurse | Sort-Object FullName) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked SceneHost entry: $($entry.Name)" }
        if (!$entry.PSIsContainer -and $entry.Name -ne '.maybi-scene-host') {
            $relative = [IO.Path]::GetRelativePath($scene,$entry.FullName).Replace('\','/')
            AddMember $entry.FullName "SceneHost/$relative"
        }
    }
    $json = $manifest | ConvertTo-Json -Depth 4
    [IO.File]::WriteAllText((Join-Path $working 'expected-payload.json'), $json)
    $entry = $archive.CreateEntry('payload-manifest.json')
    $writer = [IO.StreamWriter]::new($entry.Open())
    try { $writer.Write($json) } finally { $writer.Dispose() }
} finally { $archive.Dispose() }

$project = Join-Path $PSScriptRoot 'SuiteSetup/MayBi.SuiteSetup.csproj'
$publish = Join-Path $working 'publish'
$args = @('publish',$project,'-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=false','-p:DebugType=None',
    "-p:SuitePayload=$payload",'-o',$publish,'--nologo')
& $Dotnet @args
if ($LASTEXITCODE) { throw 'Suite setup build failed.' }

[void][IO.Directory]::CreateDirectory($output)
$setup = Join-Path $output 'MayBi-win-x64-Complete-Setup.exe'
Copy-Item -LiteralPath (Join-Path $publish 'MayBi.SuiteSetup.exe') -Destination $setup
$report = Join-Path $working 'verified-payload.json'
$verify = Start-Process -FilePath $setup -ArgumentList ('--verify-only "' + $report + '"') -PassThru -Wait
if ($verify.ExitCode -or !(Test-Path -LiteralPath $report -PathType Leaf)) { throw 'Self-extraction and component verification failed.' }
Get-FileHash -LiteralPath $setup -Algorithm SHA256
