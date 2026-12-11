param([Parameter(Mandatory)][string]$Preview)
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Preview -PathType Leaf)) { throw 'The standalone File Operation Styler preview was not built.' }

function Invoke-PreviewCheck([string[]]$Lines, [string]$Mode = '--verify-config') {
    $info = [Diagnostics.ProcessStartInfo]::new((Resolve-Path -LiteralPath $Preview).Path, $Mode)
    $info.UseShellExecute = $false
    $info.RedirectStandardInput = $true
    $info.RedirectStandardOutput = $true
    $info.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
    $process = [Diagnostics.Process]::Start($info)
    try {
        $process.StandardInput.Write(($Lines -join "`n") + "`n")
        $process.StandardInput.Close()
        if (!$process.WaitForExit(5000)) {
            $process.Kill()
            throw 'The headless preview check timed out.'
        }
        [pscustomobject]@{ ExitCode = $process.ExitCode; Output = $process.StandardOutput.ReadToEnd().Trim() }
    } finally { $process.Dispose() }
}

$config = @(
    'customization.enabled' + "`t1"
    'customization.preset' + "`tglass"
    'customization.glassEffect' + "`tblur"
    'customization.glassTint' + "`t#183048"
    'customization.glassTintStrength' + "`t43"
    'customization.style.circleThickness' + "`t14"
    'customization.style.innerCircleBorder.style' + "`tanimatedDashed"
    'customization.style.innerCircleBorder.segments' + "`t7"
    'hideSmallControlButtons' + "`t1"
    'hideTitleBarPercentage' + "`t1"
    'showCurrentFileProgressBar' + "`t0"
    'apply'
)
$result = Invoke-PreviewCheck $config
if ($result.ExitCode -ne 0) { throw "The preview rejected a valid settings update ($($result.ExitCode))." }
$expected = 'glass blur #183048 43 14 animatedDashed 7 1 1 0'
if ($result.Output -ne $expected) { throw "Expected '$expected', got '$($result.Output)'." }

$result = Invoke-PreviewCheck $config[0..($config.Length - 2)]
if ($result.ExitCode -ne 2 -or $result.Output) { throw 'The preview applied an unfinished settings update.' }
$result = Invoke-PreviewCheck @() '--verify-render'
if ($result.ExitCode -ne 0) { throw "The author's renderer failed the offscreen pixel check ($($result.ExitCode)). $($result.Output)" }
Write-Output 'Verified original settings parsing, atomic update framing, and original GDI+ ring colors.'
