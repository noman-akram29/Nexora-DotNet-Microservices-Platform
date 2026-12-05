<#
.SYNOPSIS
  Sets .NET user-secrets for every service, reading values from the repo-root .env
  (single source of truth shared with docker compose).
.USAGE
  From the repo root:  .\scripts\set-dev-secrets.ps1        (optional: -EnvFile path)
#>
param([string]$EnvFile = ".env")
$ErrorActionPreference = "Stop"
Set-Location (Join-Path $PSScriptRoot "..")

if (-not (Test-Path $EnvFile)) {
    throw "$EnvFile not found. Copy .env.example to .env and set real values first."
}

# ---- load .env into a hashtable (strips BOM, CR, surrounding quotes) ----
$e = @{}
foreach ($raw in (Get-Content $EnvFile)) {
    $line = $raw.TrimStart([char]0xFEFF).Trim()
    if ($line -eq "" -or $line.StartsWith("#")) { continue }
    $i = $line.IndexOf("=")
    if ($i -lt 1) { continue }
    $e[$line.Substring(0, $i).Trim()] = $line.Substring($i + 1).Trim().Trim('"')
}

# ---- validate everything up front: abort before writing anything ----
$required = @(
    "AUTH_DB_PASSWORD", "CUSTOMER_DB_PASSWORD", "ORDER_DB_PASSWORD", "PAYMENT_DB_PASSWORD",
    "PRODUCT_DB_PASSWORD", "REPORT_DB_PASSWORD", "JWT_SECRET_KEY", "JWT_REFRESH_SECRET_KEY",
    "JWT_ISSUER", "JWT_AUDIENCE", "REDIS_PASSWORD", "RABBITMQ_DEFAULT_USER", "RABBITMQ_DEFAULT_PASS",
    "MINIO_ROOT_USER", "MINIO_ROOT_PASSWORD", "MINIO_BUCKET_NAME", "SMTP_HOST", "SMTP_PORT",
    "SMTP_SECURITY", "SMTP_FROM_EMAIL", "SMTP_FROM_NAME", "NEXORA_ADMIN_EMAIL", "NEXORA_ADMIN_PASSWORD"
)
foreach ($k in $required) {
    if (-not $e.ContainsKey($k) -or [string]::IsNullOrWhiteSpace($e[$k])) {
        throw "Missing or empty $k in $EnvFile"
    }
}

function Set-Secret([string]$Project, [string]$Key, [string]$Value) {
    dotnet user-secrets set $Key $Value --project $Project | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "dotnet user-secrets failed for $Project : $Key" }
    Write-Host ("  {0,-20} {1}" -f $Project, $Key)
}
function Db([string]$Name, [string]$Password) {
    "Host=127.0.0.1;Port=5555;Database=${Name}_db;Username=${Name}_service;Password=$Password"
}

$allServices = @("AuthService", "ApiGateway", "CustomerService", "NotificationService", "OrderService",
    "PaymentService", "ProductService", "ReportService", "AggregatorService")
$jwtServices = @("AuthService", "ApiGateway", "CustomerService", "OrderService",
    "PaymentService", "ProductService", "ReportService", "AggregatorService")
$redisServices = @("AuthService", "CustomerService", "OrderService", "PaymentService",
    "ProductService", "ReportService", "AggregatorService")
$rabbitServices = @("AuthService", "CustomerService", "NotificationService", "OrderService",
    "PaymentService", "ProductService", "ReportService")

# adds <UserSecretsId> to each .csproj if missing (commit these; the GUID is not a secret)
foreach ($p in $allServices) { dotnet user-secrets init --project $p | Out-Null }

foreach ($p in $jwtServices) {
    Set-Secret $p "Jwt:SecretKey" $e["JWT_SECRET_KEY"]
    Set-Secret $p "Jwt:Issuer"    $e["JWT_ISSUER"]
    Set-Secret $p "Jwt:Audience"  $e["JWT_AUDIENCE"]
}
foreach ($p in $redisServices) {
    Set-Secret $p "ConnectionStrings:Redis" ("localhost:6379,password=" + $e["REDIS_PASSWORD"])
}
foreach ($p in $rabbitServices) {
    Set-Secret $p "RabbitMQ:Host"     "localhost"
    Set-Secret $p "RabbitMQ:Port"     "5600"
    Set-Secret $p "RabbitMQ:Username" $e["RABBITMQ_DEFAULT_USER"]
    Set-Secret $p "RabbitMQ:Password" $e["RABBITMQ_DEFAULT_PASS"]
}

Set-Secret "AuthService" "ConnectionStrings:AuthDb" (Db "auth" $e["AUTH_DB_PASSWORD"])
Set-Secret "AuthService" "Jwt:RefreshSecretKey"     $e["JWT_REFRESH_SECRET_KEY"]
Set-Secret "AuthService" "NEXORA_ADMIN_EMAIL"       $e["NEXORA_ADMIN_EMAIL"]
Set-Secret "AuthService" "NEXORA_ADMIN_PASSWORD"    $e["NEXORA_ADMIN_PASSWORD"]

Set-Secret "CustomerService" "ConnectionStrings:Default" (Db "customer" $e["CUSTOMER_DB_PASSWORD"])
Set-Secret "OrderService"    "ConnectionStrings:Default" (Db "order"    $e["ORDER_DB_PASSWORD"])
Set-Secret "PaymentService"  "ConnectionStrings:Default" (Db "payment"  $e["PAYMENT_DB_PASSWORD"])
Set-Secret "ProductService"  "ConnectionStrings:Default" (Db "product"  $e["PRODUCT_DB_PASSWORD"])
Set-Secret "ReportService"   "ConnectionStrings:Default" (Db "report"   $e["REPORT_DB_PASSWORD"])

# Order calls Product over HTTP; the code's default is the Docker hostname.
Set-Secret "OrderService" "ProductService:BaseUrl" "http://localhost:5165"

foreach ($p in @("ProductService", "CustomerService")) {
    Set-Secret $p "MinioSettings:Endpoint"       "localhost:9000"
    Set-Secret $p "MinioSettings:PublicEndpoint" "localhost:9000"
    Set-Secret $p "MinioSettings:AccessKey"      $e["MINIO_ROOT_USER"]
    Set-Secret $p "MinioSettings:SecretKey"      $e["MINIO_ROOT_PASSWORD"]
    Set-Secret $p "MinioSettings:BucketName"     $e["MINIO_BUCKET_NAME"]
    Set-Secret $p "MinioSettings:UseSSL"         "false"
}

# SMTP: .env uses the Docker hostname "mailpit"; from the host it is localhost:1025.
$smtpHost = $e["SMTP_HOST"]
$smtpPort = $e["SMTP_PORT"]
if ($smtpHost -eq "mailpit") { $smtpHost = "localhost"; $smtpPort = "1025" }
Set-Secret "NotificationService" "Smtp:Host"      $smtpHost
Set-Secret "NotificationService" "Smtp:Port"      $smtpPort
Set-Secret "NotificationService" "Smtp:Security"  $e["SMTP_SECURITY"]
Set-Secret "NotificationService" "Smtp:FromEmail" $e["SMTP_FROM_EMAIL"]
Set-Secret "NotificationService" "Smtp:FromName"  $e["SMTP_FROM_NAME"]
if ($e.ContainsKey("SMTP_USERNAME") -and $e["SMTP_USERNAME"]) { Set-Secret "NotificationService" "Smtp:Username" $e["SMTP_USERNAME"] }
if ($e.ContainsKey("SMTP_PASSWORD") -and $e["SMTP_PASSWORD"]) { Set-Secret "NotificationService" "Smtp:Password" $e["SMTP_PASSWORD"] }

Write-Host "Done. Secrets are stored outside the repo (%APPDATA%\Microsoft\UserSecrets)."