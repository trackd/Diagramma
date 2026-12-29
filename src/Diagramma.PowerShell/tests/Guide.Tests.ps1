#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeDiscovery {
    $page = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot '..' '..' '..' 'docs' 'guide' 'powershell.md')).ReplaceLineEndings("`n")
    # Each block of PowerShell, with the text that the page says it prints.
    $blocks = foreach ($match in [regex]::Matches($page, '(?s)```powershell\n(?<code>.*?)```\n(?:\nIt prints:\n\n```text\n(?<shown>.*?)```\n)?')) {
        @{ Line = $page.Substring(0, $match.Index).Split("`n").Count; Code = $match.Groups['code'].Value; Shown = $match.Groups['shown'].Value.Trim() }
    }
}
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
}

Describe 'The guide, docs/guide/powershell.md' {
    It 'prints what it shows, line <Line>' -ForEach $blocks {
        $folder = Join-Path $TestDrive "line$Line"
        $null = New-Item -ItemType Directory -Path $folder
        Push-Location -LiteralPath $folder
        try {
            Set-Content -LiteralPath readme.md -Value "# Read me`n`n``````mermaid`n$flow`n``````"
            $printed = & ([scriptblock]::Create("`$ErrorActionPreference = 'Stop'`n$Code")) | Out-String
            $printed.ReplaceLineEndings("`n").Trim() | Should -BeExactly $Shown
        }
        finally {
            Pop-Location
        }
    }

    It 'names every command' {
        $page = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..' '..' '..' 'docs' 'guide' 'powershell.md') -Raw
        foreach ($command in Get-Command -Module Diagramma) {
            $page | Should -Match "\| ``$($command.Name)`` \|"
        }
    }
}
