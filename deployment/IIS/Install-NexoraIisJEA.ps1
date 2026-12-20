[CmdletBinding()]
param(
    [string]$DeploymentAccount = '.\NexoraDeploy',
    [string]$EndpointName = 'NexoraIisDeploy'
)
$ErrorActionPreference = 'Stop'
if (-not ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this one-time JEA installation from an elevated PowerShell session.'
}
$source = Join-Path $PSScriptRoot 'NexoraIisJEA'
$moduleRoot = Join-Path $env:ProgramFiles 'WindowsPowerShell\Modules\NexoraIisJEA'
$configRoot = Join-Path $env:ProgramData 'Nexora\Deployment\JEA'
if (-not (Test-Path (Join-Path $source 'NexoraIisJEA.psm1'))) { throw "JEA module source not found: $source" }
New-Item -ItemType Directory -Path $moduleRoot -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $moduleRoot 'RoleCapabilities') -Force | Out-Null
New-Item -ItemType Directory -Path $configRoot -Force | Out-Null
Copy-Item (Join-Path $source 'NexoraIisJEA.psm1') $moduleRoot -Force
Copy-Item (Join-Path $source 'NexoraIisJEA.psd1') $moduleRoot -Force
Copy-Item (Join-Path $source 'RoleCapabilities\NexoraIisDeploy.psrc') (Join-Path $moduleRoot 'RoleCapabilities') -Force

$account = New-Object Security.Principal.NTAccount($DeploymentAccount)
$sid = $account.Translate([Security.Principal.SecurityIdentifier]).Value
$canonicalAccount = $account.Translate([Security.Principal.NTAccount]).Value`n$roleDefinitions = @{ $canonicalAccount = @{ RoleCapabilities = 'NexoraIisDeploy' } }
$sessionConfig = Join-Path $configRoot ($EndpointName + '.pssc')
New-PSSessionConfigurationFile -Path $sessionConfig -SessionType RestrictedRemoteServer -RunAsVirtualAccount -ModulesToImport @('NexoraIisJEA','WebAdministration') -RoleDefinitions $roleDefinitions -TranscriptDirectory (Join-Path $configRoot 'Transcripts')

# Only the deployment identity, local Administrators and SYSTEM may connect.
# The connected identity receives only the three allow-listed JEA functions.
$sddl = "O:NSG:BAD:P(A;;GA;;;BA)(A;;GA;;;SY)(A;;GA;;;$sid)"
if (Get-PSSessionConfiguration -Name $EndpointName -ErrorAction SilentlyContinue) {
    Unregister-PSSessionConfiguration -Name $EndpointName -Force
}
Register-PSSessionConfiguration -Name $EndpointName -Path $sessionConfig -Force -SecurityDescriptorSddl $sddl | Out-Null
Import-Module WebAdministration
$requiredSites = @('NexoraAuth','NexoraCustomer','NexoraProduct','NexoraOrder','NexoraPayment','NexoraAggregator','NexoraReport','NexoraApiGateway')
foreach ($site in $requiredSites) {
    if (-not (Test-Path "IIS:\Sites\$site")) { throw "Required IIS site missing: $site" }
}
Write-Host "Installed constrained JEA endpoint '$EndpointName' for $DeploymentAccount."
Write-Host 'Exposed operations: Get-NexoraSiteRelease, Set-NexoraRelease, Restore-NexoraRelease.'
Write-Host 'The deployment identity is not added to Administrators or Remote Management Users.'
