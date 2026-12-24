param([switch]$Quiet,[switch]$KeepData,[switch]$RemoveData)
$ErrorActionPreference = 'Stop'

function Get-MayBiDataRoots([string]$LocalRoot, [string]$TempRoot) {
    $local = [IO.Path]::GetFullPath($LocalRoot)
    $temp = [IO.Path]::GetFullPath($TempRoot)
    $roots = @('MayBi','MayBi-Updates') | ForEach-Object { Join-Path $local $_ }
    # Interrupted profile migrations and speech jobs belong to this app only.
    foreach ($parent in @($local,$temp)) {
        if (Test-Path -LiteralPath $parent -PathType Container) {
            $roots += @(Get-ChildItem -LiteralPath $parent -Directory -Force | Where-Object {
                ($parent -eq $local -and $_.Name -match '^MayBi\.migration-[a-f0-9]{32}$') -or
                ($parent -eq $temp -and $_.Name -match '^MayBi-speech-[a-f0-9]{32}$')
            } | ForEach-Object FullName)
        }
    }
    foreach ($name in @('MayBi','MayBi-Setup','MayBi-win-x64-Setup','MayBi-win-arm64-Setup','MayBi-UpdateHelper','MayBi-Previous')) {
        $roots += Join-Path (Join-Path $temp '.net') $name
    }
    return @($roots | ForEach-Object { [IO.Path]::GetFullPath($_) } | Select-Object -Unique)
}

function Get-MayBiExplorerLauncher([string]$LocalRoot) {
    # A moved MayBi profile can be a junction. Inside it, both the dedicated
    # integration directory and its executable must be ordinary filesystem entries.
    $directory = Join-Path ([IO.Path]::GetFullPath($LocalRoot)) 'MayBi\ExplorerIntegration'
    $folder = Get-Item -LiteralPath $directory -Force -ErrorAction SilentlyContinue
    if (!$folder.PSIsContainer -or ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint)) { return }
    $path = Join-Path $directory 'MayBi.ExplorerLauncher.exe'
    $launcher = Get-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue
    if ($launcher -and !$launcher.PSIsContainer -and !($launcher.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        return $path
    }
}

function Remove-MayBiExplorerLauncher([string]$LocalRoot) {
    $launcher = Get-MayBiExplorerLauncher $LocalRoot
    if ($launcher) {
        $selection = Join-Path ([IO.Path]::GetDirectoryName($launcher)) 'MayBi.ExplorerSelection.exe'
        $companion = Get-Item -LiteralPath $selection -Force -ErrorAction SilentlyContinue
        if ($companion -and !$companion.PSIsContainer -and !($companion.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            Remove-Item -LiteralPath $selection -Force
        }
        Remove-Item -LiteralPath $launcher -Force
    }
}

function Restore-MayBiWindowsLook([string]$LocalRoot) {
    # MayBi gives back the Windows cursors and hidden taskbars when it exits. When it had to be
    # stopped by force, its recovery records are still here, so the uninstaller puts both back.
    $data = Join-Path ([IO.Path]::GetFullPath($LocalRoot)) 'MayBi'
    $cursorBackup = Join-Path $data 'cursor-restore.json'
    $taskbarLease = Join-Path $data 'windows-taskbar-recovery.json'
    $needCursors = Test-Path -LiteralPath $cursorBackup -PathType Leaf
    $needTaskbars = Test-Path -LiteralPath $taskbarLease -PathType Leaf
    if (!$needCursors -and !$needTaskbars) { return }
    if (-not ('MayBiWindowsLook' -as [type])) {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class MayBiWindowsLook {
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int command);
    public static void ShowTaskbars() {
        foreach (string name in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) {
            IntPtr window = IntPtr.Zero;
            while ((window = FindWindowEx(IntPtr.Zero, window, name, null)) != IntPtr.Zero) ShowWindow(window, 8);
        }
    }
}
"@
    }
    if ($needCursors) {
        try {
            # The scheme name is stored under an empty key, which ConvertFrom-Json cannot read in Windows PowerShell.
            Add-Type -AssemblyName System.Web.Extensions
            $saved = (New-Object System.Web.Script.Serialization.JavaScriptSerializer).DeserializeObject((Get-Content -LiteralPath $cursorBackup -Raw))
            $key = 'HKCU:\Control Panel\Cursors'
            foreach ($name in @($saved.Keys)) {
                $value = $saved[$name]
                $target = if ($name -eq '') { '(default)' } else { $name }
                if ($null -eq $value) { Remove-ItemProperty -LiteralPath $key -Name $target -ErrorAction SilentlyContinue; continue }
                if ($name -eq 'Scheme Source' -or $name -eq 'CursorBaseSize') { $number = 0; [void][int]::TryParse([string]$value, [ref]$number); Set-ItemProperty -LiteralPath $key -Name $target -Value $number -Type DWord }
                elseif ($name -eq '') { Set-ItemProperty -LiteralPath $key -Name $target -Value ([string]$value) -Type String }
                else { Set-ItemProperty -LiteralPath $key -Name $target -Value ([string]$value) -Type ExpandString }
            }
            [void][MayBiWindowsLook]::SystemParametersInfo(0x57, 0, [IntPtr]::Zero, 3)
            Remove-Item -LiteralPath $cursorBackup -Force
            Remove-Item -LiteralPath (Join-Path $data 'cursor-applied.txt') -Force -ErrorAction SilentlyContinue
        } catch { }
    }
    if ($needTaskbars) {
        try { [MayBiWindowsLook]::ShowTaskbars(); Remove-Item -LiteralPath $taskbarLease -Force } catch { }
    }
}

function Assert-MayBiOwnedPath([string]$Path,[string]$Root) {
    $full = [IO.Path]::GetFullPath($Path)
    $base = [IO.Path]::GetFullPath($Root).TrimEnd('\','/')
    if ($base -eq [IO.Path]::GetPathRoot($base).TrimEnd('\','/') -or
        ($full -ne $base -and -not $full.StartsWith($base+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase))) {
        throw 'Cleanup path is outside its dedicated application folder.'
    }
    # Validate ancestors too: no junction may redirect a validated root elsewhere.
    $cursor = $full
    while ($cursor) {
        if (Test-Path -LiteralPath $cursor) {
            if ((Get-Item -LiteralPath $cursor -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Cleanup stopped because a linked folder or file was found: $cursor"
            }
        }
        $cursor = [IO.Path]::GetDirectoryName($cursor)
    }
    return $full
}

function New-MayBiRemovalPlan([string[]]$Roots) {
    $files = New-Object 'Collections.Generic.List[object]'
    $directories = New-Object 'Collections.Generic.List[object]'
    foreach ($root in $Roots) {
        $full = Assert-MayBiOwnedPath $root $root
        if (-not (Test-Path -LiteralPath $full)) { continue }
        if (-not (Test-Path -LiteralPath $full -PathType Container)) { throw "Expected an application folder: $full" }
        $pending = New-Object 'Collections.Generic.Stack[string]'
        $pending.Push($full)
        while ($pending.Count -gt 0) {
            $folder = $pending.Pop()
            $null = Assert-MayBiOwnedPath $folder $full
            $directories.Add([pscustomobject]@{Path=$folder;Root=$full})
            foreach ($entry in Get-ChildItem -LiteralPath $folder -Force) {
                $path = Assert-MayBiOwnedPath $entry.FullName $full
                if ($entry.PSIsContainer) { $pending.Push($path) }
                else { $files.Add([pscustomobject]@{Path=$path;Root=$full}) }
            }
        }
    }
    return [pscustomobject]@{Files=$files.ToArray();Directories=@($directories.ToArray() | Sort-Object { $_.Path.Length } -Descending)}
}

function Remove-MayBiPlannedData($Plan) {
    # Preflight the entire plan before the first mutation, then check each item again.
    foreach ($entry in @($Plan.Files)+@($Plan.Directories)) { $null = Assert-MayBiOwnedPath $entry.Path $entry.Root }
    foreach ($entry in $Plan.Files) {
        $path = Assert-MayBiOwnedPath $entry.Path $entry.Root
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    foreach ($entry in $Plan.Directories) {
        $path = Assert-MayBiOwnedPath $entry.Path $entry.Root
        # A concurrent writer is an error; never recursively delete an unplanned item.
        if (Test-Path -LiteralPath $path -PathType Container) { [IO.Directory]::Delete($path,$false) }
    }
}

function Remove-MayBiSceneHost([string]$InstallRoot) {
    $directory = Join-Path $InstallRoot 'SceneHost'
    $manifest = Join-Path $directory '.maybi-scene-host'
    if (!(Test-Path -LiteralPath $manifest -PathType Leaf)) { return }
    $null = Assert-MayBiOwnedPath $manifest $directory
    $files = @(Get-Content -LiteralPath $manifest -Encoding UTF8 | Where-Object { $_ } | ForEach-Object {
        Assert-MayBiOwnedPath (Join-Path $directory $_) $directory
    })
    $folders = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($path in $files) {
        if ($path -eq $directory) { throw 'Invalid scene host removal manifest.' }
        $folder = [IO.Path]::GetDirectoryName($path)
        while ($folder -ne $directory) {
            $null = $folders.Add($folder)
            $folder = [IO.Path]::GetDirectoryName($folder)
        }
    }
    foreach ($path in $files + $manifest) {
        $null = Assert-MayBiOwnedPath $path $directory
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    foreach ($folder in @($folders | Sort-Object Length -Descending) + $directory) {
        $null = Assert-MayBiOwnedPath $folder $directory
        if ((Test-Path -LiteralPath $folder -PathType Container) -and !(Get-ChildItem -LiteralPath $folder -Force)) { [IO.Directory]::Delete($folder) }
    }
}

function Remove-MayBiSavedKeys {
    if (-not ('MayBiUninstallCredentials' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
public static class MayBiUninstallCredentials {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] private struct Credential {
        public uint Flags,Type; public string TargetName; public string Comment;
        public System.Runtime.InteropServices.ComTypes.FILETIME Written; public uint Size;
        public IntPtr Blob; public uint Persist,Count; public IntPtr Attributes; public string Alias,UserName;
    }
    [DllImport("advapi32",EntryPoint="CredEnumerateW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)] private static extern bool Enumerate(string filter,uint flags,out uint count,out IntPtr list);
    [DllImport("advapi32",EntryPoint="CredDeleteW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)] private static extern bool Delete(string target,uint type,uint flags);
    [DllImport("advapi32")] private static extern void CredFree(IntPtr pointer);
    public static void Remove() {
        uint count; IntPtr list;
        if(!Enumerate("MayBi/Assistant/*",0,out count,out list)) {
            int code=Marshal.GetLastWin32Error();if(code==1168)return;throw new Win32Exception(code);
        }
        try {
            for(int i=0;i<count;i++) {
                var entry=(Credential)Marshal.PtrToStructure(Marshal.ReadIntPtr(list,i*IntPtr.Size),typeof(Credential));
                if(entry.Type!=1 || !Regex.IsMatch(entry.TargetName,@"^MayBi/Assistant/[a-fA-F0-9]{32}$"))continue;
                if(!Delete(entry.TargetName,1,0) && Marshal.GetLastWin32Error()!=1168)throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        } finally { CredFree(list); }
    }
}
'@
    }
    [MayBiUninstallCredentials]::Remove()
}

function New-MayBiUninstallDialog([bool]$RemoveAll) {
    Add-Type -AssemblyName System.Windows.Forms
    [Windows.Forms.Application]::EnableVisualStyles()
    $form = New-Object Windows.Forms.Form
    $form.Text='Uninstall MayBi';$form.ClientSize=New-Object Drawing.Size(560,255)
    $form.FormBorderStyle='FixedDialog';$form.StartPosition='CenterScreen';$form.MaximizeBox=$false;$form.MinimizeBox=$false
    $heading=New-Object Windows.Forms.Label;$heading.Text='Remove MayBi from this PC?';$heading.Location=New-Object Drawing.Point(24,22);$heading.Size=New-Object Drawing.Size(515,28)
    $heading.Font=New-Object Drawing.Font('Segoe UI',14);$form.Controls.Add($heading)
    $choice=New-Object Windows.Forms.CheckBox;$choice.Text='Also remove my data and downloaded ASR / TTS models';$choice.Checked=$removeAll;$choice.Location=New-Object Drawing.Point(24,68);$choice.Size=New-Object Drawing.Size(515,32);$form.Controls.Add($choice)
    $detail=New-Object Windows.Forms.Label;$detail.Text='Includes settings, history, caches, downloaded engines and saved API keys. Imported files outside MayBi and shared Windows components are kept.';$detail.Location=New-Object Drawing.Point(24,108);$detail.Size=New-Object Drawing.Size(510,58);$form.Controls.Add($detail)
    $confirm=New-Object Windows.Forms.Button;$confirm.Text='Uninstall';$confirm.DialogResult='OK';$confirm.Location=New-Object Drawing.Point(320,192);$confirm.Size=New-Object Drawing.Size(100,34);$form.Controls.Add($confirm)
    $cancel=New-Object Windows.Forms.Button;$cancel.Text='Cancel';$cancel.DialogResult='Cancel';$cancel.Location=New-Object Drawing.Point(432,192);$cancel.Size=New-Object Drawing.Size(100,34);$form.Controls.Add($cancel)
    $form.AcceptButton=$confirm;$form.CancelButton=$cancel
    $form.Tag=$choice
    return $form
}

function Invoke-MayBiUninstall {
    if ($KeepData -and $RemoveData) { throw 'Choose either KeepData or RemoveData.' }
    $removeAll = [bool]$RemoveData
    $islandTarget = [IO.Path]::GetFullPath($PSScriptRoot)
    $uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MayBi'
    $registered = (Get-ItemProperty -LiteralPath $uninstallKey -Name InstallLocation -ErrorAction Stop).InstallLocation
    if ($islandTarget -ne [IO.Path]::GetFullPath($registered)) { throw 'Invalid uninstaller location.' }
    $null = Assert-MayBiOwnedPath $islandTarget $islandTarget
    if (-not $Quiet) {
        $form=New-MayBiUninstallDialog $removeAll
        try { if ($form.ShowDialog() -ne 'OK') { return };$removeAll=$form.Tag.Checked } finally { $form.Dispose() }
    }
    $local=[Environment]::GetFolderPath('LocalApplicationData')
    $roots=@()
    if ($removeAll) {
        $roots=Get-MayBiDataRoots $local ([IO.Path]::GetTempPath())
        # A linked profile is outside the scope of removal, even if its files
        # otherwise look like MayBi data.
        foreach ($root in $roots) { $null=Assert-MayBiOwnedPath $root $root }
    }
    $appExe=Join-Path $islandTarget 'MayBi.exe'
    $routingKey='HKCU:\Software\MayBi\ExplorerRouting'
    $hasExplorerBackup=(Test-Path -LiteralPath $routingKey) -and
        $null -ne (Get-ItemProperty -LiteralPath $routingKey -ErrorAction Stop).Transaction
    $appExists=Test-Path -LiteralPath $appExe -PathType Leaf
    $restoreExecutable=Get-MayBiExplorerLauncher $local
    if (!$restoreExecutable -and $appExists) { $restoreExecutable=$appExe }
    if (!$restoreExecutable -and $hasExplorerBackup) {
        throw 'MayBi.exe is missing and File Explorer recovery data is present. Reinstall MayBi into this folder, then retry uninstalling to restore the previous Explorer registration safely.'
    }
    if ($restoreExecutable -and $hasExplorerBackup) {
        $restoreExplorer=Start-Process -FilePath $restoreExecutable -ArgumentList '--restore-default-explorer' -WindowStyle Hidden -Wait -PassThru
        if ($restoreExplorer.ExitCode -ne 0) { throw 'MayBi could not restore the previous File Explorer registration. Retry before uninstalling.' }
    }
    if ($appExists) {
        Start-Process -FilePath $appExe -ArgumentList '--exit' -WindowStyle Hidden -Wait
    }
    Start-Sleep -Milliseconds 800
    foreach ($process in Get-Process) {
        try { $processPath=$process.Path } catch { continue }
        if (-not $processPath -or $process.Id -eq $PID) { continue }
        $owned=$processPath.StartsWith($islandTarget.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)
        foreach ($root in $roots) { if ($processPath.StartsWith($root.TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) { $owned=$true } }
        if ($owned) {
            try { if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction Stop };if(-not $process.WaitForExit(10000)){throw 'An application process did not stop. Retry after closing MayBi.'} }
            catch { if (-not $process.HasExited) { throw } }
        }
    }
    Restore-MayBiWindowsLook $local
    if ($appExists) {
        # The MayBi service runs as SYSTEM from Program Files; Windows asks permission to remove it.
        # Declining it must not stop the uninstall, so the person is told the service stayed.
        $removeService=Start-Process -FilePath $appExe -ArgumentList '--remove-service' -WindowStyle Hidden -Wait -PassThru
        if ($removeService.ExitCode -ne 0 -and -not $Quiet) {
            [Windows.Forms.MessageBox]::Show("The MayBi service was not removed. To remove it, install MayBi again, choose 'Remove MayBi service' in Settings, then uninstall.",'MayBi') | Out-Null
        }
        $removeSteam=Start-Process -FilePath $appExe -ArgumentList '--remove-steam-explorer-registration' -WindowStyle Hidden -Wait -PassThru
        if ($removeSteam.ExitCode -ne 0) { throw 'MayBi could not remove its Steam Explorer registration. Retry before uninstalling.' }
        $removeMedia=Start-Process -FilePath $appExe -ArgumentList '--remove-media-registration' -WindowStyle Hidden -Wait -PassThru
        if ($removeMedia.ExitCode -ne 0) { throw 'MayBi could not remove its media registration. Retry before uninstalling.' }
    }
    if ($removeAll) {
        $plan=New-MayBiRemovalPlan $roots
        Remove-MayBiSavedKeys
        Remove-MayBiPlannedData $plan
    }
    else { Remove-MayBiExplorerLauncher $local }
    $startupKey='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
    foreach ($name in @('MayBi')) {
        $value=(Get-ItemProperty -LiteralPath $startupKey -Name $name -ErrorAction SilentlyContinue).$name
        if ($value -and $value.Contains($islandTarget)) { Remove-ItemProperty -LiteralPath $startupKey -Name $name }
    }
    # maybi:// setup links: remove the handler only when it still opens this MayBi.
    $linkKey='HKCU:\Software\Classes\maybi'
    $linkCommand=(Get-ItemProperty -LiteralPath "$linkKey\shell\open\command" -ErrorAction SilentlyContinue).'(default)'
    if ($linkCommand -and $linkCommand.Contains($islandTarget)) { Remove-Item -LiteralPath $linkKey -Recurse -Force -ErrorAction SilentlyContinue }
    # The protected service uses a separate administrator-approved removal script.
    # Remove this user's consent so it cannot start an uninstalled MayBi.
    Remove-ItemProperty -LiteralPath 'HKCU:\Software\MayBi\Startup' -Name Enabled -ErrorAction SilentlyContinue
    # The service keeps the last lock screen choice, so an explicit "off" is needed, not a missing value.
    if (Test-Path -LiteralPath 'HKCU:\Software\MayBi\LockScreen') { Set-ItemProperty -LiteralPath 'HKCU:\Software\MayBi\LockScreen' -Name Enabled -Value 0 -Type DWord -ErrorAction SilentlyContinue }
    Remove-ItemProperty -LiteralPath 'HKCU:\Software\MayBi\WindowsIntegration' -Name FileOperationStyleEnabled -ErrorAction SilentlyContinue
    # The Settings styler keeps only the chosen theme here. MayBi.exe has already exited, so nothing re-applies it.
    Remove-Item -LiteralPath 'HKCU:\Software\MayBi\WindowsIntegration\SettingsStyler' -Recurse -Force -ErrorAction SilentlyContinue
    $startupLink=Join-Path ([Environment]::GetFolderPath('Startup')) 'MayBi.lnk'
    if(Test-Path -LiteralPath $startupLink){
        $startupShell=New-Object -ComObject WScript.Shell
        $startupShortcut=$null
        try {
            $startupShortcut=$startupShell.CreateShortcut($startupLink)
            if($startupShortcut.Description -eq 'MayBi startup shortcut' -and $startupShortcut.TargetPath -eq $appExe -and $startupShortcut.Arguments -eq '--background'){Remove-Item -LiteralPath $startupLink -Force}
        }
        finally{if($startupShortcut){[Runtime.InteropServices.Marshal]::FinalReleaseComObject($startupShortcut) | Out-Null};[Runtime.InteropServices.Marshal]::FinalReleaseComObject($startupShell) | Out-Null}
    }
    $programs=[Environment]::GetFolderPath('Programs')
    $shell=New-Object -ComObject WScript.Shell
    try {
        foreach ($name in @('MayBi.lnk','Uninstall MayBi.lnk')) {
            $shortcut=Join-Path $programs $name
            if (-not (Test-Path -LiteralPath $shortcut)) { continue }
            $link=$shell.CreateShortcut($shortcut)
            try {
                $ownedExecutables=@($appExe)
                $ownedUninstall=$name -eq 'Uninstall MayBi.lnk' -and $link.Arguments.Contains(('"'+(Join-Path $islandTarget 'Uninstall.ps1')+'"'))
                if ($ownedExecutables -contains $link.TargetPath -or $ownedUninstall) { Remove-Item -LiteralPath $shortcut -Force }
            }
            finally { [Runtime.InteropServices.Marshal]::FinalReleaseComObject($link) | Out-Null }
        }
    } finally { [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null }
    Remove-MayBiSceneHost $islandTarget
    foreach ($name in @('MayBi.exe','MayBi.UI.exe','MayBi.Core.exe','MayBi.ico','Uninstall.ps1','LICENSE','START-SHELL-APACHE-LICENSE.txt','EVERYTHING-ES-LICENSE.txt','LUCIDE-LICENSE.txt','FLUENT-ICONS-LICENSE.txt','CURSOR-SETS-LICENSES.txt','MANROPE-OFL.txt','INTER-OFL.txt','NAudio-LICENSE.txt','System.Speech-LICENSE.txt','DOTNET-LICENSE.txt','DOTNET-ThirdPartyNotices.txt','ROMAJI-ThirdPartyNotices.txt','LYRICS-LANGUAGE-LICENSE.txt','WINGET-INDEX-LICENSE.txt','FILES-SHELL-SELECTION-LICENSE.txt','ScreenRecorderLib-LICENSE.txt','QRCoder-LICENSE.txt','ZXing.Net-LICENSE.txt','WEBVIEW2-LICENSE.txt','WEBVIEW2-NOTICE.txt','STEAM-GAMES-IN-EXPLORER-LICENSE.txt','MACOS-MINIMIZE-ANIMATION-LICENSE.txt','FILE-OPERATION-STYLER-GPL-3.0.txt','MayBi.FileOperationPreview-1.5.0-source.zip','WINDOWS-11-SETTINGS-STYLER-GPL-3.0.txt','MayBi.NativeSettingsStyler-1.2.1-source.zip','NATIVE-ThirdPartyNotices.txt','FFmpeg-NOTICE.txt','RUST-Library-COPYRIGHT.html','SceneHost-install-error.txt')) {
        $path=Assert-MayBiOwnedPath (Join-Path $islandTarget $name) $islandTarget
        if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
    }
    if ((Test-Path -LiteralPath $islandTarget -PathType Container) -and -not (Get-ChildItem -LiteralPath $islandTarget -Force | Select-Object -First 1)) { [IO.Directory]::Delete($islandTarget,$false) }
    Remove-Item -LiteralPath $uninstallKey -Force
    if (-not $Quiet) { [Windows.Forms.MessageBox]::Show('MayBi has been uninstalled.','MayBi') | Out-Null }
}

# Dot-source only exposes helpers for isolated fixture tests; no Registry or credential changes.
if ($MyInvocation.InvocationName -eq '.') { return }
try { Invoke-MayBiUninstall }
catch {
    if (-not $Quiet) { Add-Type -AssemblyName System.Windows.Forms;[Windows.Forms.MessageBox]::Show(('Uninstall could not finish. '+$_.Exception.Message),'MayBi') | Out-Null }
    else { [Console]::Error.WriteLine($_.Exception.Message) }
    exit 1
}
