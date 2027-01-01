# SPDX-License-Identifier: MPL-2.0
# Run in a new Windows PowerShell STA process with two trusted, verified packages.
param([Parameter(Mandatory)][string]$Previous, [string]$Candidate = 'dist')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$app = [Windows.Application]::new()
$app.ShutdownMode = 'OnExplicitShutdown'
$flags = [Reflection.BindingFlags]'Instance,NonPublic,Public'

function Open-ProfileCopy($package, $folder, $stage) {
    $exe = (Resolve-Path "$package/DDO-Strongbox.exe").Path
    $version = [Diagnostics.FileVersionInfo]::GetVersionInfo($exe)
    $converter = (Get-Item "$package/DDO-Strongbox-Catalog-Converter.exe").VersionInfo
    if (!$version.ProductVersion -or $version.ProductVersion -ne $converter.ProductVersion -or
        $version.FileVersion -ne $converter.FileVersion -or
        $version.FileVersion -ne ($version.ProductVersion -replace '-beta\.', '.')) {
        throw 'Inconsistent executable versions'
    }
    $type = [Reflection.Assembly]::Load([IO.File]::ReadAllBytes($exe)).GetType('View', $true)
    $view = [Activator]::CreateInstance($type, $true)
    $type.GetField('profileFolder', $flags).SetValue($view, $folder)
    $window = $type.GetField('w', $flags).GetValue($view)
    try {
        $type.GetMethod('ReadPreferences', $flags).Invoke($view, $null)
        $type.GetMethod('InitLayout', $flags).Invoke($view, @($true))
        $type.GetMethod('ReadExceptions', $flags).Invoke($view, $null)
        $warning = $type.GetMethod('ReadQueries', $flags).Invoke($view, $null)
        $type.GetMethod('ReadViews', $flags).Invoke($view, $null)
        $prefs = $type.GetField('prefs', $flags).GetValue($view)
        $saved = $type.GetField('saved', $flags).GetValue($view)
        $clean = $stage -in 'clean','seed'
        if ($warning -or $prefs.Sockets -ne $clean -or
            ($clean -and $saved.Count) -or (!$clean -and $saved['Recovery'].World -ne 'Test World')) {
            throw "Unexpected profile contents during $stage"
        }
        if ($stage -in 'seed','upgrade') {
            $prefs.Sockets = !$clean
            if (!$type.GetMethod('SavePreferences', $flags).Invoke($view, @($prefs,$window))) {
                throw 'Save failed'
            }
        }
        Write-Output "PASS $stage $($version.ProductVersion) $($version.FileVersion)"
    } finally { $window.Close() }
}

function Get-ProfileDigest($folder) {
    Get-ChildItem $folder -File -Recurse -Force | Sort-Object FullName | ForEach-Object {
        $_.FullName.Substring($folder.Length) + ' ' + (Get-FileHash -LiteralPath $_.FullName).Hash
    }
}

$temp = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
[void](New-Item -ItemType Directory -Path $temp)
try {
    Open-ProfileCopy $Candidate "$temp/empty" clean
    Open-ProfileCopy $Previous "$temp/profile" seed
    Set-Content "$temp/profile/queries.json" '{"Recovery":{"World":"Test World","Root":{"Children":[]}}}' -Encoding ASCII
    $before = Get-ProfileDigest "$temp/profile"
    Copy-Item "$temp/profile" "$temp/backup" -Recurse
    Open-ProfileCopy $Candidate "$temp/profile" upgrade
    if (!(Get-Content "$temp/profile/settings.json" -Raw | ConvertFrom-Json).Sockets) { throw 'No upgrade write' }
    if ($savedQuery = Get-Content "$temp/profile/queries.json" -Raw | ConvertFrom-Json) {
        if ($savedQuery.Recovery.World -ne 'Test World') { throw 'Query changed' }
    } else { throw 'Missing query' }
    Move-Item "$temp/profile" "$temp/retained"
    Copy-Item "$temp/backup" "$temp/profile" -Recurse
    Open-ProfileCopy $Previous "$temp/profile" recovery
    if (Compare-Object $before (Get-ProfileDigest "$temp/profile")) { throw 'Restore mismatch' }
    Write-Output 'PASS restored profile matches pre-upgrade hashes'
} finally {
    $app.Shutdown()
    Remove-Item -LiteralPath $temp -Recurse -Force
}
