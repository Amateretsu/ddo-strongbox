# SPDX-License-Identifier: MPL-2.0
param([string]$Tag = '')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs = @('System.Windows.Forms','System.Drawing','mscorlib','System','System.Core','System.Xaml','System.Xml','System.Web.Extensions','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') | ForEach-Object {
    $file = Join-Path $fx "$_.dll"
    if (!(Test-Path $file)) {throw "Missing .NET Framework assembly $file"}
    "/r:$file"
}
$compiler = dotnet --list-sdks | ForEach-Object {
    if ($_ -match '^(\d+\.\d+\.\d+) \[(.+)\]$' -and [version]$Matches[1] -ge [version]'8.0.0') {
        Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
    }
} | Select-Object -Last 1
if (!$compiler -or !(Test-Path $compiler)) {throw 'Install a stable .NET SDK 8 or later.'}
$viewerSources = @(
    'src/Viewer/Inventory/Cache.cs'
    'src/Viewer/Filters/Rules.cs'
    'src/Viewer/View.cs'
    'src/Viewer/Effects/Bonus.cs'
    'src/Viewer/Effects/EffectPicker.cs'
    'src/Viewer/Layouts.cs'
    'src/Viewer/Inventory/Details.cs'
    'src/Viewer/Filters/Exclusions.cs'
    'src/Viewer/Effects/EffectSort.cs'
    'src/Viewer/Filters/Exceptions.cs'
    'src/Viewer/Inventory/Views.cs'
    'src/Shared/Version.cs'
    'src/Viewer/Lists.cs'
    'src/Viewer/Settings.cs'
    'src/Viewer/Theme.cs'
    'src/Viewer/Inventory/SlotIcons.cs'
    'src/Viewer/Filters/QuickFilters.cs'
    'src/Viewer/Workspace.cs'
    'src/Shared/Catalog.cs'
    'src/Viewer/Effects/EffectCatalog.cs'
    'src/Viewer/Effects/CatalogEditor.cs'
)
$converterSources = @(
    'src/Shared/Catalog.cs'
    'src/Converter/BuilderCatalog.cs'
    'src/Converter/Converter.cs'
    'src/Shared/Version.cs'
)
$icon = "/win32icon:assets/Strongbox.ico"
New-Item -ItemType Directory -Path dist -Force | Out-Null
$exe = 'dist\DDO-Strongbox.exe'
dotnet $compiler /nologo /nostdlib /deterministic+ /optimize+ @refs /target:winexe $icon "/out:$exe" /resource:src/Viewer/View.xaml,View.xaml @viewerSources
if ($LASTEXITCODE) {throw 'Compilation failed'}
$converter = 'dist\DDO-Strongbox-Catalog-Converter.exe'
dotnet $compiler /nologo /nostdlib /deterministic+ /optimize+ @refs /define:CONVERTER /target:winexe $icon "/out:$converter" @converterSources
if ($LASTEXITCODE) {throw 'Converter compilation failed'}
$info = (Get-Item $exe).VersionInfo
$version = $info.ProductVersion
if ($version -notmatch '^(\d+\.\d+\.\d+)-beta\.(\d+)$' -or $info.FileVersion -ne "$($Matches[1]).$($Matches[2])") {throw "Check src/Shared/Version.cs file and product versions ($version)"}
if ($Tag -and $Tag -cne "v$version") {throw "Expected v$version, got $Tag"}
if (!(Select-String -Path CHANGELOG.md -SimpleMatch "## $version" -Quiet)) {throw 'Missing changelog entry'}
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  DDO-Strongbox.exe`n" | Set-Content -NoNewline -Encoding ascii "$exe.sha256"
$converterHash = (Get-FileHash $converter -Algorithm SHA256).Hash.ToLowerInvariant()
"$converterHash  DDO-Strongbox-Catalog-Converter.exe`n" | Set-Content -NoNewline -Encoding ascii "$converter.sha256"
Write-Output "Built DDO Strongbox $version ($hash)"
