# Getting started

You need the .NET 10 SDK or a newer one. `dotnet --version` shows yours.

## Draw your first picture

Make a project and add the library:

```text
dotnet new console -o shop
cd shop
dotnet add package Diagramma
```

Put this into `Program.cs`, in place of what is there:

```csharp
using Diagramma.Mermaid;

string source = "flowchart LR\nA[Start] --> B{Ready?}";

string svg = MermaidDiagram.ToSvg(source);
File.WriteAllText("diagram.svg", svg);
```

Run it with `dotnet run`, and open `diagram.svg` in a browser. It looks as Mermaid 13 draws it, on white. For other colours, or a dark page,
see [Themes](themes.md).

For a PNG, call `ToPng`, which gives you the bytes of the file. A `scale` of 2 makes it sharp on a screen of high resolution:

```csharp
using Diagramma.Mermaid;

byte[] png = MermaidDiagram.ToPng("flowchart LR\nA[Start] --> B{Ready?}", scale: 2);
File.WriteAllBytes("diagram.png", png);
```

More in [Output formats](output-formats.md).

## Draw it as text

```csharp
using Diagramma.Mermaid;

string source = """
    flowchart LR
    A[Start] --> B{Ready?}
    B -->|yes| C[Go]
    """;

Console.WriteLine(MermaidDiagram.ToText(source));
```

It prints:

```text
┌───────┐      ◇────────◇             ┌────┐
│ Start │─────▶│ Ready? │──── yes ───▶│ Go │
└───────┘      ◇────────◇             └────┘
```

If you see question marks in place of the lines, put `Console.OutputEncoding = System.Text.Encoding.UTF8;` before it. For a terminal
that has no such characters, `ToText(source, charset: CellCharset.Ascii)` draws with `+`, `-` and `|`. `CellCharset` is in
`Diagramma.Rendering`.

The drawing fits into 80 columns where it can. `ToText(source, width: 120)` gives it more room.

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

Every call that draws throws a `MermaidException`, which says where the mistake is:

```csharp
using Diagramma.Mermaid;

try {
    MermaidDiagram.ToSvg("flowchart LR\nA[Start --> B");
} catch (MermaidException error) {
    Console.WriteLine($"Line {error.Line}, column {error.Column}: {error.ShortMessage}");
}
```

It prints:

```text
Line 2, column 2: Unbalanced bracket.
```

If you don't want an exception, `MermaidDiagram.TryArrange` returns `false` instead, and `TryArrangeText` does so for text. What they give
you to draw is in [the C# API](csharp-api.md).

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

bool isDrawn = MermaidDiagram.TryArrange(document, out PixelScene? scene);
Console.WriteLine(isDrawn ? "Drawn" : "Not drawn");
```

It prints:

```text
Error at 2:2: Unbalanced bracket.
Not drawn
```

Messages can also come from the drawing step, for example when a diagram is too large. Look at `document.Diagnostics` again
after `Arrange` to see them.

### Correct a mistake

For many mistakes `GetFixes` has a correction, with a short title for a button. `Apply` gives the corrected text; nothing changes by itself:

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

string source = "flowchart LR\nsubgraph Shop\nCart --> Pay";
using var context = new MermaidParserContext();
MermaidDocument document = context.Parse(source);
foreach (DiagnosticFix fix in MermaidDiagram.GetFixes(document)) {
    Console.WriteLine($"{fix.Diagnostic.Message} {fix.Title}");
    Console.WriteLine(fix.Apply(source));
}
```

It prints:

```text
Subgraph is not closed with 'end'. Add 'end'
flowchart LR
subgraph Shop
Cart --> Pay
end
```

Each correction was tried: with it that mistake is gone and no new one has come. Several with the same `Diagnostic` are a choice, the
likeliest first. Many mistakes have none, because only you know what was meant. A correction is for the text it was found in, so after one
is made, parse the new text and ask again.

Something else went wrong? See [Troubleshooting](troubleshooting.md).
