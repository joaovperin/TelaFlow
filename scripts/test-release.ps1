$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/release-tools.ps1"

function Test-TelaFlowVersion([string]$requested, [string[]]$tags, [string]$expected) {
    $actual = Get-TelaFlowVersion $requested $tags
    if ($actual -ne $expected) { throw "Esperado $expected, obtido $actual." }
}

Test-TelaFlowVersion '1.2.0' @() '1.2.0'
Test-TelaFlowVersion '1.2.0' @('v1.2.0') '1.2.1'
Test-TelaFlowVersion '1.2.0' @('v1.2.9', 'v1.2.12', 'v3.0.0-beta', 'v0.4.0') '1.2.13'
Test-TelaFlowVersion '2.0.0' @('v1.2.8', 'v0.0.1') '2.0.0'
$hash = 'a' * 64
$release = @{
    tag_name = 'v1.2.0'
    target_commitish = 'test'
    prerelease = $false
    assets = @(@{ name = 'TelaFlow.exe'; state = 'uploaded'; size = 12; digest = "sha256:$hash" })
}
Assert-TelaFlowAsset $release 'v1.2.0' 'test' $hash 12
$release.assets[0].digest = 'sha256:invalido'
$rejected = $false
try { Assert-TelaFlowAsset $release 'v1.2.0' 'test' $hash 12 }
catch { $rejected = $true }
if (!$rejected) { throw 'Digest divergente foi aceito.' }
Write-Host 'OK  versões e integridade da release'
