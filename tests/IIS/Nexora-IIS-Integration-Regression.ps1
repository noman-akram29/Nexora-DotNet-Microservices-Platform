[CmdletBinding()]
param(
    [string]$PublicBaseUrl = "https://nexora.local",
    [string]$FrontendBaseUrl = "http://127.0.0.1:8101",
    [switch]$SkipReadiness
)
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$script:Results = New-Object System.Collections.Generic.List[object]

function Add-Result {
    param([string]$Name, [bool]$Passed, [string]$Detail)
    $script:Results.Add([pscustomobject]@{
        Result = $(if ($Passed) { "PASS" } else { "FAIL" })
        Test = $Name
        Detail = $Detail
    }) | Out-Null
}
function Test-Get {
    param([string]$Name, [string]$Uri, [switch]$AsJson)
    try {
        $r = Invoke-WebRequest -Uri $Uri -Method Get -UseBasicParsing -TimeoutSec 20
        $ok = ([int]$r.StatusCode -eq 200)
        Add-Result $Name $ok ("HTTP {0}: {1}" -f [int]$r.StatusCode, $Uri)
        if ($ok -and $AsJson) { return ($r.Content | ConvertFrom-Json) }
        if ($ok) { return $r.Content }
    } catch { Add-Result $Name $false $_.Exception.Message }
    return $null
}

Write-Host "========== DIRECT IIS SERVICE LIVENESS ==========" -ForegroundColor Cyan
$services = @(
    @{ Name = "AuthService"; Port = 8091 },
    @{ Name = "CustomerService"; Port = 8092 },
    @{ Name = "ProductService"; Port = 8093 },
    @{ Name = "OrderService"; Port = 8094 },
    @{ Name = "PaymentService"; Port = 8095 },
    @{ Name = "NotificationService"; Port = 8096 },
    @{ Name = "AggregatorService"; Port = 8097 },
    @{ Name = "ReportService"; Port = 8098 }
)
foreach ($s in $services) {
    $base = "http://127.0.0.1:$($s.Port)"
    Test-Get ($s.Name + " liveness") ($base + "/health/live") | Out-Null
    if (-not $SkipReadiness) {
        Test-Get ($s.Name + " readiness") ($base + "/health/ready") | Out-Null
    }
}

Write-Host "========== API GATEWAY / API REGRESSION ==========" -ForegroundColor Cyan
Test-Get "ApiGateway health" "http://127.0.0.1:8099/health/live" | Out-Null
$products = Test-Get "Gateway products endpoint" ($PublicBaseUrl + "/api/v1/products") -AsJson
$productItems = $null
if ($null -ne $products -and $null -ne $products.data -and $null -ne $products.data.result) {
    $productItems = @($products.data.result)
}
$hasProducts = ($null -ne $productItems -and $productItems.Count -gt 0)
Add-Result "Products response has data.result items" $hasProducts "Expected at least one product in the API envelope."

Test-Get "Gateway categories dropdown" ($PublicBaseUrl + "/api/v1/categories/dropdown") -AsJson | Out-Null
if ($hasProducts) {
    $id = $productItems[0].id
    if ($null -ne $id) {
        $detail = Test-Get "Gateway product detail" ($PublicBaseUrl + "/api/v1/products/" + [uri]::EscapeDataString("$id")) -AsJson
        $detailJson = if ($null -ne $detail) { $detail | ConvertTo-Json -Depth 20 -Compress } else { "" }
        Add-Result "Product detail contains requested ID" ($detailJson.Contains("$id")) "Checked returned JSON for the selected product ID."
    } else {
        Add-Result "Gateway product detail" $false "Product list item has no id field."
    }
} else {
    Add-Result "Gateway product detail" $false "Not run because product list was unavailable."
}

Write-Host "========== ANGULAR SSR / PUBLIC IIS ==========" -ForegroundColor Cyan
Test-Get "Frontend SSR healthz" ($FrontendBaseUrl + "/healthz") | Out-Null
$homepageContent = Test-Get "Public HTTPS homepage" ($PublicBaseUrl + "/")
if ($null -ne $homepageContent) {
    Add-Result "Homepage contains server-rendered seeded product" ([string]$homepageContent -match "Classic Oxford Shirt") "Expected known seeded product text in HTML."
}
if ($hasProducts -and $null -ne $productItems[0].id) {
    $id = "$($productItems[0].id)"
    $html = Test-Get "Public SSR product route" ($PublicBaseUrl + "/products/" + [uri]::EscapeDataString($id))
    if ($null -ne $html) {
        Add-Result "SSR product page contains selected product ID" ([string]$html -match [regex]::Escape($id)) "Checked rendered HTML for product ID."
    }
}

Write-Host "========== TEST SUMMARY ==========" -ForegroundColor Cyan
$script:Results | Format-Table -AutoSize
$passed = @($script:Results | Where-Object { $_.Result -eq "PASS" }).Count
$failed = @($script:Results | Where-Object { $_.Result -eq "FAIL" }).Count
Write-Host ("Passed: {0} | Failed: {1}" -f $passed, $failed)
if ($failed -gt 0) { exit 1 }
exit 0
