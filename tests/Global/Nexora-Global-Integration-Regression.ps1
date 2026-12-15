[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidateSet("Docker","Kubernetes","CI","Custom")]
    [string]$Environment,
    [Parameter(Mandatory=$true)]
    [uri]$BaseUrl,
    [uri]$GatewayHealthUrl = $null,
    [switch]$SkipFrontend
)
$ErrorActionPreference = "Stop"
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$results = New-Object System.Collections.Generic.List[object]

function Add-Result {
    param([string]$Name,[string]$Status,[string]$Detail)
    $results.Add([pscustomobject]@{Environment=$Environment;Stage="INTEGRATION/REGRESSION";Result=$Status;Test=$Name;Detail=$Detail}) | Out-Null
}
function Invoke-Check {
    param([string]$Name,[string]$Uri,[string]$Method="GET",[int[]]$ExpectedStatus=@(200),[hashtable]$Headers=$null)
    try {
        $response = Invoke-WebRequest -Uri $Uri -Method $Method -Headers $Headers -UseBasicParsing -TimeoutSec 25 -ErrorAction Stop
        $status = [int]$response.StatusCode
        if ($ExpectedStatus -contains $status) {
            Add-Result $Name "PASS" "HTTP $status"
            return $response
        }
        Add-Result $Name "FAIL" "Expected HTTP $($ExpectedStatus -join ','); received HTTP $status"
        return $null
    } catch {
        $status = -1
        if ($_.Exception.Response) { try { $status = [int]$_.Exception.Response.StatusCode } catch {} }
        if ($ExpectedStatus -contains $status) {
            Add-Result $Name "PASS" "HTTP $status"
            return $_.Exception.Response
        }
        Add-Result $Name "FAIL" "Expected HTTP $($ExpectedStatus -join ','); received $status. $($_.Exception.GetBaseException().Message)"
        return $null
    }
}
function Get-BodyText($Response) {
    if ($null -eq $Response) { return "" }
    try { return [string]$Response.Content } catch { return "" }
}

Write-Host "========== NEXORA GLOBAL $Environment INTEGRATION / REGRESSION ==========" -ForegroundColor Cyan
if ($null -eq $GatewayHealthUrl) { $GatewayHealthUrl = [uri]::new($BaseUrl, "/health/live") }
Invoke-Check "Gateway liveness" $GatewayHealthUrl.AbsoluteUri | Out-Null

$productsResponse = Invoke-Check "Public products endpoint" ([uri]::new($BaseUrl,"/api/v1/products").AbsoluteUri)
$products = $null
if ($null -ne $productsResponse) {
    try { $products = (Get-BodyText $productsResponse) | ConvertFrom-Json -ErrorAction Stop } catch {
        Add-Result "Products response JSON contract" "FAIL" "Response is not valid JSON: $($_.Exception.Message)"
    }
}
$productItems = @()
if ($null -ne $products -and $null -ne $products.data -and $null -ne $products.data.result) {
    $productItems = @($products.data.result)
}
if ($productItems.Count -gt 0) {
    Add-Result "Products response contains items" "PASS" "Count=$($productItems.Count)"
    $first = $productItems[0]
    if ($null -ne $first.id -and -not [string]::IsNullOrWhiteSpace([string]$first.id)) {
        Add-Result "Product list contract includes ID" "PASS" "Product ID present"
        $id = [uri]::EscapeDataString([string]$first.id)
        $detailResponse = Invoke-Check "Product detail endpoint" ([uri]::new($BaseUrl,"/api/v1/products/$id").AbsoluteUri)
        if ($null -ne $detailResponse) {
            $detailText = Get-BodyText $detailResponse
            if ($detailText.Contains([string]$first.id)) { Add-Result "Product detail contract matches requested ID" "PASS" "Requested product ID returned" }
            else { Add-Result "Product detail contract matches requested ID" "FAIL" "Requested ID not found in response" }
        }
    } else { Add-Result "Product list contract includes ID" "FAIL" "First product has no ID" }
} else {
    Add-Result "Products response contains items" "FAIL" "Expected data.result to contain at least one product"
}

$categoriesResponse = Invoke-Check "Public categories endpoint" ([uri]::new($BaseUrl,"/api/v1/categories/dropdown").AbsoluteUri)
if ($null -ne $categoriesResponse) {
    try {
        $null = (Get-BodyText $categoriesResponse) | ConvertFrom-Json -ErrorAction Stop
        Add-Result "Categories response JSON contract" "PASS" "Valid JSON"
    } catch { Add-Result "Categories response JSON contract" "FAIL" "Invalid JSON: $($_.Exception.Message)" }
}

Invoke-Check "Protected profile rejects anonymous request" ([uri]::new($BaseUrl,"/api/v1/profile").AbsoluteUri) "GET" @(401) | Out-Null

if ($SkipFrontend) {
    Add-Result "Frontend SSR checks" "SKIP" "SkipFrontend was requested for an API-only target."
} else {
    $homeResponse = Invoke-Check "Frontend homepage" ([uri]::new($BaseUrl,"/").AbsoluteUri)
    if ($null -ne $homeResponse) {
        $html = Get-BodyText $homeResponse
        if ($html -match "<html|<!doctype") { Add-Result "Frontend returns HTML document" "PASS" "HTML document detected" }
        else { Add-Result "Frontend returns HTML document" "FAIL" "Response did not contain an HTML document" }
    }
    if ($productItems.Count -gt 0 -and $null -ne $productItems[0].id) {
        $id = [uri]::EscapeDataString([string]$productItems[0].id)
        $page = Invoke-Check "Frontend product route" ([uri]::new($BaseUrl,"/products/$id").AbsoluteUri)
        if ($null -ne $page) {
            $html = Get-BodyText $page
            if ($html.Contains([string]$productItems[0].id)) { Add-Result "SSR product route renders requested product" "PASS" "Product ID present in HTML" }
            else { Add-Result "SSR product route renders requested product" "FAIL" "Product ID missing from HTML" }
        }
    }
}

Write-Host "========== $Environment TEST RESULTS ==========" -ForegroundColor Cyan
$results | Format-Table -AutoSize
$passed = @($results | Where-Object Result -eq "PASS").Count
$failed = @($results | Where-Object Result -eq "FAIL").Count
Write-Host ("{0}: Passed={1}; Failed={2}; Total={3}" -f $Environment,$passed,$failed,$results.Count)
if ($failed -gt 0) { exit 1 }
exit 0
