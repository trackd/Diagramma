#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeDiscovery {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $commands = Get-Command -Module Diagramma | ForEach-Object { @{ Name = $_.Name } }
    # An assistant starts the server, and it goes on until that one is done.
    $examples = foreach ($command in $commands | Where-Object Name -NE 'Start-DiagramServer') {
        $number = 0
        foreach ($example in (Get-Help -Name $command.Name -Full).examples.example) {
            $number++
            @{ Name = $command.Name; Number = $number; Code = $example.code }
        }
    }
}
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
}

Describe 'Help of <Name>' -ForEach $commands {
    BeforeAll {
        $help = Get-Help -Name $Name -Full
        $command = Get-Command -Name $Name
        $common = [System.Management.Automation.PSCmdlet]::CommonParameters
    }

    It 'opens the command page on x64.se for online help' {
        $expected = "https://x64.se/Diagramma/cmdlets/$($Name.ToLowerInvariant())/"
        $command.HelpUri | Should -BeExactly $expected
        $help.relatedLinks.navigationLink[0].uri | Should -BeExactly $expected
        [Microsoft.PowerShell.Commands.GetHelpCodeMethods]::GetHelpUri($command) | Should -BeExactly $expected
    }

    It 'has a synopsis and a description' {
        $help.Synopsis | Should -Not -BeNullOrEmpty
        $help.Synopsis | Should -Not -Match ([regex]::Escape($Name) + '\s+\[')
        ($help.description | Out-String).Trim() | Should -Not -BeNullOrEmpty
    }

    It 'describes every parameter, and none that is not there' {
        $names = $command.Parameters.Keys | Where-Object { $_ -notin $common }
        foreach ($parameter in $names) {
            $described = $help.parameters.parameter | Where-Object name -EQ $parameter
            ($described.description | Out-String).Trim() | Should -Not -BeNullOrEmpty -Because "-$parameter"
        }
        $help.parameters.parameter.name | Where-Object { $_ -notin $names } | Should -BeNullOrEmpty
    }

    It 'says of the right parameters that they take wildcards' {
        foreach ($parameter in $help.parameters.parameter | Where-Object { $_ -and $_.name -notin $common }) {
            $takes = $command.Parameters[$parameter.name].Attributes.Where({ $_ -is [System.Management.Automation.SupportsWildcardsAttribute] }).Count -gt 0
            [bool]::Parse($parameter.globbing) | Should -Be $takes -Because "-$($parameter.name)"
        }
    }

    It 'has three examples or more' {
        @($help.examples.example).Count | Should -BeGreaterOrEqual 3
    }

    It 'has the syntax of the command as it is' {
        $page = Get-Content -LiteralPath (Join-Path $PSScriptRoot '..' 'docs' 'en-US' "$Name.md") -Raw
        $written = [regex]::Matches($page, '(?ms)^```\r?\n(.*?)\r?\n```').ForEach({ $_.Groups[1].Value -replace '\s+', ' ' })
        foreach ($set in $command.ParameterSets) {
            $written | Should -Contain ("$Name $set" -replace '\s+', ' ')
        }
    }
}

Describe 'Example <Number> of <Name>' -ForEach $examples {
    # Only Windows has services.
    It 'runs without an error' -Skip:(-not $IsWindows -and $Code -match 'Get-Service') {
        $folder = Join-Path $TestDrive "$Name$Number"
        $null = New-Item -ItemType Directory -Path $folder
        Push-Location -LiteralPath $folder
        try {
            Set-Content -LiteralPath flow.mmd -Value $flow
            Set-Content -LiteralPath readme.md -Value "# Read me`n`n``````mermaid`n$flow`n```````n"
            $flow | Export-Diagram -Path flow.png
            $Code | Should -Not -BeNullOrEmpty
            $null = & ([scriptblock]::Create("`$ErrorActionPreference = 'Stop'`n$Code"))
        }
        finally {
            Pop-Location
        }
    }
}
