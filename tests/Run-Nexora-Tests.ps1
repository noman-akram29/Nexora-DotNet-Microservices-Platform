[CmdletBinding()]
param(
    [ValidateSet("IIS","Docker","Kubernetes","CI","Custom")]
    [string]$Environment = "IIS",
    [string]$BaseUrl = "",
    [string]$GatewayHealthUrl = "",
    [switch]$SkipIntegration,
    [switch]$SkipReadiness,
    [switch]$SkipFrontend
)
$ErrorActionPreference = "Stop"

Write-Host "========== NEXORA GLOBAL TEST SUITE ==========" -ForegroundColor Cyan
Write-Host "Environment: $Environment" -ForegroundColor Gray
Write-Host "Stages: UNIT + INTEGRATION + REGRESSION (environment adapter)" -ForegroundColor Gray

$unitProject = Join-Path $PSScriptRoot "Nexora.UnitTests/Nexora.UnitTests.csproj"
Write-Host "========== UNIT TESTS ==========" -ForegroundColor Cyan
& dotnet test $unitProject --configuration Release --logger "console;verbosity=minimal"
$unitExit = $LASTEXITCODE
if ($unitExit -ne 0) { Write-Host "UNIT: FAIL (exit $unitExit)" -ForegroundColor Red }
else { Write-Host "UNIT: PASS" -ForegroundColor Green }

$integrationExit = 0
if (-not $SkipIntegration) {
    if ($Environment -eq "IIS") {
        Write-Host "========== IIS INTEGRATION / REGRESSION ==========" -ForegroundColor Cyan
        $integrationScript = Join-Path $PSScriptRoot "IIS/Nexora-IIS-Integration-Regression.ps1"
        if ($SkipReadiness) { & $integrationScript -SkipReadiness }
        else { & $integrationScript }
    } else {
        if ([string]::IsNullOrWhiteSpace($BaseUrl)) {
            if ($Environment -eq "Docker") { $BaseUrl = "http://127.0.0.1:8080" }
            else {
                Write-Host "INTEGRATION: FAIL - -BaseUrl is required for $Environment." -ForegroundColor Red
                $integrationExit = 2
            }
        }
        if ($integrationExit -eq 0) {
            if ($Environment -eq "Docker" -and [string]::IsNullOrWhiteSpace($GatewayHealthUrl)) {
                $GatewayHealthUrl = "http://127.0.0.1:5000/health/live"
            }
            $integrationScript = Join-Path $PSScriptRoot "Global/Nexora-Global-Integration-Regression.ps1"
            $args = @{
                Environment = $Environment
                BaseUrl = $BaseUrl
                SkipReadiness = $SkipReadiness
                SkipFrontend = $SkipFrontend
            }
            if (-not [string]::IsNullOrWhiteSpace($GatewayHealthUrl)) { $args.GatewayHealthUrl = $GatewayHealthUrl }
            & $integrationScript @args
        }
    }
    $integrationExit = if ($integrationExit -ne 0) { $integrationExit } else { $LASTEXITCODE }
    if ($integrationExit -ne 0) { Write-Host "$Environment INTEGRATION / REGRESSION: FAIL (exit $integrationExit)" -ForegroundColor Red }
    else { Write-Host "$Environment INTEGRATION / REGRESSION: PASS" -ForegroundColor Green }
} else {
    Write-Host "INTEGRATION / REGRESSION: SKIPPED BY PARAMETER" -ForegroundColor Yellow
}

Write-Host "========== FINAL CONSOLIDATED RESULT ==========" -ForegroundColor Cyan
if ($unitExit -ne 0 -or $integrationExit -ne 0) {
    Write-Host "NEXORA GLOBAL TEST SUITE: FAIL" -ForegroundColor Red
    exit 1
}
Write-Host "NEXORA GLOBAL TEST SUITE: PASS" -ForegroundColor Green
exit 0
