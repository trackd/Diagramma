#Requires -Version 7.6
#Requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '6.0.0' }
BeforeAll {
    . (Join-Path $PSScriptRoot 'Setup.ps1')
    $sequence = "sequenceDiagram`nparticipant a`nparticipant b`na->>b: one`nb->>a: two"
}

Describe 'Get-DiagramElement' {
    It 'lists elements, groups and links' {
        $flow | Get-DiagramElement | Should -HaveCount 3
        ($flow | Get-DiagramElement).Label | Should -Be @('Start', 'Ok?', 'C')
        ($flow | Get-DiagramElement -Link).Label | Should -Be @('', 'yes')
        ("flowchart LR`nsubgraph g`na`nend`nb" | Get-DiagramElement).Id | Should -Contain 'g'
    }

    It 'filters by id, kind, group and ends' {
        ($flow | Get-DiagramElement a, B).Id | Should -Be @('A', 'B')
        ($flow | Get-DiagramElement -Id [AC]).Id | Should -Be @('A', 'C')
        ($flow | Get-DiagramElement -Kind diam).Id | Should -Be 'B'
        ("flowchart LR`nsubgraph g`na`nend`nb" | Get-DiagramElement -Group g).Id | Should -Be 'a'
        ("flowchart LR`nsubgraph g`na`nend`nb" | Get-DiagramElement -Group '').Id | Should -Not -Contain 'a'
        ($flow | Get-DiagramElement -Link -From B).To | Should -Be 'C'
        ($flow | Get-DiagramElement -Link -To B).From | Should -Be 'A'
    }

    It 'has the mistake of a diagram that has one, and says where there is nothing to list' {
        Get-WrittenError { [CmdletBinding()]param() 'flowchart LR; A --> [' | Get-DiagramElement } | Get-ErrorId | Should -Be 'DGM102'
        Get-WrittenError { [CmdletBinding()]param() 'info' | Get-DiagramElement } | Get-ErrorId | Should -Be 'NoElements'
    }
}

Describe 'Edit-Diagram' {
    It 'gives a new diagram and changes nothing: not the old one, not its file' {
        $file = Join-Path $TestDrive 'a.mmd'
        Set-Content -LiteralPath $file -Value $flow -NoNewline
        $old = Import-Diagram $file
        $new = $old | Edit-Diagram -Element A -Label 'Begin'
        $new.Source | Should -Match 'Begin'
        $old.Source | Should -Be $flow
        Get-Content -LiteralPath $file -Raw | Should -Be $flow
        $new.Path | Should -Be $file
        $new.Name | Should -Be 'a'
    }

    It 'changes the direction, the theme and settings' {
        $new = $flow | Edit-Diagram -Direction TopToBottom -Theme ReduxDark -Config @{ flowchart = @{ curve = 'basis' }; themeVariables = @{ primaryColor = '#ff0000' } }
        $new.Model.Direction | Should -Be 'TopToBottom'
        $new.Model.Theme | Should -Be 'redux-dark'
        $new.Source | Should -Match 'curve: *"?basis'
        $new | Test-Diagram -Strict | Should -BeTrue
        ($new | Edit-Diagram -Config @{ theme = $null }).Model.Theme | Should -Not -Be 'redux-dark'
    }

    It 'adds an element, with its colours, in a group that it makes once' {
        $new = $flow | Edit-Diagram -Add 'New one' -Kind Stadium -Fill '#ff8800' -Group 'My team' | Edit-Diagram -Add 'Second' -Id second -Group 'My team'
        $added = $new | Get-DiagramElement | Where-Object Label -EQ 'New one'
        $added.Kind | Should -Be 'stadium'
        $new.Source | Should -Match 'fill:#ff8800'
        $new | Get-DiagramElement -Kind group | Should -HaveCount 1
        ($new | Get-DiagramElement second).Group | Should -Be $added.Group
    }

    It 'changes an element that is given as an object, and several at once' {
        $element = $flow | Get-DiagramElement A
        ($flow | Edit-Diagram -Element $element -Label 'x' | Get-DiagramElement A).Label | Should -Be 'x'
        (($flow | Edit-Diagram -Element ($flow | Get-DiagramElement) -Kind rounded | Get-DiagramElement).Kind | Select-Object -Unique) | Should -Be 'rounded'
    }

    It 'moves an element into a group and out of it' {
        $in = $flow | Edit-Diagram -Element A -Group team
        ($in | Get-DiagramElement A).Group | Should -Be 'team'
        ($in | Edit-Diagram -Element A -Group '' | Get-DiagramElement A).Group | Should -BeNullOrEmpty
    }

    It 'connects, relabels, turns and removes links' {
        $new = $flow | Edit-Diagram -Connect A -To C -Label 'x "y"'
        $link = $new | Get-DiagramElement -Link -From A -To C
        $link.Label | Should -Match 'x'
        $turned = $new | Edit-Diagram -Link $link -Reverse -Label 'back'
        ($turned | Get-DiagramElement -Link -From C -To A).Label | Should -Be 'back'
        ($new | Edit-Diagram -Link 0, 1 -Remove | Get-DiagramElement -Link).From | Should -Be 'A'
        $new | Edit-Diagram -Link ($new | Get-DiagramElement -Link) -Remove | Get-DiagramElement -Link | Should -BeNullOrEmpty
    }

    It 'writes a message behind the one that -After names' {
        ($sequence | Edit-Diagram -Connect a -To b -Label 'between' -After 0 | Get-DiagramElement -Link).Label | Should -Be @('one', 'between', 'two')
        ($sequence | Edit-Diagram -Connect a -To b -Label 'before' -After -1 | Get-DiagramElement -Link).Label | Should -Be @('before', 'one', 'two')
    }

    It 'puts an element into another one, in a type without links' {
        $tree = "treeView-beta`n`"src`"`n  `"a.cs`"`n`"docs`""
        $new = $tree | Edit-Diagram -Element a.cs -Group docs
        $new.Source | Should -Match '(?s)"docs"\s+"a\.cs"'
        $new | Test-Diagram | Should -BeTrue
        ($new | Edit-Diagram -Element a.cs -Group '').Source | Should -Match '(?m)^"a\.cs"'
        Get-ThrownId { $tree | Edit-Diagram -Element a.cs -Group nowhere -ErrorAction Stop } | Should -Be 'ElementNotFound'
        Get-ThrownId { $tree | Edit-Diagram -Element a.cs -Group docs -Move Up -ErrorAction Stop } | Should -Be 'OneAtATime'
    }

    It 'changes values, by their names in any letters' {
        $pie = "pie`n'a' : 1`n'b' : 2"
        (($pie | Edit-Diagram -Element b -Value @{ value = 7.5 } | Get-DiagramElement).Values.Text) | Should -Be @('1', '7.5')
        $gantt = "gantt`ndateFormat YYYY-MM-DD`nsection S`nBuild :a, 2026-01-05, 3d"
        $new = $gantt | Edit-Diagram -Element Build -Value @{ Start = [datetime] '2026-02-01'; Length = [timespan] '5.00:00' }
        $new.Source | Should -Match 'Build :a, 2026-02-01, 5d'
        ($gantt | Edit-Diagram -Element Build -Value @{ Length = '1w' }).Source | Should -Match '2026-01-05, 1w'
        Get-ThrownId { $pie | Edit-Diagram -Element a -Value @{ Valu = 7 } -ErrorAction Stop } | Should -Be 'UnknownValueKey'
        Get-ThrownId { $pie | Edit-Diagram -Element a -Value @{ Value = 'x' } -ErrorAction Stop } | Should -Be 'NotEdited'
        Get-ThrownId { $flow | Edit-Diagram -Element A -Value @{ Value = 7 } -ErrorAction Stop } | Should -Be 'NoValues'
    }

    It 'adds behind an element and moves it' {
        $pie = "pie`n'a' : 3`n'b' : 1"
        $new = $pie | Edit-Diagram -Add 'new' -Behind a
        ($new | Get-DiagramElement).Label | Should -Be @('a', 'new', 'b')
        $element = $new | Get-DiagramElement | Where-Object -Property Label -EQ -Value 'new'
        ($new | Edit-Diagram -Element $element -Move Up | Get-DiagramElement).Label | Should -Be @('new', 'a', 'b')
        ($new | Edit-Diagram -Element $element -Move Down | Get-DiagramElement).Label | Should -Be @('a', 'b', 'new')
        ($new | Edit-Diagram -Element $element -Label 'last' -Move Down | Get-DiagramElement).Label | Should -Be @('a', 'b', 'last')
        Get-ThrownId { $new | Edit-Diagram -Element a, b -Move Up } | Should -Be 'OneAtATime'
        Get-ThrownId { $new | Edit-Diagram -Add 'x' -Behind a -Kind slice } | Should -Be 'BehindAlone'
    }

    It 'finds elements by their text and changes several without a name of their own' {
        $pie = "pie`n'a' : 3`n'b' : 1`n'b' : 2`n'c' : 4"
        ($pie | Edit-Diagram -Element a, c -Label 'a longer text' | Get-DiagramElement).Label | Should -Be @('a longer text', 'b', 'b', 'a longer text')
        ($pie | Edit-Diagram -Element c, a, a -Remove | Get-DiagramElement).Label | Should -Be @('b', 'b')
        Get-WrittenError { [CmdletBinding()]param() $pie | Edit-Diagram -Element b -Label x } | Get-ErrorId | Should -Be 'ElementNotFound'
    }

    It 'removes an element with its links' {
        $new = $flow | Edit-Diagram -Element B -Remove
        ($new | Get-DiagramElement).Id | Should -Be @('A', 'C')
        $new | Get-DiagramElement -Link | Should -BeNullOrEmpty
    }

    It 'keeps labels from anywhere as they are' {
        foreach ($name in $hostileNames) {
            $new = $flow | Edit-Diagram -Element A -Label $name | Edit-Diagram -Add $name | Edit-Diagram -Connect A -To C -Label $name
            $new | Test-Diagram -Strict | Should -BeTrue -Because $name
            $new | Get-DiagramElement | Should -HaveCount 4 -Because $name
            $new | Get-DiagramElement -Link | Should -HaveCount 3 -Because $name
        }
    }

    It 'has <Id>: <Command>' -ForEach @(
        @{ Id = 'ElementNotFound'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Element Q -Label x } }
        @{ Id = 'ElementNotFound'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Element Q -Remove } }
        @{ Id = 'LinkNotFound'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Link 9 -Reverse } }
        @{ Id = 'UnknownKind'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Element A -Kind stadion } }
        @{ Id = 'NotEdited'; Command = { [CmdletBinding()]param() 'pie' | Edit-Diagram -Direction LeftToRight } }
        @{ Id = 'ElementNotFound'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Connect A -To Q } }
        @{ Id = 'NotEdited'; Command = { [CmdletBinding()]param() $flow | Edit-Diagram -Element A -Move Up } }
        @{ Id = 'ElementNotFound'; Command = { [CmdletBinding()]param() 'pie' | Edit-Diagram -Add x -Behind Q } }
        @{ Id = 'ChartNotSupported'; Command = { [CmdletBinding()]param() 1 | New-DiagramChart | Edit-Diagram -Direction LeftToRight } }
    ) {
        Get-WrittenError $Command | Get-ErrorId | Should -Be $Id
    }

    It 'needs something to change' {
        Get-ThrownId { $flow | Edit-Diagram } | Should -Be 'NoEdit'
        { $flow | Edit-Diagram -Element A } | Should -Throw
    }
}
