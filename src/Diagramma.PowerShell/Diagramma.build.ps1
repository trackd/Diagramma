#Requires -Version 7.6
#Requires -Modules InvokeBuild
<#
.SYNOPSIS
The build tasks of the PowerShell module Diagramma; build.ps1 starts them.
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release'
)

$name = 'Diagramma'
$output = Join-Path $BuildRoot 'output'
$module = Join-Path $output $name
$source = Join-Path $BuildRoot 'module'
$helpSource = Join-Path $BuildRoot 'docs' 'en-US'
$version = (Import-PowerShellDataFile -LiteralPath (Join-Path $source "$name.psd1")).ModuleVersion

# Synopsis: Removes what the build made.
task Clean {
    Remove-Item -Recurse -Force -ErrorAction Ignore -Path $output
}

# Synopsis: Makes output/Diagramma, the module as it is published.
task Build Assemblies, ModuleFiles, Help, Validate

task Assemblies {
    $project = Join-Path $BuildRoot 'Diagramma.PowerShell.csproj'
    $published = Join-Path $output 'publish'
    Remove-Item -Recurse -Force -ErrorAction Ignore -Path $module, $published
    exec {
        dotnet publish $project --configuration $Configuration --output $published "-p:Version=$version" --nologo --verbosity quiet
    }
    $null = New-Item -ItemType Directory -Path $module -Force
    # With the docs of each library, which an editor shows to those who call it from a script.
    foreach ($assembly in 'Diagramma.PowerShell', 'Diagramma', 'Diagramma.Editor') {
        Copy-Item -LiteralPath (Join-Path $published "$assembly.dll"), (Join-Path $published "$assembly.xml") -Destination $module
    }
    # Whatever else is published would be a dependency that nobody decided on.
    $others = Get-ChildItem -LiteralPath $published -Filter '*.dll' | Where-Object Name -NotLike 'Diagramma*'
    assert (-not $others) "The module has no dependencies, but these came with it: $($others.Name -join ', ')"
    Remove-Item -Recurse -Force -ErrorAction Ignore -Path $published
}

task ModuleFiles {
    Copy-Item -Path (Join-Path $source '*') -Destination $module
    # The licences of what the library has from others go with it.
    Copy-Item -Path (Join-Path $BuildRoot '..' '..' 'LICENSE'), (Join-Path $BuildRoot '..' '..' 'ThirdPartyNotices.txt') -Destination $module
}

task Help -If { Test-Path -LiteralPath $helpSource } {
    Import-Module -Name Microsoft.PowerShell.PlatyPS
    $made = Join-Path $output 'help'
    $pages = Get-ChildItem -LiteralPath $helpSource -Filter '*-*.md' | Import-MarkdownCommandHelp
    $null = $pages | Export-MamlCommandHelp -OutputFolder $made -Force
    $target = New-Item -ItemType Directory -Path (Join-Path $module 'en-US') -Force
    foreach ($file in Get-ChildItem -LiteralPath $made -Recurse -Filter '*.xml') {
        $xml = [System.Xml.XmlDocument]::new()
        $xml.PreserveWhitespace = $true
        $xml.Load($file.FullName)
        # PlatyPS leaves the code of an example in its text, between the marks of Markdown: it goes to where Get-Help looks for code.
        foreach ($example in $xml.GetElementsByTagName('command:example')) {
            $paragraphs = @($example.GetElementsByTagName('maml:para'))
            $code = $paragraphs[0].InnerText -replace '(?s)^```powershell\r?\n(.*)\n```\s*$', '$1'
            assert ($code -ne $paragraphs[0].InnerText) "An example does not start with its code: $($example.InnerText)"
            $example['dev:code'].InnerText = $code
            foreach ($paragraph in $paragraphs) {
                $null = $paragraph.ParentNode.RemoveChild($paragraph)
                if ($paragraph -ne $paragraphs[0] -and $paragraph.InnerText -match '\w') {
                    $null = $example['dev:remarks'].AppendChild($paragraph)
                }
            }
        }
        $xml.Save((Join-Path $target $file.Name))
    }
    Remove-Item -Recurse -Force -ErrorAction Ignore -Path $made
}

task Validate {
    $manifest = Test-ModuleManifest -Path (Join-Path $module "$name.psd1") -ErrorAction Stop
    equals $manifest.Version ([version] $version)
}

# Synopsis: Tests output/Diagramma in this PowerShell, which has loaded nothing before.
task Test {
    assert (Test-Path -LiteralPath (Join-Path $module "$name.psd1")) 'There is no built module: run the task Build first.'
    Import-Module -Name Pester -MinimumVersion 6.3.0
    $settings = New-PesterConfiguration
    $settings.Run.Path = Join-Path $BuildRoot 'tests'
    $settings.Run.PassThru = $true
    $settings.Output.Verbosity = 'Normal'
    $result = Invoke-Pester -Configuration $settings
    assert ($result.TotalCount -gt 0) 'No test was found.'
    assert ($result.Result -eq 'Passed') "$($result.FailedCount) tests failed."
}

# Synopsis: Packs output/Diagramma as a nupkg. Nothing is published.
task Package {
    $packages = Join-Path $output 'packages'
    Remove-Item -Recurse -Force -ErrorAction Ignore -Path $packages
    $null = New-Item -ItemType Directory -Path $packages -Force
    Compress-PSResource -Path $module -DestinationPath $packages
    # Keep the Gallery ID Diagramma. Only the download name differs from the NuGet library.
    Rename-Item -LiteralPath (Join-Path $packages "Diagramma.$version.nupkg") -NewName "Diagramma.PowerShell.$version.nupkg" -ErrorAction Stop
}

# Synopsis: Brings the parameters in docs/en-US up to those of the built module.
task UpdateHelp {
    Import-Module -Name Microsoft.PowerShell.PlatyPS
    Import-Module -Name (Join-Path $module "$name.psd1") -Force
    $null = Get-ChildItem -LiteralPath $helpSource -Filter '*-*.md' | Update-MarkdownCommandHelp -NoBackup
}

task . Clean, Build, Test
