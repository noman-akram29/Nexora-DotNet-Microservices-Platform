[CmdletBinding()]
param(
    [switch]$SkipIntegration,
    [switch]$SkipReadiness
)
$ErrorActionPreference = "Stop"
$unitExit = 0
$integrationExit = 0

Write-Host "========== NEXORA CONSOLIDATED TEST SUITE ==========" -ForegroundColor Cyan
Write-Host "Stages: Unit (all services + API Gateway/Auth), IIS integration, Gateway route/auth regression." -ForegroundColor Gray

Write-Host "========== UNIT TESTS ==========" -ForegroundColor Cyan
$unitProject = Join-Path $PSScriptRoot "Nexora.UnitTests/Nexora.UnitTests.csproj"
& dotnet test $unitProject --configuration Release --logger "console;verbosity=minimal"
$unitExit = $LASTEXITCODE
if ($unitExit -eq 0) {
    Write-Host "UNIT: PASS" -ForegroundColor Green
} else {
    Write-Host "UNIT: FAIL (exit $unitExit)" -ForegroundColor Red
}

if (-not $SkipIntegration) {
    Write-Host "========== IIS INTEGRATION / REGRESSION ==========" -ForegroundColor Cyan
    $integrationScript = Join-Path $PSScriptRoot "IIS/Nexora-IIS-Integration-Regression.ps1"
    if ($SkipReadiness) {
        & $integrationScript -SkipReadiness
    } else {
        & $integrationScript
    }
    $integrationExit = $LASTEXITCODE
    if ($integrationExit -eq 0) {
        Write-Host "IIS INTEGRATION / REGRESSION: PASS" -ForegroundColor Green
    } else {
        Write-Host "IIS INTEGRATION / REGRESSION: FAIL (exit $integrationExit)" -ForegroundColor Red
    }
} else {
    Write-Host "IIS INTEGRATION / REGRESSION: SKIPPED BY PARAMETER" -ForegroundColor Yellow
}

Write-Host "========== FINAL CONSOLIDATED RESULT ==========" -ForegroundColor Cyan
Write-Host ("Unit exit code: {0}" -f $unitExit)
Write-Host ("IIS integration exit code: {0}" -f $integrationExit)
if ($unitExit -ne 0 -or $integrationExit -ne 0) {
    Write-Host "NEXORA TEST SUITE: FAIL" -ForegroundColor Red
    exit 1
}
Write-Host "NEXORA TEST SUITE: PASS" -ForegroundColor Green
exit 0
