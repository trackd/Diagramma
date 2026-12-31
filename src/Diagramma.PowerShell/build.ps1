#Requires -Version 7.6
<#
.SYNOPSIS
Builds and tests the PowerShell module Diagramma.
.DESCRIPTION
Runs the tasks of Diagramma.build.ps1 in a PowerShell of its own, so that no loaded assembly is in the way. What the
build needs is taken from the installed modules; -Restore gets what is missing into .tools, for this folder alone.
.EXAMPLE
./build.ps1
.EXAMPLE
./build.ps1 -Task Build
.EXAMPLE
./build.ps1 -Task Clean, Build, Test, Package -Restore
#>
[CmdletBinding()]
param(
    [ValidateSet('Clean', 'Build', 'Test', 'Package', 'UpdateHelp', '.')]
    [string[]] $Task = '.',

    [ValidateSet('Debug', 'Release')]
    [string] $Configuration = 'Release',

    # Downloads build modules that are not installed.
    [switch] $Restore
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$required = [ordered] @{
    'InvokeBuild'                   = [version] '5.14.23'
    'Pester'                        = [version] '6.3.0'
    'Microsoft.PowerShell.PlatyPS'  = [version] '1.0.4'
    'PSScriptAnalyzer'              = [version] '1.25.0'
}
$tools = Join-Path $PSScriptRoot '.tools'
if (Test-Path -LiteralPath $tools) {
    $env:PSModulePath = $tools + [System.IO.Path]::PathSeparator + $env:PSModulePath
}
foreach ($name in $required.Keys) {
    $found = Get-Module -ListAvailable -Name $name | Where-Object Version -GE $required[$name]
    if ($found) {
        continue
    }
    if (-not $Restore) {
        throw "The build needs the module $name $($required[$name]) or later. Install it, or run ./build.ps1 -Restore."
    }
    $null = New-Item -ItemType Directory -Path $tools -Force
    Save-PSResource -Name $name -Version "[$($required[$name]), )" -Path $tools -Repository PSGallery -TrustRepository
    if ($env:PSModulePath -notlike "$tools*") {
        $env:PSModulePath = $tools + [System.IO.Path]::PathSeparator + $env:PSModulePath
    }
}

# This process, unless it is dotnet, which runs pwsh.dll. PowerShell as a .NET tool has a pwsh in $PSHOME that macOS can't start.
$pwsh = [Environment]::ProcessPath
if ([System.IO.Path]::GetFileNameWithoutExtension($pwsh) -ne 'pwsh') {
    $pwsh = Join-Path $PSHOME ($IsWindows ? 'pwsh.exe' : 'pwsh')
}
$script = {
    param($file, $tasks, $configuration)
    $ErrorActionPreference = 'Stop'
    Import-Module -Name InvokeBuild
    Invoke-Build -File $file -Task $tasks.Split(',') -Configuration $configuration
}
& $pwsh -NoProfile -NonInteractive -Command $script -args (Join-Path $PSScriptRoot 'Diagramma.build.ps1'), ($Task -join ','), $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "The build failed with exit code $LASTEXITCODE."
}
