param(
    [Parameter(Mandatory)][string]$LvtArchive,
    [Parameter(Mandatory)][string]$DependencyDirectory,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$CMake,
    [string]$CppWinrt
)

$ErrorActionPreference = 'Stop'
$archive = (Resolve-Path -LiteralPath $LvtArchive).Path
$dependencies = (Resolve-Path -LiteralPath $DependencyDirectory).Path
$output = [IO.Path]::GetFullPath($OutputDirectory)
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne
    '9AB984C751C06280C7AC45D04423122F2059D1636DFA98683C6FF90B4FC83AA7') {
    throw 'The LVT archive does not match the verified 0.5.2 source.'
}

if (!$CMake) {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
    $vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    $CMake = Join-Path $vs 'Common7/IDE/CommonExtensions/Microsoft/CMake/CMake/bin/cmake.exe'
}
if (!$CppWinrt) {
    $kits = Get-ItemPropertyValue -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10
    $CppWinrt = Get-ChildItem -LiteralPath (Join-Path $kits 'bin') -Directory |
        Sort-Object Name -Descending | ForEach-Object { Join-Path $_.FullName 'x64/cppwinrt.exe' } |
        Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
}
if (!(Test-Path -LiteralPath $CMake) -or !$CppWinrt -or !(Test-Path -LiteralPath $CppWinrt)) {
    throw 'Visual Studio Build Tools and the x64 Windows SDK C++/WinRT tool are required.'
}

$wil = Join-Path $dependencies 'wil-1.0.260126.7/include'
$json = Join-Path $dependencies 'json-3.12.0/include'
$winmd = Join-Path $dependencies 'wasdk/lib/uap10.0'
if (!(Test-Path -LiteralPath (Join-Path $wil 'wil/result.h')) -or
    !(Test-Path -LiteralPath (Join-Path $json 'nlohmann/json.hpp')) -or
    !(Test-Path -LiteralPath (Join-Path $winmd 'Microsoft.UI.Xaml.winmd'))) {
    throw 'The prepared WIL, JSON for Modern C++ and Windows App SDK inputs are missing.'
}

$build = Join-Path $output ('build-' + [Guid]::NewGuid().ToString('N'))
$unpacked = Join-Path $build 'source'
$config = Join-Path $build 'config'
[void][IO.Directory]::CreateDirectory($config)
Expand-Archive -LiteralPath $archive -DestinationPath $unpacked
$source = Join-Path $unpacked 'lvt-0.5.2'
# Keep patch paths rooted in the unpacked source, including paths for new files.
& git -C $source init --quiet
if ($LASTEXITCODE -ne 0) { throw 'Could not initialize the Explorer styling source directory.' }
& git -C $source apply --check (Join-Path $PSScriptRoot 'lvt-explorer.patch')
if ($LASTEXITCODE -ne 0) { throw 'Explorer style patch does not match LVT.' }
& git -C $source apply (Join-Path $PSScriptRoot 'lvt-explorer.patch')
if ($LASTEXITCODE -ne 0) { throw 'Could not apply the Explorer style patch.' }

function Add-PackageConfig([string]$Name, [string]$Target, [string]$Includes) {
    $content = "add_library($Target INTERFACE IMPORTED GLOBAL)" + [Environment]::NewLine +
        'set_property(TARGET ' + $Target + ' PROPERTY INTERFACE_INCLUDE_DIRECTORIES "' + $Includes.Replace('\','/') + '")'
    [IO.File]::WriteAllText((Join-Path $config $Name), $content)
}
Add-PackageConfig 'wil-config.cmake' 'WIL::WIL' $wil
Add-PackageConfig 'nlohmann_jsonConfig.cmake' 'nlohmann_json::nlohmann_json' $json

$hostCode = (Join-Path $PSScriptRoot 'ExplorerStyleHost.cpp').Replace('\','/')
$targets = @'

target_compile_definitions(lvt_core PRIVATE MAYBI_EXPLORER_THEME_LAB)
target_compile_definitions(lvt_tap PRIVATE MAYBI_EXPLORER_THEME_LAB)
add_executable(maybi_explorer_style "MAYBI_HOST_CODE")
target_link_libraries(maybi_explorer_style PRIVATE lvt_core nlohmann_json::nlohmann_json runtimeobject advapi32)
set_target_properties(maybi_explorer_style PROPERTIES OUTPUT_NAME "MayBi.ExplorerStyle")
'@
[IO.File]::AppendAllText((Join-Path $source 'CMakeLists.txt'), $targets.Replace('MAYBI_HOST_CODE', $hostCode))
$binary = Join-Path $build 'bin'
$options = @(
    '-DLVT_BUILD_TESTS=OFF', '-DLVT_BUILD_TOOL=OFF', '-DLVT_ENABLE_XAML=OFF',
    '-DLVT_ENABLE_WPF=OFF', '-DLVT_ENABLE_WINFORMS=OFF', '-DLVT_ENABLE_AVALONIA=OFF',
    '-DLVT_ENABLE_CHROMIUM=OFF', '-DLVT_BUILD_MANAGED=OFF', "-Dwil_DIR=$config",
    "-Dnlohmann_json_DIR=$config", "-DLVT_WASDK_WINMD_DIR=$winmd", "-DLVT_CPPWINRT_EXE=$CppWinrt"
)
& $CMake -S $source -B $binary -G 'Visual Studio 18 2026' -A x64 @options
if ($LASTEXITCODE -ne 0) { throw 'Explorer styling configuration failed.' }
& $CMake --build $binary --target maybi_explorer_style lvt_tap --config Release --parallel 6
if ($LASTEXITCODE -ne 0) { throw 'Explorer styling build failed.' }
foreach ($name in 'MayBi.ExplorerStyle.exe','lvt_tap_x64.dll') {
    $built = Get-ChildItem -LiteralPath $binary -Recurse -File -Filter $name |
        Select-Object -First 1
    if (!$built) { throw "Missing output $name." }
    Copy-Item -LiteralPath $built.FullName -Destination (Join-Path $output $name)
}
Get-FileHash -LiteralPath @((Join-Path $output 'MayBi.ExplorerStyle.exe'),(Join-Path $output 'lvt_tap_x64.dll'))
