# SPDX-License-Identifier: MPL-2.0
# Exercise the real entry point against disposable inputs, without changing the installed SDKs.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$name = 'Strongbox build ' + [guid]::NewGuid().ToString('N')
$stage = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) $name)).FullName
$pin = (Get-Content -Raw -LiteralPath "$root/global.json" | ConvertFrom-Json).sdk.version
$installed = & dotnet --list-sdks
$line = $installed | Where-Object { $_.StartsWith("$pin [") } | Select-Object -First 1
if (!$line) { throw "Run with SDK $pin on PATH. See README.md." }

function Assert-BuildFailure([string]$Expected, [hashtable]$Options = @{}) {
    $failure = $null
    try { & "$stage/build.ps1" @Options | Out-Null }
    catch { $failure = $_.Exception.Message }
    if (!$failure -or $failure -notlike "*$Expected*") { throw "Expected '$Expected', got '$failure'" }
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
            default { throw "Compiler selected $($args[0])" }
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
} finally {
    Pop-Location
    if ((Split-Path $stage -Leaf) -eq $name) { Remove-Item -LiteralPath $stage -Recurse -Force }
}
