# Select one version for all channels. Supplying PublishedVersion allows offline tests.
[CmdletBinding()]
param(
    [ValidateSet('Auto', 'Minor', 'Build')]
    [string]$Increment = 'Auto',
    [AllowEmptyCollection()]
    [string[]]$PublishedVersion,
    [string]$Root = "$PSScriptRoot/../.."
)

$ErrorActionPreference = 'Stop'
$manifest = Import-PowerShellDataFile "$Root/src/Diagramma.PowerShell/module/Diagramma.psd1"
$extension = Get-Content "$Root/src/Diagramma.VSCode/package.json" -Raw | ConvertFrom-Json
$props = [xml](Get-Content "$Root/Directory.Build.props" -Raw)
$current = $props.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($current -notmatch '^\d+\.\d+\.\d+$' -or $manifest.ModuleVersion -ne $current -or $extension.version -ne $current) {
    throw 'The module, extension and Directory.Build.props must have the same three-part version.'
}

function Get-PackageVersion {
    param([string]$Index)
    try {
        $result = Invoke-RestMethod -Uri $Index -TimeoutSec 30
    }
    catch {
        if ([int]$_.Exception.Response.StatusCode -eq 404) { return }
        throw
    }
    if ($result.versions -isnot [array] -or !$result.versions.Count) { throw "Invalid package index at $Index" }
    $result.versions
}

if (!$PSBoundParameters.ContainsKey('PublishedVersion')) {
    $PublishedVersion = @(
        foreach ($id in 'diagramma', 'diagramma.editor', 'diagramma.markdig', 'diagramma.entityframeworkcore', 'diagramma.blazor', 'diagramma.cli') {
            Get-PackageVersion "https://api.nuget.org/v3-flatcontainer/$id/index.json"
        }
        Get-PackageVersion 'https://pwsh.gallery/flatcontainer/diagramma/index.json'
        & "$Root/src/Diagramma.VSCode/Get-NextVersion.ps1" -PublishedOnly
        git -C $Root tag --list 'v*' | Where-Object { $_ -match '^v\d+\.\d+\.\d+$' } | ForEach-Object { $_.Substring(1) }
        if ($LASTEXITCODE) { throw 'Could not list release tags.' }
    )
}

$baseVersion = [version]$current
$published = $false
foreach ($item in $PublishedVersion) {
    if ($item -like '*-*') { continue }
    $stable = ($item -split '\+', 2)[0]
    if ($stable -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected version '$item'." }
    $published = $true
    if ([version]$stable -gt $baseVersion) { $baseVersion = [version]$stable }
}
if (!$published) { return '0.1.0' }
if ($Increment -eq 'Build') { return [version]::new($baseVersion.Major, $baseVersion.Minor, $baseVersion.Build + 1).ToString() }
[version]::new($baseVersion.Major, $baseVersion.Minor + 1, 0).ToString()
