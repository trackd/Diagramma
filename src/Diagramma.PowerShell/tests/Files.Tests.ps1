#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $fence = '```'
}

Describe 'Import-Diagram' {
    BeforeAll {
        $folder = Join-Path $TestDrive 'in'
        $null = New-Item -ItemType Directory -Path $folder
        $mermaid = Join-Path $folder 'flow.mmd'
        Set-Content -LiteralPath $mermaid -Value $flow
        $odd = Join-Path $folder 'odd[1].mmd'
        Set-Content -LiteralPath $odd -Value "pie`n`"a`" : 1"
        $markdown = Join-Path $folder 'notes.md'
        Set-Content -LiteralPath $markdown -Value @"
# Notes

> $($fence)mermaid
> pie
> "a" : 1
> $fence

$($fence)text
$($fence)mermaid is no fence in here
$fence

- ~~~mermaid
  flowchart LR
    A --> B
  ~~~

````````markdown
$($fence)mermaid
pie
$fence
````````

:::mermaid
flowchart LR
A --> [
:::
"@
    }

    It 'reads a file, with its name and place' {
        $read = Import-Diagram $mermaid
        $read.Type | Should -Be 'Flowchart'
        $read.Name | Should -Be 'flow'
        $read.Path | Should -Be $mermaid
        $read.Line | Should -Be 1
    }

    It 'reads every mermaid block of a Markdown file, with its line' {
        $read = Import-Diagram $markdown
        $read | Should -HaveCount 3
        $read.Type | Should -Be @('PieChart', 'Flowchart', 'Flowchart')
        $lines = Get-Content -LiteralPath $markdown
        foreach ($one in $read) {
            $lines[$one.Line - 1] | Should -BeLike "*$($one.Source.Split("`n")[0])"
        }
        $read[1].Source | Should -Be "flowchart LR`n  A --> B"
    }

    It 'takes wildcards in -Path, and characters as they are in -LiteralPath and from the pipeline' {
        (Import-Diagram (Join-Path $folder '*.mmd')) | Should -HaveCount 2
        Import-Diagram $odd -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
        (Import-Diagram -LiteralPath $odd).Type | Should -Be 'PieChart'
        (Get-Item -LiteralPath $odd | Import-Diagram).Type | Should -Be 'PieChart'
        ($mermaid | Import-Diagram).Name | Should -Be 'flow'
    }

    It 'reads from where PowerShell is, not from where the process is' {
        Push-Location -LiteralPath $folder
        try {
            (Import-Diagram flow.mmd).Path | Should -Be $mermaid
        }
        finally {
            Pop-Location
        }
    }

    It 'writes <Id> for <Path>, and reads the next' -ForEach @(
        @{ Id = 'PathNotFound'; Path = 'nothing.mmd' }
        @{ Id = 'NotAFile'; Path = 'Env:PATH' }
        @{ Id = 'PathIsFolder'; Path = '.' }
        @{ Id = 'PathNotFound'; Path = 'nodrive:\x.mmd' }
    ) {
        $found = @()
        Import-Diagram $Path, $mermaid -ErrorAction SilentlyContinue -ErrorVariable found | Should -HaveCount 1
        $found[0] | Get-ErrorId | Should -Be $Id
    }

    It 'gives the place in the file with a mistake' {
        $written = Get-WrittenError { [CmdletBinding()]param() Import-Diagram $markdown | Convert-Diagram Svg }
        $written | Should -HaveCount 1
        $line = (Get-Content -LiteralPath $markdown | Select-String -SimpleMatch 'A --> [').LineNumber
        $written[0].ErrorDetails.Message | Should -BeLike "*notes.md:$($line):*"
    }

    It 'keeps out what -Security does not allow' {
        $found = @()
        Import-Diagram $markdown -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') } -ErrorAction SilentlyContinue -ErrorVariable found | Should -HaveCount 1
        $found | Should -HaveCount 2
    }
}

Describe 'Export-Diagram' {
    BeforeEach {
        $out = Join-Path $TestDrive ([guid]::NewGuid().ToString())
        $null = New-Item -ItemType Directory -Path $out
    }

    It 'writes <Extension> by the name of the file' -ForEach @(
        @{ Extension = '.svg'; Start = '<svg' }
        @{ Extension = '.txt'; Start = '' }
        @{ Extension = '.mmd'; Start = 'flowchart' }
        @{ Extension = '.cs'; Start = '#:property' }
    ) {
        $file = Join-Path $out "a$Extension"
        $flow | Export-Diagram $file | Should -BeNullOrEmpty
        [System.IO.File]::ReadAllText($file).StartsWith($Start) | Should -BeTrue
        [System.IO.File]::ReadAllBytes($file)[0] | Should -Not -Be 0xEF
    }

    It 'writes a PNG, and outputs the file with -PassThru' {
        $file = $flow | Export-Diagram (Join-Path $out 'a.png') -PassThru
        $file | Should -BeOfType ([System.IO.FileInfo])
        [System.IO.File]::ReadAllBytes($file.FullName)[1..3] | Should -Be ([byte[]] [char[]] 'PNG')
    }

    It 'writes a file per diagram into a folder, and loses none' {
        $names = 'a', 'A', 'a', 'CON', '../up', "x`ny:*?", '', '...' | ForEach-Object {
            $title = $_
            $made = if ($title) { New-Diagram Pie { $diagram.Slice('a', 1) } -Title $title } else { New-Diagram Pie { $diagram.Slice('a', 1) } }
            $made
        } | Export-Diagram $out -PassThru
        $names | Should -HaveCount 8
        # -Force: a name that starts with a dot is a hidden file on Linux and macOS.
        Get-ChildItem -LiteralPath $out -Force | Should -HaveCount 8
        $names.DirectoryName | Select-Object -Unique | Should -Be $out
        $names.Name | Should -Contain '_CON.svg'
        $names.Name | Should -Contain '.._up.svg'
        $names.Name | Should -Contain 'PieChart.svg'
    }

    It 'writes nothing with -WhatIf' {
        $flow | Export-Diagram (Join-Path $out 'a.svg') -WhatIf
        $flow | Export-Diagram (Join-Path $out 'new' 'a.svg') -Force -WhatIf
        Get-ChildItem -LiteralPath $out | Should -BeNullOrEmpty
    }

    It 'needs -Force for a folder that is not there' {
        $file = Join-Path $out 'new' 'a.svg'
        Get-WrittenError { [CmdletBinding()]param() $flow | Export-Diagram $file } | Get-ErrorId | Should -Be 'FolderNotFound'
        $flow | Export-Diagram $file -Force
        $file | Should -Exist
    }

    It 'keeps a file with -NoClobber, and writes over a read-only one with -Force alone' {
        $file = Join-Path $out 'a.svg'
        Set-Content -LiteralPath $file -Value 'old'
        Get-WrittenError { [CmdletBinding()]param() $flow | Export-Diagram $file -NoClobber } | Get-ErrorId | Should -Be 'FileExists'
        Get-Content -LiteralPath $file | Should -Be 'old'
        Set-ItemProperty -LiteralPath $file -Name IsReadOnly -Value $true
        # Nothing is read-only for root.
        if ($IsWindows -or [System.Environment]::UserName -ne 'root') {
            Get-WrittenError { [CmdletBinding()]param() $flow | Export-Diagram $file } | Get-ErrorId | Should -Be 'NotWritten'
        }
        $flow | Export-Diagram $file -Force
        Get-Content -LiteralPath $file -Raw | Should -BeLike '<svg*'
    }

    It 'leaves an older file alone when the diagram has a mistake' {
        $file = Join-Path $out 'a.svg'
        Set-Content -LiteralPath $file -Value 'old'
        'flowchart LR; A --> [' | Export-Diagram $file -ErrorAction SilentlyContinue
        Get-Content -LiteralPath $file | Should -Be 'old'
    }

    It 'does not write a second diagram over the first' {
        $file = Join-Path $out 'a.mmd'
        $written = Get-WrittenError { [CmdletBinding()]param() $flow, 'pie' | Export-Diagram $file }
        $written | Get-ErrorId | Should -Be 'SecondDiagram'
        Get-Content -LiteralPath $file -Raw | Should -Be $flow
    }

    It 'takes the characters of -LiteralPath as they are' {
        $file = Join-Path $out 'a[1].svg'
        $flow | Export-Diagram -LiteralPath $file
        Test-Path -LiteralPath $file | Should -BeTrue
    }

    It 'refuses <Id>' -ForEach @(
        @{ Id = 'UnknownExtension'; Path = 'x.docx' }
        @{ Id = 'UnknownExtension'; Path = 'x' }
        @{ Id = 'NotAFile'; Path = 'Env:x.svg' }
        @{ Id = 'PathNotFound'; Path = 'nodrive:\x.svg' }
    ) {
        Get-ThrownId { $flow | Export-Diagram $Path } | Should -Be $Id
    }

    It 'writes a chart as a picture, and not as text' {
        1, 2 | New-DiagramChart -Title 'T' | Export-Diagram $out
        Join-Path $out 'T.svg' | Should -Exist
        Get-WrittenError { [CmdletBinding()]param() 1, 2 | New-DiagramChart | Export-Diagram $out -Format Mermaid } | Get-ErrorId | Should -Be 'ChartNotSupported'
    }
}

Describe 'The Mermaid text in a picture' {
    BeforeAll {
        $folder = Join-Path $TestDrive 'pictures'
        $null = New-Item -ItemType Directory -Path $folder
        $text = "%% for me: <!-- a --> ]]> &amp; Zoë 日本 🚀`r`nflowchart LR`n  A[`"Zoë & 日本 🚀`"] --> B[`"<b>ok</b>`"]`n"
        $svg = Join-Path $folder 'full.svg'
        $png = Join-Path $folder 'full.png'
        $text | Export-Diagram $svg
        $text | Export-Diagram $png
        $bare = Join-Path $folder 'bare.svg'
        $flow | Export-Diagram $bare -NoSource
    }

    It 'comes back as it was from <_>' -ForEach 'svg', 'png' {
        $file = Join-Path $folder "full.$_"
        $read = Import-Diagram $file
        $read.Source | Should -BeExactly $text
        $read.Type | Should -Be 'Flowchart'
        $read.Name | Should -Be 'full'
        $read.Path | Should -Be $file
        $read.Line | Should -Be 1
        $upper = Join-Path $folder "UPPER.$($_.ToUpperInvariant())"
        Copy-Item -LiteralPath $file -Destination $upper
        (Import-Diagram $upper).Source | Should -BeExactly $text
    }

    It 'can be changed and written back' {
        $file = Join-Path $folder 'change.svg'
        $flow | Export-Diagram $file
        Import-Diagram $file | Edit-Diagram -Element A -Label 'Begin' | Export-Diagram $file
        (Import-Diagram $file).Source | Should -BeExactly $flow.Replace('[Start]', '["Begin"]')
    }

    It 'is left out by -NoSource, also against -Option, from <_>' -ForEach 'svg', 'png' {
        $file = Join-Path $folder "without.$_"
        $flow | Export-Diagram $file -NoSource -Option @{ IncludeSource = $true }
        Get-WrittenError { [CmdletBinding()]param() Import-Diagram $file } | Get-ErrorId | Should -Be 'NoSourceInPicture'
        $flow | Export-Diagram $file -Option @{ IncludeSource = $false }
        Get-WrittenError { [CmdletBinding()]param() Import-Diagram $file } | Get-ErrorId | Should -Be 'NoSourceInPicture'
        $flow | Export-Diagram $file
        (Import-Diagram $file).Source | Should -BeExactly $flow
    }

    It 'is not missed by -NoSource in other files and charts' {
        $file = Join-Path $folder 'other.mmd'
        $flow | Export-Diagram $file -NoSource
        Get-Content -LiteralPath $file -Raw | Should -BeExactly $flow
        $flow | Export-Diagram (Join-Path $folder 'other.txt') -NoSource
        Join-Path $folder 'other.txt' | Should -Exist
        $chart = Join-Path $folder 'chart.svg'
        1, 2 | New-DiagramChart | Export-Diagram $chart -NoSource
        Get-WrittenError { [CmdletBinding()]param() Import-Diagram $chart } | Get-ErrorId | Should -Be 'NoSourceInPicture'
    }

    It 'is in what Convert-Diagram gives, unless -Option says no' {
        $file = Join-Path $folder 'converted.svg'
        [System.IO.File]::WriteAllText($file, ($text | Convert-Diagram Svg))
        (Import-Diagram $file).Source | Should -BeExactly $text
        $file = Join-Path $folder 'converted.png'
        [System.IO.File]::WriteAllBytes($file, ($text | Convert-Diagram Png))
        (Import-Diagram $file).Source | Should -BeExactly $text
        $flow | Convert-Diagram Svg -Option @{ IncludeSource = $false } | Should -Not -BeLike '*<metadata>*'
    }

    It 'is an error of its own file for <Name>, and the next is read' -ForEach @(
        @{ Name = 'a picture without it' }
        @{ Name = 'a PNG that is cut off' }
        @{ Name = 'a text named .png' }
        @{ Name = 'an empty file' }
    ) {
        $file = switch ($Name) {
            'a picture without it' { $bare }
            'a PNG that is cut off' {
                $cut = Join-Path $folder 'cut.png'
                [System.IO.File]::WriteAllBytes($cut, [System.IO.File]::ReadAllBytes($png)[0..59])
                $cut
            }
            'a text named .png' {
                $named = Join-Path $folder 'text.png'
                Set-Content -LiteralPath $named -Value $flow
                $named
            }
            'an empty file' {
                $empty = Join-Path $folder 'empty.svg'
                $null = New-Item -ItemType File -Path $empty -Force
                $empty
            }
        }
        $found = @()
        (Import-Diagram $file, $svg -ErrorAction SilentlyContinue -ErrorVariable found).Path | Should -Be $svg
        $found | Should -HaveCount 1
        $found[0] | Get-ErrorId | Should -Be 'NoSourceInPicture'
        $found[0].TargetObject | Should -Be $file
        $found = @()
        Test-Diagram -Path $file, $svg -ErrorAction SilentlyContinue -ErrorVariable found | Should -BeTrue
        $found[0] | Get-ErrorId | Should -Be 'NoSourceInPicture'
    }

    It 'is tested by Test-Diagram' {
        Get-Item -LiteralPath $svg, $png | Test-Diagram | Should -Be @($true, $true)
        (Test-Diagram -Path $svg -Detailed -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') }).Path | Should -Be $svg
    }

    It 'has the theme of a hashtable in it, so it draws the same again' {
        $file = Join-Path $folder 'themed.svg'
        $flow | Export-Diagram $file -Theme @{ Base = 'Forest'; primaryColor = '#ffd8a8' }
        $again = Join-Path $folder 'again.svg'
        Import-Diagram $file | Export-Diagram $again
        Get-Content -LiteralPath $again -Raw | Should -BeExactly (Get-Content -LiteralPath $file -Raw)
    }

    It 'has to be what -Security allows' {
        $found = @()
        Import-Diagram $svg -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') } -ErrorAction SilentlyContinue -ErrorVariable found | Should -BeNullOrEmpty
        $found | Should -HaveCount 1
    }

    It 'writes nothing with -WhatIf' {
        $file = Join-Path $folder 'never.svg'
        $flow | Export-Diagram $file -NoSource -WhatIf
        $file | Should -Not -Exist
    }
}

Describe 'Test-Diagram' {
    It 'says true or false' {
        $flow | Test-Diagram | Should -BeTrue
        'flowchart LR; A --> [' | Test-Diagram | Should -BeFalse
        'nothing' | Test-Diagram | Should -BeFalse
        $flow | Test-Diagram | Should -BeOfType ([bool])
    }

    It 'says so when the text is the name of a file' {
        Set-Content -LiteralPath (Join-Path $TestDrive 'named.mmd') -Value $flow
        Push-Location -LiteralPath $TestDrive
        try {
            Test-Diagram named.mmd -WarningAction SilentlyContinue -WarningVariable said | Should -BeFalse
            $said | Should -BeLike "*'named.mmd' is the name of a file*-Path*"
            Test-Diagram -Path named.mmd -WarningVariable said | Should -BeTrue
            $said | Should -BeNullOrEmpty
        }
        finally {
            Pop-Location
        }
    }

    It 'says what is wrong and where with -Detailed, and nothing for a good one' {
        $flow | Test-Diagram -Detailed | Should -BeNullOrEmpty
        $found = "flowchart LR`nA --> [" | Test-Diagram -Detailed
        $found.Code | Should -Be 'DGM102'
        $found.Severity | Should -Be 'Error'
        $found.Line | Should -Be 2
        $found.Column | Should -Be 7
    }

    It 'fails for warnings with -Strict' {
        $warned = "---`nconfig:`n  nosuchkey: 1`n---`n$flow"
        ($warned | Test-Diagram -Detailed).Severity | Should -Be 'Warning'
        $warned | Test-Diagram | Should -BeTrue
        $warned | Test-Diagram -Strict | Should -BeFalse
    }

    It 'reads files, with the line in the file' {
        $file = Join-Path $TestDrive 'bad.md'
        Set-Content -LiteralPath $file -Value "text`n$($fence)mermaid`nflowchart LR`nA --> [`n$fence"
        (Test-Diagram -Path $file -Detailed).Line | Should -Be 4
        Test-Diagram -LiteralPath $file | Should -BeFalse
        Get-Item -LiteralPath $file | Test-Diagram | Should -BeFalse
        (Import-Diagram $file | Test-Diagram -Detailed).Path | Should -Be $file
    }

    It 'fails for what -Security does not allow' {
        $flow | Test-Diagram -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') } | Should -BeFalse
        $flow | Test-Diagram -Security @{ Base = 'Strict'; MaxSourceLength = 5 } | Should -BeFalse
        ($flow | Test-Diagram -Detailed -Security @{ Base = 'Strict'; MaxSourceLength = 5 }).Code | Should -Match '^DGM\d+$'
    }
}

Describe 'Import-Diagram -Security with allowed types' {
    It 'refuses another type, also in a diagram with mistakes' {
        Set-Content -LiteralPath (Join-Path $TestDrive 'broken-pie.mmd') -Value "pie`n`"a`" : x`n`"b`" 3"
        $errors = @()
        $out = Import-Diagram -Path (Join-Path $TestDrive 'broken-pie.mmd') -Security @{ Base = 'Strict'; AllowedTypes = 'Flowchart' } -ErrorAction SilentlyContinue -ErrorVariable errors
        $out | Should -BeNullOrEmpty
        $errors | Should -HaveCount 1
    }

    It 'reads an allowed type with mistakes, which are for the commands that draw it' {
        Set-Content -LiteralPath (Join-Path $TestDrive 'broken-flow.mmd') -Value "flowchart LR`nA[Start --> B"
        $errors = @()
        $out = Import-Diagram -Path (Join-Path $TestDrive 'broken-flow.mmd') -Security @{ Base = 'Strict'; AllowedTypes = 'Flowchart' } -ErrorAction SilentlyContinue -ErrorVariable errors
        $errors | Should -BeNullOrEmpty
        $out.Type | Should -Be 'Flowchart'
    }
}
