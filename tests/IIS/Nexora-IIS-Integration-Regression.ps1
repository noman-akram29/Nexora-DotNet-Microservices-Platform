[CmdletBinding()]
param(
    [string]$PublicBaseUrl = "https://nexora.local",
    [string]$FrontendBaseUrl = "http://127.0.0.1:8101",
    [string]$GatewayBaseUrl = "http://127.0.0.1:8099",
    [string]$OcelotConfigPath = "",
    [switch]$SkipReadiness
)
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$script:Results = New-Object System.Collections.Generic.List[object]
if ([string]::IsNullOrWhiteSpace($OcelotConfigPath)) {
    $releaseRoot = "C:\inetpub\Nexora\releases\ApiGateway"
    if (Test-Path -LiteralPath $releaseRoot) {
        $latestRelease = Get-ChildItem -LiteralPath $releaseRoot -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($null -ne $latestRelease) { $OcelotConfigPath = Join-Path $latestRelease.FullName "ocelot.json" }
    }
}

function Add-Result {
    param([string]$Name, [string]$Status, [string]$Detail)
    $script:Results.Add([pscustomobject]@{ Result = $Status; Test = $Name; Detail = $Detail }) | Out-Null
}
function Add-Pass { param([string]$Name,[string]$Detail) Add-Result $Name "PASS" $Detail }
function Add-Fail { param([string]$Name,[string]$Detail) Add-Result $Name "FAIL" $Detail }
function Add-Skip { param([string]$Name,[string]$Detail) Add-Result $Name "SKIP" $Detail }

function Get-HttpStatus {
    param([string]$Uri,[string]$Method="GET",[hashtable]$Headers,[AllowNull()][string]$Body=$null)
    $request = $null
    $response = $null
    try {
        $request = [System.Net.HttpWebRequest]::Create([uri]$Uri)
        $request.Method = $Method
        $request.Timeout = 20000
        $request.ReadWriteTimeout = 20000
        $request.Proxy = $null
        $request.AllowAutoRedirect = $true
        if ($Headers) {
            foreach ($key in $Headers.Keys) {
                if ($key -ieq "Authorization") { $request.Headers["Authorization"] = [string]$Headers[$key] }
                else { $request.Headers[[string]$key] = [string]$Headers[$key] }
            }
        }
        # PowerShell binds an omitted [string] parameter as an empty string unless
        # a null default is explicit. Never open a request stream for bodyless verbs.
        if ($Method -notin @("GET", "HEAD", "OPTIONS", "TRACE")) {
            if (-not [string]::IsNullOrEmpty($Body)) {
                $bytes = [System.Text.Encoding]::UTF8.GetBytes($Body)
                $request.ContentType = "application/json"
                $request.ContentLength = $bytes.Length
                $requestStream = $request.GetRequestStream()
                try { $requestStream.Write($bytes, 0, $bytes.Length) } finally { $requestStream.Dispose() }
            } else {
                # IIS rejects body-capable verbs without Content-Length (411).
                # An explicit zero-length body lets the Gateway evaluate JWT policy.
                $request.ContentLength = 0
            }
        }
        try {
            $response = [System.Net.HttpWebResponse]$request.GetResponse()
        } catch [System.Net.WebException] {
            if ($null -ne $_.Exception.Response) {
                $response = [System.Net.HttpWebResponse]$_.Exception.Response
            } else {
                $script:LastHttpError = $_.Exception.GetBaseException().Message
                return -1
            }
        }
        $script:LastHttpError = ""
        return [int]$response.StatusCode
    } catch {
        $script:LastHttpError = $_.Exception.GetBaseException().Message
        return -1
    } finally {
        if ($null -ne $response) { $response.Dispose() }
        if ($null -ne $request) { $request.Abort() }
    }
}
function Test-Get {
    param([string]$Name,[string]$Uri,[switch]$AsJson)
    try {
        $r = Invoke-WebRequest -Uri $Uri -Method Get -UseBasicParsing -TimeoutSec 20 -ErrorAction Stop
        $ok = ([int]$r.StatusCode -eq 200)
        if ($ok) { Add-Pass $Name ("HTTP 200: " + $Uri) } else { Add-Fail $Name ("HTTP " + [int]$r.StatusCode) }
        if ($ok -and $AsJson) { return ($r.Content | ConvertFrom-Json) }
        if ($ok) { return $r.Content }
    } catch {
        Add-Fail $Name $_.Exception.Message
    }
    return $null
}

Write-Host "========== DIRECT IIS SERVICE LIVENESS ==========" -ForegroundColor Cyan
$services = @(
    @{ Name="AuthService"; Port=8091 }, @{ Name="CustomerService"; Port=8092 },
    @{ Name="ProductService"; Port=8093 }, @{ Name="OrderService"; Port=8094 },
    @{ Name="PaymentService"; Port=8095 },
    @{ Name="AggregatorService"; Port=8097 }, @{ Name="ReportService"; Port=8098 }
)
foreach ($s in $services) {
    $serviceBase = "http://127.0.0.1:$($s.Port)"
    $status = Get-HttpStatus ($serviceBase + "/health/live")
    if ($status -eq 200) { Add-Pass ($s.Name + " liveness") "HTTP 200" } elseif ($status -eq -1) { Add-Fail ($s.Name + " liveness") "No HTTP response from expected service port $($s.Port): $script:LastHttpError" } else { Add-Fail ($s.Name + " liveness") "HTTP $status" }
    if (-not $SkipReadiness) {
        $status = Get-HttpStatus ($serviceBase + "/health/ready")
        if ($status -eq 200) { Add-Pass ($s.Name + " readiness") "HTTP 200" } elseif ($status -eq -1) { Add-Fail ($s.Name + " readiness") "No HTTP response from expected service port $($s.Port): $script:LastHttpError" } else { Add-Fail ($s.Name + " readiness") "HTTP $status" }
    }
}

Add-Skip "NotificationService direct HTTP health" "NotificationService is an event consumer, not an HTTP API; its runtime is validated by its host and messaging integration."

Write-Host "========== DEPLOYED OCELOT CONFIGURATION ==========" -ForegroundColor Cyan
if (-not (Test-Path -LiteralPath $OcelotConfigPath)) {
    Add-Fail "Deployed Ocelot config exists" "Not found: $OcelotConfigPath"
} else {
    try {
        $ocelot = Get-Content -LiteralPath $OcelotConfigPath -Raw | ConvertFrom-Json -ErrorAction Stop
        $routes = @($ocelot.Routes)
        Add-Pass "Deployed Ocelot JSON parses" "Route count: $($routes.Count)"
        Add-Result "Deployed Ocelot has exactly 35 routes" $(if ($routes.Count -eq 35) {"PASS"} else {"FAIL"}) "Actual route count: $($routes.Count)"
        $bad = @($routes | Where-Object {
            [string]::IsNullOrWhiteSpace($_.UpstreamPathTemplate) -or
            @($_.UpstreamHttpMethod).Count -eq 0 -or
            @($_.DownstreamHostAndPorts).Count -eq 0 -or
            [string]::IsNullOrWhiteSpace($_.DownstreamHostAndPorts[0].Host) -or
            [int]$_.DownstreamHostAndPorts[0].Port -le 0
        })
        if ($bad.Count -eq 0) { Add-Pass "All routes have path, methods and destination" "35 route definitions inspected" }
        else { Add-Fail "All routes have path, methods and destination" "$($bad.Count) invalid route definitions" }

        $expectedPorts = @{"8091"="AuthService";"8092"="CustomerService";"8093"="ProductService";"8094"="OrderService";"8095"="PaymentService";"8096"="NotificationService";"8097"="AggregatorService";"8098"="ReportService"}
        $usedPorts = @($routes | ForEach-Object { [string]$_.DownstreamHostAndPorts[0].Port } | Sort-Object -Unique)
        foreach ($port in $usedPorts) {
            if ($expectedPorts.ContainsKey("$port")) { Add-Pass "Route destination port $port" $expectedPorts["$port"] }
            else { Add-Fail "Route destination port $port" "No known IIS service binding for this port" }
        }
        $bearerRoutes = @($routes | Where-Object { $_.AuthenticationOptions.AuthenticationProviderKey -eq "Bearer" })
        $anonymousRoutes = @($routes | Where-Object { $null -eq $_.AuthenticationOptions })
        Add-Result "JWT route policy count" $(if ($bearerRoutes.Count -eq 25) {"PASS"} else {"FAIL"}) "Bearer=$($bearerRoutes.Count); anonymous=$($anonymousRoutes.Count)"
        Add-Result "Anonymous route policy count" $(if ($anonymousRoutes.Count -eq 10) {"PASS"} else {"FAIL"}) "Expected 10 anonymous routes."
        Add-Result "No route targets NotificationService HTTP" $(if (@($routes | Where-Object { [int]$_.DownstreamHostAndPorts[0].Port -eq 8096 }).Count -eq 0) {"PASS"} else {"FAIL"}) "NotificationService is currently event-consumer hosted."

        Write-Host "========== ALL STATIC ROUTE AUTHORIZATION REGRESSION ==========" -ForegroundColor Cyan
        foreach ($route in $routes) {
            $template = [string]$route.UpstreamPathTemplate
            $probePath = [regex]::Replace($template, '\{[^}]+\}', 'nexora-route-probe')
            $methods = @($route.UpstreamHttpMethod)
            $isBearer = ($route.AuthenticationOptions.AuthenticationProviderKey -eq "Bearer")
            foreach ($method in $methods) {
                if ($isBearer) {
                    $status = Get-HttpStatus ($PublicBaseUrl + $probePath) $method
                    if ($status -eq 401) { Add-Pass ("No-token " + $method + " " + $template) "HTTP 401 as required by Bearer policy" }
                    else { Add-Fail ("No-token " + $method + " " + $template) "Expected 401; received status $status. $script:LastHttpError" }
                } elseif ($method -eq "GET") {
                    $status = Get-HttpStatus ($PublicBaseUrl + $probePath) "GET"
                    if ($status -in 200..299) { Add-Pass ("Anonymous GET " + $template) "HTTP $status" }
                    elseif ($status -in 400,404,405,422) { Add-Pass ("Anonymous GET " + $template) "Reached anonymous endpoint; HTTP $status (endpoint-level response)" }
                    else { Add-Fail ("Anonymous GET " + $template) "Unexpected status $status. $script:LastHttpError" }
                } else {
                    Add-Skip ("Anonymous " + $method + " " + $template) "Not invoked to avoid mutating data (register/OTP/reset operations)."
                }
            }
        }
    } catch { Add-Fail "Deployed Ocelot route audit" $_.Exception.Message }
}

Write-Host "========== GATEWAY HEALTH AND PUBLIC API REGRESSION ==========" -ForegroundColor Cyan
$status = Get-HttpStatus ($GatewayBaseUrl + "/health/live")
if ($status -eq 200) { Add-Pass "API Gateway health" "HTTP 200" } elseif ($status -eq -1) { Add-Fail "API Gateway health" "No HTTP response from expected service port 8099: $script:LastHttpError" } else { Add-Fail "API Gateway health" "HTTP $status" }
$products = Test-Get "Gateway products endpoint" ($PublicBaseUrl + "/api/v1/products") -AsJson
$productItems = $null
if ($null -ne $products -and $null -ne $products.data -and $null -ne $products.data.result) { $productItems = @($products.data.result) }
$hasProducts = ($null -ne $productItems -and $productItems.Count -gt 0)
if ($hasProducts) { Add-Pass "Products response has data.result items" "Count: $($productItems.Count)" }
else { Add-Fail "Products response has data.result items" "Expected at least one product." }
Test-Get "Gateway categories dropdown" ($PublicBaseUrl + "/api/v1/categories/dropdown") -AsJson | Out-Null
if ($hasProducts -and $null -ne $productItems[0].id) {
    $id = "$($productItems[0].id)"
    $detail = Test-Get "Gateway product detail" ($PublicBaseUrl + "/api/v1/products/" + [uri]::EscapeDataString($id)) -AsJson
    $detailJson = if ($null -ne $detail) { $detail | ConvertTo-Json -Depth 20 -Compress } else { "" }
    if ($detailJson.Contains($id)) { Add-Pass "Product detail contains requested ID" "ID: $id" }
    else { Add-Fail "Product detail contains requested ID" "ID not found in response." }
} else { Add-Fail "Gateway product detail" "Product list unavailable or first item has no id." }

Write-Host "========== ANGULAR SSR / PUBLIC IIS REGRESSION ==========" -ForegroundColor Cyan
Add-Skip "Frontend SSR healthz" "SSR deployment is validated by public homepage and product-route rendering below; no healthz contract is assumed."
$homepage = Test-Get "Public HTTPS homepage" ($PublicBaseUrl + "/")
if ($null -ne $homepage) {
    if ([string]$homepage -match "Classic Oxford Shirt") { Add-Pass "Homepage SSR seeded product" "Classic Oxford Shirt found in HTML" }
    else { Add-Fail "Homepage SSR seeded product" "Expected seeded product missing from HTML." }
}
if ($hasProducts -and $null -ne $productItems[0].id) {
    $id = "$($productItems[0].id)"
    $html = Test-Get "Public SSR product route" ($PublicBaseUrl + "/products/" + [uri]::EscapeDataString($id))
    if ($null -ne $html) {
        if ([string]$html -match [regex]::Escape($id)) { Add-Pass "SSR product page contains selected ID" $id }
        else { Add-Fail "SSR product page contains selected ID" "Selected product ID missing." }
    }
}

Write-Host "========== ANGULAR STATIC ASSET REGRESSION ==========" -ForegroundColor Cyan

$loginPageUrl = $PublicBaseUrl.TrimEnd("/") + "/auth/login/"
try {
    $loginPage = Invoke-WebRequest -Uri $loginPageUrl -UseBasicParsing -TimeoutSec 20 -ErrorAction Stop
    $loginHtml = [string]$loginPage.Content

    $baseMatch = [regex]::Match($loginHtml, '<base[^>]+href=["'']([^"'']+)["'']', [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
    $assetBaseUri = if ($baseMatch.Success) {
        [uri]::new([uri]$loginPageUrl, $baseMatch.Groups[1].Value)
    } else {
        [uri]$loginPageUrl
    }

    $assetMatches = [regex]::Matches(
        $loginHtml,
        '(?:src|href)=["'']([^"'']+\.(?:js|css)(?:\?[^"'']*)?)["'']',
        [System.Text.RegularExpressions.RegexOptions]::IgnoreCase
    )

    $assetPaths = @(
        $assetMatches |
        ForEach-Object { $_.Groups[1].Value } |
        Select-Object -Unique
    )

    if ($assetPaths.Count -eq 0) {
        Add-Fail "Login page exposes static assets" "No JS/CSS references found in SSR HTML."
    } else {
        foreach ($assetPath in $assetPaths) {
            $assetUri = [uri]::new($assetBaseUri, $assetPath)

            if ($assetUri.Host -ne ([uri]$loginPageUrl).Host) {
                Add-Skip "Static asset $($assetUri.AbsolutePath)" "External asset; not validated by this IIS test."
                continue
            }

            try {
                $assetResponse = Invoke-WebRequest -Uri $assetUri.AbsoluteUri -UseBasicParsing -TimeoutSec 15 -ErrorAction Stop
                $assetStatus = [int]$assetResponse.StatusCode
                $contentType = [string]$assetResponse.Headers["Content-Type"]

                $isCss = $assetUri.AbsolutePath -match '\.css$'
                $validType = if ($isCss) {
                    $contentType -match 'text/css'
                } else {
                    $contentType -match 'javascript|ecmascript'
                }

                if ($assetStatus -eq 200 -and $validType) {
                    Add-Pass "Static asset $($assetUri.AbsolutePath)" "HTTP 200; $contentType"
                } else {
                    Add-Fail "Static asset $($assetUri.AbsolutePath)" "HTTP $assetStatus; unexpected Content-Type: $contentType"
                }
            } catch {
                Add-Fail "Static asset $($assetUri.AbsolutePath)" $_.Exception.GetBaseException().Message
            }
        }
    }
} catch {
    Add-Fail "Login page static asset discovery" $_.Exception.GetBaseException().Message
}
Write-Host "========== AUTHENTICATED FORWARDING (OPTIONAL CREDENTIALS) ==========" -ForegroundColor Cyan
$username = [Environment]::GetEnvironmentVariable("NEXORA_TEST_USERNAME")
$password = [Environment]::GetEnvironmentVariable("NEXORA_TEST_PASSWORD")
if ([string]::IsNullOrWhiteSpace($username) -or [string]::IsNullOrWhiteSpace($password)) {
    Add-Skip "Valid JWT issuance and authenticated forwarding" "Set NEXORA_TEST_USERNAME and NEXORA_TEST_PASSWORD for a verified, active test account."
} else {
    try {
        $loginBody = @{ Username=$username; Password=$password } | ConvertTo-Json -Compress
        $login = Invoke-RestMethod -Uri ($PublicBaseUrl + "/api/v1/auth/login") -Method Post -ContentType "application/json" -Body $loginBody -TimeoutSec 20 -ErrorAction Stop
        $accessToken = $login.AccessToken
        if ([string]::IsNullOrWhiteSpace($accessToken)) { throw "Login response did not contain AccessToken." }
        Add-Pass "AuthService issues access token through Gateway" "AccessToken received; token value withheld."
        $headers = @{ Authorization = "Bearer $accessToken" }
        $authenticatedUserId = [string]$login.User.Id
        if ([string]::IsNullOrWhiteSpace($authenticatedUserId)) {
            Add-Fail "Authenticated profile identity" "Login response did not contain User.Id."
        } else {
            try {
                $profile = Invoke-RestMethod -Uri ($PublicBaseUrl + "/api/v1/profile") -Method Get -Headers $headers -TimeoutSec 20 -ErrorAction Stop
                $profileJson = $profile | ConvertTo-Json -Depth 20 -Compress
                if ($profileJson.Contains($authenticatedUserId)) {
                    Add-Pass "Authenticated admin profile retrieval" "HTTP 200; profile contains authenticated user ID $authenticatedUserId."
                } else {
                    Add-Fail "Authenticated admin profile retrieval" "HTTP 200 but profile did not contain authenticated user ID $authenticatedUserId."
                }
            } catch {
                $profileStatus = -1
                if ($_.Exception.Response) { try { $profileStatus = [int]$_.Exception.Response.StatusCode } catch {} }
                Add-Fail "Authenticated admin profile retrieval" "Expected HTTP 200 and matching user ID; received HTTP $profileStatus. $($_.Exception.GetBaseException().Message)"
            }
        }
        $status = Get-HttpStatus ($PublicBaseUrl + "/api/v1/admin/products-page") "GET" $headers
        if ($status -ge 200 -and $status -lt 500 -and $status -ne 401) { Add-Pass "Authenticated admin route forwarding" "HTTP $status; request passed Gateway authentication." }
        else { Add-Fail "Authenticated admin route forwarding" "Expected a downstream response after authentication; received HTTP $status. $script:LastHttpError" }
    } catch { Add-Fail "Valid JWT issuance and authenticated forwarding" $_.Exception.Message }
    finally { $loginBody=$null; $login=$null; $accessToken=$null; $password=$null }
}

Write-Host "========== CONSOLIDATED TEST SUMMARY ==========" -ForegroundColor Cyan
$script:Results | Format-Table -AutoSize
$passed = @($script:Results | Where-Object Result -eq "PASS").Count
$failed = @($script:Results | Where-Object Result -eq "FAIL").Count
$skipped = @($script:Results | Where-Object Result -eq "SKIP").Count
Write-Host ("Passed: {0} | Failed: {1} | Skipped: {2} | Total: {3}" -f $passed,$failed,$skipped,$script:Results.Count)
if ($failed -gt 0) { exit 1 }
Write-Host "IIS integration and regression stages completed without failures." -ForegroundColor Green
exit 0
