
[CmdletBinding()]
param(
    [string]$PostgresContainer = 'nexora-postgres',
    [string]$PostgresUser = 'postgres'
)

$ErrorActionPreference = 'Stop'

$ExpectedDatabases = @(
    [pscustomobject]@{ Name = 'auth_db';     Migrations = 3; ApplicationTables = 4 }
    [pscustomobject]@{ Name = 'customer_db'; Migrations = 5; ApplicationTables = 3 }
    [pscustomobject]@{ Name = 'order_db';    Migrations = 5; ApplicationTables = 3 }
    [pscustomobject]@{ Name = 'payment_db';  Migrations = 3; ApplicationTables = 1 }
    [pscustomobject]@{ Name = 'product_db';  Migrations = 3; ApplicationTables = 3 }
    [pscustomobject]@{ Name = 'report_db';   Migrations = 2; ApplicationTables = 3 }
)

$script:Passed = 0
$script:Failed = 0
$Results = @()

function Add-Result {
    param(
        [string]$Name,
        [bool]$Success,
        [string]$Detail
    )

    if ($Success) {
        $script:Passed++
        Write-Host "[PASS] $Name - $Detail" -ForegroundColor Green
    }
    else {
        $script:Failed++
        Write-Host "[FAIL] $Name - $Detail" -ForegroundColor Red
    }
}

function Invoke-DatabaseQuery {
    param(
        [string]$Database,
        [string]$Sql
    )

    $Output = @(
        $Sql | docker exec -i $PostgresContainer psql `
            -X `
            -U $PostgresUser `
            -d $Database `
            -A `
            -t `
            -F '|' `
            -v ON_ERROR_STOP=1 2>&1
    )

    if ($LASTEXITCODE -ne 0) {
        throw "PostgreSQL query failed for '$Database': $($Output -join ' ')"
    }

    return (($Output | ForEach-Object { "$_".Trim() }) -join "`n").Trim()
}

Write-Host "`n========== NEXORA DATABASE MIGRATION VERIFICATION ==========" -ForegroundColor Cyan
Write-Host "Container: $PostgresContainer"

# 1. PostgreSQL container verification
try {
    $ContainerStatus = docker inspect $PostgresContainer `
        --format '{{.State.Status}}' 2>&1

    if ($LASTEXITCODE -ne 0 -or "$ContainerStatus".Trim() -ne 'running') {
        throw "PostgreSQL container is not running: $ContainerStatus"
    }

    Add-Result 'PostgreSQL container' $true 'Container is running.'
}
catch {
    Add-Result 'PostgreSQL container' $false $_.Exception.Message
    exit 1
}

# 2. Database-by-database verification
foreach ($Expected in $ExpectedDatabases) {

    $Database = $Expected.Name
    Write-Host "`n--- $Database ---" -ForegroundColor Cyan

    try {
        # Database existence
        $Exists = Invoke-DatabaseQuery -Database 'postgres' -Sql @"
SELECT COUNT(*)
FROM pg_database
WHERE datname = '$Database';
"@

        if ([int]$Exists -ne 1) {
            Add-Result "$Database exists" $false 'Database was not found.'
            continue
        }

        Add-Result "$Database exists" $true 'Database is present.'

        # Migration and table inventory
        $Counts = Invoke-DatabaseQuery -Database $Database -Sql @'
SELECT
    (SELECT COUNT(*) FROM "__EFMigrationsHistory"),
    (
        SELECT COUNT(*)
        FROM information_schema.tables
        WHERE table_schema = 'public'
          AND table_type = 'BASE TABLE'
          AND table_name NOT IN (
              '__EFMigrationsHistory',
              'InboxStates',
              'OutboxMessages',
              'OutboxStates'
          )
    ),
    (
        SELECT COUNT(*)
        FROM information_schema.tables
        WHERE table_schema = 'public'
          AND table_type = 'BASE TABLE'
    );
'@

        $Values = $Counts -split '\|'

        if ($Values.Count -ne 3) {
            throw "Expected 3 query values; received $($Values.Count): $Counts"
        }

        $MigrationCount = [int]$Values[0]
        $ApplicationTableCount = [int]$Values[1]
        $PublicTableCount = [int]$Values[2]

        $InfrastructureTableCount = $PublicTableCount - $ApplicationTableCount - 1

        # Migration count
        $MigrationPass = ($MigrationCount -eq $Expected.Migrations)

        Add-Result "$Database migration count" $MigrationPass `
            "Expected=$($Expected.Migrations); Actual=$MigrationCount"

        # Application table count
        $ApplicationPass = ($ApplicationTableCount -eq $Expected.ApplicationTables)

        Add-Result "$Database application tables" $ApplicationPass `
            "Expected=$($Expected.ApplicationTables); Actual=$ApplicationTableCount"

        # Infrastructure and total table counts
        Add-Result "$Database public table inventory" `
            ($PublicTableCount -eq ($ApplicationTableCount + $InfrastructureTableCount + 1)) `
            "Application=$ApplicationTableCount; Infrastructure=$InfrastructureTableCount; EFHistory=1; Total=$PublicTableCount"

        $Results += [pscustomobject]@{
            Database              = $Database
            ExpectedMigrations    = $Expected.Migrations
            AppliedMigrations     = $MigrationCount
            ApplicationTables     = $ApplicationTableCount
            InfrastructureTables  = $InfrastructureTableCount
            PublicTables          = $PublicTableCount
        }
    }
    catch {
        Add-Result "$Database database inspection" $false $_.Exception.Message
    }
}

# 3. Aggregate verification
$TotalMigrations = ($Results | Measure-Object AppliedMigrations -Sum).Sum
$TotalApplicationTables = ($Results | Measure-Object ApplicationTables -Sum).Sum
$TotalInfrastructureTables = ($Results | Measure-Object InfrastructureTables -Sum).Sum
$TotalPublicTables = ($Results | Measure-Object PublicTables -Sum).Sum

if ($null -eq $TotalMigrations) { $TotalMigrations = 0 }
if ($null -eq $TotalApplicationTables) { $TotalApplicationTables = 0 }
if ($null -eq $TotalInfrastructureTables) { $TotalInfrastructureTables = 0 }
if ($null -eq $TotalPublicTables) { $TotalPublicTables = 0 }

Add-Result 'All six databases inspected' `
    ($Results.Count -eq 6) "Expected=6; Inspected=$($Results.Count)"

Add-Result 'Total applied migrations' `
    ($TotalMigrations -eq 21) "Expected=21; Actual=$TotalMigrations"

Add-Result 'Total application tables' `
    ($TotalApplicationTables -eq 17) "Expected=17; Actual=$TotalApplicationTables"

Add-Result 'Total infrastructure tables' `
    ($TotalInfrastructureTables -eq 12) "Expected=12; Actual=$TotalInfrastructureTables"

Add-Result 'Total public tables' `
    ($TotalPublicTables -eq 35) "Expected=35; Actual=$TotalPublicTables"

# 4. Detailed report
Write-Host "`n========== DATABASE VERIFICATION DETAIL ==========" -ForegroundColor Cyan

$Results |
    Format-Table Database, ExpectedMigrations, AppliedMigrations,
        ApplicationTables, InfrastructureTables, PublicTables -AutoSize

Write-Host "`n========== AGGREGATE TOTALS ==========" -ForegroundColor Cyan
Write-Host "Databases:             $($Results.Count)"
Write-Host "Applied migrations:    $TotalMigrations"
Write-Host "Application tables:    $TotalApplicationTables"
Write-Host "Infrastructure tables: $TotalInfrastructureTables"
Write-Host "Total public tables:   $TotalPublicTables"

# 5. Final result
Write-Host "`n========== FINAL RESULT ==========" -ForegroundColor Cyan
Write-Host "Passed: $script:Passed" -ForegroundColor Green
Write-Host "Failed: $script:Failed" -ForegroundColor $(if ($script:Failed -eq 0) { 'Green' } else { 'Red' })

if ($script:Failed -eq 0) {
    Write-Host 'RESULT: ALL DATABASE MIGRATION CHECKS PASSED' -ForegroundColor Green
    exit 0
}
else {
    Write-Host 'RESULT: DATABASE VERIFICATION FAILED' -ForegroundColor Red
    exit 1
}
