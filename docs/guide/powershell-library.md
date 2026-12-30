# The library in PowerShell

The [module](powershell.md) has commands for most work. This page is for a script that calls the library itself.

You need PowerShell on .NET 10 or later, because the library is built for .NET 10. Check yours: `[Environment]::Version` must
show 10 or a higher number. The examples here were run on PowerShell 7.6 and 7.7.

## Load the library

The module loads it. Without the module, load the file `Diagramma.dll`. It is in the module's folder, and in the package `Diagramma` under
`lib/net10.0`:

```powershell
Add-Type -Path ./Diagramma.dll
```

## Draw a picture

```powershell
$svg = [Diagramma.Mermaid.MermaidDiagram]::ToSvg("flowchart LR`nCart --> Paid")
Set-Content -Path cart.svg -Value $svg
```

`Invoke-Item ./cart.svg` opens it.

## Draw text

```powershell
$scene = [Diagramma.Mermaid.MermaidDiagram]::ArrangeText(@'
flowchart LR
A[Start] --> B{Ready?}
'@)
$scene.ToText('Unicode')
```

It prints:

```text
┌───────┐      ◇────────◇
│ Start │─────▶│ Ready? │
└───────┘      ◇────────◇
```

If some characters come out as question marks, run this first: `[Console]::OutputEncoding = [Text.Encoding]::UTF8`.

## More control over SVG and PNG

`Arrange` lays the diagram out once, and a renderer writes it in each format. The options come after the source:

```powershell
$layout = [Diagramma.Layout.PixelLayoutOptions]@{ Theme = [Diagramma.Layout.DiagramTheme]::Dark }
$picture = [Diagramma.Mermaid.MermaidDiagram]::Arrange("flowchart LR`nA --> B", $layout)

$renderer = [Diagramma.Imaging.ImageRenderer]::new()
Set-Content -Path diagram.svg -Value $renderer.RenderSvg($picture)
Set-Content -Path diagram.png -Value $renderer.RenderPng($picture) -AsByteStream
```

The renderer's options can make a PNG larger, for example:

```powershell
$options = [Diagramma.Imaging.ImageOptions]@{
    Raster = [Diagramma.Rendering.RasterOptions]@{ Scale = 2 }
}
$large = $renderer.RenderPng($picture, $options)
Set-Content -Path large.png -Value $large -AsByteStream
```

An SVG or PNG holds the Mermaid text, comments too. `TryReadSource` reads it back:

```powershell
$png = [Diagramma.Mermaid.MermaidDiagram]::ToPng("flowchart LR`nA --> B")

$source = ''
if ([Diagramma.Mermaid.MermaidDiagram]::TryReadSource($png, [ref]$source)) { $source }
```

It prints:

```text
flowchart LR
A --> B
```

## Change a colour

PowerShell has no `with`, which C# uses to change a [theme](themes.md). Ask for Mermaid's `base` theme with your colours instead:

```powershell
$colors = [System.Collections.Generic.Dictionary[string, string]]::new()
$colors['primaryColor'] = '#ffd8a8'
$theme = [Diagramma.Layout.DiagramTheme]::FromMermaid('base', $colors)

$layout = [Diagramma.Layout.PixelLayoutOptions]@{ Theme = $theme }
$picture = [Diagramma.Mermaid.MermaidDiagram]::Arrange("flowchart LR`nA --> B", $layout)
Set-Content -Path orange.svg -Value $renderer.RenderSvg($picture)
```

The names are Mermaid's `themeVariables`. The `base` theme works out the other colours from yours.

Don't write `$theme.NodeFill = ...`. PowerShell allows it, but it only works on the object you hold: each `[Diagramma.Layout.DiagramTheme]::Dark` is a new one,
so no other drawing changes.

## Diagrams from strangers

Set a [security profile](limits-and-security.md) when the text comes from outside. `With` takes the settings that you want to
change and gives you a profile of your own:

```powershell
$strict = [Diagramma.Layout.SecurityProfile]::Strict.With(@{
    MaxSourceLength = 10000
    AllowedTypes    = @('Flowchart', 'Sequence')
    AllowedHosts    = @('contoso.com', '*.contoso.com')
})
$layout = [Diagramma.Layout.PixelLayoutOptions]@{ Security = $strict }
$picture = [Diagramma.Mermaid.MermaidDiagram]::Arrange("flowchart LR`nA --> B", $layout)
Set-Content -Path safe.svg -Value $renderer.RenderSvg($picture)
"$($strict.MaxSourceLength) characters, hosts: $($strict.AllowedHosts)"
```

It prints:

```text
10000 characters, hosts: *.contoso.com contoso.com
```

A wrong name or value is an error that says what is allowed. Write a list as `@(…)`: inside the call, PowerShell does not take a list without it.
Use `With` for lists: PowerShell can't make a profile with a list from `[SecurityProfile]@{…}`.

## Build a diagram from data

[Builders](builders.md) work too, and their results need no options. A call returns the builder, so send it to `$null` when you
don't want to see it:

```powershell
$pie = [Diagramma.Mermaid.MermaidDiagram]::PieChart()
'open', 'open', 'paid' | Group-Object | ForEach-Object {
    $null = $pie.Slice($_.Name, $_.Count)
}
$pie.ToMermaid()
Set-Content -Path orders.svg -Value $pie.ToSvg()
```

It prints:

```text
pie
"open" : 2
"paid" : 1
```

Call `SetTitle`, `SetSettings` and `AddRaw` for what C# writes as `.Title(…)`, `.Settings(…)` and `.Raw(…)`:

```powershell
$flow = [Diagramma.Mermaid.MermaidDiagram]::Flowchart()
$flow.SetTitle('Orders')
$null = $flow.Nodes('Cart', 'Paid').Edge('Cart', 'Paid')
$flow.ToMermaid()
```

It prints:

```text
---
title: "Orders"
---
flowchart TB
Cart
Paid
Cart --> Paid
```

If the names are in a variable, write `$flow.Nodes([string[]]$names)`. Without `[string[]]`, PowerShell makes one node of them all.
Every builder call that takes a list works like this: `$flow.Path('Cart', 'Paid')`, or `$flow.Path([string[]]$names)`. Two lists in one call, and
the tags of a commit, always need the type: `$git.Commit('one', [string[]]('v1', 'latest'))`.

## Mistakes in a diagram

```powershell
try {
    [Diagramma.Mermaid.MermaidDiagram]::ArrangeText("flowchart LR`nA[Start --> B")
} catch [Diagramma.Mermaid.MermaidException] {
    "Line $($_.Exception.Line): $($_.Exception.ShortMessage)"
}
```

It prints:

```text
Line 2: Unbalanced bracket.
```

To see every message, warnings too, read the diagram with a `MermaidParserContext`:

```powershell
$context = [Diagramma.Mermaid.MermaidParserContext]::new()
$document = $context.Parse("flowchart LR`nA[Start --> B")
$document.GetDiagnostics() | ForEach-Object { "$($_.Severity): $($_.Message)" }
$context.Dispose()
```

It prints:

```text
Error: Unbalanced bracket.
```

Use `GetDiagnostics()` here. The property `Diagnostics` is always empty in PowerShell.

For many mistakes there is a correction:

```powershell
$source = "flowchart LR`nsubgraph Shop`nCart --> Pay"
$context = [Diagramma.Mermaid.MermaidParserContext]::new()
$fixes = [Diagramma.Mermaid.MermaidDiagram]::GetFixes($context.Parse($source))
$fixes | ForEach-Object { "$($_.Diagnostic.Message) $($_.Title)" }
$fixes[0].Apply($source)
$context.Dispose()
```

It prints:

```text
Subgraph is not closed with 'end'. Add 'end'
flowchart LR
subgraph Shop
Cart --> Pay
end
```

The document's syntax tree (`$document.Root` and what is under it) is experimental: it can change in any version. The C# compiler warns
about that, but PowerShell shows no warning.
