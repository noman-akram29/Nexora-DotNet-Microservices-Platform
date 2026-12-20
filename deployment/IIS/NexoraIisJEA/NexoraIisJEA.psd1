@{
    RootModule = 'NexoraIisJEA.psm1'
    ModuleVersion = '1.0.0'
    GUID = 'b3cce2e7-7f48-4dc0-b0f4-5b1c9b4a25e1'
    Author = 'Nexora'
    Description = 'Constrained IIS release switching for the Nexora deployment identity.'
    PowerShellVersion = '5.1'
    FunctionsToExport = @('Get-NexoraSiteRelease','Set-NexoraRelease','Restore-NexoraRelease')
    CmdletsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
    PrivateData = @{
        PSData = @{
            Tags = @('IIS','JEA','Deployment')
        }
    }
}