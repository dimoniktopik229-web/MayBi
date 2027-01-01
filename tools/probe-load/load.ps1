param([string]$Folder)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System;using System.Diagnostics;using System.Runtime.InteropServices;using System.Text;using System.Threading;
public static class P {
  [DllImport("user32.dll")] public static extern bool SystemParametersInfo(uint a,uint b,IntPtr v,uint u);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x,int y);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);
  [DllImport("user32.dll")] static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);
  delegate bool E(IntPtr h,IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(E e,IntPtr l);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder s,int n);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  public static void Pointer(int ms){var c=Stopwatch.StartNew();int i=0;while(c.ElapsedMilliseconds<ms){i++;SetCursorPos(500+(int)(200*Math.Cos(i/20.0)),380+(int)(150*Math.Sin(i/20.0)));Thread.Sleep(8);}}
  public static void Drag(IntPtr h,int ms){var c=Stopwatch.StartNew();int i=0;while(c.ElapsedMilliseconds<ms){i++;SetWindowPos(h,IntPtr.Zero,200+(int)(150*Math.Cos(i/30.0)),200+(int)(100*Math.Sin(i/30.0)),0,0,0x15);System.Windows.Forms.Application.DoEvents();Thread.Sleep(15);}}
  static IntPtr Find(string title,bool own){IntPtr r=IntPtr.Zero;EnumWindows((h,l)=>{if(!IsWindowVisible(h))return true;var s=new StringBuilder(200);GetWindowText(h,s,200);if(s.ToString()!=title)return true;GetClassName(h,s,200);if(s.ToString().StartsWith("HwndWrapper")==own){r=h;return false;}return true;},IntPtr.Zero);return r;}
  static void Key(byte k,bool up){keybd_event(k,0,up?2u:0u,UIntPtr.Zero);}
  public static string RunKeys(){
    var c=Stopwatch.StartNew();Key(0x5B,false);Key(0x52,false);Key(0x52,true);Key(0x5B,true);
    double shown=-1,front=-1;string kind="";while(c.ElapsedMilliseconds<3000){var h=Find("Run",true);if(h==IntPtr.Zero){h=Find("Run",false);if(h!=IntPtr.Zero)kind="windows";}else kind="maybi";if(h!=IntPtr.Zero){if(shown<0)shown=c.Elapsed.TotalMilliseconds;if(GetForegroundWindow()==h){front=c.Elapsed.TotalMilliseconds;break;}}Thread.Sleep(1);}
    Thread.Sleep(500);Key(0x1B,false);Key(0x1B,true);Thread.Sleep(900);return kind+" shown "+shown.ToString("0")+" ms, in front "+front.ToString("0")+" ms";}
}
'@ -ReferencedAssemblies System.Windows.Forms, System.Windows.Forms.Primitives, System.Diagnostics.Process, System.Threading, System.Threading.Thread, System.Runtime.InteropServices, System.ComponentModel.Primitives
[void][P]::SystemParametersInfo(0x1043, 0, [IntPtr]1, 0)
$exe = Get-ChildItem -Path $Folder -Filter MayBi.exe -Recurse | Select-Object -First 1
$profileFolder = Join-Path $env:LOCALAPPDATA 'MayBi'; New-Item -ItemType Directory -Force $profileFolder | Out-Null
'{"UiLanguage":"en","NativeRunDialogEnabled":true,"RunDialogKind":"MayBi","DesktopContextMenuEnabled":true,"MayDockVisibility":"Always","StartMenuEnabled":true}' | Set-Content -Encoding utf8NoBOM (Join-Path $profileFolder 'settings.json')
$p = Start-Process -FilePath $exe.FullName -ArgumentList '--background' -PassThru; $null = $p.Handle
function Shot([string]$name) {
  $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds; $i = New-Object System.Drawing.Bitmap $b.Width, $b.Height
  $g = [System.Drawing.Graphics]::FromImage($i); $g.CopyFromScreen(0, 0, 0, 0, $i.Size); $g.Dispose(); $f = Join-Path $env:RUNNER_TEMP $name; $i.Save($f); $i.Dispose()
  $text = [Convert]::ToBase64String([IO.File]::ReadAllBytes($f)); "PREVIEW-BEGIN $name"
  for ($k = 0; $k -lt $text.Length; $k += 3000) { "PREVIEW|" + $text.Substring($k, [Math]::Min(3000, $text.Length - $k)) }; "PREVIEW-END $name"
}
function Span([string]$name, [scriptblock]$work) {
  $p.Refresh(); $cpu = $p.TotalProcessorTime.TotalMilliseconds; $c = [Diagnostics.Stopwatch]::StartNew(); & $work; $s = $c.Elapsed.TotalSeconds; $p.Refresh()
  $used = $p.TotalProcessorTime.TotalMilliseconds - $cpu
  "PROBE {0,-26} processor {1,6:0} ms in {2,4:0} s = {3:0.00} % of one core; memory {4:0} MB, private {5:0} MB, handles {6}, threads {7}" -f $name, $used, $s, ($used / $s / 10), ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB), $p.HandleCount, $p.Threads.Count
}
$form = New-Object System.Windows.Forms.Form; $form.Text = 'Probe window'; $form.Width = 420; $form.Height = 300; $form.StartPosition = 'Manual'; $form.Left = 200; $form.Top = 200

function Trace([string]$name, [scriptblock]$work) {
  $f = Join-Path $env:RUNNER_TEMP "$name.nettrace"
  $t = Start-Process dotnet-trace -ArgumentList @('collect','-p',$p.Id,'--profile','dotnet-sampled-thread-time','--duration','00:00:00:12','-o',$f) -PassThru -NoNewWindow -RedirectStandardOutput "$f.out" -RedirectStandardError "$f.err"
  Start-Sleep 3; & $work; if (-not $t.WaitForExit(60000)) { $t.Kill() }
  "PROBE trace $name $((Get-Item $f -ErrorAction SilentlyContinue).Length) $(Get-Content "$f.err" -Tail 2)"
  foreach ($mode in @(), @('--inclusive')) {
    "PROBE top $name $mode"
    dotnet-trace report $f topN -n 45 @mode 2>&1 | ForEach-Object { "PROBE   $_" }
  }
}
Start-Sleep 90
Span 'idle 1' { Start-Sleep 30 }
Span 'pointer 1' { [P]::Pointer(15000) }
$form.Show(); [System.Windows.Forms.Application]::DoEvents(); Start-Sleep 5
Span 'idle 2' { Start-Sleep 30 }
Span 'drag 1' { [P]::Drag($form.Handle, 15000) }
Span 'idle 3' { Start-Sleep 30 }
Span 'drag 2' { [P]::Drag($form.Handle, 15000) }
Trace 'drag' { [P]::Drag($form.Handle, 9000) }
foreach ($i in 1..4) { "PROBE Win+R $i : " + [P]::RunKeys() }
Span 'idle 4' { Start-Sleep 30 }
Span 'idle 5' { Start-Sleep 30 }
Trace 'idle' { Start-Sleep 9 }
Shot 'desk.png'
"PROBE alive: $(-not $p.HasExited)"
if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
