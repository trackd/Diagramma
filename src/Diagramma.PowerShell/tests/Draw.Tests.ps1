#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $png = [byte[]] (0x89, 0x50, 0x4E, 0x47)
}

Describe 'Convert-Diagram' {
    It 'makes a string of <_>' -ForEach 'Svg', 'Text', 'Sixel', 'Kitty', 'ITerm2', 'Mermaid', 'CSharp' {
        $made = $flow | Convert-Diagram -To $_
        $made | Should -BeOfType ([string])
        $made | Should -HaveCount 1
    }

    It 'makes one byte array of a PNG' {
        $made = $flow | Convert-Diagram Png
        , $made | Should -BeOfType ([byte[]])
        $made[0..3] | Should -Be $png
    }

    It 'takes text, a diagram, a builder and what a job gives back' {
        $svg = $flow | Convert-Diagram Svg
        $svg | Should -BeLike '<svg*Start*'
        New-Diagram Pie { $diagram.Slice('a', 1) } | Convert-Diagram Svg | Should -BeLike '<svg*'
        [Diagramma.Mermaid.MermaidDiagram]::PieChart().Slice('a', 1) | Convert-Diagram Svg | Should -BeLike '<svg*'
        $again = [System.Management.Automation.PSSerializer]::Deserialize([System.Management.Automation.PSSerializer]::Serialize((New-Diagram Pie { $diagram.Slice('a', 1) } -Title 'T')))
        ($again | Convert-Diagram Mermaid) | Should -BeLike '*"a" : 1*'
        Convert-Diagram Svg -InputObject $flow | Should -Be $svg
    }

    It 'draws the type that the diagram names with the kind of characters that were asked for' {
        $flow | Convert-Diagram Text -Charset Ascii | Should -Not -Match '[^\x00-\x7f]'
        $flow | Convert-Diagram Text | Should -Match '[^\x00-\x7f]'
        ($flow | Convert-Diagram Text -Width 200).Split("`n").Count | Should -BeLessThan ($flow | Convert-Diagram Text -Width 20).Split("`n").Count
    }

    It 'makes a picture larger with -Scale' {
        $width = { param($bytes) [System.Buffers.Binary.BinaryPrimitives]::ReadInt32BigEndian([byte[]] $bytes[16..19]) }
        (& $width ($flow | Convert-Diagram Png -Scale 3)) | Should -Be (3 * (& $width ($flow | Convert-Diagram Png)))
    }

    It 'goes on after a diagram with a mistake' {
        $found = @()
        $made = "flowchart LR`nA --> [", $flow | Convert-Diagram Svg -ErrorAction SilentlyContinue -ErrorVariable found
        $made | Should -HaveCount 1
        $found | Should -HaveCount 1
        $found[0] | Get-ErrorId | Should -Be 'DGM102'
        $found[0].CategoryInfo.Category | Should -Be 'ParserError'
        $found[0].TargetObject.Source | Should -Match 'A -->'
        { "flowchart LR`nA --> [" | Convert-Diagram Svg -ErrorAction Stop } | Should -Throw
    }

    It 'says what an object is that it cannot take' {
        Get-WrittenError { [CmdletBinding()]param() 5 | Convert-Diagram Svg } | Get-ErrorId | Should -Be 'InputNotSupported'
        Get-WrittenError { [CmdletBinding()]param() $null | Convert-Diagram Svg } | Get-ErrorId | Should -Be 'NoInput'
        $written = Get-WrittenError { [CmdletBinding()]param() Get-Item -LiteralPath $PSCommandPath | Convert-Diagram Svg }
        $written | Get-ErrorId | Should -Be 'FileNotRead'
        "$written" | Should -Match 'Import-Diagram'
        "$(Get-WrittenError { [CmdletBinding()]param() 'flowchart LR', 'A --> B' | Select-Object -Last 1 | Convert-Diagram Svg })" | Should -Not -BeNullOrEmpty
    }
}

Describe '-Theme, -Background' {
    BeforeAll {
        # For the drawings of two texts to be the same, without the text itself.
        $plain = @{ To = 'Svg'; Option = @{ IncludeSource = $false } }
    }

    It 'draws <_>' -ForEach 'Default', 'Neutral', 'Dark', 'Forest', 'Base', 'Classic', 'ClassicDark', 'Redux', 'ReduxColor', 'ReduxDark', 'ReduxDarkColor', 'Neo', 'NeoDark', 'None', 'redux-dark', 'NEO' {
        $flow | Convert-Diagram Svg -Theme $_ | Should -BeLike '<svg*'
    }

    It 'draws a name as the library draws a diagram that names it' {
        foreach ($name in 'Dark', 'Neutral', 'Forest', 'Base', 'Redux', 'ReduxDark', 'ReduxColor', 'Neo', 'NeoDark') {
            $written = ($name -creplace '(?<=.)([A-Z])', '-$1').ToLowerInvariant()
            $flow | Convert-Diagram @plain -Theme $name | Should -Be ("---`nconfig:`n  theme: $written`n---`n$flow" | Convert-Diagram @plain) -Because $name
        }
    }

    It 'wins over the theme in the diagram' {
        "---`nconfig:`n  theme: dark`n---`n$flow" | Convert-Diagram @plain -Theme Default | Should -Be ($flow | Convert-Diagram @plain -Theme Default)
    }

    It 'takes sizes and fonts as the diagram would, and texts from data as they are' {
        $flow | Convert-Diagram Svg -Theme @{ fontSize = '30px' } | Should -Match 'font-size="30"'
        $flow | Convert-Diagram Svg -Theme @{ Base = 'Neo'; useGradient = $false } | Should -Not -Match 'linearGradient'
        $flow | Convert-Diagram Svg -Theme @{ mainBkg = "red`"`n  securityLevel: loose" } | Should -BeLike '<svg*'
        $own = "---`nconfig:`n  theme: forest`n  themeVariables:`n    mainBkg: '#111111'`n---`n$flow"
        $own | Convert-Diagram @plain -Theme Neutral | Should -Be ($flow | Convert-Diagram @plain -Theme Neutral)
    }

    It 'draws a theme on a diagram whose own text may set nothing' {
        $flow | Convert-Diagram Svg -Theme Dark -Security Stricter | Should -Not -Be ($flow | Convert-Diagram Svg -Security Stricter)
    }

    It 'gives the lines of the diagram as it is with a mistake in it' {
        $written = Get-WrittenError { [CmdletBinding()]param() "flowchart LR`nA --> [" | Convert-Diagram Svg -Theme Dark }
        "$written" | Should -Match 'line 2, column 7'
    }

    It 'takes a hashtable of variables, over a base' {
        $flow | Convert-Diagram Svg -Theme @{ mainBkg = '#123456' } | Should -Match '#123456'
        $flow | Convert-Diagram Svg -Theme @{ Base = 'Dark' } | Should -Be ($flow | Convert-Diagram Svg -Theme Dark)
    }

    It 'warns of a variable that no theme has, and names the nearest' {
        $said = @()
        $flow | Convert-Diagram Svg -Theme @{ primaryColr = '#123456' } -WarningVariable said -WarningAction SilentlyContinue | Should -BeLike '<svg*'
        "$said" | Should -Match "'primaryColor'"
    }

    It 'warns of none that Mermaid documents' {
        $said = @()
        $documented = 'darkMode', 'background', 'fontFamily', 'fontSize', 'primaryColor', 'primaryTextColor', 'primaryBorderColor', 'secondaryColor', 'secondaryBorderColor',
            'secondaryTextColor', 'tertiaryColor', 'tertiaryBorderColor', 'tertiaryTextColor', 'noteBkgColor', 'noteTextColor', 'noteBorderColor', 'lineColor', 'textColor', 'mainBkg',
            'errorBkgColor', 'errorTextColor', 'nodeBorder', 'clusterBkg', 'clusterBorder', 'defaultLinkColor', 'titleColor', 'edgeLabelBackground', 'nodeTextColor', 'actorBkg', 'actorBorder',
            'actorTextColor', 'actorLineColor', 'signalColor', 'signalTextColor', 'labelBoxBkgColor', 'labelBoxBorderColor', 'labelTextColor', 'loopTextColor', 'activationBorderColor',
            'activationBkgColor', 'sequenceNumberColor', 'pie1', 'pie12', 'pieTitleTextSize', 'pieTitleTextColor', 'pieSectionTextSize', 'pieSectionTextColor', 'pieLegendTextSize',
            'pieLegendTextColor', 'pieStrokeColor', 'pieStrokeWidth', 'pieOuterStrokeWidth', 'pieOuterStrokeColor', 'pieOpacity', 'altBackground', 'classText', 'fillType0', 'fillType7'
        foreach ($name in $documented) {
            $null = $flow | Convert-Diagram Mermaid -Theme @{ $name = '1' } -WarningVariable +said -WarningAction SilentlyContinue
        }
        $said | Should -BeNullOrEmpty
    }

    It 'leaves the hashtable as it was' {
        $table = @{ Base = 'Dark'; mainBkg = '#123456' }
        $null = $flow | Convert-Diagram Svg -Theme $table
        $table.Count | Should -Be 2
    }

    It 'refuses a name that is none, and says which it may have been' {
        Get-ThrownId { $flow | Convert-Diagram Svg -Theme Drak } | Should -Be 'InvalidTheme'
        { $flow | Convert-Diagram Svg -Theme Drak } | Should -Throw "*'Dark'*"
    }

    It 'paints the page in the colour of -Background' {
        $flow | Convert-Diagram Svg -Background '#0abcde' | Should -Match '#0abcde'
        $flow | Convert-Diagram Svg -Background '#0abcde' -Theme None | Should -Match '#0abcde'
        $flow | Convert-Diagram Svg -Background transparent | Should -Not -Match '<rect width="100%"'
        $flow | Convert-Diagram Svg -Background rebeccapurple | Should -Match '#663399'
        Get-ThrownId { $flow | Convert-Diagram Svg -Background nocolour } | Should -Be 'InvalidBackgroundColor'
    }
}

Describe '-Option' {
    It 'sets the layout and what is in it' {
        $flow | Convert-Diagram Svg -Option @{ RankSpacing = 200 } | Should -Not -Be ($flow | Convert-Diagram Svg)
        $flow | Convert-Diagram Svg -Option @{ Svg = @{ IdPrefix = 'mine' } } | Should -Match 'mine'
        ($flow | Convert-Diagram Png -Option @{ Raster = @{ Scale = 2 } }).Length | Should -Be ($flow | Convert-Diagram Png -Scale 2).Length
    }

    It 'takes an object of the library, and changes nothing in it' {
        $layout = [Diagramma.PixelLayoutOptions]::new()
        $null = $flow | Convert-Diagram Svg -Option $layout -Theme Dark -Width 100
        $layout.Width | Should -BeNullOrEmpty
        $layout.Theme | Should -Be ([Diagramma.PixelLayoutOptions]::new().Theme)
    }

    It 'refuses <Id>: <Option>' -ForEach @(
        @{ Id = 'UnknownOptionKey'; Text = "*'NodeSpacing'*"; Option = @{ NodeSpacin = 3 } }
        @{ Id = 'UnknownOptionKey'; Text = "*'Scale'*"; Option = @{ Raster = @{ Scal = 3 } } }
        @{ Id = 'UnknownOptionKey'; Text = '*-Width*'; Option = @{ Width = 3 } }
        @{ Id = 'InvalidOptionValue'; Text = '*NodeSpacing*'; Option = @{ NodeSpacing = 'wide' } }
        @{ Id = 'InvalidOption'; Text = '*hashtable*'; Option = 5 }
    ) {
        Get-ThrownId { $flow | Convert-Diagram Svg -Option $Option } | Should -Be $Id
        { $flow | Convert-Diagram Svg -Option $Option } | Should -Throw $Text
    }
}

Describe '-Security' {
    It 'takes a name, a hashtable and a profile' {
        $link = "flowchart LR`nA`nclick A `"https://example.com`""
        $link | Convert-Diagram Svg | Should -Match 'example\.com'
        $link | Convert-Diagram Svg -Security @{ Base = 'Standard'; AllowedHosts = @('other.example') } | Should -Not -Match 'href="https://example\.com'
        $link | Convert-Diagram Svg -Security Stricter -Option @{ IncludeSource = $false } | Should -Not -Match 'example\.com'
        $link | Convert-Diagram Svg -Security ([Diagramma.SecurityProfile]::Strict) | Should -BeLike '<svg*'
    }

    It 'stops at the limits, with the id of the library' {
        $written = Get-WrittenError { [CmdletBinding()]param() $flow | Convert-Diagram Svg -Security @{ Base = 'Strict'; MaxSourceLength = 5 } }
        $written | Get-ErrorId | Should -Match '^DGM\d+$'
        $written.CategoryInfo.Category | Should -Be 'LimitsExceeded'
        Get-WrittenError { [CmdletBinding()]param() $flow | Convert-Diagram Svg -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') } } | Get-ErrorId | Should -Match '^DGM\d+$'
        Get-WrittenError { [CmdletBinding()]param() $flow | Convert-Diagram Text -Security @{ Base = 'Strict'; AllowedTypes = @('PieChart') } } | Get-ErrorId | Should -Match '^DGM\d+$'
    }

    It 'refuses <Id>' -ForEach @(
        @{ Id = 'SecurityWithoutBase'; Security = @{ Deadline = '00:00:05' } }
        @{ Id = 'UnknownSecurityKey'; Security = @{ Base = 'Strict'; Deadlin = '00:00:05' } }
        @{ Id = 'InvalidSecurityValue'; Security = @{ Base = 'Strict'; Deadline = 'soon' } }
        @{ Id = 'InvalidSecurity'; Security = 'Strickt' }
    ) {
        Get-ThrownId { $flow | Convert-Diagram Svg -Security $Security } | Should -Be $Id
    }
}

Describe 'Show-Diagram' {
    It 'draws text where no picture is sure to show' {
        $flow | Show-Diagram | Should -Match 'Start'
        $flow | Show-Diagram -As Text -Charset Ascii | Should -Match '\+-'
    }

    It 'draws the picture that is asked for' {
        $flow | Show-Diagram -As Sixel | Should -BeLike "`eP*"
        $flow | Show-Diagram -As Kitty | Should -BeLike "`e_G*"
        $flow | Show-Diagram -As ITerm2 | Should -BeLike "`e]1337;*"
    }

    It 'has no text for a chart, and says so' {
        Get-WrittenError { [CmdletBinding()]param() 1, 2 | New-DiagramChart | Show-Diagram -As Text } | Get-ErrorId | Should -Be 'ChartNotSupported'
        1, 2 | New-DiagramChart | Show-Diagram -As Sixel | Should -BeLike "`eP*"
    }
}

Describe 'Stopping' {
    It 'ends a long drawing soon after Ctrl+C' {
        # A few seconds of work: thousands of nodes on the drawing side, in one call of the library.
        $large = [System.Text.StringBuilder]::new("flowchart LR`n")
        foreach ($i in 1..150000) {
            $null = $large.Append('n').Append($i).Append(' --> n').Append(($i * 7) % 150000).Append("`n")
        }
        $shell = [powershell]::Create()
        try {
            $null = $shell.AddScript('param($module) Import-Module $module; "pie" | Convert-Diagram Svg').AddArgument($modulePath).Invoke()
            $shell.Commands.Clear()
            $null = $shell.AddScript('param($source) $source | Convert-Diagram Svg -Option @{ MaxNodes = 1000000; MaxEdges = 1000000 }').AddArgument($large.ToString())
            $running = $shell.BeginInvoke()
            Start-Sleep -Milliseconds 400
            $running.IsCompleted | Should -BeFalse -Because 'there must be something to stop'
            $clock = [System.Diagnostics.Stopwatch]::StartNew()
            $shell.Stop()
            $clock.ElapsedMilliseconds | Should -BeLessThan 1500
            $shell.InvocationStateInfo.State | Should -Be 'Stopped'
        }
        finally {
            $shell.Dispose()
        }
    }
}
