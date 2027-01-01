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
$locations = @{}
foreach ($place in $data.Locations) {
    if (!$place.label -or $locations.ContainsKey($place.label)) { throw "Invalid location $($place.label)" }
    $locations[$place.label] = $place.pack
}
$items = @{}
$extra = @{}
$primary = @{}
foreach ($item in $data.Items) {
    if (!$item.Name -or !$item.Quest -or !$item.Icon -or $item.Icon -cnotmatch '^[0-9a-f]{64}$') {
        throw "Incomplete item $($item.Name)"
    }
    [void]$keys.Add($item.Icon)
    $id = "$($item.ML)|$($item.Name)"
    if ($items.ContainsKey($id)) { throw "Duplicate item $id" }
    $items[$id] = $item
    if (!$item.Other -and $locations.ContainsKey($item.Quest)) { $primary[$item.Quest] = $true }
    $seen = @{}
    foreach ($label in $item.AdditionalQuests) {
        if (!$label -or !$locations.ContainsKey($label) -or $label -eq $item.Quest -or $seen.ContainsKey($label)) {
            throw "Invalid extra quest for $id"
        }
        $seen[$label] = $true
        $extra[$label]++
    }
}
foreach ($pair in @{
    'Raiding the Raiders' = @('Bracers of the Spider Queen','Duergarcraft Robe','Great Forge Helm',"High Priestess' Focus")
    'A Blood Pact' = @('Dark Star of the Deep','Shards of the Deep')
    'Stealing from Sorcere' = @("Drow Wizard's Greaves")
    'The Proper Authorities' = @('Socket Chain')
}.GetEnumerator()) {
    foreach ($name in $pair.Value) {
        $levels = if ($name -eq 'Socket Chain') { 8,34 } else { 11,35 }
        foreach ($id in "$($levels[0])|$name","$($levels[1])|Legendary $name") {
            $item = $items[$id]
            if ($item.Other -or $item.Quest -ne $pair.Key -or $item.Pack -ne $locations[$pair.Key]) {
                throw "Wrong quest or pack for $id"
            }
        }
    }
}
$crafted = @($data.Items | Where-Object { $_.Name -like 'Cannith Crafted *' -and $_.ML -eq 0 })
if ($crafted.Count -ne 20 -or ($crafted | Where-Object { !$_.Other -or $_.Pack -or $_.Quest -ne 'Cannith Crafting' })) {
    throw 'Crafting templates must remain non-quest sources'
}
if ($items['1|+1 Starter Docent'].Quest -ne 'Shipwreck Shore' -or !$items['1|+1 Starter Docent'].Other) {
    throw 'Starter gear must remain outside quest drops'
}
$unresolved = @($data.Items | Where-Object Quest -eq 'Unknown source')
if ($unresolved.Count -ne 9 -or ($unresolved | Where-Object { !$_.Other -or $_.Source -or $_.Pack -or $_.AdditionalQuests })) {
    throw 'Review unresolved sources'
}
foreach ($pair in @{'Assault on Splinterskull'=@('Tangleroot Gorge',21); 'Cult of the Six'=@('Sorrowdusk Isle',26);
    'The Abandoned Excavation'=@('Ruins of Threnal',23)}.GetEnumerator()) {
    $rewards = @($data.Items | Where-Object Quest -eq $pair.Key)
    if ($rewards.Count -ne $pair.Value[1] -or ($rewards | Where-Object { !$_.Other -or $_.Pack -ne $pair.Value[0] -or $_.AdditionalQuests })) {
        throw "Review chain rewards for $($pair.Key)"
    }
}
foreach ($pair in @{'Feast or Famine'=18; 'Trial by Fire'=12; 'Foundation of Discord'=12;
    'Hiding in Plain Sight'=1; 'I Dream of Jeets'=1; 'Finding the Path'=1; 'The Dreaming Dark'=11}.GetEnumerator()) {
    if ($extra[$pair.Key] -ne $pair.Value) { throw "Review secondary sources for $($pair.Key)" }
}
if ($primary.Count -ne 421 -or $extra.Count -ne 7 -or ($extra.Keys | Where-Object { $primary.ContainsKey($_) })) {
    throw 'Review primary and additional location coverage'
}
Write-Output "PASS $($primary.Count) primary and $($extra.Count) additional location labels, $($unresolved.Count) unverified sources"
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
