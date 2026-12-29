<#
.SYNOPSIS
Tests the packed extension in a real VS Code, with a profile, an extension folder and a workspace of its own.
.DESCRIPTION
Your own VS Code and its settings stay as they are. Needs Node.js and Playwright (npm install -g playwright; no browser of its own).
The folder artifacts/vscode-tests/<id> keeps the logs and a picture of how each test ended.
.PARAMETER VsixPath
The package; the newest one in artifacts/vscode when it is left out.
.PARAMETER CodePath
Code.exe, or `code` on Linux; the VS Code on the path when it is left out.
.EXAMPLE
./src/Diagramma.VSCode/tests/Run-ExtensionTest.ps1
#>
[CmdletBinding()]
param(
    [Parameter()]
    [string]$VsixPath,

    [Parameter()]
    [string]$CodePath
)

$ErrorActionPreference = 'Stop'
$artifacts = Join-Path $PSScriptRoot '../../../artifacts'
if (-not $VsixPath) {
    $VsixPath = Get-ChildItem (Join-Path $artifacts 'vscode') -Filter '*.vsix' -File | Sort-Object LastWriteTime | Select-Object -Last 1 -ExpandProperty FullName
}
$vsix = (Resolve-Path -LiteralPath $VsixPath).Path
$cliName = $IsWindows ? 'code.cmd' : 'code'
if ($CodePath) {
    $codeExe = (Resolve-Path -LiteralPath $CodePath).Path
    $codeCli = Join-Path (Split-Path $codeExe) "bin/$cliName"
}
else {
    $codeCli = (Get-Command $cliName -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
    # On Linux and macOS the command is a link into VS Code's own folder.
    $codeCli = (Get-Item -LiteralPath $codeCli).ResolvedTarget
    $codeExe = Join-Path (Split-Path (Split-Path $codeCli)) ($IsWindows ? 'Code.exe' : 'code')
}

$testRoot = New-Item -ItemType Directory -Force -Path (Join-Path $artifacts "vscode-tests/$([guid]::NewGuid().ToString('N').Substring(0, 8))")
$profile = Join-Path $testRoot.FullName 'profile'
$extensions = Join-Path $testRoot.FullName 'extensions'
# Without it the list of recent folders goes to ~/.vscode-shared, which every VS Code of the user reads, whatever its profile.
$shared = Join-Path $testRoot.FullName 'shared'
$userSettings = New-Item -ItemType Directory -Force -Path (Join-Path $profile 'User')
[ordered]@{
    'workbench.startupEditor'         = 'none'
    'workbench.tips.enabled'          = $false
    'workbench.colorTheme'            = 'Default Dark Modern'
    'window.titleBarStyle'            = 'custom'
    'window.dialogStyle'              = 'custom'
    'files.simpleDialog.enable'       = $true
    'files.hotExit'                   = 'off'
    'git.openRepositoryInParentFolders' = 'never'
    'chat.disableAIFeatures'          = $true
    'security.workspace.trust.startupPrompt' = 'never'
    'update.mode'                     = 'none'
    'extensions.autoCheckUpdates'     = $false
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $userSettings.FullName 'settings.json') -Encoding utf8
$workspace = New-Item -ItemType Directory -Path (Join-Path $testRoot.FullName 'workspace')
[IO.File]::WriteAllText((Join-Path $workspace.FullName 'plan.mmd'), "flowchart LR`r`n  a[Alpha] --> b[Beta]`r`n")
[IO.File]::WriteAllText((Join-Path $workspace.FullName 'broken.mmd'), "flowchart LR`n  a[Alpha --> b`n")
[IO.File]::WriteAllText((Join-Path $workspace.FullName 'notes.md'), "# Notes`n`n``````mermaid`nflowchart LR`n  one[First] --> two[Second]`n```````n")
$env:DIAGRAMMA_WORKSPACE = $workspace.FullName

# Chromium's sandbox does not start for root, as in a container.
$asRoot = -not $IsWindows -and (id -u) -eq 0 ? @('--no-sandbox') : @()
& $codeCli --user-data-dir $profile --extensions-dir $extensions --shared-data-dir $shared @asRoot --install-extension $vsix
if ($LASTEXITCODE -ne 0) {
    throw 'VS Code could not install the test VSIX.'
}

$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
try {
    $port = $listener.LocalEndpoint.Port
}
finally {
    $listener.Stop()
}
$env:DIAGRAMMA_VSCODE = "http://127.0.0.1:$port"
# The workspace is not trusted, and nobody is asked: the extension must work there too.
$arguments = @(
    '--user-data-dir', ('"{0}"' -f $profile),
    '--extensions-dir', ('"{0}"' -f $extensions),
    '--shared-data-dir', ('"{0}"' -f $shared),
    '--remote-debugging-address=127.0.0.1', "--remote-debugging-port=$port",
    '--disable-telemetry', '--skip-welcome', '--skip-release-notes', '--locale=en'
) + $asRoot + @('--new-window', ('"{0}"' -f $workspace.FullName))
$start = @{
    FilePath               = $codeExe
    ArgumentList           = $arguments
    WorkingDirectory       = $workspace.FullName
    RedirectStandardError  = Join-Path $testRoot.FullName 'vscode-stderr.log'
    RedirectStandardOutput = Join-Path $testRoot.FullName 'vscode-stdout.log'
}
if ($IsWindows) {
    $start.WindowStyle = 'Hidden'
}
$instance = Start-Process @start -PassThru
try {
    $deadline = (Get-Date).AddSeconds(45)
    while ($true) {
        try {
            $targets = Invoke-RestMethod "$env:DIAGRAMMA_VSCODE/json/list" -TimeoutSec 1
            if ($targets.url -match '/workbench/workbench\.html') {
                break
            }
        }
        catch {
            # The endpoint is unavailable until Electron starts listening.
        }
        if ($instance.HasExited -or (Get-Date) -ge $deadline) {
            throw "The isolated VS Code workbench did not start. Logs: $($testRoot.FullName)"
        }
        Start-Sleep -Milliseconds 250
    }

    node --test --test-force-exit --test-timeout=120000 (Join-Path $PSScriptRoot 'desktop.mjs')
    if ($LASTEXITCODE -ne 0) {
        throw "The test in VS Code failed. Logs and pictures: $($testRoot.FullName)"
    }
}
finally {
    if (!$instance.HasExited) {
        Stop-Process -InputObject $instance
    }
}
