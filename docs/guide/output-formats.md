# Output formats

| Format | Good for |
|---|---|
| SVG | web pages and documents; stays sharp at every size |
| PNG | everywhere else: mail, chat, office files |
| sixel, kitty, iTerm2 | a picture inside a terminal that can show one |
| Terminal text | every terminal, logs, code comments |

SVG, PNG and the terminal images are the same drawing. Terminal text is laid out on its own, in characters.

## SVG

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", new PixelLayoutOptions { Theme = DiagramTheme.Default });
var options = new ImageOptions { Svg = new SvgOptions { IdPrefix = "cart" } };
File.WriteAllText("cart.svg", new ImageRenderer().RenderSvg(scene, options));
```

`SvgOptions` has these settings:

| Setting | What it does |
|---|---|
| `IdPrefix` | the name of this SVG on the page. Give each one its own if you put several into one web page |
| `CssVariables` | writes colours as CSS variables, so that the page can change them |

Which links and tooltips an SVG keeps is in its [security profile](limits-and-security.md).

### Find a part with a script

Set `DataAst` in `PixelLayoutOptions` when a script has to find the parts of a drawing:

```csharp
string svg = MermaidDiagram.ToSvg("flowchart LR\ncart --> paid", layout: new PixelLayoutOptions { DataAst = true });
```

Then every part has these attributes, and `svg.querySelector('[data-id="cart"]')` finds the box:

| Attribute | What it is |
|---|---|
| `data-id` | the name in the source, `cart`. A line has none |
| `data-ast` | the id that Mermaid 13 gives the part, `n:cart` or `e:cart>paid` |
| `data-part` | the number of the part in `PixelScene.Parts`. It can change when the source changes |

Don't rely on anything else inside the SVG, such as the order of its elements: it can change between versions.

### SVG inside a web page

The text of an SVG can stand in the HTML of a page as it is, and several can stand in one page: they don't disturb each other. Give one an id of
its own when a script or a style sheet has to find it:

```csharp
string svg = MermaidDiagram.ToSvg("flowchart LR\nA --> B", layout: new PixelLayoutOptions { IdPrefix = "cart" });
string page = $"<h1>Cart</h1>{svg}";
```

`IdPrefix` also starts every id inside the drawing. A drawing has its own size on the page. To let it shrink on a narrow one, put
`svg { max-width: 100%; height: auto; }` into the style sheet. A content security policy that forbids inline styles changes neither its size nor its colours,
except where shapes are blended over each other, as in a Sankey diagram.

### SVG into a buffer

To write an SVG without a string in between, give `MermaidDiagram.WriteSvg` a buffer of your own, any `IBufferWriter<byte>`. It writes UTF-8, and nothing
at all when the diagram has a mistake:

```csharp
using System.Buffers;
using Diagramma.Mermaid;

var output = new ArrayBufferWriter<byte>();
MermaidDiagram.WriteSvg("flowchart LR\nA --> B", output);
Console.WriteLine(output.WrittenCount > 0);
```

It prints:

```text
True
```

`WritePng` does the same for a PNG. The buffer can be a web response too. In ASP.NET, pass `Response.BodyWriter`, and
`HttpContext.RequestAborted` as the `cancellationToken`.

- The text in an SVG is real text. You can select it, and it is drawn with the fonts of the computer that shows it.
- Neighbours with the same colors or font get them from the `<g>` around them. A program that reads an SVG has to look there too, or ask
  the browser with `getComputedStyle`.
- An SVG holds no scripts. Links are kept only if they are web, mail or relative addresses.

## PNG

`scale` makes the picture larger, for sharp text on a high-resolution screen. It is a number above 0 and at most 8, such as 1.5 or 2.

```csharp
using Diagramma.Mermaid;

byte[] png = MermaidDiagram.ToPng("flowchart LR\nA --> B", scale: 2);
File.WriteAllBytes("diagram.png", png);
```

- The built-in font has Latin, Greek and Cyrillic letters and common symbols. Other characters, such as Chinese or emoji, need a
  [font file](csharp-api.md#a-font-of-your-own). Without one, each is drawn as an empty box. An SVG doesn't have this problem.
- ZenUML's emoji words, such as `[rocket]`, are emoji in an SVG. `ToPng` and `ToTerminal` keep the word if the font has no such emoji.
  If you call `Arrange` for a picture, set `ForPicture = true` in its options for the same.
- A picture can have at most 16 million pixels, counted at its scale. `ToPng` throws an exception for a larger one.
- An `ImageRenderer` draws a scene that you have arranged. Its scale is that of `RasterOptions`, and its `TryRenderPng` returns `false` for a picture
  that is too large.

## A picture that holds its diagram

An SVG or PNG has the Mermaid text that it was drawn from inside it. `TryReadSource` reads it back, so a picture can be opened and
changed again years later:

```csharp
using Diagramma.Mermaid;

string source = "flowchart LR\nA[Read me] --> B";
byte[] png = MermaidDiagram.ToPng(source);

if (MermaidDiagram.TryReadSource(png, out string? found))
    Console.WriteLine(found);
```

It prints:

```text
flowchart LR
A[Read me] --> B
```

- **All of the text goes along, comments too.** Whoever gets the picture can read it. For a picture that is only the drawing, set `IncludeSource` to `false`:
  `MermaidDiagram.ToPng(source, layout: new() { IncludeSource = false })`. On the command line it is `--no-source`, and the export of
  [the editor](editor.md#open-a-file-or-a-picture) and of VS Code has a box and a setting for it.
- `TryReadSource` gives `false` for a picture without a source, for a damaged one and for any other file. It never throws an exception.
- The text is in the `<metadata>` of an SVG and in an `iTXt` chunk of a PNG. Programs that make pictures smaller, and many websites
  that take uploads, remove both.
- A picture in the terminal never has the text, and a chart of your own data has none. [Diagrams in Markdown](markdown.md) leave it out too.

## A picture in the terminal

```csharp
using Diagramma;
using Diagramma.Mermaid;

var flow = MermaidDiagram.Flowchart().Node("Cart").Node("Paid").Edge("Cart", "Paid");
Console.Write(flow.ToTerminal(protocol: ImageProtocol.Kitty));
```

[samples/TerminalDemo.cs](https://github.com/trackd/diagramma/blob/main/samples/TerminalDemo.cs) draws in each of them, on the background colour that it asks the
terminal for, and [samples/LiveChart.cs](https://github.com/trackd/diagramma/blob/main/samples/LiveChart.cs) a chart that moves.

The protocols are `Sixel`, `Kitty` and `ITerm2`. Diagramma doesn't find out which one your terminal knows: you choose. The wrong
one shows nothing, or a lot of random characters.

For a diagram from Mermaid text, use `MermaidDiagram.ToTerminal`:

```csharp
using Diagramma;
using Diagramma.Mermaid;

Console.Write(MermaidDiagram.ToTerminal("flowchart LR\nCart --> Paid", protocol: ImageProtocol.Kitty));
```

## Terminal text

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

TextScene scene = MermaidDiagram.ArrangeText("flowchart LR\nA --> B", new TextLayoutOptions { Width = 100 });
Console.WriteLine(scene.ToText(CellCharset.Unicode));
Console.WriteLine(scene.ToText(CellCharset.Ascii));
```

It prints:

```text
┌───┐      ┌───┐
│ A │─────▶│ B │
└───┘      └───┘
+---+      +---+
| A |----->| B |
+---+      +---+
```

- `Unicode` draws with line characters, and `Ascii` with characters that every font has. Both take the same room.
- The labels are written as they are, also with `Ascii`.
- A diagram can choose for itself with `ascii: { charset: ascii }` in its `config`. A builder's `ToText` follows it when you name no `charset`.
- If the drawing doesn't fit the width, it is drawn wider, with a warning. A flowchart from left to right may be drawn from top
  to bottom instead.
- A diagram can set `ascii: { padding: roomy }` in its `config` for blank room in its boxes and wider gaps. The room is left out where the
  drawing would then be too wide.
