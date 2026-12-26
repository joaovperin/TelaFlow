param([switch]$Publish)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $sdk = if (Test-Path '.tools/dotnet/dotnet.exe') { '.\.tools\dotnet\dotnet.exe' } else { 'dotnet' }
    & $sdk build TelaFlow.sln -c Release
    if ($LASTEXITCODE) { throw 'Falha na compilação' }
    & $sdk run --project tests -c Release --no-build
    if ($LASTEXITCODE) { throw 'Falha nos testes' }
    & $sdk run --project tests/Runtime -c Release --no-build
    if ($LASTEXITCODE) { throw "Falha na simulação" }
    if ($Publish) {
        & $sdk publish src/TelaFlow -c Release -r win-x64 --self-contained true -o artifacts/TelaFlow -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None
        if ($LASTEXITCODE) { throw 'Falha na publicação' }
    }
} finally { Pop-Location }
