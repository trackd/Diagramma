BeforeAll {
    $selectVersion = Join-Path $PSScriptRoot 'Get-ReleaseVersion.ps1'
    $setVersion = Join-Path $PSScriptRoot 'Set-ReleaseVersion.ps1'
    $root = Join-Path $TestDrive 'release'
    foreach ($file in 'Directory.Build.props', 'src/Diagramma.PowerShell/module/Diagramma.psd1', 'src/Diagramma.VSCode/package.json', 'CHANGELOG.md') {
        $path = Join-Path $root $file
        $null = [IO.Directory]::CreateDirectory((Split-Path $path))
        Copy-Item -LiteralPath "$PSScriptRoot/../../$file" -Destination $path
    }
    foreach ($project in 'Diagramma', 'Diagramma.Editor', 'Diagramma.Markdig', 'Diagramma.Blazor', 'Diagramma.EntityFrameworkCore') {
        $null = [IO.Directory]::CreateDirectory("$root/src/$project")
        Set-Content "$root/src/$project/PublicAPI.Shipped.txt" -Value '#nullable enable', 'Old', 'Keep'
        Set-Content "$root/src/$project/PublicAPI.Unshipped.txt" -Value '#nullable enable', '*REMOVED*Old', 'New'
    }
    & $setVersion -Root $root -Version 0.1.0
}

Describe 'Combined release' {
    It 'promotes additions and removals and resets the pending API' {
        (Get-Content "$root/src/Diagramma/PublicAPI.Shipped.txt") -join ',' | Should -Be '#nullable enable,Keep,New'
        (Get-Content "$root/src/Diagramma/PublicAPI.Unshipped.txt" -Raw) | Should -Be ("#nullable enable" + [char]10)
    }

    It 'selects 0.1.0 for the first release with <_>' -ForEach 'Auto', 'Minor', 'Build' {
        & $selectVersion -Root $root -Increment $_ -PublishedVersion @() | Should -Be '0.1.0'
        & $selectVersion -Root $root -Increment $_ -PublishedVersion '2.0.0-beta' | Should -Be '0.1.0'
    }

    It 'starts incrementing after the first release' {
        & $selectVersion -Root $root -PublishedVersion '0.1.0' -Increment Build | Should -Be '0.1.1'
        & $selectVersion -Root $root -PublishedVersion '0.1.0' -Increment Minor | Should -Be '0.2.0'
        & $selectVersion -Root $root -PublishedVersion '0.1.0' | Should -Be '0.2.0'
    }

    It 'compares published versions numerically and uses the highest across channels' {
        & $selectVersion -Root $root -PublishedVersion '0.9.9', '0.10.2', '0.2.0' | Should -Be '0.11.0'
        & $selectVersion -Root $root -PublishedVersion '0.9.9', '0.10.2' -Increment Build | Should -Be '0.10.3'
    }

    It 'never goes backwards when a registry is behind' {
        & $selectVersion -Root $root -PublishedVersion '0.0.8' -Increment Build | Should -Be '0.1.1'
        & $selectVersion -Root $root -PublishedVersion '0.0.8' -Increment Minor | Should -Be '0.2.0'
    }

    It 'rejects malformed versions' {
        { & $selectVersion -Root $root -PublishedVersion 'bad' } | Should -Throw
        { & $setVersion -Root $root -Version '1.2' } | Should -Throw
    }

    It 'updates all versions together and leaves one section for future changes' {
        & $setVersion -Root $root -Version 1.2.3
        & $selectVersion -Root $root -PublishedVersion @() | Should -Be '0.1.0'
        & $selectVersion -Root $root -PublishedVersion '0.1.0' -Increment Build | Should -Be '1.2.4'
        $lines = Get-Content "$root/CHANGELOG.md"
        @($lines -eq '## Unreleased').Count | Should -Be 1
        $lines[4] | Should -Match '^## 1\.2\.3 - \d{4}-\d{2}-\d{2}$'
    }
}
