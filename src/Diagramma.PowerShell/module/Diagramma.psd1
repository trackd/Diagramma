@{
    RootModule           = 'Diagramma.PowerShell.dll'
    # The only place of the module's version: the build gives it to the assemblies.
    ModuleVersion        = '0.1.0'
    GUID                 = '6fa5e567-92c9-45e4-909a-85f4574cf315'
    Author               = 'trackd'
    Copyright            = 'Copyright (c) 2026 trackd'
    Description          = 'Draws Mermaid diagrams in the terminal and as SVG and PNG files, makes them from objects, and reads, checks and changes them. No browser, no Node.js, no network.'
    PowerShellVersion    = '7.6'
    CompatiblePSEditions = @('Core')
    RequiredAssemblies   = @('Diagramma.dll', 'Diagramma.Editor.dll')
    FormatsToProcess     = @('Diagramma.Format.ps1xml')
    CmdletsToExport      = @(
        'Compare-Diagram'
        'Convert-Diagram'
        'Edit-Diagram'
        'Export-Diagram'
        'Get-DiagramElement'
        'Import-Diagram'
        'New-Diagram'
        'New-DiagramChart'
        'Show-Diagram'
        'Start-DiagramServer'
        'Test-Diagram'
        'Update-DiagramPicture'
    )
    FunctionsToExport    = @()
    VariablesToExport    = @()
    AliasesToExport      = @()
    PrivateData          = @{
        PSData = @{
            Tags       = @('Mermaid', 'Diagram', 'Chart', 'Flowchart', 'SVG', 'PNG', 'Sixel', 'Terminal', 'PSEdition_Core', 'Windows', 'Linux', 'MacOS')
            LicenseUri = 'https://github.com/trackd/diagramma/blob/main/LICENSE'
            ProjectUri = 'https://github.com/trackd/diagramma'
        }
    }
}
