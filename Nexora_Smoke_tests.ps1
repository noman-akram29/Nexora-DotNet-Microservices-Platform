<#
.SYNOPSIS
  Non-destructive smoke tests for the Nexora .NET microservices platform.

.DESCRIPTION
  Tests Docker container state, frontend reachability, API Gateway reachability,
  authentication, and selected read-only protected API routes.

  This script does NOT create, update, or delete business records.
  Login POST requests may create or refresh authentication-session state.
  Credentials are requested securely at runtime; passwords and tokens are not written to the report.

.NOTES
  Run from the repository root in PowerShell.
  Expected local URLs:
    Frontend:   http://localhost:8088 (from .env.example; Compose falls back to 8080 if EDGE_PORT is unset)
    API Gateway:http://localhost:5000

  The login contract used here is POST /api/v1/auth/login with { username, password }.
  If your deployed login DTO differs, adjust New-LoginBody below.
#>

[CmdletBinding()]
param(
    [string]$BaseUrl = "http://localhost:5000",
    [string]$FrontendUrl = "http://localhost:8088",
    [string]$AdminEmail = "admin@nexora.com",
    [string]$UserEmail = "",
    [switch]$SkipDocker,
    [switch]$SkipFrontend,
    [switch]$SkipLogin
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"

$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$reportDirectory = Join-Path (Get-Location) "test-results"
$reportPath = Join-Path $reportDirectory "nexora-smoke-$timestamp.txt"

New-Item -ItemType Directory -Path $reportDirectory -Force | Out-Null

$script:Results = [System.Collections.Generic.List[object]]::new()
$script:AdminToken = $null
$script:UserToken = $null

function Add-TestResult {
    param(
        [string]$Id,
        [string]$Name,
        [ValidateSet("PASS", "FAIL", "SKIP", "WARN")]
        [string]$Status,
        [string]$Details = ""
    )

    $script:Results.Add([pscustomobject]@{
        ID = $Id
        Test = $Name
        Status = $Status
        Details = $Details
    }) | Out-Null

    $color = switch ($Status) {
        "PASS" { "Green" }
        "FAIL" { "Red" }
        "WARN" { "Yellow" }
        default { "DarkGray" }
    }

    Write-Host ("[{0}] {1} - {2}" -f $Status, $Id, $Name) -ForegroundColor $color
    if ($Details) {
        Write-Host ("       {0}" -f $Details) -ForegroundColor Gray
    }
}

function Get-HttpStatusCode {
    param($ErrorRecord)

    try {
        if ($ErrorRecord.Exception.Response.StatusCode) {
            return [int]$ErrorRecord.Exception.Response.StatusCode
        }
    } catch {}

    try {
        if ($ErrorRecord.Exception.Response.StatusCode.value__) {
            return [int]$ErrorRecord.Exception.Response.StatusCode.value__
        }
    } catch {}

    return 0
}

function Invoke-Api {
    param(
        [Parameter(Mandatory)][string]$Method,
        [Parameter(Mandatory)][string]$Path,
        [string]$Token,
        $Body
    )

    $uri = $BaseUrl.TrimEnd("/") + $Path
    $headers = @{ Accept = "application/json" }

    if ($Token) {
        $headers.Authorization = "Bearer $Token"
    }

    $params = @{
        Uri = $uri
        Method = $Method
        Headers = $headers
        TimeoutSec = 20
        ErrorAction = "Stop"
    }

    if ($null -ne $Body) {
        $params.ContentType = "application/json"
        $params.Body = ($Body | ConvertTo-Json -Depth 10 -Compress)
    }

    try {
        $response = Invoke-WebRequest @params
        $parsed = $null
        if ($response.Content) {
            try { $parsed = $response.Content | ConvertFrom-Json } catch {}
        }

        return [pscustomobject]@{
            StatusCode = [int]$response.StatusCode
            Data = $parsed
            Error = $null
        }
    }
    catch {
        $status = Get-HttpStatusCode $_
        $content = $null

        try {
            $stream = $_.Exception.Response.GetResponseStream()
            if ($stream) {
                $reader = [System.IO.StreamReader]::new($stream)
                $content = $reader.ReadToEnd()
                $reader.Dispose()
            }
        } catch {}

        $parsed = $null
        if ($content) {
            try { $parsed = $content | ConvertFrom-Json } catch {}
        }

        return [pscustomobject]@{
            StatusCode = $status
            Data = $parsed
            Error = $_.Exception.Message
        }
    }
}

function Get-AccessToken {
    param($ResponseData)

    if ($null -eq $ResponseData) { return $null }

    # Expected response envelope: { data: { accessToken: "...", user: ... } }
    if ($ResponseData.data -and $ResponseData.data.accessToken) {
        return [string]$ResponseData.data.accessToken
    }

    # Also accept a direct response shape.
    if ($ResponseData.accessToken) {
        return [string]$ResponseData.accessToken
    }

    return $null
}

function New-LoginBody {
    param(
        [string]$Email,
        [securestring]$Password
    )

    $credential = [System.Net.NetworkCredential]::new("", $Password)
    return @{
        username = $Email
        password = $credential.Password
    }
}

function Invoke-Login {
    param(
        [string]$RoleLabel,
        [string]$Email
    )

    if ([string]::IsNullOrWhiteSpace($Email)) {
        Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "SKIP" "No email supplied."
        return $null
    }

    $securePassword = Read-Host "Enter $RoleLabel password for $Email" -AsSecureString
    if ($null -eq $securePassword -or $securePassword.Length -eq 0) {
        Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "SKIP" "No password entered."
        return $null
    }

    $body = $null
    $response = $null
    try {
        $body = New-LoginBody -Email $Email -Password $securePassword
        $response = Invoke-Api -Method "POST" -Path "/api/v1/auth/login" -Body $body
    }
    catch {
        Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "FAIL" $_.Exception.Message
        return $null
    }
    finally {
        # Drop references promptly. Immutable plaintext strings are reclaimed by the runtime.
        if ($null -ne $body) { $body.password = $null }
        $body = $null
        if ($null -ne $securePassword) { $securePassword.Dispose() }
        $securePassword = $null
    }

    if ($response.StatusCode -eq 200) {
        $token = Get-AccessToken $response.Data
        if ($token) {
            Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "PASS" "HTTP 200; access token received (not displayed or saved)."
            return $token
        }

        Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "FAIL" "HTTP 200 but accessToken was not found in the response envelope."
        return $null
    }

    Add-TestResult "AUTH-$RoleLabel-LOGIN" "$RoleLabel login" "FAIL" ("HTTP {0}; {1}" -f $response.StatusCode, $response.Error)
    return $null
}

function Test-FrontendRoute {
    param(
        [string]$Id,
        [string]$Name,
        [string]$Path
    )

    $uri = $FrontendUrl.TrimEnd("/") + $Path
    try {
        $response = Invoke-WebRequest -Uri $uri -Method GET -TimeoutSec 15 -UseBasicParsing
        if ([int]$response.StatusCode -ge 200 -and [int]$response.StatusCode -lt 400) {
            Add-TestResult $Id $Name "PASS" ("HTTP {0}" -f [int]$response.StatusCode)
        }
        else {
            Add-TestResult $Id $Name "FAIL" ("HTTP {0}" -f [int]$response.StatusCode)
        }
    }
    catch {
        $status = Get-HttpStatusCode $_
        if ($status -ge 200 -and $status -lt 400) {
            Add-TestResult $Id $Name "PASS" ("HTTP {0}" -f $status)
        }
        else {
            Add-TestResult $Id $Name "FAIL" ("HTTP {0}; {1}" -f $status, $_.Exception.Message)
        }
    }
}

function Test-ExpectedStatus {
    param(
        [string]$Id,
        [string]$Name,
        [string]$Path,
        [string]$Token,
        [int[]]$ExpectedStatus
    )

    $response = Invoke-Api -Method "GET" -Path $Path -Token $Token
    if ($ExpectedStatus -contains $response.StatusCode) {
        Add-TestResult $Id $Name "PASS" ("HTTP {0}" -f $response.StatusCode)
    }
    else {
        $detail = "Expected HTTP {0}; received HTTP {1}" -f ($ExpectedStatus -join " or "), $response.StatusCode
        if ($response.Error) { $detail += "; " + $response.Error }
        Add-TestResult $Id $Name "FAIL" $detail
    }
}

Write-Host "`n=== NEXORA NON-DESTRUCTIVE SMOKE TEST ===" -ForegroundColor Cyan
Write-Host "API:      $BaseUrl"
Write-Host "Frontend: $FrontendUrl"
Write-Host "Report:   $reportPath"
Write-Host "Mode:     NON-DESTRUCTIVE (GET checks + optional login POST)"
Write-Host ""

# 1. Docker container state
if ($SkipDocker) {
    Add-TestResult "INF-DOCKER" "Docker Compose container state" "SKIP" "Skipped by parameter."
}
else {
    $composeCommand = Get-Command docker -ErrorAction SilentlyContinue
    if (-not $composeCommand) {
        Add-TestResult "INF-DOCKER" "Docker Compose container state" "WARN" "Docker CLI not found."
    }
    else {
        $composeOutput = & docker compose ps --format json 2>&1
        if ($LASTEXITCODE -eq 0) {
            $containers = @()
            foreach ($line in $composeOutput) {
                if ($line -is [string] -and $line.Trim().StartsWith("{")) {
                    try { $containers += ($line | ConvertFrom-Json) } catch {}
                }
            }

            if ($containers.Count -eq 0) {
                Add-TestResult "INF-DOCKER" "Docker Compose container state" "WARN" "Compose returned no parseable containers; run docker compose ps manually."
            }
            else {
                $unhealthy = @($containers | Where-Object {
                    ($_.State -and $_.State -notmatch "running") -or
                    ($_.Health -and $_.Health -notmatch "healthy")
                })

                if ($unhealthy.Count -eq 0) {
                    Add-TestResult "INF-DOCKER" "Docker Compose container state" "PASS" ("{0} containers reported running." -f $containers.Count)
                }
                else {
                    $names = ($unhealthy | ForEach-Object { $_.Name }) -join ", "
                    Add-TestResult "INF-DOCKER" "Docker Compose container state" "FAIL" ("Containers need attention: {0}" -f $names)
                }
            }
        }
        else {
            Add-TestResult "INF-DOCKER" "Docker Compose container state" "FAIL" (($composeOutput | Out-String).Trim())
        }
    }
}

# 2. Frontend availability
if ($SkipFrontend) {
    Add-TestResult "UI-HOME" "Frontend home page" "SKIP" "Skipped by parameter."
}
else {
    try {
        $frontendResponse = Invoke-WebRequest -Uri $FrontendUrl -Method GET -TimeoutSec 15 -UseBasicParsing
        if ([int]$frontendResponse.StatusCode -ge 200 -and [int]$frontendResponse.StatusCode -lt 400) {
            Add-TestResult "UI-HOME" "Frontend home page" "PASS" ("HTTP {0}" -f [int]$frontendResponse.StatusCode)
        }
        else {
            Add-TestResult "UI-HOME" "Frontend home page" "FAIL" ("HTTP {0}" -f [int]$frontendResponse.StatusCode)
        }
    }
    catch {
        Add-TestResult "UI-HOME" "Frontend home page" "FAIL" $_.Exception.Message
    }
}

# 2b. Public Angular SSR route availability
if (-not $SkipFrontend) {
    $publicFrontendRoutes = @(
        @{ Id = "UI-LOGIN"; Name = "Login route is served"; Path = "/auth/login" },
        @{ Id = "UI-REGISTER"; Name = "Registration route is served"; Path = "/auth/register" },
        @{ Id = "UI-VERIFY"; Name = "Email verification route is served"; Path = "/auth/verify-email" },
        @{ Id = "UI-FORGOT"; Name = "Forgot-password route is served"; Path = "/auth/forgot-password" }
    )

    foreach ($route in $publicFrontendRoutes) {
        Test-FrontendRoute -Id $route.Id -Name $route.Name -Path $route.Path
    }
}

# 3. API Gateway reachability (root may not expose a health route; any HTTP response proves reachability)
try {
    $gatewayResponse = Invoke-WebRequest -Uri $BaseUrl -Method GET -TimeoutSec 15 -UseBasicParsing
    Add-TestResult "API-GATEWAY" "API Gateway reachable" "PASS" ("HTTP {0}; root endpoint responded." -f [int]$gatewayResponse.StatusCode)
}
catch {
    $gatewayStatus = Get-HttpStatusCode $_
    if ($gatewayStatus -gt 0) {
        Add-TestResult "API-GATEWAY" "API Gateway reachable" "PASS" ("HTTP {0}; gateway responded, although root may not be a configured route." -f $gatewayStatus)
    }
    else {
        Add-TestResult "API-GATEWAY" "API Gateway reachable" "FAIL" $_.Exception.Message
    }
}

# 4. Unauthenticated API protection
Test-ExpectedStatus -Id "SEC-UNAUTH-ACCOUNT" -Name "Account endpoint rejects unauthenticated request" -Path "/api/v1/auth/account" -ExpectedStatus @(401, 403)
Test-ExpectedStatus -Id "SEC-UNAUTH-PRODUCTS" -Name "Admin products endpoint rejects unauthenticated request" -Path "/api/v1/admin/products-page" -ExpectedStatus @(401, 403)
Test-ExpectedStatus -Id "SEC-UNAUTH-ACCOUNTS" -Name "Admin accounts endpoint rejects unauthenticated request" -Path "/api/v1/admin/accounts-page" -ExpectedStatus @(401, 403)
Test-ExpectedStatus -Id "SEC-UNAUTH-ROLES" -Name "Admin roles endpoint rejects unauthenticated request" -Path "/api/v1/admin/roles-page" -ExpectedStatus @(401, 403)
Test-ExpectedStatus -Id "SEC-UNAUTH-REPORTS" -Name "Reports endpoint rejects unauthenticated request" -Path "/api/v1/reports" -ExpectedStatus @(401, 403)

# 5. Optional login and role checks
if ($SkipLogin) {
    Add-TestResult "AUTH-ADMIN-LOGIN" "ADMIN login and authenticated checks" "SKIP" "Skipped by parameter."
    Add-TestResult "AUTH-USER-LOGIN" "USER login and authenticated checks" "SKIP" "Skipped by parameter."
}
else {
    $script:AdminToken = Invoke-Login -RoleLabel "ADMIN" -Email $AdminEmail

    if ($script:AdminToken) {
        Test-ExpectedStatus -Id "AUTH-ADMIN-ACCOUNT" -Name "ADMIN can load authenticated account" -Path "/api/v1/auth/account" -Token $script:AdminToken -ExpectedStatus @(200)

        $adminRoutes = @(
            @{ Id = "ADMIN-PRODUCTS"; Name = "ADMIN can access product administration"; Path = "/api/v1/admin/products-page" },
            @{ Id = "ADMIN-ACCOUNTS"; Name = "ADMIN can access account administration"; Path = "/api/v1/admin/accounts-page" },
            @{ Id = "ADMIN-ROLES"; Name = "ADMIN can access role administration"; Path = "/api/v1/admin/roles-page" },
            @{ Id = "ADMIN-REPORTS"; Name = "ADMIN can access reports"; Path = "/api/v1/reports" },
            @{ Id = "ADMIN-REPORT-DASH"; Name = "ADMIN can access report dashboard"; Path = "/api/v1/reports/dashboard" },
            @{ Id = "ADMIN-REPORT-REV"; Name = "ADMIN can access revenue report"; Path = "/api/v1/reports/revenue" },
            @{ Id = "ADMIN-REPORT-STOCK"; Name = "ADMIN can access stock snapshots"; Path = "/api/v1/reports/stock-snapshots" }
        )

        foreach ($route in $adminRoutes) {
            Test-ExpectedStatus -Id $route.Id -Name $route.Name -Path $route.Path -Token $script:AdminToken -ExpectedStatus @(200)
        }
    }

    if (-not [string]::IsNullOrWhiteSpace($UserEmail)) {
        $script:UserToken = Invoke-Login -RoleLabel "USER" -Email $UserEmail

        if ($script:UserToken) {
            Test-ExpectedStatus -Id "AUTH-USER-ACCOUNT" -Name "USER can load authenticated account" -Path "/api/v1/auth/account" -Token $script:UserToken -ExpectedStatus @(200)

            $userAdminRoutes = @(
                @{ Id = "USER-DENY-PRODUCTS"; Name = "USER is denied product administration"; Path = "/api/v1/admin/products-page" },
                @{ Id = "USER-DENY-ACCOUNTS"; Name = "USER is denied account administration"; Path = "/api/v1/admin/accounts-page" },
                @{ Id = "USER-DENY-ROLES"; Name = "USER is denied role administration"; Path = "/api/v1/admin/roles-page" },
                @{ Id = "USER-DENY-REPORTS"; Name = "USER is denied reports"; Path = "/api/v1/reports" }
            )

            foreach ($route in $userAdminRoutes) {
                Test-ExpectedStatus -Id $route.Id -Name $route.Name -Path $route.Path -Token $script:UserToken -ExpectedStatus @(403)
            }
        }
    }
    else {
        Add-TestResult "AUTH-USER-LOGIN" "USER login and role checks" "SKIP" "Supply -UserEmail to run USER authorization checks."
    }
}

# 6. Summary and report
$passCount = @($script:Results | Where-Object Status -eq "PASS").Count
$failCount = @($script:Results | Where-Object Status -eq "FAIL").Count
$skipCount = @($script:Results | Where-Object Status -eq "SKIP").Count
$warnCount = @($script:Results | Where-Object Status -eq "WARN").Count

$report = @()
$report += "NEXORA NON-DESTRUCTIVE SMOKE TEST"
$report += "Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')"
$report += "API: $BaseUrl"
$report += "Frontend: $FrontendUrl"
$report += "Mode: NON-DESTRUCTIVE (login POST may update auth-session state; no business records modified)"
$report += ""
$report += ($script:Results | Format-Table -AutoSize | Out-String -Width 220)
$report += ""
$report += "PASS: $passCount"
$report += "FAIL: $failCount"
$report += "SKIP: $skipCount"
$report += "WARN: $warnCount"
$report += "OVERALL: $(if ($failCount -eq 0) { 'PASS (review SKIP/WARN items)' } else { 'FAIL' })"

$report | Set-Content -Path $reportPath -Encoding UTF8

Write-Host "`n=== SMOKE TEST SUMMARY ===" -ForegroundColor Cyan
Write-Host "PASS: $passCount" -ForegroundColor Green
Write-Host "FAIL: $failCount" -ForegroundColor $(if ($failCount -gt 0) { "Red" } else { "Green" })
Write-Host "SKIP: $skipCount" -ForegroundColor Gray
Write-Host "WARN: $warnCount" -ForegroundColor Yellow
Write-Host "Report: $reportPath" -ForegroundColor Cyan

if ($failCount -gt 0) {
    exit 1
}

exit 0
