<#
.SYNOPSIS
  Builds the solution once, then starts all 9 services, each in its own PowerShell window.
.PREREQS
  1) docker compose up -d postgres rabbitmq redis minio mailpit
  2) migrations applied   3) .\scripts\set-dev-secrets.ps1 has been run
.USAGE
  From the repo root:  .\scripts\run-local.ps1
  Stop everything by closing the service windows (or Ctrl+C in each).
#>
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
Set-Location $root

# service -> port (matches ApiGateway/ocelot.json and the launchSettings "http" profiles)
$services = [ordered]@{
    AuthService         = 5017
    ProductService      = 5165
    CustomerService     = 5123
    OrderService        = 5121
    PaymentService      = 5205
    ReportService       = 5207
    NotificationService = 5081
    AggregatorService   = 5190
    ApiGateway          = 5000
}

function Wait-Port([int]$Port, [int]$TimeoutSec) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.Elapsed.TotalSeconds -lt $TimeoutSec) {
        try {
            $c = New-Object Net.Sockets.TcpClient
            $c.Connect("127.0.0.1", $Port)
            $c.Close()
            return $true
        }
        catch { Start-Sleep -Seconds 2 }
    }
    return $false
}

# 1) infrastructure must be reachable
foreach ($p in 5555, 5600, 6379, 9000, 1025) {
    if (-not (Wait-Port $p 5)) {
        throw "Infrastructure port $p is not reachable. Run: docker compose up -d postgres rabbitmq redis minio mailpit"
    }
}

# 2) our service ports must be free (e.g. the Docker gateway also uses 5000)
foreach ($name in $services.Keys) {
    $port = $services[$name]
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        throw "Port $port ($name) is already in use. If it is a Docker app container, run: docker compose down"
    }
}

# 3) build once (parallel 'dotnet run' builds would fight over CommonService's obj/bin files)
Write-Host "Building solution..." -ForegroundColor Cyan
dotnet build MicroserviceShop.slnx -c Debug --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

# 4) start each service
foreach ($name in $services.Keys) {
    $port = $services[$name]
    $cmd = "`$Host.UI.RawUI.WindowTitle = '$name :$port'; " +
    "`$env:ASPNETCORE_ENVIRONMENT = 'Development'; " +
    "`$env:ASPNETCORE_URLS = 'http://localhost:$port'; " +
    "dotnet run --project $name --no-build --no-launch-profile"
    Start-Process powershell -WorkingDirectory $root -ArgumentList @("-NoExit", "-Command", $cmd)
    if ($name -eq "AuthService") { Wait-Port $port 120 | Out-Null }   # Auth seeds the admin user first
}

# 5) report which ports opened (port open = process started; it is NOT a readiness check)
Write-Host "`nWaiting for ports..." -ForegroundColor Cyan
foreach ($name in $services.Keys) {
    $port = $services[$name]
    $up = Wait-Port $port 120
    $state = if ($up) { "UP" } else { "NOT UP - read that service's window" }
    Write-Host ("{0,-22} :{1}  {2}" -f $name, $port, $state)
}