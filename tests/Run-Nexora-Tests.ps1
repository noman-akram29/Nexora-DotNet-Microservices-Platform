[CmdletBinding()]
param(
    [switch]$SkipIntegration,
    [switch]$SkipReadiness
)
$ErrorActionPreference = "Stop"

Write-Host "========== NEXORA CONSOLIDATED TEST SUITE ==========" -ForegroundColor Cyan
Write-Host "Existing service tests + Gateway/Auth unit tests + IIS integration and regression." -ForegroundColor Gray

Write-Host "========== UNIT TESTS ==========" -ForegroundColor Cyan
$unitProject = Join-Path $PSScriptRoot "Nexora.UnitTests/Nexora.UnitTests.csproj"
& dotnet test $unitProject --configuration Release --logger "console;verbosity=minimal"
$unitExit = $LASTEXITCODE
if ($unitExit -ne 0) {
    Write-Host "UNIT: FAIL (exit $unitExit)" -ForegroundColor Red
} else {
    Write-Host "UNIT: PASS" -ForegroundColor Green
}

$integrationExit = 0
if (-not $SkipIntegration) {
    Write-Host "========== IIS INTEGRATION / REGRESSION ==========" -ForegroundColor Cyan
    $integrationScript = Join-Path $PSScriptRoot "IIS/Nexora-IIS-Integration-Regression.ps1"
    if ($SkipReadiness) { & $integrationScript -SkipReadiness } else { & $integrationScript }
    $integrationExit = $LASTEXITCODE
    if ($integrationExit -ne 0) { Write-Host "IIS INTEGRATION / REGRESSION: FAIL (exit $integrationExit)" -ForegroundColor Red }
    else { Write-Host "IIS INTEGRATION / REGRESSION: PASS" -ForegroundColor Green }
} else {
    Write-Host "IIS INTEGRATION / REGRESSION: SKIPPED BY PARAMETER" -ForegroundColor Yellow
}

Write-Host "========== FINAL CONSOLIDATED RESULT ==========" -ForegroundColor Cyan
if ($unitExit -ne 0 -or $integrationExit -ne 0) {
    Write-Host "NEXORA TEST SUITE: FAIL" -ForegroundColor Red
    exit 1
}
Write-Host "NEXORA TEST SUITE: PASS" -ForegroundColor Green
exit 0
