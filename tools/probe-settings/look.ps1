
$f=Get-ChildItem "$env:windir\ImmersiveControlPanel\Settings" -Filter 'AllSystemSettings*.xml' | Select-Object -First 1
[xml]$x=[IO.File]::ReadAllText($f.FullName)
$all=$x.DocumentElement.ChildNodes
"KINDS"; $all | ForEach-Object { ($_.SelectNodes('.//*[not(*)]') | ForEach-Object { $n=$_; $path=''; while($n -and $n.Name -ne 'SearchableContent'){ $path='/'+$n.Name+$path; $n=$n.ParentNode }; $path } | Sort-Object -Unique) -join ' ' } | Group-Object | Sort-Object Count -Descending | Select-Object -First 30 | ForEach-Object { "$($_.Count) $($_.Name)" }
"CLASSIC"; $all | Where-Object { $_.Filename -like 'Classic*' } | Select-Object -First 400 | Where-Object { $_.OuterXml -match 'DeepLink' } | Select-Object -First 14 | ForEach-Object { $_.OuterXml }
"LINKS"; $all | ForEach-Object { $_.SelectNodes('.//DeepLink') } | ForEach-Object { $_.InnerText } | Sort-Object -Unique | Select-Object -First 200
"NOPOLICY"; $all | Where-Object { -not $_.SelectSingleNode('.//PolicyIds') -and $_.Filename -notlike 'Classic*' } | Select-Object -First 3 | ForEach-Object { $_.OuterXml }
