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
$files = 'Cache.cs Rules.cs View.cs Bonus.cs EffectPicker.cs Layouts.cs Details.cs Exclusions.cs EffectSort.cs Exceptions.cs Views.cs Version.cs Lists.cs Settings.cs Theme.cs SlotIcons.cs QuickFilters.cs Workspace.cs Catalog.cs EffectCatalog.cs CatalogEditor.cs'.Split(' ')
New-Item -ItemType Directory -Path dist -Force | Out-Null
$exe = 'dist\DDO-Strongbox.exe'
dotnet $compiler /nologo /nostdlib /deterministic+ /optimize+ @refs /target:winexe /win32icon:Strongbox.ico "/out:$exe" /resource:View.xaml,View.xaml @files
if ($LASTEXITCODE) {throw 'Compilation failed'}
$converter = 'dist\DDO-Strongbox-Catalog-Converter.exe'
dotnet $compiler /nologo /nostdlib /deterministic+ /optimize+ @refs /define:CONVERTER /target:winexe /win32icon:Strongbox.ico "/out:$converter" Catalog.cs BuilderCatalog.cs Converter.cs Version.cs
if ($LASTEXITCODE) {throw 'Converter compilation failed'}
$info = (Get-Item $exe).VersionInfo
$version = $info.ProductVersion
if ($version -notmatch '^(\d+\.\d+\.\d+)-beta\.(\d+)$' -or $info.FileVersion -ne "$($Matches[1]).$($Matches[2])") {throw "Check Version.cs file and product versions ($version)"}
if ($Tag -and $Tag -cne "v$version") {throw "Expected v$version, got $Tag"}
if (!(Select-String -Path CHANGELOG.md -SimpleMatch "## $version" -Quiet)) {throw 'Missing changelog entry'}
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  DDO-Strongbox.exe" | Set-Content -Encoding ascii "$exe.sha256"
$converterHash = (Get-FileHash $converter -Algorithm SHA256).Hash.ToLowerInvariant()
"$converterHash  DDO-Strongbox-Catalog-Converter.exe" | Set-Content -Encoding ascii "$converter.sha256"
Write-Output "Built DDO Strongbox $version ($hash)"
