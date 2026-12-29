#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeDiscovery {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
}
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
}

Describe 'New-Diagram of .NET types' {
    It 'draws classes with their members and the lines between them' {
        $made = [System.IO.FileInfo], [System.IO.FileSystemInfo] | New-Diagram
        $made.Type | Should -Be 'Class'
        $made.Source | Should -Match 'FileSystemInfo <\|-- FileInfo'
        $made.Source | Should -Match '\+Length : long'
        $made | Test-Diagram | Should -BeTrue
    }

    It 'shows the members that -Member names, and hidden ones with -Force' {
        $made = [System.IO.FileInfo] | New-Diagram -Member 'Len*'
        $made.Source | Should -Match 'Length'
        $made.Source | Should -Not -Match 'Name'
        [System.IO.FileSystemInfo] | New-Diagram | Select-Object -ExpandProperty Source | Should -Not -Match '-_'
        $all = ([System.IO.FileSystemInfo] | New-Diagram -Force).Source
        $all | Should -Match '-_'
        $all | Should -Match '#FullPath'
        $all | Should -Not -Match 'BackingField'
    }

    It 'takes a type once' {
        ([string], [string] | New-Diagram | Get-DiagramElement) | Should -HaveCount 1
    }
}

Describe 'New-Diagram of files' {
    BeforeAll {
        $root = Join-Path $TestDrive 'root'
        foreach ($folder in 'a', 'a/b', 'a/b/c', 'a/b/c/d', 'z') {
            $null = New-Item -ItemType Directory -Path (Join-Path $root $folder) -Force
        }
        foreach ($file in 'top.txt', 'a/one.txt', 'a/b/two.txt', 'a/b/c/three.txt', 'a/b/c/d/four.txt', 'z/[x].txt') {
            Set-Content -LiteralPath (Join-Path $root $file) -Value ('x' * 100) -NoNewline
        }
        $hidden = Join-Path $root '.hidden'
        Set-Content -LiteralPath $hidden -Value 'h'
        if ($IsWindows) {
            (Get-Item -LiteralPath $hidden -Force).Attributes = 'Hidden'
        }
    }

    It 'reads one folder three levels deep, or as deep as -Depth says' {
        $made = Get-Item -LiteralPath $root | New-Diagram
        $made.Type | Should -Be 'TreeView'
        $made.Source | Should -Match 'two\.txt'
        $made.Source | Should -Not -Match 'three\.txt'
        (Get-Item -LiteralPath $root | New-Diagram -Depth 5).Source | Should -Match 'four\.txt'
        (Get-Item -LiteralPath $root | New-Diagram -Depth 0).Source | Should -Not -Match 'txt'
    }

    It 'draws several objects as they are, below the folders that are among them' {
        $made = Get-ChildItem -LiteralPath $root -Recurse -File | New-Diagram
        $made.Source | Should -Match '"a/b/two\.txt"'
        $made.Source | Should -Not -Match '"a/"'
        $all = Get-ChildItem -LiteralPath $root -Recurse | New-Diagram
        $all.Source | Should -Match '(?m)^    "two\.txt"'
    }

    It 'shows hidden files with -Force alone' {
        (Get-Item -LiteralPath $root | New-Diagram).Source | Should -Not -Match 'hidden'
        (Get-Item -LiteralPath $root | New-Diagram -Force).Source | Should -Match 'hidden'
    }

    It 'says how many are left out' {
        $said = @()
        $made = Get-Item -LiteralPath $root | New-Diagram -First 3 -WarningVariable said -WarningAction SilentlyContinue
        $made.Source.Trim().Split("`n") | Should -HaveCount 4
        "$said" | Should -Match '^\d+ more'
    }

    It 'makes a treemap in which a closed folder has its whole size' {
        $made = Get-Item -LiteralPath $root | New-Diagram -Type Treemap -Depth 1
        $made.Source | Should -Match '"a": 400'
        $made | Test-Diagram | Should -BeTrue
    }

    It 'does not follow a link in a circle' {
        $link = Join-Path $root 'z' 'loop'
        # Elsewhere than on Windows a junction is neither made nor refused.
        $null = New-Item -ItemType ($IsWindows ? 'Junction' : 'SymbolicLink') -Path $link -Target $root -ErrorAction Stop
        try {
            ((Get-Item -LiteralPath $root | New-Diagram -Depth 50).Source -split '"top\.txt"').Count | Should -Be 2
        }
        finally {
            (Get-Item -LiteralPath $link -Force).Delete()
        }
    }

    It 'takes a path once' {
        $one = Get-Item -LiteralPath (Join-Path $root 'top.txt')
        ($one, $one | New-Diagram).Source | Should -Be ($one | New-Diagram).Source
    }
}

Describe 'New-Diagram of processes' {
    It 'draws a line from a parent that is among them' {
        $hidden = $IsWindows ? @{ WindowStyle = 'Hidden' } : @{}
        $child = Start-Process -FilePath $pwshPath -ArgumentList '-NoProfile', '-Command', 'Start-Sleep -Seconds 60' -PassThru @hidden
        try {
            $made = (Get-Process -Id $PID), (Get-Process -Id $child.Id) | New-Diagram
            $made.Type | Should -Be 'Flowchart'
            $made.Source | Should -Match "p$PID --> p$($child.Id)"
            (Get-Process -Id $child.Id | New-Diagram).Source | Should -Not -Match '-->'
        }
        finally {
            $child.Kill()
            $child.Dispose()
        }
    }
}

Describe 'New-Diagram of rows' {
    It 'takes properties, script blocks and keys of hashtables' {
        $rows = [pscustomobject] @{ N = 'a'; V = 1 }, [pscustomobject] @{ N = 'b'; V = 2 }
        ($rows | New-Diagram Pie -Name N -Value { $_.V * 2 }).Source | Should -Match '"b" : 4'
        (@{ Name = 'a'; Value = 3 } | New-Diagram Pie).Source | Should -Match '"a" : 3'
        ('aa', 'b', 'aa' | Group-Object | New-Diagram Pie).Source | Should -Match '"aa" : 2'
    }

    It 'links an object to each that -To gives' {
        $made = [pscustomobject] @{ Name = 'a'; Needs = 'b', 'c' }, [pscustomobject] @{ Name = 'd'; Needs = @() } | New-Diagram Flowchart -To Needs
        $made | Get-DiagramElement | Should -HaveCount 4
        ($made | Get-DiagramElement -Link).To | Should -Be @('b', 'c')
    }

    It 'puts them in groups' {
        $rows = [pscustomobject] @{ Name = 'a'; T = 'x' }, [pscustomobject] @{ Name = 'b'; T = 'y' }, [pscustomobject] @{ Name = 'c'; T = 'x' }
        $made = $rows | New-Diagram Flowchart -Group T
        ($made | Get-DiagramElement -Group x).Id | Should -Be @('a', 'c')
    }

    It 'nests a mindmap and a tree view by -Group' {
        $rows = [pscustomobject] @{ Name = 'leaf'; P = 'mid' }, [pscustomobject] @{ Name = 'mid'; P = 'top' }
        ($rows | New-Diagram TreeView -Group P).Source | Should -Match '(?m)^"top"\n  "mid"\n    "leaf"'
        ($rows | New-Diagram Mindmap -Group P -Title 'M').Source | Should -Match '(?m)^M\n  top\n    mid\n      leaf'
        Get-ThrownId { $rows | New-Diagram Mindmap } | Should -Be 'NoTitle'
        Get-ThrownId { [pscustomobject] @{ Name = 'a'; P = 'a' } | New-Diagram TreeView -Group P } | Should -Be 'GroupsInCircle'
    }

    It 'plans tasks with an end or a length' {
        $made = [pscustomobject] @{ Name = 'a'; Start = [datetime] '2026-01-01'; Finish = [datetime] '2026-01-03' }, [pscustomobject] @{ Name = 'a'; Start = '2026-01-02'; Finish = [timespan] '1.0:0:0' } | New-Diagram Gantt
        $made | Test-Diagram | Should -BeTrue
        $made.Source.Split("`n") -match '2026-01-0' | Should -HaveCount 2
    }

    It 'has an error for each object without a value, and draws the others' {
        $found = @()
        $made = [pscustomobject] @{ Name = 'a'; Value = 1 }, [pscustomobject] @{ Name = 'b' }, [pscustomobject] @{ Name = 'c'; Value = 'much' } |
            New-Diagram Pie -ErrorAction SilentlyContinue -ErrorVariable found
        $made.Source | Should -Match '"a" : 1'
        $found | Get-ErrorId | Should -Be @('NoValue', 'NotANumber')
        [pscustomobject] @{ Name = 'b' } | New-Diagram Pie -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
    }

    It 'reports what a script block threw, with its id' {
        $written = Get-WrittenError { [CmdletBinding()]param() 1, 2 | New-Diagram Pie -Name { if ($_ -eq 2) { Write-Error 'mine' -ErrorId Mine -ErrorAction Stop }; 'n' } -Value { 1 } }
        "$written" | Should -Match 'mine'
        $written | Get-ErrorId | Should -Match 'Mine'
    }

    It 'warns of a property that no object has' {
        $said = @()
        $null = [pscustomobject] @{ Name = 'a' } | New-Diagram Flowchart -Label Lable -WarningVariable said -WarningAction SilentlyContinue
        "$said" | Should -Match "'Lable'"
    }

    It 'has <Id>: <Command>' -ForEach @(
        @{ Id = 'NoType'; Command = { 1 | New-Diagram -Name x } }
        @{ Id = 'ParameterNotUsed'; Command = { 1 | New-Diagram Pie -Group x } }
        @{ Id = 'MapNotSupported'; Command = { 1 | New-Diagram Radar -Name x } }
        @{ Id = 'MapNotSupported'; Command = { 1 | New-Diagram Radar } }
        @{ Id = 'DirectionNotSupported'; Command = { 1 | New-Diagram Pie -Direction LeftToRight } }
        @{ Id = 'UnknownSettingKey'; Command = { 1 | New-Diagram Pie -Setting @{ Them = 'Dark' } } }
        @{ Id = 'InvalidSetting'; Command = { 1 | New-Diagram Pie -Setting 5 } }
        @{ Id = 'NoType'; Command = { New-Diagram -Process { } } }
        @{ Id = 'NoBuilder'; Command = { New-Diagram -Begin { 5 } -Process { } } }
    ) {
        Get-ThrownId $Command | Should -Be $Id
    }

    It 'asks for a type where the objects say none, and keeps to the kind of the first' {
        Get-WrittenError { [CmdletBinding()]param() 1 | New-Diagram } | Get-ErrorId | Should -Be 'NoType'
        Get-WrittenError { [CmdletBinding()]param() [string], (Get-Process -Id $PID) | New-Diagram } | Get-ErrorId | Should -Be 'OtherKind'
    }

    It 'writes data as JSON' {
        $made = [pscustomobject] @{ a = 1; b = @{ c = '</script>' } } | New-Diagram Json
        $made | Test-Diagram | Should -BeTrue
        ('{"x":[1,2]}' | New-Diagram Json).Source | Should -Match '"x"'
    }

    It 'puts -Setting and -Title into the text' {
        $made = 'a' | New-Diagram Flowchart -Name { $_ } -Title 'T' -Setting @{ Theme = 'Dark'; ThemeVariables = @{ primaryColor = '#f00' } }
        $made.Name | Should -Be 'T'
        $made.Model.Theme | Should -Be 'dark'
        $made.Source | Should -Match '#f00'
    }
}

Describe 'New-Diagram with names from anywhere: <_>' -ForEach 'Flowchart', 'Swimlane', 'State', 'Class', 'Entity', 'Sequence' {
    It 'keeps every name as it is' {
        $made = $hostileNames | New-Diagram $_ -Name { $_ } -To { 'hub' } -Label { $_ }
        $made | Test-Diagram -Strict | Should -BeTrue
        $made | Get-DiagramElement | Should -HaveCount ($hostileNames.Count + 1)
        $made | Get-DiagramElement -Link | Should -HaveCount $hostileNames.Count
        $svg = $made | Convert-Diagram Svg
        $svg | Should -Not -Match '<script'
        $svg | Should -Not -Match 'href='
        $null = [xml] $svg
    }
}

Describe 'New-Diagram with names from anywhere, in lists: <_>' -ForEach 'Pie', 'XyChart', 'Treemap', 'Sankey', 'Timeline', 'Kanban', 'Mindmap', 'TreeView', 'Gantt' {
    It 'keeps every name as it is' {
        $type = $_
        $rest = switch ($type) {
            'Sankey' { @{ From = { $_ }; To = { 'hub' }; Value = { 1 } } }
            { $_ -in 'Pie', 'XyChart', 'Treemap' } { @{ Name = { $_ }; Value = { 1 } } }
            'Gantt' { @{ Name = { $_ }; Start = { '2026-01-01' }; Finish = { '2026-01-02' }; Group = { "g $_" } } }
            default { @{ Name = { $_ }; Group = { "g $_" }; Label = { $_ } } }
        }
        $title = if ($type -eq 'Mindmap') { @{ Title = 'M' } } else { @{} }
        $made = $hostileNames | New-Diagram $type @rest @title
        $made | Test-Diagram -Strict | Should -BeTrue
        $svg = $made | Convert-Diagram Svg
        $svg | Should -Not -Match '<script'
        $null = [xml] $svg
    }
}

Describe 'New-Diagram -Process' {
    It 'gives the builder as $diagram and the object as $_, and shares variables between the blocks' {
        $made = 'a', 'b' | New-Diagram Flowchart -Begin { $count = 10 } -Process { $count++; $null = $diagram.Node("n$count", $_) } -End { $diagram.Node('sum', "$count") }
        ($made | Get-DiagramElement).Label | Should -Be @('a', 'b', '12')
    }

    It 'leaves nothing behind and reaches what is around it' {
        function Get-Word { 'word' }
        $around = 'here'
        $made = New-Diagram Flowchart { $inner = 1; $around = 'changed'; $null = $diagram.Node((Get-Word), $around) }
        ($made | Get-DiagramElement).Id | Should -Be 'word'
        $around | Should -Be 'here'
        Get-Variable -Name inner, diagram, count -Scope 0 -ErrorAction SilentlyContinue | Should -BeNullOrEmpty
    }

    It 'runs in a function of a module, which sees its own variables' {
        $module = New-Module -ScriptBlock {
            $secret = 'mine'
            function Get-Own { New-Diagram Flowchart { $null = $diagram.Node($secret) } }
        }
        (& $module { Get-Own } | Get-DiagramElement).Id | Should -Be 'mine'
    }

    It 'reaches the variables of where the block was written, also from a function of a module that it is given to' {
        $module = New-Module -ScriptBlock {
            function Invoke-Block { param($Block) New-Diagram Flowchart $Block }
        }
        $global:DiagrammaTestWord = 'outside'
        try {
            (Invoke-Block { $null = $diagram.Node($DiagrammaTestWord) } | Get-DiagramElement).Id | Should -Be 'outside'
        }
        finally {
            Remove-Variable -Name DiagrammaTestWord -Scope Global
            Remove-Module -ModuleInfo $module
        }
    }

    It 'takes a script block where C# has a lambda' {
        $made = New-Diagram Flowchart { $null = $diagram.Subgraph('team', { param($inside) $null = $inside.Node('a') }) }
        ($made | Get-DiagramElement a).Group | Should -Be 'team'
    }

    It 'goes on after an object with an error, and stops for one in -Begin' {
        $found = @()
        $made = 1, 2, 3 | New-Diagram Pie { if ($_ -eq 2) { throw 'two' }; $diagram.Slice("s$_", $_) } -ErrorAction SilentlyContinue -ErrorVariable found
        $made.Source | Should -Match '"s3" : 3'
        "$found" | Should -Match 'two'
        { New-Diagram Pie { } -Begin { throw 'early' } } | Should -Throw 'early'
    }

    It 'uses the builder that -Begin outputs' {
        $made = New-Diagram -Begin { [Diagramma.Mermaid.MermaidDiagram]::C4('Container') } -Process { $diagram.Person('u', 'User') } -Title 'C'
        $made.Source | Should -Match 'C4Container'
        $made.Source | Should -Match 'title'
    }

    It 'does nothing for a pipeline without objects' {
        $script:runs = 0
        $null = @() | New-Diagram Flowchart { $script:runs++ } -ErrorAction SilentlyContinue
        $script:runs | Should -Be 0
    }
}

Describe 'New-DiagramChart' {
    It 'draws bars for names and lines for numbers and times' {
        $named = [pscustomobject] @{ Name = 'a'; Value = 1 }, [pscustomobject] @{ Name = 'b'; Value = 2 } | New-DiagramChart
        $named.Series[0].Kind | Should -Be 'Bars'
        $named.XAxis.Categories | Should -Be @('a', 'b')
        (3, 1, 2 | New-DiagramChart).Series[0].Kind | Should -Be 'Line'
        $timed = 0..3 | ForEach-Object { [pscustomobject] @{ T = ([datetime] '2026-01-01').AddDays($_); V = $_ } } | New-DiagramChart -X T -Y V
        $timed.Series[0].Kind | Should -Be 'Line'
        $timed | Convert-Diagram Svg | Should -BeLike '<svg*'
    }

    It 'makes a series of each -Y and of each group' {
        $rows = foreach ($s in 'x', 'y') { foreach ($n in 1..3) { [pscustomobject] @{ N = "n$n"; S = $s; V = $n; W = -$n } } }
        ($rows | New-DiagramChart -X N -Y V -Group S).Series.Name | Should -Be @('x', 'y')
        ($rows | Where-Object S -EQ 'x' | New-DiagramChart -X N -Y V, W).Series.Name | Should -Be @('V', 'W')
        ($rows | New-DiagramChart -X N -Y V, W -Group S).Series | Should -HaveCount 4
        { $rows | New-DiagramChart -X N -Y V, W -ErrorAction Stop } | Should -Throw '*two values*'
    }

    It 'sets the axes, the title and the stacking' {
        $chart = 1, 10, 100 | New-DiagramChart Bars -Title 'T' -Scale Logarithmic -Unit 'ms' -Horizontal
        $chart.Title | Should -Be 'T'
        $chart.YAxis.Scale | Should -Be 'Logarithmic'
        $chart.YAxis.Unit | Should -Be 'ms'
        $chart.Horizontal | Should -BeTrue
        (1, 2 | New-DiagramChart Area -Stacking Stacked).Stacking | Should -Be 'Stacked'
    }

    It 'draws <_>' -ForEach 'Line', 'Area', 'Bars', 'Step', 'Scatter', 'Histogram', 'Pie' {
        $svg = 1..9 | New-DiagramChart $_ | Convert-Diagram Svg -Theme Dark -Width 400
        $svg | Should -BeLike '<svg*width="400"*'
    }

    It 'refuses what means nothing' {
        Get-ThrownId { 1 | New-DiagramChart Pie -Group x } | Should -Be 'ParameterNotUsed'
        Get-ThrownId { 1 | New-DiagramChart Histogram -X x } | Should -Be 'ParameterNotUsed'
        Get-WrittenError { [CmdletBinding()]param() 'a' | New-DiagramChart } | Get-ErrorId | Should -Be 'NoValue'
    }

    It 'says how many are left out' {
        $said = @()
        (1..10 | New-DiagramChart -First 4 -WarningVariable said -WarningAction SilentlyContinue).Series | Should -HaveCount 1
        "$said" | Should -Match '^6 more'
    }

    It 'keeps names from anywhere as they are' {
        $svg = $hostileNames | New-DiagramChart -X { $_ } -Y { 1 } | Convert-Diagram Svg
        $svg | Should -Not -Match '<script'
        $null = [xml] $svg
    }
}
