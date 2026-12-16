[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [guid]$CancelledOrderId,

    [Parameter(Mandatory=$true)]
    [guid]$CompletedOrderId,

    [Parameter(Mandatory=$true)]
    [guid]$ProductId,

    [string]$PostgresContainer = 'nexora-postgres'
)

$ErrorActionPreference = 'Stop'
$orderDb = 'order_db'
$productDb = 'product_db'
$reportDb = 'report_db'
$passed = 0
$failed = 0

function Invoke-PsqlScalar {
    param([string]$Database, [string]$Sql)

    $output = $Sql | docker exec -i $PostgresContainer psql `
        -U postgres -d $Database -X -A -t -v ON_ERROR_STOP=1 2>&1

    if ($LASTEXITCODE -ne 0) {
        throw "PostgreSQL query failed in $Database : $($output -join "`n")"
    }

    return (($output -join '').Trim())
}

function Assert-E2E {
    param([string]$Name, [bool]$Condition, [string]$Evidence)

    if ($Condition) {
        $script:passed++
        Write-Host "[PASS] $Name - $Evidence" -ForegroundColor Green
    }
    else {
        $script:failed++
        Write-Host "[FAIL] $Name - $Evidence" -ForegroundColor Red
    }
}

function Get-OrderItemMetrics {
    param([guid]$OrderId)

    $result = Invoke-PsqlScalar $orderDb @"
SELECT
    COUNT(*) || '|' ||
    COALESCE(SUM("Quantity"), 0) || '|' ||
    COALESCE(SUM("Quantity" * "UnitPrice"), 0)::numeric(18,2) || '|' ||
    COALESCE(SUM("Quantity" * "UnitCost"), 0)::numeric(18,2)
FROM "OrderItems"
WHERE "OrderId" = '$OrderId'
  AND "ProductId" = '$ProductId';
"@

    $parts = $result -split '\|'
    if ($parts.Count -ne 4) {
        throw "Unexpected order-item query result for $OrderId : $result"
    }

    return @{
        Count   = [int]$parts[0]
        Quantity = [int]$parts[1]
        Revenue = [decimal]::Parse($parts[2], [Globalization.CultureInfo]::InvariantCulture)
        Cost    = [decimal]::Parse($parts[3], [Globalization.CultureInfo]::InvariantCulture)
    }
}

Write-Host "`n========== DYNAMIC ORDER LIFECYCLE VERIFICATION ==========" -ForegroundColor Cyan
Write-Host "Cancelled order: $CancelledOrderId"
Write-Host "Completed order: $CompletedOrderId"
Write-Host "Product: $ProductId"

# Confirm both orders and their persisted items.
$cancelItem = Get-OrderItemMetrics $CancelledOrderId
$completeItem = Get-OrderItemMetrics $CompletedOrderId

$count = Invoke-PsqlScalar $orderDb @"
SELECT COUNT(*) FROM "Orders" WHERE "Id" = '$CancelledOrderId';
"@
Assert-E2E 'Cancellation order exists' ($count -eq '1') "Matches=$count"

Assert-E2E 'Cancellation order item persisted' `
    ($cancelItem.Count -eq 1 -and $cancelItem.Quantity -gt 0) `
    "Items=$($cancelItem.Count); quantity=$($cancelItem.Quantity); revenue=$($cancelItem.Revenue)"

$status = Invoke-PsqlScalar $orderDb @"
SELECT "Status" FROM "Orders" WHERE "Id" = '$CancelledOrderId';
"@
Assert-E2E 'Cancelled order final status' ($status -eq '4') "Expected=4; actual=$status"

$count = Invoke-PsqlScalar $orderDb @"
SELECT COUNT(*) FROM "Orders" WHERE "Id" = '$CompletedOrderId';
"@
Assert-E2E 'Completion order exists' ($count -eq '1') "Matches=$count"

Assert-E2E 'Completion order item persisted' `
    ($completeItem.Count -eq 1 -and $completeItem.Quantity -gt 0) `
    "Items=$($completeItem.Count); quantity=$($completeItem.Quantity); revenue=$($completeItem.Revenue); cost=$($completeItem.Cost)"

$status = Invoke-PsqlScalar $orderDb @"
SELECT "Status" FROM "Orders" WHERE "Id" = '$CompletedOrderId';
"@
Assert-E2E 'Completed order final status' ($status -eq '3') "Expected=3; actual=$status"

# Cancellation must produce one SaleOut and one matching ReturnIn.
$sale = Invoke-PsqlScalar $productDb @"
SELECT COUNT(*) || '|' || COALESCE(SUM("Quantity"),0)
FROM "InventoryTransactions"
WHERE "ReferenceOrderId" = '$CancelledOrderId'
  AND "ProductId" = '$ProductId'
  AND "Type" = 1;
"@
$saleParts = $sale -split '\|'
$saleValid = ($saleParts.Count -eq 2 -and [int]$saleParts[0] -eq 1 -and
              [int]$saleParts[1] -eq $cancelItem.Quantity)
Assert-E2E 'Cancellation inventory deduction' $saleValid `
    "SaleOut=$sale; expected quantity=$($cancelItem.Quantity)"

$return = Invoke-PsqlScalar $productDb @"
SELECT COUNT(*) || '|' || COALESCE(SUM("Quantity"),0)
FROM "InventoryTransactions"
WHERE "ReferenceOrderId" = '$CancelledOrderId'
  AND "ProductId" = '$ProductId'
  AND "Type" = 2;
"@
$returnParts = $return -split '\|'
$returnValid = ($returnParts.Count -eq 2 -and [int]$returnParts[0] -eq 1 -and
                [int]$returnParts[1] -eq $cancelItem.Quantity)
Assert-E2E 'Cancellation inventory restoration' $returnValid `
    "ReturnIn=$return; expected quantity=$($cancelItem.Quantity)"

$stockRestored = Invoke-PsqlScalar $productDb @"
SELECT CASE
  WHEN
    (SELECT COUNT(*) FROM "InventoryTransactions"
     WHERE "ReferenceOrderId" = '$CancelledOrderId'
       AND "ProductId" = '$ProductId' AND "Type" = 1) = 1
    AND
    (SELECT COUNT(*) FROM "InventoryTransactions"
     WHERE "ReferenceOrderId" = '$CancelledOrderId'
       AND "ProductId" = '$ProductId' AND "Type" = 2) = 1
  THEN
    ((SELECT "StockAfter" FROM "InventoryTransactions"
      WHERE "ReferenceOrderId" = '$CancelledOrderId'
        AND "ProductId" = '$ProductId' AND "Type" = 2)
     =
     (SELECT "StockAfter" FROM "InventoryTransactions"
      WHERE "ReferenceOrderId" = '$CancelledOrderId'
        AND "ProductId" = '$ProductId' AND "Type" = 1)
     + $($cancelItem.Quantity))::text
  ELSE 'false'
END;
"@
Assert-E2E 'Cancellation restored original stock level' ($stockRestored -eq 'true' -or $stockRestored -eq 't') `
    "Stock relationship valid=$stockRestored"

# Completion must produce one SaleOut for the completed order.
$completeSale = Invoke-PsqlScalar $productDb @"
SELECT COUNT(*) || '|' || COALESCE(SUM("Quantity"),0)
FROM "InventoryTransactions"
WHERE "ReferenceOrderId" = '$CompletedOrderId'
  AND "ProductId" = '$ProductId'
  AND "Type" = 1;
"@
$completeSaleParts = $completeSale -split '\|'
$completeSaleValid = ($completeSaleParts.Count -eq 2 -and
    [int]$completeSaleParts[0] -eq 1 -and
    [int]$completeSaleParts[1] -eq $completeItem.Quantity)
Assert-E2E 'Completion inventory deduction' $completeSaleValid `
    "SaleOut=$completeSale; expected quantity=$($completeItem.Quantity)"

$count = Invoke-PsqlScalar $reportDb @"
SELECT COUNT(*) FROM "ProcessedOrders" WHERE "OrderId" = '$CompletedOrderId';
"@
Assert-E2E 'Completed order processed by reporting' ($count -eq '1') "Matches=$count"

# Revenue report values can include other completed orders in the same period.
$labels = Invoke-PsqlScalar $reportDb @"
SELECT
    to_char("CompletedAt" AT TIME ZONE 'UTC', 'YYYY-MM-DD') || '|' ||
    to_char("CompletedAt" AT TIME ZONE 'UTC', 'YYYY-MM') || '|' ||
    to_char("CompletedAt" AT TIME ZONE 'UTC', 'YYYY')
FROM "ProcessedOrders"
WHERE "OrderId" = '$CompletedOrderId';
"@

$labelParts = $labels -split '\|'
Assert-E2E 'Reporting completion timestamp available' ($labelParts.Count -eq 3 -and -not [string]::IsNullOrWhiteSpace($labelParts[0])) `
    "Labels=$labels"

if ($labelParts.Count -eq 3 -and -not [string]::IsNullOrWhiteSpace($labelParts[0])) {
    $periods = @(
        @{ Name='Daily'; Value=0; Label=$labelParts[0] },
        @{ Name='Monthly'; Value=1; Label=$labelParts[1] },
        @{ Name='Yearly'; Value=2; Label=$labelParts[2] }
    )

    foreach ($period in $periods) {
        $metrics = Invoke-PsqlScalar $reportDb @"
SELECT
    COUNT(*) || '|' ||
    COALESCE(SUM("TotalRevenue"),0)::numeric(18,2) || '|' ||
    COALESCE(SUM("TotalCost"),0)::numeric(18,2) || '|' ||
    COALESCE(SUM("TotalOrders"),0) || '|' ||
    COALESCE(SUM("TotalItemsSold"),0)
FROM "RevenueReports"
WHERE "Period" = $($period.Value)
  AND "PeriodLabel" = '$($period.Label)';
"@

        $parts = $metrics -split '\|'
        $valid = $false

        if ($parts.Count -eq 5) {
            $revenue = [decimal]::Parse($parts[1], [Globalization.CultureInfo]::InvariantCulture)
            $cost = [decimal]::Parse($parts[2], [Globalization.CultureInfo]::InvariantCulture)
            $orders = [int]$parts[3]
            $items = [int]$parts[4]

            $valid = (
                [int]$parts[0] -ge 1 -and
                $revenue -ge $completeItem.Revenue -and
                $cost -ge $completeItem.Cost -and
                $orders -ge 1 -and
                $items -ge $completeItem.Quantity
            )
        }

        Assert-E2E "$($period.Name) revenue aggregation" $valid `
            "Period=$($period.Label); actual=$metrics; order revenue=$($completeItem.Revenue); order cost=$($completeItem.Cost); items=$($completeItem.Quantity)"
    }
}

Write-Host "`n========== E2E REGRESSION RESULT ==========" -ForegroundColor Cyan
Write-Host "Passed: $passed" -ForegroundColor Green
Write-Host "Failed: $failed" -ForegroundColor $(if ($failed -eq 0) { 'Green' } else { 'Red' })

if ($failed -eq 0) {
    Write-Host "RESULT: ALL CHECKS PASSED" -ForegroundColor Green
}
else {
    Write-Host "RESULT: FAILURES DETECTED" -ForegroundColor Red
    exit 1
}
