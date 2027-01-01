# SPDX-License-Identifier: MPL-2.0
param([string]$Tag = '', [switch]$Test, [switch]$Benchmark, [switch]$VerifyReproducible)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$manifest = 'dist/build-info.json'
if (Test-Path -LiteralPath $manifest) { Remove-Item -LiteralPath $manifest -Force }
$results = 'dist/regression-results.json'
if ($Test -and (Test-Path -LiteralPath $results)) { Remove-Item -LiteralPath $results -Force }
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$framework = [ordered]@{}
$refs = @('System.Windows.Forms','System.Drawing','mscorlib','System','System.Core','System.Xaml','System.Xml','System.Web.Extensions','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework') | ForEach-Object {
    $file = Join-Path $fx "$_.dll"
    if (!(Test-Path $file)) {throw "Missing .NET Framework assembly $file"}
    $framework["$_.dll"] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
    "/r:$file"
}
if (!(Test-Path -LiteralPath global.json -PathType Leaf)) { throw 'Missing global.json. Restore the repository SDK pin.' }
try { $policy = (Get-Content -Raw -LiteralPath global.json | ConvertFrom-Json).sdk }
catch { throw "Invalid global.json. $($_.Exception.Message)" }
$pin = $policy.version
if ($pin -notmatch '^\d+\.\d+\.\d+$' -or $policy.rollForward -cne 'disable' -or
    $policy.allowPrerelease -isnot [bool] -or $policy.allowPrerelease) {
    throw 'Invalid global.json. Pin an exact stable SDK with rollForward disabled and allowPrerelease false.'
}
if (!(Get-Command dotnet -ErrorAction SilentlyContinue)) { throw "Install .NET SDK $pin (x64) on PATH. See README.md." }
$installed = dotnet --list-sdks
if ($LASTEXITCODE) { throw 'dotnet --list-sdks failed' }
$sdk = $null
foreach ($entry in $installed) {
    if ($entry -match '^(\d+\.\d+\.\d+) \[(.+)\]$' -and $Matches[1] -eq $pin) {
        $sdk = Join-Path $Matches[2] $pin
        break
    }
}
if (!$sdk) { throw "Install .NET SDK $pin (x64). See README.md. Installed: $($installed -join ', ')" }
$compiler = Join-Path $sdk 'Roslyn\bincore\csc.dll'
$roslyn = Join-Path (Split-Path $compiler -Parent) 'Microsoft.CodeAnalysis.CSharp.dll'
foreach ($file in $compiler,$roslyn) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing compiler file $file. Reinstall SDK $pin." }
}
$selected = dotnet --version
if ($LASTEXITCODE -or $selected -ne $pin) { throw "SDK resolution mismatch. Expected $pin, got $selected." }
Write-Output "SDK $(Split-Path $sdk -Leaf), Roslyn $((Get-Item $roslyn).VersionInfo.ProductVersion)"
Write-Output "Roslyn C# SHA-256 $((Get-FileHash $roslyn -Algorithm SHA256).Hash)"
$viewerSources = @(
    'src/Converter/BuilderCatalog.cs'
    'src/Viewer/Inventory/Cache.cs'
    'src/Viewer/Filters/Rules.cs'
    'src/Viewer/View.cs'
    'src/Viewer/Inventory/InventoryState.cs'
    'src/Viewer/Inventory/Refresh.cs'
    'src/Viewer/Inventory/Coverage.cs'
    'src/Viewer/QuestSearch.cs'
    'src/Viewer/Collector.cs'
    'src/Viewer/Inventory/Comparisons.cs'
    'src/Viewer/Filters/InventoryFilter.cs'
    'src/Viewer/Filters/InventoryMatches.cs'
    'src/Viewer/Filters/RuleBuilder.cs'
    'src/Viewer/Filters/SavedQueries.cs'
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
    'src/Shared/LocalFiles.cs'
    'src/Viewer/Effects/EffectCatalog.cs'
    'src/Viewer/Effects/CatalogEditor.cs'
)
$converterSources = @(
    'src/Shared/Catalog.cs'
    'src/Shared/LocalFiles.cs'
    'src/Converter/BuilderCatalog.cs'
    'src/Converter/Converter.cs'
    'src/Shared/Version.cs'
)
$inputs = $viewerSources + $converterSources + @('assets/Strongbox.ico','src/Viewer/View.xaml','build.ps1','global.json','CHANGELOG.md')
$catalogInputs = @('catalog/catalog.json','catalog/Icons.resources')
$inputs += $catalogInputs
$checks = @()
if ($Test) { $checks += 'tests/InventoryTests.cs','tests/FeatureTests.cs' }
if ($Benchmark) { $checks += 'tests/Benchmarks.cs' }
$files = [ordered]@{}
foreach ($relative in (($inputs + $checks) | Sort-Object -Unique)) {
    if (!(Test-Path -LiteralPath $relative -PathType Leaf)) {
        $targets = @()
        if ($relative -in $viewerSources -or $relative -in $catalogInputs -or $relative -eq 'src/Viewer/View.xaml') { $targets += 'viewer' }
        if ($relative -in $converterSources) { $targets += 'converter' }
        if ($relative -in $checks) { $targets += 'verification' }
        if (!$targets) { $targets = 'viewer and converter' }
        throw "Missing input $relative for $($targets -join ' and ')"
    }
    $files[$relative] = (Get-FileHash -LiteralPath $relative -Algorithm SHA256).Hash
}
foreach ($source in Get-ChildItem -LiteralPath src -File -Filter '*.cs' -Recurse -Force) {
    $relative = $source.FullName.Substring($PSScriptRoot.Length + 1).Replace('\','/')
    if ($relative -notin $inputs) { throw "Unlisted production source: $relative. Check build.ps1 and .gitignore." }
}
Write-Output "View.xaml SHA-256 $($files['src/Viewer/View.xaml'])"
$common = @('/nologo','/nostdlib','/deterministic+','/optimize+','/target:winexe','/win32icon:assets/Strongbox.ico')
$viewerFlags = $common + '/resource:src/Viewer/View.xaml,View.xaml'
$viewerFlags += '/resource:catalog/catalog.json,Strongbox.Catalog.json','/resource:catalog/Icons.resources,Strongbox.Icons.resources'
Write-Output 'Embedding catalog and artwork in DDO-Strongbox.exe'
$converterFlags = $common + '/define:CONVERTER'
New-Item -ItemType Directory -Path dist -Force | Out-Null
$exe = 'dist\DDO-Strongbox.exe'
dotnet $compiler @viewerFlags @refs "/out:$exe" @viewerSources
if ($LASTEXITCODE) {throw 'Compilation failed'}
$converter = 'dist\DDO-Strongbox-Catalog-Converter.exe'
dotnet $compiler @converterFlags @refs "/out:$converter" @converterSources
if ($LASTEXITCODE) {throw 'Converter compilation failed'}
$info = (Get-Item $exe).VersionInfo
$version = $info.ProductVersion
if ($version -notmatch '^(\d+\.\d+\.\d+)-beta\.(\d+)$' -or $info.FileVersion -ne "$($Matches[1]).$($Matches[2])") {throw "Check src/Shared/Version.cs file and product versions ($version)"}
$converterInfo = (Get-Item $converter).VersionInfo
if ($converterInfo.ProductVersion -cne $version -or $converterInfo.FileVersion -cne $info.FileVersion) {
    throw 'Converter and viewer versions differ'
}
if ($Tag -and $Tag -cne "v$version") {throw "Expected v$version, got $Tag"}
if (!(Select-String -Path CHANGELOG.md -SimpleMatch "## $version" -Quiet)) {throw 'Missing changelog entry'}
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  DDO-Strongbox.exe`n" | Set-Content -NoNewline -Encoding ascii "$exe.sha256"
$converterHash = (Get-FileHash $converter -Algorithm SHA256).Hash.ToLowerInvariant()
"$converterHash  DDO-Strongbox-Catalog-Converter.exe`n" | Set-Content -NoNewline -Encoding ascii "$converter.sha256"
Write-Output "Built DDO Strongbox $version ($hash)"
if ($VerifyReproducible) {
    # Include uncommitted changes, but copy only explicit build inputs.
    $parent = (Resolve-Path -LiteralPath 'dist').ProviderPath
    $name = 'rebuild-' + [guid]::NewGuid().ToString('N')
    $stage = (New-Item -ItemType Directory -Path (Join-Path $parent $name)).FullName
    try {
        foreach ($relative in ($inputs | Sort-Object -Unique)) {
            $target = Join-Path $stage $relative
            New-Item -ItemType Directory -Force -Path (Split-Path $target -Parent) | Out-Null
            Copy-Item -LiteralPath $relative -Destination $target
        }
        Push-Location -LiteralPath $stage
        try { & (Join-Path $stage 'build.ps1') -Tag "v$version" }
        finally { Pop-Location }
        foreach ($binary in @($exe,$converter)) {
            $first = (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash
            $second = (Get-FileHash -LiteralPath (Join-Path $stage $binary) -Algorithm SHA256).Hash
            if ($first -cne $second) { throw "Clean build differs for $binary. Original $first, rebuilt $second" }
            Write-Output "Reproduced $binary ($first)"
        }
    } finally {
        $resolved = (Resolve-Path -LiteralPath $stage).ProviderPath
        if ((Split-Path $resolved -Parent) -eq $parent -and (Split-Path $resolved -Leaf) -eq $name) {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
# Archives and the staged rebuild must never report an enclosing repository's HEAD.
$revision = $dirty = $null
if ((Test-Path -LiteralPath .git) -and (Get-Command git -ErrorAction SilentlyContinue)) {
    $head = git rev-parse --verify HEAD
    if (!$LASTEXITCODE) {
        $revision = $head
        $changes = git status --porcelain
        if (!$LASTEXITCODE) { $dirty = [bool]$changes }
    }
}
if ($Test) {
    $tests = 'dist\InventoryTests.exe'
    dotnet $compiler /nologo /nostdlib /optimize+ @refs /target:exe /main:InventoryTests "/out:$tests" /resource:src/Viewer/View.xaml,View.xaml @viewerSources tests/InventoryTests.cs tests/FeatureTests.cs
    if ($LASTEXITCODE) {throw 'Test compilation failed'}
    & ".\$tests"
    $testExit = $LASTEXITCODE
    if (!(Test-Path -LiteralPath $results)) { throw "Missing regression report (runner exit $testExit)" }
    $summary = Get-Content -LiteralPath $results -Raw -Encoding UTF8 | ConvertFrom-Json
    $summary | Add-Member -NotePropertyName revision -NotePropertyValue $revision
    $summary | Add-Member -NotePropertyName dirty -NotePropertyValue $dirty
    $summary | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $results -Encoding utf8
    if ($testExit -ne $summary.exitCode) { throw "Regression report disagrees with runner exit $testExit" }
    if ($testExit) { throw "Inventory regression tests failed in $($summary.scenario) (exit $testExit)" }
    if (!$summary.passed) { throw 'No regression checks ran' }
}
if ($Benchmark) {
    $bench = 'dist\Benchmarks.exe'
    dotnet $compiler /nologo /nostdlib /optimize+ @refs /target:exe /main:Benchmarks "/out:$bench" /resource:src/Viewer/View.xaml,View.xaml @viewerSources tests/Benchmarks.cs
    if ($LASTEXITCODE) {throw 'Benchmark compilation failed'}
    & ".\$bench"
    if ($LASTEXITCODE) {throw 'Inventory benchmarks failed'}
}

$report = [ordered]@{
    environment = [ordered]@{
        revision = $revision
        dirty = $dirty
        windows = [Environment]::OSVersion.Version.ToString()
        image = $env:ImageOS
        imageVersion = $env:ImageVersion
        powershell = $PSVersionTable.PSVersion.ToString()
        architecture = $env:PROCESSOR_ARCHITECTURE
    }
    compiler = [ordered]@{
        sdk = $pin
        roslyn = (Get-Item -LiteralPath $roslyn).VersionInfo.ProductVersion
        cscSHA256 = (Get-FileHash -LiteralPath $compiler -Algorithm SHA256).Hash
        csharpSHA256 = (Get-FileHash -LiteralPath $roslyn -Algorithm SHA256).Hash
        codeAnalysisSHA256 = (Get-FileHash -LiteralPath (Join-Path (Split-Path $compiler) 'Microsoft.CodeAnalysis.dll') -Algorithm SHA256).Hash
    }
    frameworkSHA256 = $framework
    filesSHA256 = $files
    viewer = [ordered]@{ flags = $viewerFlags; sources = $viewerSources; sha256 = $hash }
    converter = [ordered]@{ flags = $converterFlags; sources = $converterSources; sha256 = $converterHash }
    verified = [ordered]@{ reproducible = [bool]$VerifyReproducible; tests = [bool]$Test; benchmark = [bool]$Benchmark }
}
if ($Benchmark) { $report.benchmarkSHA256 = (Get-FileHash -LiteralPath $bench).Hash }
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifest -Encoding utf8
