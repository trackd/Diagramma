<#
.SYNOPSIS
Builds the VS Code extension: artifacts/vscode/diagramma-<version>.vsix.
.DESCRIPTION
Publishes src/Diagramma.Editor.Web as WebAssembly for Node.js, which VS Code runs the extension in, and packs it with the editor element and
the extension's own files. Needs a .NET 10.0.4xx SDK and Node.js, on Windows, Linux or macOS.
.PARAMETER PreRelease
Marks the package as a pre-release for the Marketplace.
.PARAMETER Version
The version of the package, in place of the one in package.json, which stays as it is.
.PARAMETER EditorPath
A folder that src/Diagramma.Editor.Web was published to before, to pack again without building it.
.EXAMPLE
./src/Diagramma.VSCode/Build-Vsix.ps1
#>
[CmdletBinding()]
param(
    [Parameter()]
    [switch]$PreRelease,

    [Parameter()]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,

    [Parameter()]
    [string]$EditorPath
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$output = Join-Path $repoRoot 'artifacts/vscode'
$package = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'package.json') | ConvertFrom-Json
if (-not $Version) {
    $Version = $package.version
}
$vsix = Join-Path $output "$($package.name)-$Version.vsix"

$scratch = [IO.Path]::GetFullPath((Join-Path $output ([guid]::NewGuid().ToString('N'))))
$staging = Join-Path $scratch 'extension'
$media = Join-Path $staging 'media'
$null = New-Item -ItemType Directory -Force -Path $media
try {
    if (-not $EditorPath) {
        $EditorPath = Join-Path $scratch 'editor'
        dotnet publish (Join-Path $repoRoot 'src/Diagramma.Editor.Web') -c Release -o $EditorPath -p:NetWasmJavaScriptHosts=node
    }
    Copy-Item -LiteralPath (Join-Path $repoRoot 'src/Diagramma.Editor.Web/wwwroot/element') -Destination $media -Recurse
    $engine = New-Item -ItemType Directory -Path (Join-Path $media 'engine')
    foreach ($file in 'Editor.node.mjs', 'netwasm.node.mjs', 'Editor.raw-adapter.mjs', 'Editor.wasm', 'Editor.later.lazy.wasm', 'interop.json', 'runtime-layout.json', 'deployment.json') {
        Copy-Item -LiteralPath (Join-Path $EditorPath $file) -Destination $engine
    }

    foreach ($file in 'webview.mjs', 'webview.css', 'markdown-preview.js', 'markdown-preview.css', 'engine-worker.mjs', $package.icon) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $media
    }
    foreach ($file in 'package.json', '.vscodeignore', 'extension.cjs', 'engine.cjs', 'diagrams.cjs', 'markdown.cjs', 'language-configuration.json', $package.icon) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination $staging
    }
    $manifest = Join-Path $staging 'package.json'
    $text = [regex]::new('(?m)^  "version": "[^"]*"').Replace((Get-Content -Raw -LiteralPath $manifest), "  `"version`": `"$Version`"", 1)
    if (($text | ConvertFrom-Json).version -ne $Version) {
        throw 'The version in package.json could not be set.'
    }
    Set-Content -LiteralPath $manifest -Value $text -NoNewline
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs/guide/vscode.md') -Destination (Join-Path $staging 'README.md')
    Copy-Item -Path (Join-Path $repoRoot 'LICENSE'), (Join-Path $repoRoot 'ThirdPartyNotices.txt') -Destination $staging

    # The guide's links are beside the guide, not beside the README that it becomes.
    $guide = 'https://github.com/trackd/diagramma/blob/main/docs/guide'
    $packageArguments = @('--yes', '@vscode/vsce@4.1.1', 'package', '--no-dependencies', '--baseContentUrl', $guide, '--baseImagesUrl', ($guide -replace '/blob/', '/raw/'), '--out', $vsix)
    if ($PreRelease.IsPresent) {
        $packageArguments += '--pre-release'
    }
    Push-Location $staging
    try {
        npx @packageArguments
    }
    finally {
        Pop-Location
    }
}
finally {
    $resolvedScratch = (Resolve-Path -LiteralPath $scratch).Path
    if ([IO.Path]::GetDirectoryName($resolvedScratch) -eq $output) {
        Remove-Item -LiteralPath $resolvedScratch -Recurse -Force
    }
}
