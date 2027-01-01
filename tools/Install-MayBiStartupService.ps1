# Run only after reviewing the staged source and obtaining administrator consent.
# This script is intentionally separate from MayBi's ordinary per-user installer.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublishedHost,
    [Parameter(Mandatory)][string]$MayBiExecutable,
    [Parameter(Mandatory)][ValidatePattern('^S-1-5-21-(\d+-){3}\d+$')][string]$UserSid,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$ExpectedHostSha256,
    [switch]$ValidateOnly
)
$ErrorActionPreference='Stop'
$hostSource=(Resolve-Path -LiteralPath $PublishedHost).Path
$appPath=(Resolve-Path -LiteralPath $MayBiExecutable).Path
if([IO.Path]::GetFileName($hostSource) -ne 'MayBi.StartupService.exe' -or [IO.Path]::GetFileName($appPath) -ne 'MayBi.exe'){throw 'Unexpected executable names.'}
function Test-LocalRegularFile([string]$Path) {
    if(-not [IO.Path]::IsPathFullyQualified($Path) -or $Path.StartsWith('\\')){throw 'Choose a local absolute path.'}
    $item=Get-Item -LiteralPath $Path
    if($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'The source must be a regular file, not a link.'}
    $ancestor=$item.Directory
    while($null -ne $ancestor){if($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'The source path contains a link or junction.'};$ancestor=$ancestor.Parent}
}
Test-LocalRegularFile $hostSource
Test-LocalRegularFile $appPath
if((Get-FileHash -LiteralPath $hostSource -Algorithm SHA256).Hash -ne $ExpectedHostSha256){throw 'The startup service payload changed. Prepare fresh setup files in MayBi.'}
$userInstall=Get-ItemPropertyValue -LiteralPath ('Registry::HKEY_USERS\'+$UserSid+'\Software\Microsoft\Windows\CurrentVersion\Uninstall\MayBi') -Name InstallLocation
if([IO.Path]::GetFullPath((Join-Path $userInstall 'MayBi.exe')) -ne $appPath){throw 'The executable is not the registered MayBi installation for the intended Windows account.'}
$target=Join-Path $env:ProgramFiles 'MayBiStartup'
$serviceExe=Join-Path $target 'MayBi.StartupService.exe'
$serviceKey='HKLM:\SYSTEM\CurrentControlSet\Services\MayBiStartup'
$taskName='Startup-'+$UserSid
if(Test-Path -LiteralPath $target){throw 'Target already exists; review and remove the previous dedicated service installation first.'}
if(Test-Path -LiteralPath $serviceKey){throw 'Service name already exists. Refusing to replace it.'}
if(Get-ScheduledTask -TaskPath '\MayBi\' -TaskName $taskName -ErrorAction SilentlyContinue){throw 'Task already exists. Refusing to replace it.'}
# Refuse junction ancestors. The service must never execute a binary in a writable worktree.
$ancestor=[IO.DirectoryInfo]$env:ProgramFiles
while($null -ne $ancestor){if(($ancestor.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0){throw 'Program Files has a reparse-point ancestor.'};$ancestor=$ancestor.Parent}
if($ValidateOnly){Write-Output 'Validation passed. No service, task, files or registry settings were changed. Installation still requires administrator approval.';return}
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Administrator consent is required. No changes were made.'}
$createdTask=$false;$createdService=$false;$createdFolder=$false
try {
    New-Item -ItemType Directory -Path $target | Out-Null;$createdFolder=$true
    $acl=New-Object Security.AccessControl.DirectorySecurity
    $acl.SetAccessRuleProtection($true,$false)
    foreach($entry in @(@('S-1-5-18','FullControl'),@('S-1-5-32-544','FullControl'),@('S-1-5-32-545','ReadAndExecute'))){
        $identity=New-Object Security.Principal.SecurityIdentifier($entry[0])
        $rule=New-Object Security.AccessControl.FileSystemAccessRule($identity,$entry[1],'ContainerInherit,ObjectInherit','None','Allow')
        $acl.AddAccessRule($rule)
    }
    Set-Acl -LiteralPath $target -AclObject $acl
    Copy-Item -LiteralPath $hostSource -Destination $serviceExe
    if((Get-FileHash -LiteralPath $serviceExe -Algorithm SHA256).Hash -ne $ExpectedHostSha256){throw 'The copied startup service payload failed verification.'}
    $action=New-ScheduledTaskAction -Execute $appPath -Argument '--background' -WorkingDirectory ([IO.Path]::GetDirectoryName($appPath))
    # Interactive, Limited: the scheduler launches with the logged-on user's ordinary token.
    $principal=New-ScheduledTaskPrincipal -UserId $UserSid -LogonType Interactive -RunLevel Limited
    # Without -Priority a task runs at 7, below normal, and MayBi with everything opened from it would too.
    $settings=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -MultipleInstances IgnoreNew -ExecutionTimeLimit ([TimeSpan]::Zero) -Priority 5
    Register-ScheduledTask -TaskPath '\MayBi\' -TaskName $taskName -Action $action -Principal $principal -Settings $settings -Description 'MayBiStartup owned interactive launch bridge' | Out-Null
    $createdTask=$true
    New-Service -Name MayBiStartup -BinaryPathName ('"'+$serviceExe+'"') -StartupType Automatic -DisplayName 'MayBi startup' -Description 'MayBi dedicated startup service; interactive launch bridge only' | Out-Null
    $createdService=$true
    New-Item -Path ($serviceKey+'\Parameters') | Out-Null
    New-ItemProperty -LiteralPath ($serviceKey+'\Parameters') -Name UserSid -Value $UserSid -PropertyType String | Out-Null
    New-ItemProperty -LiteralPath ($serviceKey+'\Parameters') -Name Owner -Value 'MayBiStartup.v1' -PropertyType String | Out-Null
    # Single-file native runtime extraction is protected by the same directory ACL.
    New-ItemProperty -LiteralPath $serviceKey -Name Environment -Value @('DOTNET_BUNDLE_EXTRACT_BASE_DIR='+(Join-Path $target 'runtime')) -PropertyType MultiString | Out-Null
    # Do not enable user consent or launch MayBi here. The setting is applied by MayBi.
    Start-Service MayBiStartup
    Write-Output 'Installed protected service and Limited interactive task. Select the service in MayBi and Apply; verify at the next sign-in.'
}
catch {
    if($createdService){Stop-Service MayBiStartup -ErrorAction SilentlyContinue; & sc.exe delete MayBiStartup | Out-Null}
    if($createdTask){Unregister-ScheduledTask -TaskPath '\MayBi\' -TaskName $taskName -Confirm:$false}
    if($createdFolder){Remove-Item -LiteralPath $serviceExe -Force -ErrorAction SilentlyContinue;Remove-Item -LiteralPath $target -Force -ErrorAction SilentlyContinue}
    throw
}
