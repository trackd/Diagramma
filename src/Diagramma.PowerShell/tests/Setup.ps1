#Requires -Version 7.6
# Loads the built module: nothing here tests the source folder.
$ErrorActionPreference = 'Stop'
# Not the path of this process: that can be dotnet, which runs pwsh.dll.
$pwshPath = Join-Path $PSHOME ($IsWindows ? 'pwsh.exe' : 'pwsh')
$modulePath = Join-Path $PSScriptRoot '..' 'output' 'Diagramma' 'Diagramma.psd1'
if (-not (Test-Path -LiteralPath $modulePath)) {
    throw 'There is no built module. Run ./build.ps1 -Task Build first.'
}
Import-Module -Name $modulePath

$flow = "flowchart LR`nA[Start] --> B{Ok?}`nB -- yes --> C"

# Runs a command and gives the errors that it wrote, not those it threw.
function Get-WrittenError {
    param([scriptblock] $Command)
    $written = @()
    $null = & $Command -ErrorAction SilentlyContinue -ErrorVariable written
    $written
}

# What stands in front of the command's name in the id of an error.
function Get-ErrorId {
    param([Parameter(ValueFromPipeline)] $ErrorRecord)
    process { $ErrorRecord.FullyQualifiedErrorId.Split(',')[0] }
}

# The id of an error that ends the command.
function Get-ThrownId {
    param([scriptblock] $Command)
    try {
        $null = & $Command
    }
    catch {
        return $_ | Get-ErrorId
    }
    'nothing was thrown'
}

$hostileNames = @(
    'a"]; click A "javascript:alert(1)"'
    "x`nflowchart TD"
    '<script>alert(1)</script>'
    'end'
    '%%{init: {"theme":"dark"}}%%'
    'A-->B'
    "---`ntitle: x`n---"
    'subgraph'
    '#quot;'
    '; drop'
    '{{x}}'
    'o'
    '[*]'
    ':::'
    '../../up'
    '$(throw)'
)
