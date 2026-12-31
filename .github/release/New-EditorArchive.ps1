[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [string]$Element = 'src/Diagramma.Editor.Web/bin/Release/net10.0-netwasm/publish/wwwroot/element',
    [string]$Destination = '.'
)

$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath "$Element/browser/Editor.wasm" -PathType Leaf)) { throw 'Missing editor WebAssembly.' }
$archive = Join-Path (Resolve-Path $Destination) "diagramma-editor-$Version.zip"
$staging = [IO.Directory]::CreateTempSubdirectory('diagramma-')
try {
    $target = Join-Path $staging.FullName 'diagramma-editor'
    Copy-Item -LiteralPath $Element -Destination $target -Recurse
    Copy-Item -LiteralPath LICENSE, ThirdPartyNotices.txt -Destination $target
    [IO.Compression.ZipFile]::CreateFromDirectory($staging.FullName, $archive)
}
finally {
    $staging.Delete($true)
}
