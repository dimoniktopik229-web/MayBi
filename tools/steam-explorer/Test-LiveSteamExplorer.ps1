#Requires -Version 5.1
<#
.SYNOPSIS
Tests MayBi's Steam navigation entry through its settings and native Explorer.
.DESCRIPTION
Run interactively in an isolated Windows user profile with this MayBi build
running. Open Settings, Windows integration, and expand Windows appearance mods
before running. Leave the Steam option off and commit or discard other changes.
The script uses the settings UI to enable and disable this option, finds the
registered node in a separate Explorer window, and restores the off state.
No games or launcher commands are started.
.EXAMPLE
powershell.exe -NoProfile -Sta -File .\Test-LiveSteamExplorer.ps1 -SettingsHwnd 0x130A64
#>
[CmdletBinding(SupportsShouldProcess)]
param([Parameter(Mandatory)][string]$SettingsHwnd,
    [string]$WinAppPath='D:/Coder/Code/WinApp CLI/v0.8.0/bin/winapp.exe',
    [string]$ScreenshotPath)
if (-not (Test-Path -LiteralPath $WinAppPath -PathType Leaf)) { throw 'WinApp CLI is required to inspect the Windows 11 navigation tree.' }
$env:WINAPP_UI_WORKFLOW_ID = [guid]::NewGuid().ToString()

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$windowHandle = if ($SettingsHwnd -match '^0x[0-9a-f]+$') {
    [IntPtr][Convert]::ToInt64($SettingsHwnd.Substring(2), 16)
} elseif ($SettingsHwnd -match '^[0-9]+$') {
    [IntPtr][Convert]::ToInt64($SettingsHwnd, 10)
} else {
    throw 'Pass a decimal or 0x-prefixed hexadecimal settings window handle.'
}
$settingsWindow = [System.Windows.Automation.AutomationElement]::FromHandle($windowHandle)
if ((Get-Process -Id $settingsWindow.Current.ProcessId).ProcessName -ne 'MayBi') { throw 'Expected a MayBi settings window.' }

$folderClass = '{1025100A-B056-41D0-9095-C2B7F3D86A61}'
$classKey = "HKCU:\Software\Classes\CLSID\$folderClass"
$namespaceKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\$folderClass"
$journal = 'HKCU:\Software\MayBi\SteamExplorer'
$hideKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel'
$toggleId = 'general-control:explorer-steam-games'
$uiElement = [System.Windows.Automation.AutomationElement]
$treeScope = [System.Windows.Automation.TreeScope]::Descendants

function Find-UiElement($window, $property, $value) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($property, $value)
    $window.FindFirst($treeScope, $condition)
}

function Get-SteamToggle {
    $toggle = Find-UiElement $settingsWindow ($uiElement::AutomationIdProperty) $toggleId
    if ($null -eq $toggle) { throw 'Open Windows integration and expand Windows appearance mods in MayBi.' }
    $toggle.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
}

function Get-ApplyButton {
    $button = Find-UiElement $settingsWindow ($uiElement::AutomationIdProperty) 'Apply changes'
    if ($null -ne $button) { return $button }
    throw 'The Apply changes button was not found.'
}

function Invoke-Apply {
    $button = Get-ApplyButton
    if (-not $button.Current.IsEnabled) { throw 'The changed preference did not enable Apply.' }
    $button.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Wait-Check([scriptblock]$Condition, [string]$Failure) {
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    do {
        $result = & $Condition
        if ($result) { return $result }
        Start-Sleep -Milliseconds 200
    } while ([DateTime]::UtcNow -lt $deadline)
    throw $Failure
}

function Test-RegistryClean {
    -not (Test-Path -LiteralPath $classKey) -and
        -not (Test-Path -LiteralPath $namespaceKey) -and
        $null -eq ([Microsoft.Win32.Registry]::GetValue($journal.Replace('HKCU:', 'HKEY_CURRENT_USER'), 'Registration', $null)) -and
        $null -eq ([Microsoft.Win32.Registry]::GetValue($hideKey.Replace('HKCU:', 'HKEY_CURRENT_USER'), $folderClass, $null))
}

function Get-ExplorerWindows {
    $windows = $shell.Windows()
    for ($index = 0; $index -lt $windows.Count; $index++) {
        try {
            $window = $windows.Item($index)
            if ($null -ne $window -and [IO.Path]::GetFileName($window.FullName) -ieq 'explorer.exe') {
                ,$window
            }
        } catch [Runtime.InteropServices.COMException] {
            # A window can close between Count and Item.
        }
    }
}

function Open-TestExplorer([string]$Argument) {
    $previous = @(Get-ExplorerWindows | ForEach-Object { $_.HWND })
    Start-Process -FilePath (Join-Path $env:WINDIR 'explorer.exe') -ArgumentList $Argument
    Wait-Check {
        Get-ExplorerWindows | Where-Object { $_.HWND -notin $previous } | Select-Object -First 1
    } 'A separate File Explorer window did not open.'
}

function Find-NavigationItem($explorer, [string]$Label) {
    $handle = [long]$explorer.HWND
    $reply = & $WinAppPath ui search $Label -w $handle --type TreeItem --json | Out-String | ConvertFrom-Json
    if ($null -eq $reply -or $reply.error -or $null -eq $reply.matchCount) { throw 'WinApp could not inspect the native navigation tree.' }
    @($reply.matches | Where-Object { $_.name -ceq $Label -and -not $_.isOffscreen }) | Select-Object -First 1
}

function Test-ExplorerTarget($explorer, [string]$TargetPath) {
    try {
        $currentPath = [string]$explorer.Document.Folder.Self.Path
        $currentPath -ieq $TargetPath -or $currentPath -ieq "::$folderClass" -or $currentPath -ieq "shell:::$folderClass"
    } catch [Runtime.InteropServices.COMException] { $false }
}

if ((Get-ApplyButton).Current.IsEnabled -or (Get-SteamToggle).Current.ToggleState -ne 'Off' -or -not (Test-RegistryClean)) {
    throw 'Use an isolated Windows profile with Steam Explorer disabled, no previous Steam registration, and no settings draft.'
}
if (-not $PSCmdlet.ShouldProcess('MayBi settings in the current Windows profile', 'Enable and then roll back the Steam Explorer entry')) { return }

$shell = New-Object -ComObject Shell.Application
$enabledExplorer = $null
$disabledExplorer = $null
$restored = $false
try {
    (Get-SteamToggle).Toggle()
    if (-not (Test-RegistryClean)) { throw 'Changing the draft unexpectedly modified Windows registration.' }
    Invoke-Apply
    $target = Wait-Check {
        if (Test-Path -LiteralPath $namespaceKey) {
            Get-ItemPropertyValue -LiteralPath "$classKey\Instance\InitPropertyBag" -Name TargetFolderPath -ErrorAction SilentlyContinue
        }
    } 'MayBi did not register its Steam folder after Apply.'
    if (-not (Test-Path -LiteralPath $target -PathType Container)) { throw 'The registered folder does not exist.' }
    $label = (Get-Item -LiteralPath $namespaceKey).GetValue('')
    $desktop = [Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)
    $enabledExplorer = Open-TestExplorer "/n,`"$desktop`""
    $node = Wait-Check { Find-NavigationItem $enabledExplorer $label } 'The registered folder was not visible as an Explorer navigation item.'
    $handle = [long]$enabledExplorer.HWND
    if ($ScreenshotPath) {
        & $WinAppPath ui screenshot $node.selector -w $handle --type TreeItem -o $ScreenshotPath --json | Out-Null
        if ($LASTEXITCODE) { throw 'The Steam navigation entry could not be captured.' }
    }
    & $WinAppPath ui invoke $node.selector -w $handle --type TreeItem --action select --json | Out-Null
    if ($LASTEXITCODE) { throw 'The exact Steam navigation entry could not be selected.' }
    $null = Wait-Check { Test-ExplorerTarget $enabledExplorer $target } 'Opening the navigation item did not reach the registered Steam folder.'
    Write-Output "Steam navigation entry visible in Explorer: $label"
    Write-Output "Registered folder: $target"

    (Get-SteamToggle).Toggle()
    Invoke-Apply
    $null = Wait-Check { Test-RegistryClean } 'Turning the feature off did not remove its Windows registration.'
    $restored = $true
    $disabledExplorer = Open-TestExplorer "/n,`"$desktop`""
    if (Find-NavigationItem $disabledExplorer $label) {
        throw 'The removed navigation item is still visible in a new Explorer window.'
    }
    Write-Output 'The draft left Windows untouched. Apply registered the Steam node, and disabling removed it.'
}
finally {
    foreach ($window in @($enabledExplorer, $disabledExplorer)) {
        if ($null -ne $window) {
            try { $window.Quit() } catch { Write-Warning $_.Exception.Message }
        }
    }
    if (-not $restored) {
        try {
            $toggle = Get-SteamToggle
            if ($toggle.Current.ToggleState -eq 'On') { $toggle.Toggle() }
            if ((Get-ApplyButton).Current.IsEnabled) { Invoke-Apply }
            $null = Wait-Check { Test-RegistryClean } 'Automatic cleanup did not remove the registered Steam node.'
        }
        catch { Write-Warning ("Restore Steam integration from MayBi Settings. " + $_.Exception.Message) }
    }
}
