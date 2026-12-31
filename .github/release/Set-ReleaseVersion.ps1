# Update the three manifests without reformatting them. Date the current changelog section.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [string]$Root = "$PSScriptRoot/../.."
)

$ErrorActionPreference = 'Stop'
$patterns = @{
    'Directory.Build.props' = '(?<=<Version>)\d+\.\d+\.\d+(?=</Version>)'
    'src/Diagramma.PowerShell/module/Diagramma.psd1' = "(?m)(?<=^    ModuleVersion += ')\d+\.\d+\.\d+(?=')"
    'src/Diagramma.VSCode/package.json' = '(?m)(?<=^  "version": ")\d+\.\d+\.\d+(?=")'
    'CHANGELOG.md' = '(?m)^## Unreleased(?:: \d+\.\d+\.\d+)?$'
}
$changes = @{}
foreach ($file in $patterns.Keys) {
    $path = (Resolve-Path -LiteralPath (Join-Path $Root $file)).Path
    $text = [IO.File]::ReadAllText($path)
    $pattern = [regex]$patterns[$file]
    if ($pattern.Matches($text).Count -ne 1) { throw "Expected one version marker in $file." }
    $replacement = if ($file -eq 'CHANGELOG.md') {
        "## Unreleased" + [char]10 + [char]10 + "## $Version - $([datetime]::UtcNow.ToString('yyyy-MM-dd'))"
    }
    else { $Version }
    $changes[$path] = $pattern.Replace($text, $replacement)
}
$manifest = Import-PowerShellDataFile "$Root/src/Diagramma.PowerShell/module/Diagramma.psd1"
if ($manifest.PrivateData.PSData.Prerelease) { throw 'The Gallery module must be a stable release.' }

foreach ($project in 'Diagramma', 'Diagramma.Editor', 'Diagramma.Markdig', 'Diagramma.Blazor', 'Diagramma.EntityFrameworkCore') {
    $shipped = (Resolve-Path "$Root/src/$project/PublicAPI.Shipped.txt").Path
    $pending = (Resolve-Path "$Root/src/$project/PublicAPI.Unshipped.txt").Path
    $apis = [Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
    foreach ($line in [IO.File]::ReadAllLines($shipped) + [IO.File]::ReadAllLines($pending)) {
        if (!$line -or $line -ceq '#nullable enable') { continue }
        if ($line.StartsWith('*REMOVED*')) {
            if (!$apis.Remove($line.Substring(9))) { throw "Unknown removal in $project $line" }
        }
        elseif (!$apis.Add($line)) { throw "Duplicate API in $project $line" }
    }
    $changes[$shipped] = (@('#nullable enable') + @($apis) + '') -join [char]10
    $changes[$pending] = '#nullable enable' + [char]10
}
foreach ($path in $changes.Keys) { [IO.File]::WriteAllText($path, $changes[$path]) }
