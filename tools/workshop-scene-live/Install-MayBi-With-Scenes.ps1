param(
    [switch]$ValidateOnly,
    [string]$SceneHostDirectory = (Join-Path $PSScriptRoot 'SceneHost'),
    [string]$SceneHostSourceArchive = (Join-Path $PSScriptRoot 'MayBi.SceneHost-source.zip'),
    [string[]]$SetupArguments = @()
)

$ErrorActionPreference = 'Stop'
$runtime = Get-Item -LiteralPath $SceneHostDirectory
if (!$runtime.PSIsContainer -or ($runtime.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Choose a local MayBi SceneHost component directory.'
}
$archive = Get-Item -LiteralPath $SceneHostSourceArchive -ErrorAction SilentlyContinue
if (!$archive -or $archive.PSIsContainer -or ($archive.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'The corresponding SceneHost source archive is missing or linked.'
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$prefix = 'MayBi.SceneHost-source/'
$bundle = [IO.Compression.ZipFile]::OpenRead($archive.FullName)
try {
    $manifestEntry = $bundle.GetEntry($prefix + 'source-manifest.json')
    if (!$manifestEntry -or $manifestEntry.Length -gt 16MB) {
        throw 'The SceneHost source archive has no usable manifest.'
    }
    $reader = [IO.StreamReader]::new($manifestEntry.Open())
    try { $manifest = $reader.ReadToEnd() | ConvertFrom-Json }
    finally { $reader.Dispose() }

    foreach ($path in @('companion/main.cpp','companion/CMakeLists.txt','companion/LICENSE-GPL-2.0.txt',
        'engine/CMakeLists.txt','scripts/bootstrap-native.py','REBUILD-MayBi.SceneHost.md',
        '.deps/ffmpeg-lgpl21/sources/ffmpeg/COPYING.LGPLv2.1','.deps/ffmpeg-lgpl21/sources/dav1d/COPYING')) {
        $source = $bundle.GetEntry($prefix + $path)
        if (!$source -or $source.Length -eq 0) {
            throw "The SceneHost source archive is incomplete: $path"
        }
    }

    $expected = @('MayBi.SceneHost.exe','avcodec-62.dll','avformat-62.dll','avutil-60.dll','libc++.dll',
        'libunwind.dll','swresample-6.dll','swscale-9.dll','LICENSE-GPL.txt','THIRD-PARTY-NOTICES.md')
    foreach ($component in Get-ChildItem -LiteralPath $runtime.FullName -Force -Recurse) {
        if ($component.Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw 'The SceneHost package contains a linked file or folder.'
        }
        if (!$component.PSIsContainer -and $component.Extension -in @('.dll','.exe')) {
            if ($component.DirectoryName -ne $runtime.FullName -or $component.Name -notin $expected) {
                throw "Unexpected SceneHost executable component: $($component.Name)"
            }
        }
    }
    foreach ($name in $expected) {
        $file = Join-Path $runtime.FullName $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf) -or
            (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $manifest.runtimeFiles.$name) {
            throw "SceneHost file does not match the corresponding source archive: $name"
        }
    }
}
finally { $bundle.Dispose() }

if (!$ValidateOnly) {
    $setup = Join-Path $PSScriptRoot 'MayBi-win-x64-Setup.exe'
    & $setup @SetupArguments '--scene-host-dir' $runtime.FullName
}
