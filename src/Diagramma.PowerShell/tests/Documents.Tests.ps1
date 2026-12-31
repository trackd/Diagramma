#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $fence = '```'
    $text = "# Page`n`n![a](img/a.svg)`n`n${fence}mermaid`n$flow`n$fence`n`n![b](img/b.png)`n`n${fence}mermaid`npie`n'x' : 1`n$fence`n`nEnd.`n"
}

Describe 'Update-DiagramPicture' {
    BeforeEach {
        $folder = Join-Path $TestDrive ([guid]::NewGuid())
        $null = New-Item -ItemType Directory -Path $folder
        $page = Join-Path $folder 'page.md'
        [System.IO.File]::WriteAllText($page, $text)
    }

    It 'draws what is missing, once' {
        $written = Update-DiagramPicture $folder
        $written.Status | Should -Be 'Written', 'Written'
        $written.Line | Should -Be 3, 11
        $written.Document | Should -Be $page, $page
        [System.IO.File]::ReadAllBytes($written[1].Path)[1..3] | Should -Be 80, 78, 71
        Update-DiagramPicture $page | Should -BeNullOrEmpty
        Get-Item -LiteralPath $page | Update-DiagramPicture -Check | Should -BeNullOrEmpty
        [System.IO.File]::ReadAllText($page) | Should -BeExactly $text
    }

    It 'writes nothing with -Check or -WhatIf' {
        (Update-DiagramPicture $folder -Check).Status | Should -Be 'Missing', 'Missing'
        Update-DiagramPicture $folder -WhatIf | Should -BeNullOrEmpty
        Join-Path $folder 'img' | Should -Not -Exist
    }

    It 'sees that a diagram changed, and that a picture lost its diagram' {
        $null = Update-DiagramPicture $folder
        [System.IO.File]::WriteAllText($page, $text.Replace("'x' : 1", "'x' : 1`n'y' : 2").Replace("a.svg)`n", "a.svg)`n`nWords.`n"))
        $found = Update-DiagramPicture $folder -Check
        $found.Status | Sort-Object | Should -Be 'Outdated', 'Detached'
        (Update-DiagramPicture $folder -WarningVariable said -WarningAction SilentlyContinue).Status | Should -Be 'Written'
        $said | Should -Match 'a.svg'
    }

    It 'takes the ends of lines of any system for the same' {
        $null = Update-DiagramPicture $folder
        [System.IO.File]::WriteAllText($page, $text.Replace("`n", "`r`n"))
        Update-DiagramPicture $folder -Check | Should -BeNullOrEmpty
    }

    It 'keeps a picture of something else, unless forced' {
        $null = New-Item -ItemType Directory -Path "$folder/img"
        Set-Content "$folder/img/a.svg" '<svg/>'
        $null = Update-DiagramPicture $folder -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'OtherPicture'
        Get-Content "$folder/img/a.svg" | Should -Be '<svg/>'
        (Update-DiagramPicture $folder -Force).Path | Should -BeLike '*a.svg'
    }

    It 'never writes outside of the folder' {
        [System.IO.File]::WriteAllText($page, $text.Replace('img/a.svg', '../out.svg'))
        $null = Update-DiagramPicture $folder -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'PictureOutside'
        Join-Path $TestDrive 'out.svg' | Should -Not -Exist
    }

    It 'tells of a mistake, and draws the rest' {
        [System.IO.File]::WriteAllText($page, $text.Replace('B{Ok?}', 'B{Ok?'))
        (Update-DiagramPicture $folder -ErrorAction SilentlyContinue -ErrorVariable wrong).Path | Should -BeLike '*b.png'
        $wrong | Should -HaveCount 1
        $wrong[0] | Get-ErrorId | Should -BeLike 'DGM*'
    }

    It 'refuses what is no Markdown' {
        Set-Content "$folder/x.txt" 'x'
        $null = Update-DiagramPicture "$folder/x.txt" -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'NotMarkdown'
    }
}

Describe 'Export-Diagram to a Markdown file' {
    BeforeEach {
        $folder = Join-Path $TestDrive ([guid]::NewGuid())
        $null = New-Item -ItemType Directory -Path $folder
        $page = Join-Path $folder 'page.md'
        [System.IO.File]::WriteAllText($page, $text)
    }

    It 'writes a copy with pictures' {
        (Import-Diagram $page | Export-Diagram "$folder/out.md" -PassThru).Name | Should -Be 'out-1.svg', 'out-2.svg', 'out.md'
        [System.IO.File]::ReadAllText("$folder/out.md") | Should -BeExactly "# Page`n`n![a](img/a.svg)`n`n![diagram](./out-1.svg)`n`n![b](img/b.png)`n`n![diagram](./out-2.svg)`n`nEnd.`n"
    }

    It 'takes a folder and a format for the pictures, and leaves the diagrams that did not come' {
        Import-Diagram $page | Where-Object Type -EQ PieChart | Export-Diagram "$folder/out.md" -PictureFolder "$folder/pics" -Format Png -Force
        Get-ChildItem "$folder/pics" | ForEach-Object Name | Should -Be 'out-1.png'
        $copy = [System.IO.File]::ReadAllText("$folder/out.md")
        $copy | Should -Match '\./pics/out-1\.png'
        $copy | Should -Match 'flowchart LR'
    }

    It 'can be written over the file itself' {
        Import-Diagram $page | Export-Diagram $page
        [System.IO.File]::ReadAllText($page) | Should -Match 'page-2\.svg'
    }

    It 'writes nothing when a diagram has a mistake, or with -WhatIf or -NoClobber' {
        Import-Diagram $page | Export-Diagram "$folder/out.md" -WhatIf
        Set-Content "$folder/new-2.svg" 'mine'
        Import-Diagram $page | Export-Diagram "$folder/new.md" -NoClobber -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'FileExists'
        [System.IO.File]::WriteAllText($page, $text.Replace('B{Ok?}', 'B{Ok?'))
        Import-Diagram $page | Export-Diagram "$folder/out.md" -ErrorAction SilentlyContinue
        (Get-ChildItem $folder).Name | Sort-Object | Should -Be 'new-2.svg', 'page.md'
    }

    It 'keeps a diagram that was changed in the file since it was read' {
        $read = @(Import-Diagram $page)
        $newer = $text.Replace('B{Ok?}', 'B{Newer?}')
        [System.IO.File]::WriteAllText($page, $newer)
        $read | Export-Diagram $page -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'DocumentChanged'
        [System.IO.File]::ReadAllText($page) | Should -BeExactly $newer
        (Get-ChildItem $folder).Name | Should -Be 'page.md'
    }

    It 'draws a diagram as Edit-Diagram changed it' {
        Import-Diagram $page | Where-Object Type -EQ Flowchart | Edit-Diagram -Direction TopToBottom | Export-Diagram "$folder/out.md"
        (Import-Diagram "$folder/out-1.svg").Source | Should -Match 'flowchart TB'
    }

    It 'asks once for the copy and all its pictures' {
        $asked = @(Import-Diagram $page | Export-Diagram "$folder/out.md" -Verbose 4>&1 | Where-Object { $_ -is [System.Management.Automation.VerboseRecord] -and $_.Message -match 'Export diagram' })
        $asked | Should -HaveCount 1
        $asked[0].Message | Should -Match 'out-1\.svg.+out-2\.svg.+out\.md'
    }

    It 'needs diagrams of one Markdown file' {
        $flow | Export-Diagram "$folder/out.md" -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong | Get-ErrorId | Should -Be 'NotOfDocument'
        Get-ThrownId { $flow | Export-Diagram "$folder/out.svg" -PictureFolder $folder } | Should -Be 'NoDocument'
        Get-ThrownId { Import-Diagram $page | Export-Diagram "$folder/out.md" -Format Text } | Should -Be 'InvalidFormat'
    }
}

Describe '-Config and -Size' {
    It 'takes a hashtable or a JSON file' {
        $file = Join-Path $TestDrive 'mermaid.json'
        Set-Content -LiteralPath $file -Value '{"flowchart":{"nodeSpacing":150},"theme":"dark"}'
        $plain = $flow | Convert-Diagram Svg
        $given = $flow | Convert-Diagram Svg -Config $file
        $given | Should -Not -Be $plain
        $flow | Convert-Diagram Svg -Config ([ordered] @{ flowchart = @{ nodeSpacing = 150 }; theme = 'dark' }) | Should -BeExactly $given
    }

    It 'lets the diagram win' {
        $dark = "%%{init: {'theme':'dark'}}%%`n$flow"
        $dark | Convert-Diagram Svg -Config @{ theme = 'forest' } -Option @{ IncludeSource = $false } | Should -BeExactly ($dark | Convert-Diagram Svg -Option @{ IncludeSource = $false })
    }

    It 'tells of a mistake with the lines of the text' {
        $null = "flowchart LR`nA[" | Convert-Diagram Svg -Config @{ theme = 'dark' } -ErrorAction SilentlyContinue -ErrorVariable wrong
        $wrong[0].Exception.Message | Should -Match 'line 2'
    }

    It 'refuses what is no configuration' {
        $file = Join-Path $TestDrive 'bad.json'
        Set-Content -LiteralPath $file -Value '{"theme":'
        Get-ThrownId { $flow | Convert-Diagram Svg -Config $file } | Should -Be 'InvalidConfig'
        Get-ThrownId { $flow | Convert-Diagram Svg -Config (Join-Path $TestDrive 'none.json') } | Should -Be 'ConfigNotRead'
        Get-ThrownId { $flow | Convert-Diagram Svg -Config 5 } | Should -Be 'InvalidConfig'
    }

    It 'makes a PNG as large as fits in -Size' {
        $side = { param($png) [System.Buffers.Binary.BinaryPrimitives]::ReadInt32BigEndian([byte[]] $png[16..19]) }
        $plain = & $side ($flow | Convert-Diagram Png)
        $large = & $side ($flow | Convert-Diagram Png -Size ($plain * 3 + 5))
        $large | Should -Be ($plain * 3)
    }
}
