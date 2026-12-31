# Inspect the downloaded build outputs before granting a publisher access to them.
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [Parameter(Mandatory)]
    [string]$Path,
    [Parameter(Mandatory)]
    [string]$Commit
)

$ErrorActionPreference = 'Stop'
$expected = @(
    foreach ($id in 'Diagramma', 'Diagramma.Editor', 'Diagramma.Markdig', 'Diagramma.Blazor', 'Diagramma.EntityFrameworkCore') {
        "$id.$Version.nupkg"
        "$id.$Version.snupkg"
    }
    "Diagramma.Cli.$Version.nupkg"
    "Diagramma.PowerShell.$Version.nupkg"
    "diagramma-$Version.vsix"
    "diagramma-editor-$Version.zip"
)
$files = @(Get-ChildItem -LiteralPath $Path -File -Recurse)
$difference = Compare-Object -ReferenceObject $expected -DifferenceObject $files.Name -CaseSensitive
if ($difference) { throw "Missing, duplicate or unexpected assets: $($difference.InputObject -join ', ')" }

foreach ($file in $files) {
    $zip = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        if ($file.Extension -eq '.zip') {
            if (!$zip.GetEntry('diagramma-editor/browser/Editor.wasm').Length) { throw 'Missing editor engine.' }
            continue
        }
        if ($file.Extension -eq '.vsix') {
            $reader = [IO.StreamReader]::new($zip.GetEntry('extension/package.json').Open())
            try { $extension = $reader.ReadToEnd() | ConvertFrom-Json } finally { $reader.Dispose() }
            if ($extension.version -ne $Version -or "$($extension.publisher).$($extension.name)" -ne 'trackd.diagramma') {
                throw 'Unexpected extension identity.'
            }
            continue
        }
        $entry = @($zip.Entries | Where-Object Name -Like '*.nuspec')
        if ($entry.Count -ne 1) { throw "Missing package metadata in $file." }
        $reader = [IO.StreamReader]::new($entry[0].Open())
        try { $meta = ([xml]$reader.ReadToEnd()).package.metadata } finally { $reader.Dispose() }
        $module = $file.Name -eq "Diagramma.PowerShell.$Version.nupkg"
        $id = if ($module) { 'Diagramma' } else { $file.BaseName.Substring(0, $file.BaseName.Length - $Version.Length - 1) }
        if ($meta.version -ne $Version -or $meta.id -ne $id) { throw "Unexpected identity in $file." }
        if ($module) {
            if (!$zip.GetEntry('Diagramma.psd1') -or !$zip.GetEntry('Diagramma.PowerShell.dll')) { throw 'Incomplete Gallery module.' }
        }
        elseif ($meta.repository.commit -ne $Commit) { throw "Wrong source revision in $file." }
    }
    finally { $zip.Dispose() }
}
$files.FullName
