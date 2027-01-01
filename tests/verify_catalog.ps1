# SPDX-License-Identifier: MPL-2.0
# Run under Windows PowerShell so the verifier uses the viewer's .NET Framework.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$root = Split-Path $PSScriptRoot -Parent
$viewer = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$root/dist/DDO-Strongbox.exe"))
$resources = @{
    'Strongbox.Catalog.json' = 'catalog.json'
    'Strongbox.Icons.resources' = 'Icons.resources'
}
foreach ($name in $resources.Keys) {
    $stream = $viewer.GetManifestResourceStream($name)
    if (!$stream) { throw "Missing resource $name" }
    try {
        $actual = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
        $expected = (Get-FileHash -LiteralPath "$root/catalog/$($resources[$name])").Hash
        if ($actual -ne $expected) { throw "Unexpected resource contents for $name" }
    } finally { $stream.Dispose() }
}
$reader = [IO.StreamReader]::new($viewer.GetManifestResourceStream('Strongbox.Catalog.json'))
try { $data = $reader.ReadToEnd() | ConvertFrom-Json }
finally { $reader.Dispose() }
# Update these counts when reviewing a new catalog snapshot.
if ($data.Version -ne 1 -or $data.Items.Count -ne 8926 -or $data.Locations.Count -ne 604) {
    throw 'Unexpected catalog version, item or location count'
}
$keys = [Collections.Generic.HashSet[string]]::new()
foreach ($item in $data.Items) {
    if (!$item.Name -or !$item.Quest -or !$item.Icon -or $item.Icon -cnotmatch '^[0-9a-f]{64}$') {
        throw "Incomplete item $($item.Name)"
    }
    [void]$keys.Add($item.Icon)
}
if ($keys.Count -ne 2446) { throw 'Unexpected icon count' }
$open = $viewer.GetType('View').GetMethod('OpenIcon',[Reflection.BindingFlags]'NonPublic,Static')
$absent = [IO.Path]::Combine([IO.Path]::GetTempPath(),[guid]::NewGuid().ToString())
foreach ($key in $keys) {
    $stream = $open.Invoke($null,@($key,$absent))
    try {
        if ((Get-FileHash -InputStream $stream -Algorithm SHA256).Hash -ne $key) {
            throw "Icon content mismatch for $key"
        }
        $stream.Position = 0
        $image = [Windows.Media.Imaging.BitmapImage]::new()
        $image.BeginInit()
        $image.StreamSource = $stream
        $image.CacheOption = 'OnLoad'
        $image.DecodePixelWidth = 32
        $image.EndInit()
        if ($image.PixelWidth -ne 32) { throw "Cannot decode icon $key" }
    } finally { $stream.Dispose() }
}
Write-Output "PASS $($data.Items.Count) items, $($data.Locations.Count) locations, $($keys.Count) offline icons"
