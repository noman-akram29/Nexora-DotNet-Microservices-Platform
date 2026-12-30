#requires -RunAsAdministrator
[CmdletBinding()]
param(
    [string]$EventLogConfig = (Join-Path $PSScriptRoot "..\..\docker\alloy\windows-eventlog.alloy"),
    [string]$LokiUrl = "http://127.0.0.1:13100/loki/api/v1/push"
)
$ErrorActionPreference = "Stop"
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backupRoot = Join-Path $env:ProgramData "Nexora\Monitoring-Backup\$timestamp"
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
Write-Host "== Nexora Windows monitoring configuration ==" -ForegroundColor Cyan

# Enable the IIS collector while preserving every currently enabled exporter collector.
$exporter = Get-CimInstance Win32_Service -Filter "Name='windows_exporter'"
if (-not $exporter) { throw "windows_exporter service was not found." }
$oldImagePath = $exporter.PathName
$oldImagePath | Set-Content -LiteralPath (Join-Path $backupRoot "windows_exporter-ImagePath.txt") -Encoding UTF8
$collectorMatch = [regex]::Match($oldImagePath, '--collectors\.enabled(?:=|\s+)(?:"(?<quoted>[^"]+)"|(?<plain>[^\s]+))')
if (-not $collectorMatch.Success) { throw "Could not safely identify --collectors.enabled in the service command." }
$oldCollectors = if ($collectorMatch.Groups["quoted"].Success) { $collectorMatch.Groups["quoted"].Value } else { $collectorMatch.Groups["plain"].Value }
$newCollectors = (@($oldCollectors -split ',') + 'iis' | Select-Object -Unique) -join ','
if ($newCollectors -ne $oldCollectors) {
    $newToken = $collectorMatch.Value -replace [regex]::Escape($oldCollectors), $newCollectors
    $newImagePath = $oldImagePath.Replace($collectorMatch.Value, $newToken)
    Write-Host "Enabling IIS collector; preserving existing collectors: $oldCollectors"
    # Update the service ImagePath registry value directly. This avoids sc.exe
    # argument parsing/quoting differences for executable paths containing spaces.
    $serviceRegistryPath = "HKLM:\SYSTEM\CurrentControlSet\Services\windows_exporter"
    if (-not (Test-Path -LiteralPath $serviceRegistryPath)) {
        throw "Windows service registry key not found: $serviceRegistryPath"
    }
    try {
        Stop-Service -Name windows_exporter -Force
        Set-ItemProperty -LiteralPath $serviceRegistryPath -Name ImagePath -Value $newImagePath
        Start-Service -Name windows_exporter
    }
    catch {
        # Do not leave the existing exporter stopped if the update fails.
        if ((Get-Service -Name windows_exporter).Status -ne 'Running') {
            Start-Service -Name windows_exporter -ErrorAction SilentlyContinue
        }
        throw
    }
} else {
    Write-Host "IIS collector is already enabled."
    if ((Get-Service windows_exporter).Status -ne 'Running') { Start-Service windows_exporter }
}

# Install native Alloy if missing. Docker Alloy remains unchanged.
$alloyService = Get-Service -Name Alloy -ErrorAction SilentlyContinue
if (-not $alloyService) {
    $winget = Get-Command winget.exe -ErrorAction SilentlyContinue
    if (-not $winget) { throw "Alloy is not installed and winget.exe is unavailable. Install Grafana Alloy for Windows, then rerun." }
    & $winget.Source install --id GrafanaLabs.Alloy --exact --silent --accept-package-agreements --accept-source-agreements
    if ($LASTEXITCODE -ne 0) { throw "winget failed to install Grafana Alloy (exit $LASTEXITCODE)." }
    $alloyService = Get-Service -Name Alloy -ErrorAction SilentlyContinue
}
if (-not $alloyService) { throw "Grafana Alloy installer completed but the Alloy service was not found." }

# Load the existing Windows Event Log pipeline into the native Alloy service.
if (-not (Test-Path -LiteralPath $EventLogConfig)) { throw "Event Log config not found: $EventLogConfig" }
$alloyDir = Join-Path $env:ProgramFiles "GrafanaLabs\Alloy"
$configDestination = Join-Path $alloyDir "config.alloy"
if (-not (Test-Path -LiteralPath $alloyDir)) { throw "Alloy installation directory not found: $alloyDir" }
if (Test-Path -LiteralPath $configDestination) {
    Copy-Item -LiteralPath $configDestination -Destination (Join-Path $backupRoot "config.alloy.before") -Force
}
New-Item -ItemType Directory -Path (Join-Path $env:ProgramData "GrafanaLabs\Alloy\bookmarks") -Force | Out-Null
$configText = Get-Content -LiteralPath $EventLogConfig -Raw
$configText = $configText.Replace("http://127.0.0.1:13100/loki/api/v1/push", $LokiUrl)
$configText | Set-Content -LiteralPath $configDestination -Encoding UTF8
Set-Service -Name Alloy -StartupType Automatic
if ((Get-Service Alloy).Status -eq 'Running') { Restart-Service -Name Alloy -Force } else { Start-Service -Name Alloy }

# Verify service state and the five IIS metrics used by Dashboard 3.
Start-Sleep -Seconds 5
$exporterState = (Get-Service windows_exporter).Status
$alloyState = (Get-Service Alloy).Status
if ($exporterState -ne 'Running') { throw "windows_exporter is not running after configuration." }
if ($alloyState -ne 'Running') { throw "Alloy is not running. Inspect Windows Application Event Log, source Grafana Alloy." }
$metrics = Invoke-WebRequest -Uri "http://127.0.0.1:9182/metrics" -UseBasicParsing -TimeoutSec 15
$metricText = $metrics.Content
$requiredMetrics = @(
    "windows_iis_current_application_pool_state",
    "windows_iis_current_worker_processes",
    "windows_iis_application_pool_recycles_total",
    "windows_iis_worker_process_failures_total",
    "windows_iis_http_requests_current_queue_size"
)
$missing = @($requiredMetrics | Where-Object { $metricText -notmatch [regex]::Escape($_) })
if ($missing.Count -gt 0) {
    Write-Warning ("IIS collector started but metrics are missing: " + ($missing -join ", "))
    Write-Warning "Check IIS performance counters and exporter logs before considering Dashboard 3 verified."
} else {
    Write-Host "All IIS metrics required by Dashboard 3 are exposed." -ForegroundColor Green
}
Write-Host "Services: windows_exporter=$exporterState; Alloy=$alloyState"
Write-Host "Backup: $backupRoot"
Write-Host "Next: verify Loki label job=nexora-windows-events and refresh Grafana."
