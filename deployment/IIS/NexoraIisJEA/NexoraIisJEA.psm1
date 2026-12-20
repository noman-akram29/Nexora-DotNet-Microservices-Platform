Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$script:SiteMap = [ordered]@{
    NexoraAuth      = @{ Service = 'AuthService';      Pool = 'NexoraAuthPool' }
    NexoraCustomer  = @{ Service = 'CustomerService';  Pool = 'NexoraCustomerPool' }
    NexoraProduct   = @{ Service = 'ProductService';   Pool = 'NexoraProductPool' }
    NexoraOrder     = @{ Service = 'OrderService';     Pool = 'NexoraOrderPool' }
    NexoraPayment   = @{ Service = 'PaymentService';   Pool = 'NexoraPaymentPool' }
    NexoraAggregator= @{ Service = 'AggregatorService';Pool = 'NexoraAggregatorPool' }
    NexoraReport    = @{ Service = 'ReportService';    Pool = 'NexoraReportPool' }
    NexoraApiGateway= @{ Service = 'ApiGateway';       Pool = 'NexoraApiGatewayPool' }
}
$script:ReleaseRoot = 'C:\inetpub\Nexora\Services'
$script:StateRoot = 'C:\ProgramData\Nexora\Deployment\State\IIS'

function Get-NexoraSiteRelease {
    [CmdletBinding()]
    param()
    Import-Module WebAdministration
    foreach ($siteName in $script:SiteMap.Keys) {
        $site = Get-Item -LiteralPath "IIS:\Sites\$siteName"
        [pscustomobject]@{
            Site = $siteName
            Pool = $script:SiteMap[$siteName].Pool
            PhysicalPath = [string]$site.physicalPath
            State = [string]$site.State
        }
    }
}

function Set-NexoraRelease {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][ValidatePattern('^Build-[A-Za-z0-9-]+$')][string]$ReleaseId
    )
    Import-Module WebAdministration
    $releasePaths = @{}
    foreach ($siteName in $script:SiteMap.Keys) {
        $service = $script:SiteMap[$siteName].Service
        $path = Join-Path (Join-Path (Join-Path $script:ReleaseRoot $service) 'releases') $ReleaseId
        if (-not (Test-Path -LiteralPath $path -PathType Container)) {
            throw "Release directory missing for ${siteName}: $path"
        }
        if (-not (Test-Path -LiteralPath (Join-Path $path 'web.config') -PathType Leaf)) {
            throw "web.config missing for ${siteName}: $path"
        }
        $releasePaths[$siteName] = (Resolve-Path -LiteralPath $path).Path
    }

    New-Item -ItemType Directory -Path $script:StateRoot -Force | Out-Null
    $backupId = 'IIS-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
    $before = @{}
    foreach ($siteName in $script:SiteMap.Keys) {
        $before[$siteName] = [string](Get-Item -LiteralPath "IIS:\Sites\$siteName").physicalPath
    }
    $manifest = [pscustomobject]@{
        BackupId = $backupId
        ReleaseId = $ReleaseId
        CreatedUtc = [DateTime]::UtcNow.ToString('o')
        PreviousPaths = $before
        TargetPaths = $releasePaths
    }
    $manifestPath = Join-Path $script:StateRoot ($backupId + '.json')
    $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

    try {
        foreach ($siteName in $script:SiteMap.Keys) {
            Set-ItemProperty -LiteralPath "IIS:\Sites\$siteName" -Name physicalPath -Value $releasePaths[$siteName]
        }
        foreach ($pool in ($script:SiteMap.Values | ForEach-Object Pool | Select-Object -Unique)) {
            Restart-WebAppPool -Name $pool
        }
    } catch {
        foreach ($siteName in $script:SiteMap.Keys) {
            if ($before[$siteName]) {
                Set-ItemProperty -LiteralPath "IIS:\Sites\$siteName" -Name physicalPath -Value $before[$siteName]
            }
        }
        foreach ($pool in ($script:SiteMap.Values | ForEach-Object Pool | Select-Object -Unique)) {
            Restart-WebAppPool -Name $pool
        }
        throw
    }
    [pscustomobject]@{ BackupId = $backupId; ReleaseId = $ReleaseId; Manifest = $manifestPath; SitesChanged = $script:SiteMap.Count }
}

function Restore-NexoraRelease {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)][ValidatePattern('^IIS-[0-9-]+$')][string]$BackupId
    )
    Import-Module WebAdministration
    $manifestPath = Join-Path $script:StateRoot ($BackupId + '.json')
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "Rollback manifest not found: $manifestPath"
    }
    $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    foreach ($siteName in $script:SiteMap.Keys) {
        $oldPath = [string]$manifest.PreviousPaths.$siteName
        if ([string]::IsNullOrWhiteSpace($oldPath) -or -not (Test-Path -LiteralPath $oldPath -PathType Container)) {
            throw "Previous release path is unavailable for ${siteName}: $oldPath"
        }
    }
    foreach ($siteName in $script:SiteMap.Keys) {
        Set-ItemProperty -LiteralPath "IIS:\Sites\$siteName" -Name physicalPath -Value ([string]$manifest.PreviousPaths.$siteName)
    }
    foreach ($pool in ($script:SiteMap.Values | ForEach-Object Pool | Select-Object -Unique)) {
        Restart-WebAppPool -Name $pool
    }
    [pscustomobject]@{ RestoredBackupId = $BackupId; SitesRestored = $script:SiteMap.Count }
}

Export-ModuleMember -Function Get-NexoraSiteRelease,Set-NexoraRelease,Restore-NexoraRelease
