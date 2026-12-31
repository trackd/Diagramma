#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $old = "flowchart LR`nA[Cart] --> B[Paid]`nB --> C[Gone]"
    $new = "flowchart LR`nA[Cart] --> B[Paid by card]`nB --> D[Sent]"
}

Describe 'Compare-Diagram' {
    It 'says what changed, and where' {
        $changes = Compare-Diagram $old $new
        $changes | Should -HaveCount 5
        $changed = $changes | Where-Object Kind -EQ Changed
        "$($changed.Part) $($changed.Name) $($changed.Line)" | Should -Be 'Element Paid by card 2'
        ($changes | Where-Object Kind -EQ Removed).Name | Should -Contain 'Gone'
        ($changes | Where-Object Kind -EQ Added).Name | Should -Contain 'Sent'
    }

    It 'outputs nothing for two that say the same' {
        Compare-Diagram $old $old | Should -BeNullOrEmpty
    }

    It 'reads files, and gives the lines of a Markdown file' {
        $file = Join-Path $TestDrive 'old.md'
        Set-Content -LiteralPath $file -Value "# Old`n`n``````mermaid`n$old`n``````"
        $removed = Get-Item -LiteralPath $file | ForEach-Object { Compare-Diagram $_ $new } | Where-Object { $_.Kind -eq 'Removed' -and $_.Part -eq 'Element' }
        $removed.Line | Should -Be 6
        $removed.Path | Should -Be $file
    }

    It 'takes the newer one from the pipeline' {
        ($old | Edit-Diagram -Element A -Label Basket | Compare-Diagram $old).Name | Should -Match 'Basket'
    }

    It 'draws both versions in one: <_>' -ForEach 'Text', 'Svg', 'Sixel' {
        $drawn = Compare-Diagram $old $new -AsDiagram | Convert-Diagram -To $_
        $drawn | Should -Not -Be ($new | Convert-Diagram -To $_)
        if ($_ -ne 'Sixel') {
            $drawn | Should -Match 'Gone'
        }
    }

    It 'writes a picture' {
        $file = Join-Path $TestDrive 'changes.png'
        Compare-Diagram $old $new -AsDiagram | Export-Diagram $file -Theme Dark -Config @{ flowchart = @{ nodeSpacing = 90 } }
        [System.IO.File]::ReadAllBytes($file)[1..3] | Should -Be 80, 78, 71
    }

    It 'keeps its security profile for the drawing, with -Config too' {
        $linked = "$new`nclick A `"https://example.com`""
        $free = Compare-Diagram $old $linked -AsDiagram
        $free | Convert-Diagram Svg -Option @{ IncludeSource = $false } | Should -Match 'href="https://example.com'
        $safe = Compare-Diagram $old $linked -AsDiagram -Security @{ Base = 'Strict'; AllowedHosts = @('contoso.com') }
        foreach ($more in @{}, @{ Config = @{ flowchart = @{ nodeSpacing = 90 } } }) {
            $safe | Convert-Diagram Svg -Option @{ IncludeSource = $false } @more | Should -Not -Match 'href="https://example.com'
        }
    }

    It 'names what was removed where the type cannot show it' {
        $both = Compare-Diagram "pie`n'a' : 1`n'b' : 2" "pie`n'a' : 1" -AsDiagram
        $both.ShowsRemovedParts | Should -BeFalse
        $null = $both | Convert-Diagram Svg -WarningVariable said -WarningAction SilentlyContinue
        $said | Should -BeLike '*not in the picture: b*'
    }

    It 'needs two diagrams of one type, without mistakes' {
        $null = Compare-Diagram 'pie' 'flowchart LR; A' -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong[0] | Get-ErrorId | Should -Be 'OtherType'
        $null = Compare-Diagram $old "flowchart LR`nA[" -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong[0] | Get-ErrorId | Should -Be 'DGM102'
        $null = Compare-Diagram $old $new -AsDiagram | Convert-Diagram -To Mermaid -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong[0] | Get-ErrorId | Should -Be 'ComparisonNotSupported'
    }
}

Describe 'New-Diagram of projects' {
    BeforeAll {
        $root = Join-Path $TestDrive 'code'
        $null = New-Item -ItemType Directory -Path "$root/App", "$root/Core"
        Set-Content "$root/All.slnx" '<Solution><Project Path="App/App.csproj" /><Project Path="Core/Core.csproj" /></Solution>'
        Set-Content "$root/App/App.csproj" '<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><ProjectReference Include="../Core/Core.csproj" /><PackageReference Include="Pack" Version="1.2.0" /></ItemGroup></Project>'
        Set-Content "$root/Core/Core.csproj" '<Project Sdk="Microsoft.NET.Sdk" />'
    }

    It 'draws a solution, with packages if asked' {
        $links = Get-Item "$root/All.slnx" | New-Diagram | Get-DiagramElement -Link
        $links | Should -HaveCount 1
        $source = (Get-Item "$root/All.slnx" | New-Diagram -Package -Direction LeftToRight).Source
        $source | Should -Match '^flowchart LR'
        $source | Should -Match 'Pack'
    }

    It 'draws a folder with -Type Flowchart, and a tree without it' {
        (Get-Item $root | New-Diagram -Type Flowchart -Title Shop).Source | Should -Match 'App --> Core'
        (Get-Item $root | New-Diagram).Type | Should -Be 'TreeView'
        (Get-Item "$root/All.slnx" | New-Diagram -Type TreeView).Type | Should -Be 'TreeView'
    }

    It 'warns of a reference that leads nowhere, and of -Package without projects' {
        Remove-Item "$root/Core" -Recurse
        $null = Get-Item "$root/App/App.csproj" | New-Diagram -WarningVariable said -WarningAction SilentlyContinue
        $said | Should -Match 'App.csproj\(1\)'
        $null = Get-Item $root | New-Diagram -Package -WarningVariable said -WarningAction SilentlyContinue
        $said | Should -Match '-Package'
    }
}

Describe 'Start-DiagramServer' {
    It 'answers an assistant, and prints nothing else' {
        $start = [System.Diagnostics.ProcessStartInfo]::new($pwshPath, [string[]] ($pwshDll + '-NoProfile', '-NonInteractive', '-Command', "Import-Module '$modulePath'; Start-DiagramServer"))
        $start.RedirectStandardInput = $start.RedirectStandardOutput = $true
        $server = [System.Diagnostics.Process]::Start($start)
        try {
            $ask = {
                param($message)
                $server.StandardInput.WriteLine(($message | ConvertTo-Json -Compress -Depth 9))
                $server.StandardInput.Flush()
                $answer = $server.StandardOutput.ReadLineAsync()
                $answer.Wait(30000) | Should -BeTrue
                $answer.Result | ConvertFrom-Json
            }
            $hello = & $ask @{ jsonrpc = '2.0'; id = 1; method = 'initialize'; params = @{ protocolVersion = '2025-06-18'; capabilities = @{}; clientInfo = @{ name = 'test'; version = '1' } } }
            $hello.result.serverInfo.name | Should -Be 'diagramma'
            $server.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}')
            $checked = & $ask @{ jsonrpc = '2.0'; id = 2; method = 'tools/call'; params = @{ name = 'check_diagram'; arguments = @{ source = "flowchart LR`nA[" } } }
            $checked.result.content[0].text | Should -Match 'line 2, column 2: error DGM102'
            # The examples have to be in the module.
            $types = & $ask @{ jsonrpc = '2.0'; id = 3; method = 'tools/call'; params = @{ name = 'diagram_types'; arguments = @{} } }
            $types.result.isError | Should -Not -BeTrue
            $types.result.content[0].text | Should -Match 'flowchart'
            $server.StandardInput.Close()
            $server.WaitForExit(20000) | Should -BeTrue
            $server.ExitCode | Should -Be 0
        }
        finally {
            if (-not $server.HasExited) {
                $server.Kill()
            }
            $server.Dispose()
        }
    }
}
