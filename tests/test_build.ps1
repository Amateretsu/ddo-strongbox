# SPDX-License-Identifier: MPL-2.0
# Exercise the real entry point against disposable inputs, without changing the installed SDKs.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$name = 'Strongbox build ' + [guid]::NewGuid().ToString('N')
$pin = (Get-Content -Raw -LiteralPath "$root/global.json" | ConvertFrom-Json).sdk.version
$installed = & dotnet --list-sdks
$line = $installed | Where-Object { $_.StartsWith("$pin [") } | Select-Object -First 1
if (!$line) { throw "Run with SDK $pin on PATH. See README.md." }
$stage = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) $name)).FullName

function Assert-BuildFailure([string]$Expected, [hashtable]$Options = @{}) {
    $failure = $null
    try { & "$stage/build.ps1" @Options | Out-Null }
    catch { $failure = $_.Exception.Message }
    if (!$failure -or !$failure.Contains($Expected)) { throw "Expected '$Expected', got '$failure'" }
    Write-Output "PASS $Expected"
}

Push-Location -LiteralPath $stage
try {
    foreach ($item in 'global.json','build.ps1','CHANGELOG.md','assets','src') {
        Copy-Item -LiteralPath "$root/$item" -Destination $stage -Recurse
    }
    # Intercept the compiler boundary. Never invoke a tool from a simulated SDK.
    $listing = @($line, "99.0.100 [$stage]", "100.0.100-preview.1 [$stage]")
    $resolved = $pin
    function dotnet {
        $global:LASTEXITCODE = 0
        switch ($args[0]) {
            '--list-sdks' { return $listing }
            '--version' { return $resolved }
            default {
                if (!$tamper) { throw "Compiler selected $($args[0])" }
                & dotnet.exe @args
                if ($LASTEXITCODE) { throw 'Fixture compilation failed' }
                # Append a byte only to the independently staged output.
                if ((Split-Path $PWD.Path -Leaf) -like 'rebuild-*' -and $args -contains "/out:dist\$tamper") {
                    Add-Content -LiteralPath "dist\$tamper" -Encoding ascii -NoNewline -Value 'x'
                }
            }
        }
    }
    Assert-BuildFailure "Compiler selected $($line.Split('[')[1].TrimEnd(']'))\$pin\Roslyn\bincore\csc.dll"
    $listing = @("99.0.100 [$stage]")
    Assert-BuildFailure "Install .NET SDK $pin"
    $listing = @("$pin [$stage]")
    Assert-BuildFailure 'Missing compiler'
    $listing = @($line)
    $resolved = '99.0.100'
    Assert-BuildFailure 'SDK resolution mismatch'
    $resolved = $pin
    Set-Content global.json '{' -Encoding ascii
    Assert-BuildFailure 'Invalid global.json'
    Remove-Item -LiteralPath "$stage/global.json"
    Assert-BuildFailure 'Missing global.json'
    Copy-Item -LiteralPath "$root/global.json" -Destination $stage
    Set-Content src/Unexpected.cs '// not in either build'
    Assert-BuildFailure 'Unlisted production source: src/Unexpected.cs'
    Remove-Item -LiteralPath "$stage/src/Unexpected.cs"
    foreach ($file in 'src/Viewer/View.xaml','assets/Strongbox.ico','src/Converter/Converter.cs') {
        Move-Item -LiteralPath $file -Destination backup
        Assert-BuildFailure "Missing input $file"
        Move-Item -LiteralPath backup -Destination $file
    }
    Assert-BuildFailure 'Missing input tests/FeatureTests.cs' @{ Test = $true }
    New-Item -ItemType Directory tests | Out-Null
    Copy-Item -LiteralPath "$root/tests/FeatureTests.cs" -Destination tests
    Assert-BuildFailure 'Missing input tests/InventoryTests.cs' @{ Test = $true }
    Assert-BuildFailure 'Missing input tests/Benchmarks.cs' @{ Benchmark = $true }
    $windows = $env:WINDIR
    try {
        $env:WINDIR = $stage
        Assert-BuildFailure 'Missing .NET Framework assembly'
    } finally { $env:WINDIR = $windows }
    foreach ($tamper in 'DDO-Strongbox.exe','DDO-Strongbox-Catalog-Converter.exe') {
        Set-Content dist/build-info.json 'stale'
        Assert-BuildFailure "Clean build differs for dist\$tamper" @{ VerifyReproducible = $true }
        if (Test-Path dist/build-info.json) { throw 'Stale build evidence survived failure' }
    }
} finally {
    Pop-Location
    if ((Split-Path $stage -Leaf) -eq $name) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
