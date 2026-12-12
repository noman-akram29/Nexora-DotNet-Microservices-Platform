[CmdletBinding()]
param([switch]$SkipIntegration, [switch]$SkipReadiness)
$ErrorActionPreference = "Stop"
$failed = $false

Write-Host "========== .NET UNIT TESTS ==========" -ForegroundColor Cyan
dotnet test (Join-Path $PSScriptRoot "Nexora.UnitTests/Nexora.UnitTests.csproj") --configuration Release
if ($LASTEXITCODE -ne 0) { $failed = $true }

if ($failed) {
    Write-Error "Unit tests failed; integration tests were not started."
    exit 1
}

if (-not $SkipIntegration) {
    Write-Host "========== IIS INTEGRATION / REGRESSION ==========" -ForegroundColor Cyan
    $script = Join-Path $PSScriptRoot "IIS/Nexora-IIS-Integration-Regression.ps1"
    if ($SkipReadiness) { & $script -SkipReadiness } else { & $script }
    if ($LASTEXITCODE -ne 0) { $failed = $true }
}
if ($failed) { Write-Error "Nexora test suite failed."; exit 1 }
Write-Host "All selected Nexora test stages passed." -ForegroundColor Green
exit 0
