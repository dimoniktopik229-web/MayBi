[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
if(-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Administrator consent is required. No changes were made.'}
$target=Join-Path $env:ProgramFiles 'MayBiStartup'
$serviceExe=Join-Path $target 'MayBi.StartupService.exe'
$key='HKLM:\SYSTEM\CurrentControlSet\Services\MayBiStartup'
$config=Get-ItemProperty -LiteralPath ($key+'\Parameters')
$service=Get-ItemProperty -LiteralPath $key
if($config.Owner -ne 'MayBiStartup.v1' -or $service.ImagePath -ne ('"'+$serviceExe+'"')){throw 'Service ownership changed; refusing removal.'}
$taskName='Startup-'+$config.UserSid
$task=Get-ScheduledTask -TaskPath '\MayBi\' -TaskName $taskName -ErrorAction SilentlyContinue
if($task){
    if($task.Description -ne 'MayBiStartup owned interactive launch bridge'){throw 'Task ownership changed; refusing removal.'}
    try {
        $principalId=[string]$task.Principal.UserId
        $principalSid=if($principalId.StartsWith('S-',[StringComparison]::OrdinalIgnoreCase)){
            [Security.Principal.SecurityIdentifier]::new($principalId)
        } else {
            ([Security.Principal.NTAccount]::new($principalId)).Translate([Security.Principal.SecurityIdentifier])
        }
    }
    catch {throw 'Could not resolve the task principal; refusing removal.'}
    if($principalSid.Value -cne $config.UserSid){throw 'Task ownership changed; refusing removal.'}
}
Stop-Service MayBiStartup
& sc.exe delete MayBiStartup | Out-Null
if($LASTEXITCODE -ne 0){throw 'Could not delete the MayBi service.'}
if($task){Unregister-ScheduledTask -TaskPath '\MayBi\' -TaskName $taskName -Confirm:$false}
# Delete only the shipped host, never recursively delete a computed directory.
if((Get-Item -LiteralPath $target).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Service folder is a reparse point; leave files for manual review.'}
Remove-Item -LiteralPath $serviceExe -Force
if(-not (Get-ChildItem -LiteralPath $target -Force)){Remove-Item -LiteralPath $target}
Write-Output 'Removed the dedicated service and its own interactive task. Disable autostart or choose another mode in MayBi.'
