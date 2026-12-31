@{
    RootModule           = 'Diagramma.PowerShell.dll'
    # The only place of the module's version: the build gives it to the assemblies.
    ModuleVersion        = '0.1.0'
    GUID                 = '11e3cbe6-006c-4be1-878f-3153f1566f35'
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
            Tags       = @(
                'Mermaid', 'Diagrams', 'Flowchart', 'SequenceDiagram', 'Charts'
                'Markdown', 'SVG', 'PNG', 'Terminal', 'Sixel'
            )
            LicenseUri = 'https://github.com/trackd/Diagramma/blob/main/LICENSE'
            ProjectUri = 'https://x64.se/Diagramma/'
        }
    }
}
