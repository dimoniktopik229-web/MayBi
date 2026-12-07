param(
    [Parameter(Mandatory)][string]$Dll,
    [Parameter(Mandatory)][string]$Dumpbin
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Dll -PathType Leaf)) {
    throw "The native Run adapter was not built at $Dll."
}

$headers = & $Dumpbin /nologo /headers $Dll
if ($LASTEXITCODE -ne 0 -or ($headers -join "`n") -notmatch '8664 machine \(x64\)') {
    throw 'The native Run adapter must be an x64 Windows PE.'
}

$exports = & $Dumpbin /nologo /exports $Dll
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the native Run adapter exports.' }
$names = @($exports | ForEach-Object {
    if ($_ -match '^\s+\d+\s+[0-9A-F]+\s+[0-9A-F]+\s+(\w+)\s*$') { $Matches[1] }
})
if ($names.Count -ne 1 -or $names[0] -cne 'MayBiRunDialogHook') {
    throw "Expected exactly the MayBiRunDialogHook export. Observed exports: $($names -join ', ')."
}

$imports = & $Dumpbin /nologo /dependents $Dll
if ($LASTEXITCODE -ne 0 -or ($imports -join "`n") -match '(?i)windhawk|vcruntime|msvcp') {
    throw 'The adapter must load without Windhawk or a separately installed Visual C++ runtime.'
}

Get-FileHash -Algorithm SHA256 -LiteralPath $Dll
