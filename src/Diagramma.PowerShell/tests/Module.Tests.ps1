#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $manifest = Import-PowerShellDataFile -LiteralPath $modulePath
}

Describe 'The module' {
    It 'exports the twelve commands and nothing else' {
        (Get-Command -Module Diagramma).Name | Sort-Object | Should -Be @(
            'Compare-Diagram', 'Convert-Diagram', 'Edit-Diagram', 'Export-Diagram', 'Get-DiagramElement', 'Import-Diagram', 'New-Diagram', 'New-DiagramChart', 'Show-Diagram', 'Start-DiagramServer', 'Test-Diagram', 'Update-DiagramPicture')
        Get-Alias | Where-Object Source -EQ 'Diagramma' | Should -BeNullOrEmpty
    }

    It 'names its exports one by one' {
        $manifest.CmdletsToExport | Should -Not -Contain '*'
        $manifest.FunctionsToExport | Should -BeNullOrEmpty
        $manifest.AliasesToExport | Should -BeNullOrEmpty
        $manifest.VariablesToExport | Should -BeNullOrEmpty
    }

    It 'has the version of its manifest in its assembly' {
        [Diagramma.PowerShell.Diagram].Assembly.GetName().Version.ToString(3) | Should -Be $manifest.ModuleVersion
    }

    It 'has the XML docs of <_> beside it' -ForEach 'Diagramma', 'Diagramma.Editor', 'Diagramma.PowerShell' {
        $file = Join-Path (Split-Path -Path $modulePath) "$_.xml"
        ([xml] (Get-Content -LiteralPath $file -Raw)).doc.assembly.name | Should -Be $_
    }

    It 'refers to PowerShell, .NET and its own two libraries only' {
        [Diagramma.PowerShell.Diagram].Assembly.GetReferencedAssemblies().Name |
            Where-Object { $_ -notlike 'System.*' -and $_ -notin 'Diagramma', 'Diagramma.Editor', 'Microsoft.Win32.Primitives' } | Should -BeNullOrEmpty
    }

    It 'declares what each command outputs' {
        foreach ($command in Get-Command -Module Diagramma) {
            $command.OutputType | Should -Not -BeNullOrEmpty -Because $command.Name
        }
    }

    It 'imports in a new PowerShell without an error or a word' {
        $said = & $pwshPath @pwshDll -NoProfile -NonInteractive -Command "`$ErrorActionPreference = 'Stop'; Import-Module '$modulePath'" 2>&1
        $LASTEXITCODE | Should -Be 0
        $said | Should -BeNullOrEmpty
    }

    It 'changes nothing but files: only the two commands that write them ask' {
        (Get-Command -Module Diagramma | Where-Object { $_.Parameters.ContainsKey('WhatIf') }).Name | Should -Be 'Export-Diagram', 'Update-DiagramPicture'
    }
}

Describe 'The library' {
    It 'is within reach: a command calls each entry point, or a reason stands here' {
        # What nobody at a prompt needs, and why. A new entry point that is not here and that no command calls fails this test.
        $excused = @{
            'LabelFont'                       = 'measures text for a program that draws by itself'
            'FontFile'                        = 'a value for -Option: @{ FontResolver = [Diagramma.FontFile]::new("Inter.ttf") }'
            'RgbaColor'                       = 'colors of a program; a command takes the text of one'
            'Mermaid.SourceSpan'              = 'a place in a text, which Test-Diagram gives as line and column'
            'TextColor'                       = 'values of a theme, which a hashtable writes as text'
            'TextStyle'                       = 'styles of a program that draws by itself'
            'Rendering.PixelScene'            = 'hit testing and drawing into buffers of a program with a window'
            'Rendering.SceneLink'             = 'links of a program with a window'
            'Rendering.TextScene'             = 'buffers; Convert-Diagram -To Text gives the string'
            'Mermaid.EntityBuilder'           = 'used from New-Diagram -Process'
            'Mermaid.GanttStart'              = 'used from New-Diagram -Process'
            'Mermaid.RailroadPartBuilder'     = 'used from New-Diagram -Process'
            'Mermaid.MermaidLabel'            = 'used from New-Diagram -Process'
            'Mermaid.MermaidBuilder'          = 'New-Diagram gives a diagram, which the other commands draw'
            'Mermaid.MermaidBuilderExtensions' = '-Title and -Setting; AddRaw is there in -Process'
            'Mermaid.DiagramComparison'       = 'other forms of what the commands call: they draw its scene'
            'Mermaid.MermaidDiagram'          = 'other forms of what the commands call: buffers, and Try... in place of errors'
            'Mermaid.MermaidText'             = 'reads labels for a program that has a syntax tree'
            'Imaging.FrameRenderer'           = 'draws frames that change, which is for a later version'
            'ImageRenderer'                   = 'other forms of what the commands call: buffers, and Try... in place of errors'
            'ITerm2Size'                      = 'a value for -Option'
            'Imaging.KittyEncoder'            = 'places and deletes pictures of a program that owns the screen'
            'Charts.TimeSeries'               = 'grows while it is drawn, which is for a later version'
            'Charts.ChartModel'               = 'Show-Diagram, Export-Diagram and Convert-Diagram draw it'
            'Charts.ChartSeries'              = 'changes a chart that is on the screen'
            'Charts.ChartView'                = 'hit testing and updates of a program with a window'
            'Editor.DiagramModel'             = 'finds what is at a place on the screen'
            'Editor.DiagramEditor.MergeSettings' = 'settings that came with a link of Mermaid Live, for a page that opens one'
            'Editor.DiagramEditor.GetFixes'    = 'corrections for the buttons of a page; the guide has MermaidDiagram.GetFixes for a script'
            'Editor.DiagramEditor.Complete'   = 'suggestions at a cursor, for a program with a text editor'
            'Editor.DiagramEditor.FindId'     = 'the id at a cursor, for a program with a text editor'
            'Editor.DiagramEdit.RenameId'     = 'takes a place in the text, which a text editor knows'
            'Editor.DiagramEditor.GetSettings' = 'the list for a settings window; -Config changes one by its name'
            'Editor.DiagramEdit.SetSetting' = 'a field of a settings window; -Config changes one by its name'
            'Mermaid.MermaidNames'            = 'the words that Mermaid knows, for the suggestions of a text editor'
        }
        $reader = [System.Reflection.PortableExecutable.PEReader]::new([System.IO.File]::OpenRead([Diagramma.PowerShell.Diagram].Assembly.Location))
        $called = [System.Collections.Generic.HashSet[string]]::new()
        try {
            $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($reader)
            foreach ($handle in $metadata.MemberReferences) {
                $member = $metadata.GetMemberReference($handle)
                if ($member.Parent.Kind -ne [System.Reflection.Metadata.HandleKind]::TypeReference) {
                    continue
                }
                $type = $metadata.GetTypeReference([System.Reflection.Metadata.TypeReferenceHandle] $member.Parent)
                $null = $called.Add("$($metadata.GetString($type.Namespace)).$($metadata.GetString($type.Name)).$($metadata.GetString($member.Name))")
            }
        }
        finally {
            $reader.Dispose()
        }
        $called.Count | Should -BeGreaterThan 50

        $missing = @()
        $needed = [System.Collections.Generic.HashSet[string]]::new()
        foreach ($type in [Diagramma.Mermaid.MermaidDiagram].Assembly.GetExportedTypes() + [Diagramma.Editor.DiagramEditor].Assembly.GetExportedTypes()) {
            # Syntax trees are the property Syntax, and mistakes what Test-Diagram gives; the builders of the types are $diagram.
            if ($type.IsEnum -or $type.IsInterface -or $type.Namespace -like 'Diagramma.Mermaid.Diagrams*' -or $type.Namespace -eq 'Diagramma.Mermaid.Syntax' -or $type.Name -match '^(MermaidDocument|Diagnostic\w*)$' -or
                $type.IsSubclassOf([Diagramma.Mermaid.MermaidBuilder])) {
                continue
            }
            $name = "$($type.Namespace).$($type.Name)"
            foreach ($method in $type.GetMethods('Public, Instance, Static, DeclaredOnly')) {
                if ($method.IsSpecialName -or $method.Name -in 'Equals', 'GetHashCode', 'ToString', 'Dispose', 'Deconstruct', '<Clone>$' -or $called.Contains("$name.$($method.Name)")) {
                    continue
                }
                $short = $name -replace '^Diagramma\.'
                if ($excused.ContainsKey("$short.$($method.Name)")) {
                    $null = $needed.Add("$short.$($method.Name)")
                }
                elseif ($excused.ContainsKey($short)) {
                    $null = $needed.Add($short)
                }
                else {
                    $missing += "$name.$($method.Name)"
                }
            }
        }
        $missing | Should -BeNullOrEmpty
        $excused.Keys | Where-Object { -not $needed.Contains($_) } | Should -BeNullOrEmpty -Because 'an excuse for nothing should go'
    }

    It 'has a builder for every type but the one without content' {
        $types = [enum]::GetValues([Diagramma.Mermaid.DiagramType])
        foreach ($type in $types | Where-Object { $_ -ne 'Info' }) {
            $script:builder = $null
            $null = New-Diagram $type { $script:builder = $diagram } -Title 'T' -ErrorAction SilentlyContinue
            $script:builder | Should -BeOfType ([Diagramma.Mermaid.MermaidBuilder]) -Because $type
        }
        Get-ThrownId { New-Diagram Info { } } | Should -Be 'TypeNotSupported'
    }

    It 'has all its settings behind -Option, -Security and -Setting' {
        # Each name is found; the value is wrong on purpose where it needs an object.
        $own = 'Theme', 'Security', 'Width', 'Protocol', 'ForPicture'
        foreach ($type in [Diagramma.PixelLayoutOptions], [Diagramma.ImageOptions], [Diagramma.TextLayoutOptions], [Diagramma.Charts.ChartOptions]) {
            foreach ($property in $type.GetProperties() | Where-Object { $_.SetMethod.IsPublic -and $_.Name -notin $own }) {
                # What has no value now takes one of another kind; that the name is known is the point.
                $value = $property.GetValue([System.Activator]::CreateInstance($type))
                $id = Get-ThrownId { $flow | Convert-Diagram Mermaid -Option @{ $property.Name = $value } }
                $id | Should -Not -Be 'UnknownOptionKey' -Because $property.Name
            }
        }
    }
}
