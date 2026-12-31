<#
.SYNOPSIS
Says which version of the extension to publish next.
.DESCRIPTION
The version in package.json, if it is higher than every one on the VS Code Marketplace or the extension is not there yet. Otherwise the highest
published one with 1 added in the third place. Pre-releases count, for all versions of an extension share one row of numbers. An answer of
the Marketplace that can't be read is an error, never a version. It asks without an account and changes nothing.
.PARAMETER PackagePath
The package.json.
.PARAMETER AnswerPath
A file with an answer of the Marketplace, to use in place of asking.
.PARAMETER PublishedOnly
Return the highest published version, or no output before the first publication.
.EXAMPLE
./src/Diagramma.VSCode/Get-NextVersion.ps1
.OUTPUTS
System.String
#>
[CmdletBinding()]
[OutputType([string])]
param(
    [Parameter()]
    [string]$PackagePath = (Join-Path $PSScriptRoot 'package.json'),

    [Parameter()]
    [string]$AnswerPath,

    [switch]$PublishedOnly
)

$ErrorActionPreference = 'Stop'

function ConvertTo-ReleaseVersion {
    param([object]$Text, [string]$Source)

    if ($Text -isnot [string] -or $Text -notmatch '^(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})\.(0|[1-9]\d{0,8})$') {
        throw "$Source has a version that is not three numbers: '$Text'."
    }
    [version]$Text
}

$package = Get-Content -Raw -LiteralPath $PackagePath | ConvertFrom-Json
$own = ConvertTo-ReleaseVersion -Text $package.version -Source 'package.json'
$id = "$($package.publisher).$($package.name)"

if ($AnswerPath) {
    $answer = Get-Content -Raw -LiteralPath $AnswerPath | ConvertFrom-Json
}
else {
    # 7 is the filter for an extension's full name, and flag 1 asks for all its versions.
    $question = @{
        filters = @(@{ criteria = @(@{ filterType = 7; value = $id }); pageNumber = 1; pageSize = 1 })
        flags = 1
    } | ConvertTo-Json -Depth 8
    $request = @{
        Uri = 'https://marketplace.visualstudio.com/_apis/public/gallery/extensionquery'
        Method = 'Post'
        ContentType = 'application/json'
        Headers = @{ Accept = 'application/json;api-version=7.1-preview.1' }
        Body = $question
        TimeoutSec = 30
        MaximumRetryCount = 3
        RetryIntervalSec = 5
    }
    $answer = Invoke-RestMethod @request
}

# An empty list says that the extension is not there. No list at all says nothing.
$results = $answer.results
if ($results -isnot [array] -or $results.Count -ne 1 -or $results[0].extensions -isnot [array]) {
    throw "The Marketplace's answer about $id can't be read."
}
$extensions = $results[0].extensions
if ($extensions.Count -eq 0) {
    Write-Verbose "$id is not on the Marketplace yet."
    if ($PublishedOnly.IsPresent) { return }
    return $own.ToString()
}
if ($extensions.Count -ne 1 -or $extensions[0].extensionName -ne $package.name -or $extensions[0].publisher.publisherName -ne $package.publisher) {
    throw "The Marketplace answered about another extension than $id."
}
if ($extensions[0].versions -isnot [array] -or $extensions[0].versions.Count -eq 0) {
    throw "The Marketplace names no version of $id."
}
$highest = $extensions[0].versions |
    ForEach-Object { ConvertTo-ReleaseVersion -Text $_.version -Source 'The Marketplace' } |
    Sort-Object -Descending |
    Select-Object -First 1
Write-Verbose "The highest version of $id on the Marketplace is $highest."
if ($PublishedOnly.IsPresent) { return $highest.ToString() }
if ($own -gt $highest) {
    return $own.ToString()
}
[version]::new($highest.Major, $highest.Minor, $highest.Build + 1).ToString()
