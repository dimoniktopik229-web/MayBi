# Prints what a published single-file MayBi.exe is made of: the files of its .NET bundle
# and the resources embedded in MayBi.dll. It only reads the file; build.ps1 calls it after
# publishing so every CI log shows the size and where it comes from.
param(
    [Parameter(Mandatory)][string]$Executable,
    [int]$Top = 25,
    [string]$SceneHostDirectory = ''
)
$ErrorActionPreference = 'Stop'
function Format-Size([long]$Bytes) { '{0,8:N1} MB' -f ($Bytes / 1MB) }
$signature = [byte[]](0x8b,0x12,0x02,0xb9,0x6a,0x61,0x20,0x38,0x72,0x7b,0x93,0x02,0x14,0xd7,0xa0,0x32,0x13,0xf5,0xb9,0xe6,0xef,0xae,0x33,0x18,0xee,0x3b,0x2d,0xce,0x24,0xb3,0x6a,0xae)
$stream = [IO.File]::OpenRead($Executable)
$reader = [IO.BinaryReader]::new($stream, [Text.Encoding]::UTF8)
try {
    $total = $stream.Length
    # The bundle signature sits in the host executable, preceded by the 8-byte header offset.
    $window = [Math]::Min($total, 32MB)
    $head = $reader.ReadBytes([int]$window)
    $found = -1
    for ($i = 8; $i -le $head.Length - 32; $i++) {
        if ($head[$i] -ne 0x8b -or $head[$i+1] -ne 0x12) { continue }
        $match = $true
        for ($j = 2; $j -lt 32; $j++) { if ($head[$i+$j] -ne $signature[$j]) { $match = $false; break } }
        if ($match) { $found = $i; break }
    }
    if ($found -lt 0) { throw 'This is not a single-file .NET bundle.' }
    $headerOffset = [BitConverter]::ToInt64($head, $found - 8)
    if ($headerOffset -le 0 -or $headerOffset -ge $total) { throw 'The bundle header offset is invalid.' }
    $stream.Position = $headerOffset
    $major = $reader.ReadUInt32(); [void]$reader.ReadUInt32()
    $count = $reader.ReadInt32(); [void]$reader.ReadString()
    if ($major -ge 2) { [void]$reader.ReadBytes(8 * 4 + 8) }
    $types = @('Other','Assembly','Native','Deps','Config','Symbols')
    $entries = for ($n = 0; $n -lt $count; $n++) {
        $offset = $reader.ReadInt64(); $size = $reader.ReadInt64()
        $stored = if ($major -ge 6) { $reader.ReadInt64() } else { 0 }
        $type = $reader.ReadByte(); $path = $reader.ReadString()
        [pscustomobject]@{ Path = $path; Offset = $offset; Size = $size; Stored = $(if ($stored -gt 0) { $stored } else { $size }); Type = $types[[Math]::Min([int]$type, 5)] }
    }
    $satellites = @($entries | Where-Object { $_.Path -match '^[a-z]{2}(-[A-Za-z]+)?/.+\.resources\.dll$' })
    $hostBytes = ($entries | Measure-Object Offset -Minimum).Minimum
    Write-Output ''
    Write-Output "MayBi package size: $(Split-Path -Leaf $Executable) $(Format-Size $total) ($count bundled files, bundle format $major)"
    Write-Output ("  host executable      " + (Format-Size $hostBytes))
    foreach ($group in ($entries | Group-Object Type | Sort-Object { ($_.Group | Measure-Object Stored -Sum).Sum } -Descending)) {
        $sum = ($group.Group | Measure-Object Stored -Sum).Sum
        Write-Output ("  {0,-20} {1} ({2} files)" -f $group.Name, (Format-Size $sum), $group.Count)
    }
    if ($satellites.Count) {
        $languages = @($satellites | ForEach-Object { $_.Path.Split('/')[0] } | Sort-Object -Unique)
        Write-Output ("  framework languages  " + (Format-Size (($satellites | Measure-Object Stored -Sum).Sum)) + ' (' + ($languages -join ', ') + ')')
    }
    Write-Output "  largest bundled files:"
    foreach ($entry in ($entries | Sort-Object Stored -Descending | Select-Object -First $Top)) {
        Write-Output ("    {0} {1}" -f (Format-Size $entry.Stored), $entry.Path)
    }
    # MayBi.dll carries the helper programs and media components as managed resources.
    $app = $entries | Where-Object { $_.Path -eq 'MayBi.dll' } | Select-Object -First 1
    if ($app -and $app.Stored -eq $app.Size) {
        $stream.Position = $app.Offset
        $image = $reader.ReadBytes([int]$app.Size)
        $pe = [Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($image), [Reflection.PortableExecutable.PEStreamOptions]::PrefetchEntireImage)
        try {
            $metadata = [Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
            $directory = $pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress
            $resources = foreach ($handle in $metadata.ManifestResources) {
                $resource = $metadata.GetManifestResource($handle)
                if (!$resource.Implementation.IsNil) { continue }
                $block = $pe.GetSectionData($directory + [int]$resource.Offset)
                $length = [BitConverter]::ToInt32([byte[]]$block.GetContent(0, 4), 0)
                [pscustomobject]@{ Name = $metadata.GetString($resource.Name); Size = [long]$length }
            }
            $resourceSum = ($resources | Measure-Object Size -Sum).Sum
            Write-Output ("  MayBi.dll embedded resources " + (Format-Size $resourceSum) + " of " + (Format-Size $app.Size) + ':')
            foreach ($resource in ($resources | Sort-Object Size -Descending | Select-Object -First $Top)) {
                Write-Output ("    {0} {1}" -f (Format-Size $resource.Size), $resource.Name)
            }
        } finally { $pe.Dispose() }
    }
} finally { $reader.Dispose(); $stream.Dispose() }
if ($SceneHostDirectory -and (Test-Path -LiteralPath $SceneHostDirectory -PathType Container)) {
    $scene = (Get-ChildItem -LiteralPath $SceneHostDirectory -File -Recurse | Measure-Object Length -Sum).Sum
    Write-Output ("  installed footprint  " + (Format-Size ($total + $scene)) + ' (MayBi.exe + SceneHost folder ' + (Format-Size $scene).Trim() + '; license texts not counted)')
}
Write-Output ''
