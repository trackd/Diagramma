<#
.SYNOPSIS
As fixtures.setup.ps1, and makes sure that the command line is there.
.DESCRIPTION
The recording runs diagramma, the .NET tool of the package Diagramma.Cli. It is not installed here: a recording must not change
the computer, and must not record another version than the one it is for.
.NOTES
Install it before: dotnet tool install -g Diagramma.Cli
#>
[CmdletBinding()]
param()

. (Join-Path $PSScriptRoot 'fixtures.setup.ps1')
if (-not (Get-Command -Name diagramma -CommandType Application -ErrorAction Ignore)) {
    throw 'The command diagramma is missing. Install it with: dotnet tool install -g Diagramma.Cli'
}
