# Getting started

You need the .NET 10 SDK or a newer one.

## Add the library

In the folder of your project:

```
dotnet add package Diagramma
```

## Draw a diagram as text

```csharp
using Diagramma.Mermaid;
using Diagramma.Rendering;

string source = """
    flowchart LR
    A[Start] --> B{Ready?}
    B -->|yes| C[Go]
    """;

TextScene scene = MermaidDiagram.ArrangeText(source);
Console.WriteLine(scene.ToText(CellCharset.Unicode));
```

It prints:

```text
┌───────┐      ◇────────◇             ┌────┐
│ Start │─────▶│ Ready? │──── yes ───▶│ Go │
└───────┘      ◇────────◇             └────┘
```

If some characters come out as question marks on Windows, set `Console.OutputEncoding = System.Text.Encoding.UTF8` first, or use
`CellCharset.Ascii`, which draws with `+`, `-` and `|`.

`ArrangeText` fits the drawing into 80 columns where it can. Give another number to change that:
`MermaidDiagram.ToText(source, width: 120)`, or `ArrangeText(source, new TextLayoutOptions { Width = 120 })`.

## Save a diagram as SVG

```csharp
using Diagramma.Imaging;
using Diagramma.Mermaid;
using Diagramma.Rendering;

string source = "flowchart LR\nA[Start] --> B{Ready?}";

string svg = MermaidDiagram.ToSvg(source);
File.WriteAllText("diagram.svg", svg);
```

`ToSvg` places everything in pixels. It throws a `MermaidException` when the diagram has a mistake or can't be drawn. The
picture looks as Mermaid 13 draws it, on white. For other colours, or a dark page, see [Themes](themes.md).

For a PNG, call `RenderPng` instead. It returns the bytes of the file. More in [Output formats](output-formats.md).

## Build a diagram in C#

You don't have to write Mermaid. A [builder](builders.md) makes the diagram from your code:

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Node("Cart")
    .Decision("paid", "Paid?")
    .Edge("Cart", "paid", "check out");

File.WriteAllText("cart.svg", flow.ToSvg());
Console.WriteLine(flow.ToText());
```

It prints:

```text
┌──────┐                   ◇───────◇
│ Cart │──── check out ───▶│ Paid? │
└──────┘                   ◇───────◇
```

## When a diagram has a mistake

`ArrangeText` throws a `MermaidException` that says where the mistake is:

```csharp
using Diagramma.Mermaid;

try {
    MermaidDiagram.ArrangeText("flowchart LR\nA[Start --> B");
} catch (MermaidException error) {
    Console.WriteLine($"Line {error.Line}, column {error.Column}: {error.ShortMessage}");
}
```

It prints:

```text
Line 2, column 2: Unbalanced bracket.
```

If you don't want an exception, `MermaidDiagram.TryArrangeText` returns `false` instead. `Arrange` and `TryArrange` do the same
for pictures.

To see every message, warnings too, read the diagram with a `MermaidParserContext`:

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

using var context = new MermaidParserContext();
MermaidDocument document = context.Parse("flowchart LR\nA[Start --> B");
foreach (Diagnostic found in document.Diagnostics) {
    var (line, column) = document.GetLineColumn(found.Span.Start);
    Console.WriteLine($"{found.Severity} at {line}:{column}: {found.Message}");
}

PixelScene? scene = MermaidDiagram.Arrange(document);
Console.WriteLine(scene is null ? "Not drawn" : "Drawn");
```

It prints:

```text
Error at 2:2: Unbalanced bracket.
Not drawn
```

Messages can also come from the drawing step, for example when a diagram is too large. Look at `document.Diagnostics` again
after `Arrange` to see them.
