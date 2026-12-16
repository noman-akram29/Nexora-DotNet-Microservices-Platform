#requires -Version 5.1
<#
Nexora end-to-end order lifecycle test.
- Reads NEXORA_ADMIN_EMAIL / NEXORA_ADMIN_PASSWORD and service settings from repository .env.
- Creates a unique runtime USER through the public registration API.
- Retrieves its registration OTP from Mailpit, verifies email, and logs in as that user.
- Creates two orders as the runtime user; admin performs status transitions.
- Verifies OrderService profile, CustomerService customer, inventory ledger, payment and reporting.
- Does not prompt for credentials, mutate existing orders, purge queues, or reset databases.
#>
[CmdletBinding()]
param(
    [string]$BaseUrl,
    [string]$ProductId,
    [int]$Quantity = 1,
    [int]$TimeoutSeconds = 120,
    [string]$PostgresContainer = "nexora-postgres",
    [string]$MailpitUrl = "http://127.0.0.1:8025"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version 2
$script:Passed = 0
$script:Failed = 0
$script:CreatedOrderIds = [System.Collections.Generic.List[string]]::new()
$script:BaseUrl = $BaseUrl
$script:AdminToken = $null
$script:GuestToken = $null
$script:GuestEmail = $null
$script:GuestId = $null
$script:PgContainer = $PostgresContainer
$script:Timeout = $TimeoutSeconds

function Write-Check {
    param([string]$Name, [bool]$Condition, [string]$Evidence = "")
    if ($Condition) { $script:Passed++; Write-Host "[PASS] $Name $Evidence" -ForegroundColor Green }
    else { $script:Failed++; Write-Host "[FAIL] $Name $Evidence" -ForegroundColor Red }
}
function Find-RepoRoot {
    param([string]$Start)
    $d = Get-Item -LiteralPath $Start
    while ($null -ne $d) {
        if (Test-Path -LiteralPath (Join-Path $d.FullName ".env")) { return $d.FullName }
        $d = $d.Parent
    }
    $cwd = Get-Item -LiteralPath (Get-Location).Path
    while ($null -ne $cwd) {
        if (Test-Path -LiteralPath (Join-Path $cwd.FullName ".env")) { return $cwd.FullName }
        $cwd = $cwd.Parent
    }
    throw "Could not locate repository .env. Save this script under the repository (recommended: tests\Invoke-Nexora-OrderLifecycle-E2E.ps1) or run it from the repository root."
}
function Read-DotEnv {
    param([string]$Path)
    $map = @{}
    foreach ($line in Get-Content -LiteralPath $Path) {
        $s = $line.Trim()
        if (-not $s -or $s.StartsWith("#")) { continue }
        if ($s -match '^\s*export\s+') { $s = $s -replace '^\s*export\s+', '' }
        if ($s -match '^([A-Za-z_][A-Za-z0-9_]*)=(.*)$') {
            $key = $Matches[1]; $value = $Matches[2].Trim()
            if (($value.StartsWith('"') -and $value.EndsWith('"')) -or ($value.StartsWith("'") -and $value.EndsWith("'"))) {
                $value = $value.Substring(1, $value.Length - 2)
            } else {
                $value = ($value -replace '\s+#.*$', '').Trim()
            }
            $map[$key] = $value
        }
    }
    return $map
}
function Get-Prop {
    param($Object, [string[]]$Names)
    if ($null -eq $Object) { return $null }
    foreach ($n in $Names) {
        $p = $Object.PSObject.Properties | Where-Object { $_.Name -ieq $n } | Select-Object -First 1
        if ($p) { return $p.Value }
    }
    return $null
}
function Unwrap {
    param($Value)
    $v = $Value
    for ($i=0; $i -lt 5; $i++) {
        $next = Get-Prop $v @("data","Data")
        if ($null -eq $next) { break }
        $v = $next
    }
    return $v
}
function Invoke-Http {
    param([string]$Method, [string]$Path, $Body = $null, [string]$Token = $null, [string]$UrlBase = $null)
    if (-not $UrlBase) { $UrlBase = $script:BaseUrl }
    $h = @{}
    if ($Token) { $h.Authorization = "Bearer $Token" }
    $a = @{ Uri = $UrlBase.TrimEnd("/") + $Path; Method = $Method; Headers = $h; TimeoutSec = 30; ErrorAction = "Stop" }
    if ($null -ne $Body) {
        $a.ContentType = "application/json"
        if ($Body -is [string]) { $a.Body = $Body } else { $a.Body = ConvertTo-Json -InputObject $Body -Depth 20 -Compress }
    }
    try { return Invoke-RestMethod @a }
    catch {
        $detail = $_.Exception.Message
        if ($_.ErrorDetails -and $_.ErrorDetails.Message) { $detail += " | " + $_.ErrorDetails.Message }
        throw "$Method $($a.Uri) failed: $detail"
    }
}
function Get-Token {
    param($LoginResponse)
    $d = Unwrap $LoginResponse
    $t = Get-Prop $d @("AccessToken","accessToken","access_token","Token","token")
    if (-not $t) { throw "Login response did not contain an access token." }
    return [string]$t
}
function Invoke-Sql {
    param([string]$Database, [string]$Sql)
    $out = $Sql | docker exec -i $script:PgContainer psql -U postgres -d $Database -X -A -t -v ON_ERROR_STOP=1 2>&1
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL query failed ($Database): $($out -join "`n")" }
    return (($out -join "`n").Trim())
}
function Wait-Sql {
    param([string]$Database, [string]$Sql, [string]$Expected, [string]$What)
    $until = (Get-Date).AddSeconds($script:Timeout)
    $last = ""
    do {
        $last = Invoke-Sql $Database $Sql
        if ($last -eq $Expected) { return $last }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $until)
    throw "Timeout waiting for $What. Expected '$Expected'; last value '$last'."
}
function Wait-OrderStatus {
    param([string]$Id, [string]$Expected)
    [void](Wait-Sql "order_db" "SELECT ""Status""::text FROM ""Orders"" WHERE ""Id""='$Id';" $Expected "order $Id status $Expected")
}
function Get-MailpitOtp {
    param([string]$Email)
    $until = (Get-Date).AddSeconds($script:Timeout)
    do {
        try {
            $list = Invoke-RestMethod -Uri ($script:MailpitUrl.TrimEnd("/") + "/api/v1/messages?limit=50") -TimeoutSec 10
            $items = Get-Prop $list @("messages","Messages")
            foreach ($m in @($items)) {
                $id = Get-Prop $m @("ID","Id","id")
                if (-not $id) { continue }
                $detail = Invoke-RestMethod -Uri ($script:MailpitUrl.TrimEnd("/") + "/api/v1/message/$id") -TimeoutSec 10
                $json = ConvertTo-Json -InputObject $detail -Depth 15 -Compress
                if ($json -notmatch [regex]::Escape($Email)) { continue }
                $body = ([string](Get-Prop $detail @("Text","text"))) + "`n" +
                        ([string](Get-Prop $detail @("HTML","html"))) + "`n" + $json
                $match = [regex]::Match($body, '(?<!\d)\d{6}(?!\d)')
                if ($match.Success) { return $match.Value }
            }
        } catch { }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $until)
    throw "Could not retrieve the six-digit registration OTP for $Email from Mailpit. Confirm NotificationService -> Mailpit delivery."
}
function New-Order {
    param([string]$Label)
    $body = @{
        CustomerName = "Nexora E2E $Label"
        CustomerPhone = "03001234567"
        ShippingAddress = "Automated Nexora E2E Test Address"
        PaymentMethod = 0
        ShippingFee = 0
        Note = "Automated order lifecycle test [$Label] $(Get-Date -Format o)"
        Items = @(@{ ProductId = [Guid]$script:ProductId; ProductName = $script:ProductName; Quantity = $script:Quantity; UnitPrice = $script:UnitPrice })
    }
    $raw = Invoke-Http "POST" "/api/v1/orders" $body $script:GuestToken
    $o = Unwrap $raw
    $id = Get-Prop $o @("Id","id","OrderId","orderId")
    if (-not $id) { throw "Create-order response has no order ID: $(ConvertTo-Json $raw -Depth 12 -Compress)" }
    $id = [string]$id
    $script:CreatedOrderIds.Add($id)
    Write-Host "Created $Label order: $id" -ForegroundColor Cyan
    return $id
}
function Set-OrderStatus {
    param([string]$Id, [int]$Status)
    [void](Invoke-Http "PUT" "/api/v1/orders/$Id/status" $Status $script:AdminToken)
}
function Get-ApiByOrder {
    param([string]$OrderId)
    $r = Invoke-Http "GET" "/api/v1/payments/by-order/$OrderId" $null $script:AdminToken
    return (Unwrap $r)
}

try {
    Write-Host "`n========== NEXORA AUTOMATED ORDER LIFECYCLE E2E ==========" -ForegroundColor Cyan
    $root = Find-RepoRoot $PSScriptRoot
    $envPath = Join-Path $root ".env"
    $envMap = Read-DotEnv $envPath
    if (-not $script:BaseUrl) {
        $edgePort = if ($envMap.ContainsKey("EDGE_PORT") -and $envMap.EDGE_PORT) { $envMap.EDGE_PORT } else { "8088" }
        $script:BaseUrl = "http://127.0.0.1:$edgePort"
    }
    $adminEmail = $envMap.NEXORA_ADMIN_EMAIL
    $adminPassword = $envMap.NEXORA_ADMIN_PASSWORD
    if ([string]::IsNullOrWhiteSpace($adminEmail) -or [string]::IsNullOrWhiteSpace($adminPassword) -or $adminPassword -eq "change_me") {
        throw ".env must contain valid NEXORA_ADMIN_EMAIL and NEXORA_ADMIN_PASSWORD values (not the example placeholder)."
    }
    if ($Quantity -lt 1) { throw "Quantity must be at least 1." }

    Write-Host "Repository: $root"
    Write-Host "API: $script:BaseUrl"
    Write-Host "Credentials: loaded from .env (not displayed)"
    $null = docker inspect $script:PgContainer 2>$null
    if ($LASTEXITCODE -ne 0) { throw "PostgreSQL container '$script:PgContainer' not found." }
    $pgHealth = docker inspect --format '{{.State.Health.Status}}' $script:PgContainer 2>$null
    if ($pgHealth -ne "healthy") { throw "PostgreSQL container is not healthy: $pgHealth" }
    Write-Check "PostgreSQL container healthy" $true

    # Admin account is only used for privileged status transitions and payment confirmation.
    $adminLogin = Invoke-Http "POST" "/api/v1/auth/login" @{ Username=$adminEmail; Password=$adminPassword } $null
    $script:AdminToken = Get-Token $adminLogin
    [void](Invoke-Http "GET" "/api/v1/orders?pageNumber=1&pageSize=1" $null $script:AdminToken)
    Write-Check "Admin login and order-management authorization" $true

    # Register a fresh USER so both CustomerService and OrderService receive UserRegisteredEvent.
    $suffix = ([Guid]::NewGuid().ToString("N").Substring(0,12))
    $script:GuestEmail = "nexora.e2e.$suffix@example.test"
    $guestUsername = "e2e_$suffix"
    $guestPassword = ([Guid]::NewGuid().ToString("N") + "Aa1!")
    $register = Invoke-Http "POST" "/api/v1/auth/register" @{ Username=$guestUsername; Email=$script:GuestEmail; Password=$guestPassword } $null
    $regData = Unwrap $register
    $script:GuestId = [string](Get-Prop $regData @("Id","id"))
    Write-Check "Runtime guest registration accepted" ($null -ne $script:GuestId -and $script:GuestId.Length -gt 0) "UserId=$script:GuestId"

    $otp = Get-MailpitOtp $script:GuestEmail
    [void](Invoke-Http "POST" "/api/v1/auth/verify-email" @{ Email=$script:GuestEmail; OtpCode=$otp } $null)
    Write-Check "Runtime guest email verification" $true

    $guestLogin = Invoke-Http "POST" "/api/v1/auth/login" @{ Username=$script:GuestEmail; Password=$guestPassword } $null
    $script:GuestToken = Get-Token $guestLogin
    Write-Check "Runtime guest authentication" $true "Token acquired (not displayed)"

    # Wait for event-driven projections created from UserRegisteredEvent.
    [void](Wait-Sql "order_db" "SELECT COUNT(*)::text FROM ""CustomerProfiles"" WHERE ""Id""='$script:GuestId';" "1" "OrderService CustomerProfiles projection")
    Write-Check "OrderService customer profile provisioned by event" $true
    [void](Wait-Sql "customer_db" "SELECT COUNT(*)::text FROM ""Customers"" WHERE ""Id""='$script:GuestId';" "1" "CustomerService customer projection")
    Write-Check "CustomerService customer provisioned by event" $true

    # Pick an existing active product with enough stock; price and name come from ProductService API.
    if (-not $script:ProductId) {
        $candidateSql = @'
SELECT "Id"::text
FROM "Products"
WHERE "IsDeleted"=false AND "Status"=0 AND "StockQuantity">=$($Quantity*2)
ORDER BY "StockQuantity" DESC, "Name"
LIMIT 1;
'@
        $candidateSql = $candidateSql.Replace('$($Quantity*2)', [string]($Quantity*2))
        $script:ProductId = Invoke-Sql "product_db" $candidateSql
    }
    $parsedProduct = [Guid]::Empty
    if (-not [Guid]::TryParse([string]$script:ProductId, [ref]$parsedProduct)) {
        throw "No active product with sufficient stock was found in product_db. Pass -ProductId with a valid product GUID."
    }
    $script:ProductId = [string]$script:ProductId
    $productRaw = Invoke-Http "GET" "/api/v1/products/$script:ProductId" $null $script:GuestToken
    $product = Unwrap $productRaw
    $script:ProductName = [string](Get-Prop $product @("Name","name"))
    $script:UnitPrice = [decimal](Get-Prop $product @("Price","price"))
    if (-not $script:ProductName -or $script:UnitPrice -lt 0) { throw "Product API did not return valid product name/price." }
    $initialStock = [int](Invoke-Sql "product_db" "SELECT ""StockQuantity""::text FROM ""Products"" WHERE ""Id""='$script:ProductId';")
    if ($initialStock -lt ($Quantity*2)) { throw "Product stock is insufficient for two orders. Stock=$initialStock; required=$($Quantity*2)." }
    Write-Host "Product: $script:ProductName | ID: $script:ProductId | stock: $initialStock | unit price: $script:UnitPrice"

    $baselineSale = [int](Invoke-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ProductId""='$script:ProductId' AND ""Type""=1;")
    $baselineReturn = [int](Invoke-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ProductId""='$script:ProductId' AND ""Type""=2;")
    $baselineProcessed = [int](Invoke-Sql "report_db" 'SELECT COUNT(*)::text FROM "ProcessedOrders";')

    # Flow A: New -> Processing -> Cancelled. Stock must be deducted then restored.
    Write-Host "`n--- FLOW A: NEW -> PROCESSING -> CANCELLED ---" -ForegroundColor Cyan
    $cancelId = New-Order "CANCEL"
    Wait-OrderStatus $cancelId "0"
    Write-Check "Cancellation order persisted as New" $true "OrderId=$cancelId"
    Set-OrderStatus $cancelId 1
    Wait-OrderStatus $cancelId "1"
    [void](Wait-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ReferenceOrderId""='$cancelId' AND ""ProductId""='$script:ProductId' AND ""Type""=1 AND ""Quantity""=$Quantity;" "1" "SaleOut inventory movement")
    $stockDuringCancel = [int](Invoke-Sql "product_db" "SELECT ""StockQuantity""::text FROM ""Products"" WHERE ""Id""='$script:ProductId';")
    Write-Check "Processing generated one SaleOut and deducted stock" ($stockDuringCancel -eq ($initialStock-$Quantity)) "Stock=$stockDuringCancel"
    Set-OrderStatus $cancelId 4
    Wait-OrderStatus $cancelId "4"
    [void](Wait-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ReferenceOrderId""='$cancelId' AND ""ProductId""='$script:ProductId' AND ""Type""=2 AND ""Quantity""=$Quantity;" "1" "ReturnIn inventory movement")
    $stockRestored = [int](Invoke-Sql "product_db" "SELECT ""StockQuantity""::text FROM ""Products"" WHERE ""Id""='$script:ProductId';")
    Write-Check "Cancellation generated one ReturnIn and restored stock" ($stockRestored -eq $initialStock) "Stock=$stockRestored"

    # Flow B: New -> Processing -> Completed. Stock remains deducted and reporting consumes completion.
    Write-Host "`n--- FLOW B: NEW -> PROCESSING -> COMPLETED ---" -ForegroundColor Cyan
    $completeId = New-Order "COMPLETE"
    Wait-OrderStatus $completeId "0"
    Write-Check "Completion order persisted as New" $true "OrderId=$completeId"
    Set-OrderStatus $completeId 1
    Wait-OrderStatus $completeId "1"
    [void](Wait-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ReferenceOrderId""='$completeId' AND ""ProductId""='$script:ProductId' AND ""Type""=1 AND ""Quantity""=$Quantity;" "1" "completion SaleOut movement")
    Set-OrderStatus $completeId 3
    Wait-OrderStatus $completeId "3"
    [void](Wait-Sql "report_db" "SELECT COUNT(*)::text FROM ""ProcessedOrders"" WHERE ""OrderId""='$completeId';" "1" "reporting ProcessedOrders record")
    $processedDelta = [int](Invoke-Sql "report_db" 'SELECT COUNT(*)::text FROM "ProcessedOrders";') - $baselineProcessed
    Write-Check "Completed order consumed by ReportService" ($processedDelta -eq 1) "ProcessedOrders delta=$processedDelta"

    $saleDelta = [int](Invoke-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ProductId""='$script:ProductId' AND ""Type""=1;") - $baselineSale
    $returnDelta = [int](Invoke-Sql "product_db" "SELECT COUNT(*)::text FROM ""InventoryTransactions"" WHERE ""ProductId""='$script:ProductId' AND ""Type""=2;") - $baselineReturn
    Write-Check "Exactly two SaleOut ledger entries" ($saleDelta -eq 2) "Delta=$saleDelta"
    Write-Check "Exactly one ReturnIn ledger entry" ($returnDelta -eq 1) "Delta=$returnDelta"
    $finalStock = [int](Invoke-Sql "product_db" "SELECT ""StockQuantity""::text FROM ""Products"" WHERE ""Id""='$script:ProductId';")
    Write-Check "Net inventory equals initial stock minus completed quantity" ($finalStock -eq ($initialStock-$Quantity)) "Initial=$initialStock; final=$finalStock"

    # Verify payment event projection and perform admin confirmation for COD.
    $payment = $null
    $untilPayment = (Get-Date).AddSeconds($script:Timeout)
    do {
        try { $payment = Get-ApiByOrder $completeId; if ($payment) { break } } catch { }
        Start-Sleep -Seconds 2
    } while ((Get-Date) -lt $untilPayment)
    $paymentId = Get-Prop $payment @("Id","id","PaymentId","paymentId")
    Write-Check "PaymentService created payment for completed order" ($null -ne $paymentId) $(if ($paymentId) { "PaymentId=$paymentId" } else { "No payment record returned" })
    if ($paymentId) {
        [void](Invoke-Http "PUT" "/api/v1/payments/$paymentId/confirm" $null $script:AdminToken)
        Write-Check "Admin confirmed manual COD payment" $true
    }

    # Verify customer spend projection after completion.
    [void](Wait-Sql "customer_db" "SELECT COUNT(*)::text FROM ""CustomerOrderSpends"" WHERE ""OrderId""='$completeId' AND ""IsCompleted""=true AND ""IsCancelled""=false;" "1" "CustomerService completed-order spend ledger")
    Write-Check "CustomerService recorded completed order spend" $true

    # Read-back API and database evidence for both terminal states.
    $cancelRead = Unwrap (Invoke-Http "GET" "/api/v1/orders/$cancelId" $null $script:AdminToken)
    $completeRead = Unwrap (Invoke-Http "GET" "/api/v1/orders/$completeId" $null $script:AdminToken)
    Write-Check "Admin API read-back shows cancelled order" (([string](Get-Prop $cancelRead @("Status","status"))) -eq "Cancelled")
    Write-Check "Admin API read-back shows completed order" (([string](Get-Prop $completeRead @("Status","status"))) -eq "Completed")

    Write-Host "`n========== AUTOMATED RESULT ==========" -ForegroundColor Cyan
    Write-Host "Guest user: $script:GuestEmail"
    Write-Host "Cancelled order: $cancelId"
    Write-Host "Completed order: $completeId"
}
catch {
    Write-Host "`n[FATAL/WORKFLOW FAILURE] $($_.Exception.Message)" -ForegroundColor Red
    $script:Failed++
}
finally {
    Write-Host "`n========== CHECK SUMMARY ==========" -ForegroundColor Cyan
    Write-Host "Passed: $script:Passed"
    Write-Host "Failed: $script:Failed"
    if ($script:CreatedOrderIds.Count -gt 0) {
        Write-Host "Created orders (retained for audit):"
        $script:CreatedOrderIds | ForEach-Object { Write-Host " - $_" }
    }
    if ($script:Failed -eq 0 -and $script:Passed -gt 0) {
        Write-Host "NEXORA ORDER LIFECYCLE E2E: PASS" -ForegroundColor Green
    } else {
        Write-Host "NEXORA ORDER LIFECYCLE E2E: FAIL" -ForegroundColor Red
        exit 1
    }
}
