param(
    [ValidateSet('x64', 'ARM64')][string]$Architecture = 'x64',
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$CheckToolchain
)
$ErrorActionPreference = 'Stop'
$vswhere = "${env:ProgramFiles(x86)}/Microsoft Visual Studio/Installer/vswhere.exe"
$requiredComponents = @('Microsoft.VisualStudio.Component.VC.Tools.x86.x64')
$arm64 = $Architecture -eq 'ARM64'
if ($arm64) { $requiredComponents += 'Microsoft.VisualStudio.Component.VC.Tools.ARM64' }
$installation = & $vswhere -latest -products * -requires $requiredComponents -property installationPath
if (!$installation) { throw "Installed MSVC tools for shell-selection $Architecture are required ($($requiredComponents -join ', '))." }
$buildTools = Join-Path $installation 'VC/Auxiliary/Build'
$vcvars = Join-Path $buildTools 'vcvarsall.bat'
$toolsetVersion = (Get-Content -LiteralPath (Join-Path $buildTools 'Microsoft.VCToolsVersion.default.txt') -Raw).Trim()
$compilerDirectory = Join-Path $installation "VC/Tools/MSVC/$toolsetVersion/bin/Hostx64/$($Architecture.ToLowerInvariant())"
$compiler = Join-Path $compilerDirectory 'cl.exe'
$linker = Join-Path $compilerDirectory 'link.exe'
if (!(Test-Path -LiteralPath $compiler -PathType Leaf) -or !(Test-Path -LiteralPath $linker -PathType Leaf)) {
    throw "MSVC $Architecture compiler or linker is missing from $compilerDirectory."
}
if ($CheckToolchain) {
    Write-Output "PASS shell-selection $Architecture compiler and linker found in $compilerDirectory"
    return
}
$output = [IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $output | Out-Null
$target = if ($arm64) { 'amd64_arm64' } else { 'amd64' }
$exe = Join-Path $output 'MayBi.ExplorerSelection.exe'
$staged = Join-Path $output 'MayBi.ExplorerSelection.build.exe'
$main = Join-Path $PSScriptRoot 'Main.cpp'
$bridge = Join-Path $PSScriptRoot 'OpenInFolder.cpp'
# Restrict cmd metacharacters in build paths; runtime arguments use CreateProcessW quoting.
foreach ($path in @($vcvars, $compiler, $output, $main, $bridge)) {
    if ($path.IndexOfAny([char[]]'"%&|<>^!') -ge 0) { throw 'Unsupported metacharacter in build path.' }
}
$command = '@echo off' + "`r`n" + ('call "{0}" {1} >nul' -f $vcvars,$target) + "`r`n" + 'if errorlevel 1 exit /b %errorlevel%' + "`r`n" + ('"{0}" /nologo /std:c++20 /W4 /WX /O2 /MT /GS /guard:cf /DUNICODE /D_UNICODE "{1}" "{2}" /Fo"{3}\\" /link /OUT:"{4}" /SUBSYSTEM:WINDOWS /NXCOMPAT /DYNAMICBASE /guard:cf user32.lib ole32.lib oleaut32.lib shell32.lib shlwapi.lib propsys.lib uuid.lib' -f $compiler,$main,$bridge,$output,$staged) + "`r`n"
$batch = Join-Path $output 'build-native.cmd'
[IO.File]::WriteAllText($batch, $command, [Text.Encoding]::ASCII)
& $env:ComSpec /d /c $batch
if ($LASTEXITCODE -ne 0) { throw "Native compilation failed: $LASTEXITCODE" }
$reader = [IO.BinaryReader]::new([IO.File]::OpenRead($staged))
try {
    if ($reader.BaseStream.Length -lt 64 -or $reader.ReadUInt16() -ne 0x5A4D) { throw 'Invalid shell-selection executable.' }
    $reader.BaseStream.Position = 0x3C
    $offset = $reader.ReadInt32()
    if ($offset -lt 64 -or $offset -gt $reader.BaseStream.Length - 6) { throw 'Invalid shell-selection PE offset.' }
    $reader.BaseStream.Position = $offset
    $machine = if ($arm64) { 0xAA64 } else { 0x8664 }
    if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne $machine) { throw "Shell-selection executable does not match $Architecture." }
} finally { $reader.Dispose() }
Move-Item -LiteralPath $staged -Destination $exe -Force
Get-FileHash -Algorithm SHA256 -LiteralPath $exe
