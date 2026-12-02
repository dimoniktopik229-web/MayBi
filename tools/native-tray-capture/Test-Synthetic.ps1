param([switch]$IsolatedDiagnostics)
$ErrorActionPreference = 'Stop'
if (!$IsolatedDiagnostics) { throw 'This proof requires -IsolatedDiagnostics and exclusively creates synthetic receiver windows.' }
& "$PSScriptRoot/Build-Native.ps1"
if ($LASTEXITCODE -ne 0) { throw 'Native build failed.' }
$dotnet = Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
& $dotnet build "$PSScriptRoot/NativeTrayCapture.Proof.csproj" -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Synthetic proof build failed.' }
$proofLines = & "$PSScriptRoot/bin/Release/net10.0-windows/NativeTrayCapture.Proof.exe" --isolated-diagnostics --dll "$PSScriptRoot/bin/native/MayBi.TrayCapture.Native.dll" | Tee-Object -FilePath "$PSScriptRoot/bin/proof-log.txt"
if ($LASTEXITCODE -ne 0) { throw 'Synthetic native hook proof failed.' }
$proofLines | Write-Output
$result = ($proofLines | Select-Object -Last 1) | ConvertFrom-Json
if ($result.Passed -ne 73 -or $result.RealShellTouched) { throw 'Unexpected synthetic proof summary.' }
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'proof-result.json'), ($result | ConvertTo-Json) + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
