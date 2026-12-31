# Diagramma

**Diagramma renders every Mermaid 13 diagram type**, from flowcharts and sequence diagrams to Gantt charts and Wardley maps. Export SVG or PNG, draw with text characters, or display images directly in the terminal using **Sixel, Kitty or iTerm2**. See the [full list of diagram types](https://x64.se/lib/diagramma/diagram-types/).

Build diagrams directly in C# with the **fluent API**, or render existing Mermaid text. The renderer runs inside your .NET 10 application, has no runtime package dependencies and supports trimming and Native AOT.

```sh
dotnet add package Diagramma
```

## Build a flowchart with the fluent C# API

Model a checkout with the same branches as your payment code. Use `Path` for the common steps and chain `Edge` calls for each outcome. You can add steps in a loop or conditionally, then render the result and save editable Mermaid source from the same builder.

```csharp
using Diagramma.Mermaid;

var checkout = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Path("Cart", "Payment")
    .Node("Ship")
    .Node("Retry")
    .Edge("Payment", "Ship", "approved")
    .Edge("Payment", "Retry", "declined");

File.WriteAllText("order.mmd", checkout.ToMermaid());
File.WriteAllText("order.svg", checkout.ToSvg());
```

Explore [C# builder examples](https://x64.se/lib/diagramma/builder-examples/), [charts from data](https://x64.se/lib/diagramma/charts/) and the [API reference](https://x64.se/lib/diagramma/reference/). The [gallery](https://x64.se/lib/diagramma/gallery/) pairs each drawing with its Mermaid and C# source.

## From Mermaid to SVG, PNG and terminal text

Paste this into `Program.cs` in a console project. Run `dotnet run` to create two files and print the same flowchart in the terminal.

```csharp
using Diagramma.Mermaid;

const string source = "flowchart LR; Cart --> Paid";

File.WriteAllText("checkout.svg", MermaidDiagram.ToSvg(source));
File.WriteAllBytes("checkout.png", MermaidDiagram.ToPng(source, scale: 2));
Console.WriteLine(MermaidDiagram.ToText(source));
```

```text
┌──────┐      ┌──────┐
│ Cart │─────▶│ Paid │
└──────┘      └──────┘
```

## Display an image in the terminal

`ToTerminal()` returns an image encoded for your terminal. It defaults to `ImageProtocol.Sixel`. Choose `ImageProtocol.Kitty` or `ImageProtocol.ITerm2` if your terminal uses one of those protocols. Diagramma does not detect the protocol automatically.

```csharp
using Diagramma;
using Diagramma.Mermaid;

const string source = "flowchart LR; Cart --> Paid";
Console.Write(MermaidDiagram.ToTerminal(source, protocol: ImageProtocol.Kitty));
```

The same `ToTerminal()` method is available on C# builders. For logs or terminals without graphics support, use `ToText()`. See the [output formats guide](https://x64.se/lib/diagramma/output-formats/).

## Integrations

- [Diagramma.Blazor](https://x64.se/lib/diagramma/blazor/) renders a diagram inside a Razor component.
- [Diagramma.Markdig](https://x64.se/lib/diagramma/markdown/) renders Mermaid blocks as Markdown becomes HTML.
- [Diagramma.EntityFrameworkCore](https://x64.se/lib/diagramma/entity-framework/) draws relationships from a DbContext model.
- [Diagramma.Editor](https://x64.se/lib/diagramma/editor-guide/) makes targeted edits to Mermaid source.

For work outside a .NET project, see the [CLI](https://x64.se/lib/diagramma/command-line/), [PowerShell module](https://x64.se/lib/diagramma/powershell/) and [VS Code extension](https://x64.se/lib/diagramma/vscode/).
