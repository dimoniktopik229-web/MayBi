$ErrorActionPreference='Continue'
$dir="$env:windir\ImmersiveControlPanel"
Get-ChildItem $dir -Recurse -Filter *.xml | ForEach-Object { "XML $($_.FullName) $($_.Length)" }
$f=Get-ChildItem $dir -Recurse -Filter 'AllSystemSettings*.xml' | Select-Object -First 1
if($f){ $t=[IO.File]::ReadAllText($f.FullName); "HEAD"; $t.Substring(0,[Math]::Min(3500,$t.Length)); $i=$t.IndexOf('bluetooth',[StringComparison]::OrdinalIgnoreCase); if($i -gt 0){"BT"; $t.Substring([Math]::Max(0,$i-900),2500)}; $i=$t.IndexOf('Classic',[StringComparison]::OrdinalIgnoreCase); if($i -gt 0){"CLASSIC"; $t.Substring([Math]::Max(0,$i-300),2500)}
 [xml]$x=$t; "ROOT $($x.DocumentElement.Name) children $($x.DocumentElement.ChildNodes.Count)"; ($x.DocumentElement.ChildNodes | Group-Object Name | ForEach-Object {"  $($_.Name) $($_.Count)"}) }
"SERVICE"; Get-Service WSearch -ErrorAction SilentlyContinue | Format-List Name,Status,StartType
try { $c=New-Object -ComObject ADODB.Connection; $c.Open("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';"); $r=$c.Execute("SELECT TOP 5 System.ItemPathDisplay FROM SYSTEMINDEX WHERE System.FileName LIKE '%a%'"); while(-not $r.EOF){ "  found "+$r.Fields.Item(0).Value; $r.MoveNext() }; $c.Close() } catch { "INDEX ERROR $($_.Exception.Message)" }
"TASKS"
$w=[Diagnostics.Stopwatch]::StartNew()
$s=New-Object -ComObject Shell.Application; $n=$s.Namespace('shell:::{ED7BA470-8E54-465E-825C-99712043E01C}'); $k=0
if($n){ foreach($i in $n.Items()){ $k++; if($k -le 25){ "  '$($i.Name)' | $($n.GetDetailsOf($i,1)) | $($n.GetDetailsOf($i,2)) | $($i.Path)" } } }
"count $k in $($w.ElapsedMilliseconds) ms"
