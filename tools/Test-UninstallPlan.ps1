param([string]$Repository=(Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'Uninstall-MayBi.ps1')
$workspace=[IO.Path]::GetFullPath($Repository)
$fixture=[IO.Path]::GetFullPath((Join-Path $workspace ('outputs/uninstall-plan-'+[Guid]::NewGuid().ToString('N'))))
$allowed=[IO.Path]::GetFullPath((Join-Path $workspace 'outputs'))+[IO.Path]::DirectorySeparatorChar
if(-not $fixture.StartsWith($allowed,[StringComparison]::OrdinalIgnoreCase)){throw 'Unsafe fixture location'}
Write-Output "Isolated cleanup fixture: $fixture"
$local=Join-Path $fixture 'Local';$temp=Join-Path $local 'Temp';$outside=Join-Path $fixture 'PersonalModels'
$link=$null
New-Item -ItemType Directory -Path $local,$temp,$outside -Force | Out-Null
try {
    $sentinel=Join-Path $outside 'imported-model.onnx';'personal model' | Set-Content -LiteralPath $sentinel
    foreach($foreign in @('OtherApp','LumaIsland')) {
        $foreignRoot=Join-Path $local $foreign
        New-Item -ItemType Directory -Path $foreignRoot -Force | Out-Null
        'keep foreign profile' | Set-Content -LiteralPath (Join-Path $foreignRoot 'settings.json')
    }
    $roots=Get-MayBiDataRoots $local $temp
    foreach($folder in @('MayBi/local-speech/models','MayBi/native-runtime/fixture-hash','MayBi/native-host-spool','MayBi/local-speech/voices','MayBi-Updates/rollback')) {
        $path=Join-Path $local $folder;New-Item -ItemType Directory -Path $path -Force | Out-Null
        'downloaded by app' | Set-Content -LiteralPath (Join-Path $path 'owned.bin')
    }
    $plan=New-MayBiRemovalPlan $roots
    if($plan.Files.Count -ne 5){throw 'Managed model, native renderer cache or update roots were not included'}
    Remove-MayBiPlannedData $plan
    if((Test-Path -LiteralPath (Join-Path $local 'MayBi')) -or (Test-Path -LiteralPath (Join-Path $local 'MayBi-Updates'))){throw 'App-owned files remain'}
    if((Get-Content -LiteralPath $sentinel -Raw).Trim() -ne 'personal model'){throw 'Imported model was changed'}
    foreach($foreign in @('OtherApp','LumaIsland')) {
        if((Get-Content -LiteralPath (Join-Path (Join-Path $local $foreign) 'settings.json') -Raw).Trim() -ne 'keep foreign profile'){throw 'Another application profile was changed'}
    }
    'PASS MayBi cleanup preserves OtherApp, LumaIsland and external imported files'

    $rejected=$false
    try{Assert-MayBiOwnedPath $sentinel (Join-Path $local 'MayBi') | Out-Null}catch{$rejected=$true}
    if(-not $rejected){throw 'An outside path was accepted'}
    'PASS paths outside the dedicated root are rejected'

    $appRoot=Join-Path $local 'MayBi';New-Item -ItemType Directory -Path $appRoot -Force | Out-Null
    $preserved=Join-Path $appRoot 'settings.json';'keep until preflight passes' | Set-Content -LiteralPath $preserved
    $link=Join-Path $appRoot 'external-model-link'
    New-Item -ItemType Junction -Path $link -Target $outside | Out-Null
    $rejected=$false
    try{New-MayBiRemovalPlan (,$appRoot) | Out-Null}catch{$rejected=$true}
    if(-not $rejected -or -not (Test-Path -LiteralPath $sentinel) -or -not (Test-Path -LiteralPath $preserved)){throw 'Linked tree was not rejected before deletion'}
    'PASS junctions are rejected before any model or settings deletion'
    [IO.Directory]::Delete($link,$false);$link=$null
    Remove-MayBiPlannedData (New-MayBiRemovalPlan (,$appRoot))

    $movedProfile=Join-Path $fixture 'MovedProfile'
    $integration=Join-Path $movedProfile 'ExplorerIntegration'
    New-Item -ItemType Directory -Path $integration -Force | Out-Null
    $link=$appRoot
    New-Item -ItemType Junction -Path $link -Target $movedProfile | Out-Null
    $preserved=Join-Path $movedProfile 'settings.json'
    $actualLauncher=Join-Path $integration 'MayBi.ExplorerLauncher.exe'
    'preserved preferences' | Set-Content -LiteralPath $preserved
    'launcher fixture' | Set-Content -LiteralPath $actualLauncher
    if ((Get-MayBiExplorerLauncher $local) -ne (Join-Path $appRoot 'ExplorerIntegration/MayBi.ExplorerLauncher.exe')) {
        throw 'The dedicated launcher was not recognized through the moved profile.'
    }
    $actualSelection=Join-Path $integration 'MayBi.ExplorerSelection.exe'
    $unrelated=Join-Path $integration 'unrelated.txt'
    'selection fixture' | Set-Content -LiteralPath $actualSelection
    'preserve unrelated' | Set-Content -LiteralPath $unrelated
    Remove-MayBiExplorerLauncher $local
    if ((Test-Path -LiteralPath $actualSelection) -or !(Test-Path -LiteralPath $unrelated)) { throw 'Companion cleanup must preserve unrelated files.' }
    Remove-Item -LiteralPath $unrelated
    if ((Test-Path -LiteralPath $actualLauncher) -or !(Test-Path -LiteralPath $preserved)) {
        throw 'Launcher cleanup must preserve the moved user profile.'
    }
    $foreignLauncher=Join-Path $outside 'MayBi.ExplorerLauncher.exe'
    'outside launcher' | Set-Content -LiteralPath $foreignLauncher
    [IO.Directory]::Delete($integration,$false)
    $integrationLink=Join-Path $appRoot 'ExplorerIntegration'
    New-Item -ItemType Junction -Path $integrationLink -Target $outside | Out-Null
    try {
        if (Get-MayBiExplorerLauncher $local) { throw 'A linked integration folder must not supply the launcher.' }
        Remove-MayBiExplorerLauncher $local
        if (!(Test-Path -LiteralPath $foreignLauncher)) { throw 'Launcher cleanup reached outside the integration folder.' }
    } finally { [IO.Directory]::Delete($integrationLink,$false) }
    [IO.Directory]::Delete($link,$false);$link=$null
    'PASS launcher cleanup recognizes a moved profile, preserves settings and refuses a linked launcher folder'

    $migration=Join-Path $local ('MayBi.migration-'+[Guid]::NewGuid().ToString('N'))
    $speech=Join-Path $temp ('MayBi-speech-'+[Guid]::NewGuid().ToString('N'))
    $other=Join-Path $temp 'MayBi-unrelated-folder'
    New-Item -ItemType Directory -Path $migration,$speech,$other -Force | Out-Null
    foreach($foreign in @('OtherApp','LumaIsland')) {
        $foreignRoot=Join-Path $local $foreign
        New-Item -ItemType Directory -Path $foreignRoot -Force | Out-Null
        'keep foreign profile' | Set-Content -LiteralPath (Join-Path $foreignRoot 'settings.json')
    }
    $roots=Get-MayBiDataRoots $local $temp
    if($roots -notcontains $migration -or $roots -notcontains $speech -or $roots -contains $other){throw 'Temporary folder ownership rules are incorrect'}
    'PASS only exact migration/speech job names and app-specific runtime caches are selected'

    $tokens=$null;$parseErrors=$null
    [Management.Automation.Language.Parser]::ParseFile((Join-Path $PSScriptRoot 'Uninstall-MayBi.ps1'),[ref]$tokens,[ref]$parseErrors) | Out-Null
    if($parseErrors.Count){throw 'Uninstaller syntax is invalid'}
    'PASS complete uninstaller parses without running Registry or credential cleanup'
    $uninstaller=Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-MayBi.ps1') -Raw
    $installer=Get-Content -LiteralPath (Join-Path $workspace 'src/MayBi/Application/Installer.cs') -Raw
    $licenseSection=[regex]::Match($installer,'foreach\(var name in new\[\]\{("LICENSE"[^}]+)\}\)').Groups[1].Value
    if(-not $licenseSection){throw 'Installer license manifest was not found'}
    foreach($match in [regex]::Matches($licenseSection,'"([^"]+)"')) {
        if(-not $uninstaller.Contains(("'"+$match.Groups[1].Value+"'"))){throw ('Uninstaller omits shipped license: '+$match.Groups[1].Value)}
    }
    'PASS every shipped license is included in uninstall cleanup'
    if(-not $uninstaller.Contains('$removeAll = [bool]$RemoveData') -or -not $installer.Contains(' -Quiet -KeepData')){throw 'Uninstall must preserve personal data unless removal was explicitly requested'}
    'PASS default and registered quiet uninstall preserve personal data'
} finally {
    # Every cleanup target is under the checked absolute fixture directory.
    if($link -and (Test-Path -LiteralPath $link)){[IO.Directory]::Delete($link,$false)}
    if(Test-Path -LiteralPath $fixture){Remove-MayBiPlannedData (New-MayBiRemovalPlan (,$fixture))}
}
