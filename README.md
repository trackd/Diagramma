# Diagramma

Diagramma is a .NET 10 library that parses [Mermaid](https://mermaid.js.org/)
source and draws it as SVG, PNG, a terminal image (sixel, kitty or iTerm2) or
terminal text. It runs in-process, with no browser, Node.js or JavaScript
engine, and it is trimming and Native AOT compatible. It also has fluent C#
builders, and a syntax tree (experimental) with source spans and diagnostics for editors.

> **Status:** 0.1. The API can still change before 1.0.

The reference is Mermaid 13.0.0. Diagramma aims to draw every diagram so that
it means the same as Mermaid's: the same elements, text, relationships,
grouping, order, direction, values and authored styling, and the same decision
about which source is valid. It does not aim for pixel-identical output.

## Install

```
dotnet add package Diagramma
```

## Quick start

```csharp
using Diagramma.Mermaid;
using Diagramma.Rendering;

// Text in any terminal. Invalid source throws a MermaidException, whose message shows the line; the Try calls return false.
TextScene text = MermaidDiagram.ArrangeText("flowchart LR\nA[Start] --> B{Ready?}");
Console.WriteLine(text.ToText(CellCharset.Unicode));

// Or build the diagram in C#; every text is literal, never syntax.
var flow = MermaidDiagram.Flowchart().Node("Cart").Decision("paid", "Paid?").Edge("Cart", "paid", "check out");
File.WriteAllText("cart.svg", flow.ToSvg());
```

## Output formats

| Output | From Mermaid source | From a builder |
|---|---|---|
| SVG | `MermaidDiagram.ToSvg(source, theme, width)` | `ToSvg(theme, width)` |
| PNG | `MermaidDiagram.ToPng(source, theme, width)` | `ToPng(theme, width)` |
| Terminal image | `MermaidDiagram.ToTerminal(source, theme, width, protocol)` | `ToTerminal(theme, width, protocol)` |
| Terminal text | `MermaidDiagram.ToText(source, width, charset)` | `ToText(width, charset)` |
| Mermaid source | | `ToMermaid()`, `WriteTo(writer)` |

`MermaidDiagram.WriteSvg` and `WritePng` write into an `IBufferWriter<byte>` instead, such as an ASP.NET `Response.BodyWriter`. Every call
that lays out or draws takes a `CancellationToken` last.

`Arrange` returns a `PixelScene` for an `ImageRenderer`, and throws a
`MermaidException` when the source has errors or cannot be drawn. Its `PixelLayoutOptions` set the theme (`DiagramTheme.Mermaid13` by default,
`Mermaid13Dark`, `Forest` and the other Mermaid themes), the width to fit,
budgets and the host resolvers. `ImageProtocol` is `Sixel`, `Kitty` or `ITerm2`
for terminals; `samples/TerminalDemo.cs` also asks the terminal for its
background colour.

For diagnostics, parse with a `MermaidParserContext`: the document carries
every error and limit as an `MDxxx` code with a source span, and
`MermaidDiagram.Arrange(document)` or `ArrangeText(document)` draws it,
or returns null.

## Terminal text

`MermaidDiagram.ArrangeText` and `TryArrangeText` lay the diagram out in character cells,
as Mermaid 13's text output does, fitted to `width` columns. `ToText` picks
the glyphs:

- `CellCharset.Unicode`: box drawing, the default.
- `CellCharset.Ascii`: every line, corner and arrowhead mapped to ASCII
  (`+`, `-`, `|`, `>` and so on), as Mermaid 13 does, for logs and old
  consoles. Label text is kept as written, and the cells line up with the
  Unicode drawing.

A builder's `ToText(width, charset)` does the same; with no charset it uses
the diagram's `ascii.charset` setting, or else Unicode. A drawing wider than
`width` is drawn at its own width with a warning, never cropped.

## Builders

`MermaidDiagram` has a builder for every diagram type: `Flowchart`, `Sequence`, `ClassDiagram`, `C4`, `Gantt`, `Mindmap`, `Wardley` and the rest. They
take your collections, work in one chain or with `if` and loops, and accept
`MermaidSettings` (theme, theme variables, font, curve), which are written as
front matter so mermaid.js shows the same look. See
[Build diagrams in C#](https://github.com/trackd/diagramma/blob/main/docs/guide/builders.md),
[a short example of each type](https://github.com/trackd/diagramma/blob/main/docs/guide/builder-examples.md) and the programs in `samples/diagrams`.

`ChartModel` draws charts of your own data without Mermaid, also while the data changes. See
[Charts from data](https://github.com/trackd/diagramma/blob/main/docs/guide/charts.md) and `samples/LiveChart.cs`.

## More

- [The guide](https://github.com/trackd/diagramma/blob/main/docs/guide/index.md): getting started, the C# API, builders, themes, output formats, diagram types, limits and
  security, PowerShell, [the extension for VS Code](https://github.com/trackd/diagramma/blob/main/docs/guide/vscode.md), and the editor for your own page (`<diagramma-editor>`, package `Diagramma.Editor`).
- [docs/internal/support-matrix.md](https://github.com/trackd/diagramma/blob/main/docs/internal/support-matrix.md): each diagram type's status
  against Mermaid 13.0.0, feature by feature. Types that are new in Mermaid 13
  and still changing upstream ship as preview.
- `samples/`: runnable file-based programs (`dotnet run samples/<name>.cs`).

Diagramma never fetches anything. Fonts beyond the embedded one, icon packs,
images, external CSS classes and theme values come from resolvers that the
host sets on `PixelLayoutOptions`. `click` callbacks and links are kept as
metadata and never executed.

## License

MIT; see [LICENSE](https://github.com/trackd/diagramma/blob/main/LICENSE). Third-party notices (the embedded Liberation font
outlines, code adapted from Mermaid, and the Unicode tables) are in the
`LICENSE.*.txt` files and ship in the package; [SOURCES.md](https://github.com/trackd/diagramma/blob/main/SOURCES.md) says
what each covers.
