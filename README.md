# Diagramma

Mermaid diagrams in .NET, as SVG, PNG or in the terminal. No browser, no Node.js, no JavaScript, no other packages.

![Twelve diagrams drawn by Diagramma: flowchart, sequence, class, state, entity relationship, architecture, Sankey, mindmap, Git, radar, XY chart and use case](https://raw.githubusercontent.com/trackd/diagramma/main/docs/guide/images/gallery.png)

[The gallery](https://github.com/trackd/diagramma/blob/main/docs/guide/gallery.md) has every type, light and dark, with its source and its C#.
[Options in pictures](https://github.com/trackd/diagramma/blob/main/docs/guide/options.md) shows themes, layouts and lines side by side.

```
dotnet add package Diagramma
```

```csharp
using Diagramma.Mermaid;

string svg = MermaidDiagram.ToSvg("""
    flowchart LR
    Cart --> Paid{Paid?}
    Paid -->|yes| Ship
    Paid -->|no| Remind
    """);
```

Or build the diagram in C#, from your own data. Every text is literal, never syntax:

```csharp
string svg = MermaidDiagram.Flowchart()
    .Node("Cart")
    .Decision("paid", "Paid?")
    .Edge("Cart", "paid", "check out")
    .ToSvg();
```

- **Every type of Mermaid 13**, with the same meaning as mermaid.js: the same elements, text, order and links, though not the same pixels.
- **Fast:** a flowchart of 200 boxes takes under 1 ms.
- **For .NET 10 and newer**, trimming and Native AOT included.
- **Safe with other people's sources:** nothing is ever fetched or run, sizes are limited, and `SecurityProfile` narrows it further.
- **An editor too:** [an extension for VS Code](https://github.com/trackd/diagramma/blob/main/docs/guide/vscode.md) and [`<diagramma-editor>` for your own page](https://github.com/trackd/diagramma/blob/main/docs/guide/editor.md), where diagrams are changed with the mouse and turned into C#.

> **Status:** 0.1. The API can still change before 1.0.

## Output formats

| Output | From Mermaid source | From a builder |
|---|---|---|
| SVG | `MermaidDiagram.ToSvg(source, theme, width)` | `ToSvg(theme, width)` |
| PNG | `MermaidDiagram.ToPng(source, theme, width, scale)` | `ToPng(theme, width, scale)` |
| Terminal image | `MermaidDiagram.ToTerminal(source, theme, width, protocol)` | `ToTerminal(theme, width, protocol)` |
| Terminal text | `MermaidDiagram.ToText(source, width, charset)` | `ToText(width, charset)` |
| Mermaid source | | `ToMermaid()`, `WriteTo(writer)` |

`WriteSvg` and `WritePng`, of `MermaidDiagram` and of every builder, write into an `IBufferWriter<byte>` instead, such as an ASP.NET `Response.BodyWriter`. Every call
that lays out or draws takes a `CancellationToken` last.

`Arrange` returns a `PixelScene` for an `ImageRenderer`, and throws a
`MermaidException` when the source has errors or cannot be drawn. Its `PixelLayoutOptions` set the theme (`DiagramTheme.Default` by default,
`Dark`, `Forest` and the other Mermaid themes), the width to fit,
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

## Compared with the others

The .NET libraries that draw Mermaid, each in its newest version on 2026-12-30:

| | Diagramma | ChartForgeX | Meziantou | Mermaider | CanvasNet |
|---|---|---|---|---|---|
| Draws, of 231 valid sources | **230** | 166 | 155 | 138 | 82 |
| Flowchart of 200 boxes, SVG | **0.7 ms** | 47.5 ms | 2.0 ms | 8.5 ms | not measured |

152 of the 231 sources are our own test files, which favours us. On 48 examples by others, Diagramma
and ChartForgeX both draw 47.

Where another choice may suit you better:

- **In a web page that can run JavaScript**, use Mermaid itself. It is under a third of the size of Diagramma as WebAssembly, and faster when it draws the same text again.
- **For the smallest Native AOT program**, Meziantou's library is a little over half the size, and nearly as fast on small diagrams.
- **For a short-lived program without Native AOT**, Meziantou's library and Mermaider have their first drawing sooner on most diagrams.
- **Math labels and the hand-drawn look** are not there yet.

[All results](https://github.com/trackd/diagramma/tree/main/docs/internal/benchmarks), with what was measured and how to repeat it.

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
