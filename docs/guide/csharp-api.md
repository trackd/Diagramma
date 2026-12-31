# The C# API

Every drawing takes the same three steps:

1. **Read** the Mermaid text.
2. **Lay it out**: decide where everything goes, in characters or in pixels.
3. **Write** it as text, SVG, PNG or a terminal image.

| You have | You want | Call |
|---|---|---|
| Mermaid text | SVG or PNG | `MermaidDiagram.ToSvg` or `ToPng` |
| Mermaid text | terminal text or a terminal image | `MermaidDiagram.ToText` or `ToTerminal` |
| Mermaid text | one layout in several formats | `MermaidDiagram.Arrange`, then an `ImageRenderer`; for text `ArrangeText`, then `ToText` |
| Mermaid text | all messages, or several drawings | `MermaidDocument.Parse` first |
| your own data | any of these | a [builder](builders.md) |

## Terminal text

`MermaidDiagram.ArrangeText` reads and lays out in one call. `width` is the number of columns to fit into, 80 if you leave it out.
A drawing that can't be made that narrow is drawn wider, never cut off.

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

if (MermaidDiagram.TryArrangeText("flowchart LR\nA --> B", out TextScene? scene, new TextLayoutOptions { Width = 60 }))
    Console.WriteLine(scene.ToText(CellCharset.Ascii));
```

It prints:

```text
+---+      +---+
| A |----->| B |
+---+      +---+
```

`TryArrangeText` returns `false` for a diagram that has a mistake or can't be drawn. `ArrangeText` throws a `MermaidException` instead.

## Pictures

`MermaidDiagram.Arrange` lays a diagram out in pixels. `PixelLayoutOptions` says how:

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

var layout = new PixelLayoutOptions { Theme = DiagramTheme.Default, NodeSpacing = 30 };
PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", layout);
var renderer = new ImageRenderer();
File.WriteAllText("diagram.svg", renderer.RenderSvg(scene));
File.WriteAllBytes("diagram.png", renderer.RenderPng(scene));
```

One layout can be written as many times and in as many formats as you like.

Settings you are most likely to need:

| Setting | What it does | If you leave it out |
|---|---|---|
| `Theme` | the colours and the look, also of a diagram that names its own theme, see [Themes](themes.md) | the diagram's own, or else `DefaultTheme` |
| `DefaultTheme` | the look of a diagram that names no theme | Mermaid 13's light look |
| `Width` | the width in pixels to fit into, as far as [the type can](diagram-types.md#a-picture-that-should-fit-a-width) | the diagram's own size |
| `NodeSpacing`, `RankSpacing` | room between boxes, and between their rows or columns | 50 pixels each |
| `Margin` | room around the drawing | what Mermaid leaves for the type |
| `Culture` | the language of dates and numbers | as Mermaid writes them, in English |
| `Now` | the time that a Gantt chart takes as now | the computer's clock |
| `Security` | how much a diagram may do, see [Limits and security](limits-and-security.md) | no extra limits |
| `MaxNodes`, `MaxEdges`, `MaxDepth` | how large a diagram may get | limits that suit the type |

## Messages

`MermaidDocument.Parse` gives you the diagram as it was read, with a list of messages. You can lay out
the same document several times.

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

using MermaidDocument document = MermaidDocument.Parse("flowchart LR\nA --> B --> C");

bool hasText = MermaidDiagram.TryArrangeText(document, out TextScene? text, new TextLayoutOptions { Width = 60 });
bool hasPicture = MermaidDiagram.TryArrange(document, out PixelScene? picture, new PixelLayoutOptions { MaxNodes = 2 });

Console.WriteLine(hasText ? "Text" : "No text");
Console.WriteLine(hasPicture ? "Picture" : "No picture");
foreach (Diagnostic message in document.Diagnostics)
    Console.WriteLine($"{message.Severity} {message.Code}: {message.Message}");
```

It prints:

```text
Text
No picture
Error TooManyNodes: At most 2 nodes are drawn (MaxNodes).
```

- `Severity` is `Error`, `Warning` or `Info`. A diagram with an error isn't drawn. One with a warning is.
- `Code` says what kind of message it is. Use it in your program; the words of `Message` can change.
- `Span` is the place in the text. `document.GetLineColumn(message.Span.Start)` turns it into a line and a column.
- `document.Type` says which type of diagram the first line names, for example `DiagramType.Sequence`; it is null when it names none.
- `document.GetDiagnostics()` gives the same messages as an array, for example to keep them or for LINQ.
- Each layout replaces the messages of the layout before it. The messages from reading the text stay.

## The parts of a diagram (experimental)

A document also has a syntax tree: every node, link, message or slice, each with its place in the text. An editor or a check of your
own can walk it:

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Flowchart;

using MermaidDocument document = MermaidDocument.Parse("flowchart LR\nA -->|yes| B\nB --> C");
foreach (FlowchartEdge link in document.Descendants<FlowchartEdge>())
    Console.WriteLine($"Line {link.Node.Line}: {link.From.Id} to {link.To.Id}");
```

It prints:

```text
Line 2: A to B
Line 3: B to C
```

The tree can still change in any version, so the compiler reports `DIAGRAMMA001` as an error where you use it. Turn that off
for a file with `#pragma warning disable DIAGRAMMA001`, or for a project with `<NoWarn>$(NoWarn);DIAGRAMMA001</NoWarn>`. The document itself, its messages and
`SourceSpan` are not experimental, and neither are the values that the [builders](builders.md) take.

## Pictures and icons inside a diagram

Diagramma never loads anything from a disk or a network. When a diagram names a picture, your program can hand over its pixels:

```csharp
using Diagramma;
using Diagramma.Rendering;

sealed class Logos(GeometryImage logo) : IDiagramImageResolver {
    public bool TryResolve(ReadOnlySpan<char> reference, SourceSpan span, out GeometryImage image) {
        image = logo;
        return reference is "logo";
    }
}
```

Give it to the layout. The pixels are red, green, blue and alpha, one byte each:

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

byte[] pixels = new byte[32 * 32 * 4];
Array.Fill(pixels, (byte)255);
var logo = new GeometryImage(32, 32, pixels);

var layout = new PixelLayoutOptions { Theme = DiagramTheme.Default, ImageResolver = new Logos(logo) };
PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA@{ img: \"logo\", label: \"Shop\" }", layout);
```

Without it the diagram is still drawn, with a warning. These work the same way:

| Setting | Your program provides |
|---|---|
| `ImageResolver` | pictures |
| `IconResolver` | icons, as characters of an icon font |
| `FontResolver` | another font than the built-in one: a [font file](#a-font-of-your-own), or a class of your own |
| `ClassResolver` | styles for class names that come from a web page's style sheet |
| `ThemeValueResolver` | colours for values such as `var(--accent)` |

The references come from the diagram's text. If you didn't write that text, check them before you open a file or a web address.

## A font of your own

The built-in font has Latin, Greek and Cyrillic letters. For other letters, or for the font of your company, give a `.ttf`, `.otf` or `.ttc` file:

```csharp
var font = new FontFile("Inter-Regular.ttf") {
    Bold = new FontFile("Inter-Bold.ttf"),
    Fallback = new FontFile("NotoSansSC-Regular.otf"),
};
byte[] png = MermaidDiagram.ToPng("flowchart LR\nA[Hello] --> B[你好]", layout: new PixelLayoutOptions { FontResolver = font });
```

`FontFile.FromSystem` finds a font that is installed, with its bold and italic ones. It takes the first name that the computer has. If it has none of
them, you get the built-in font:

```csharp
var layout = new PixelLayoutOptions { FontResolver = FontFile.FromSystem("Segoe UI", "Helvetica Neue", "DejaVu Sans") };
byte[] png = MermaidDiagram.ToPng("flowchart LR\nCart --> Pay", layout: layout);
```

A picture then differs between computers, and containers often have no fonts at all. Give a file where it must look the same everywhere.

- `Bold`, `Italic`, `BoldItalic` and `Fallback` are optional. Bold and italic text is otherwise made from the one font you give, and a letter that no
  font has comes from the built-in one.
- Code in a monospace font keeps the built-in one, unless yours is monospace too.
- An SVG has the name of the font, not the font. Whoever looks at it needs the font on the computer or in the web page.
- Letters are drawn one after another, so Arabic, Hindi and other scripts whose letters join need an SVG. So do emoji in colours.
- Read a font once and keep it. Several threads can draw with it.

## Good to know

- A server or an editor that draws one diagram after another can keep an `ImageRenderer` and a `MermaidParserContext`, one of each per
  thread. They use their memory again for the next drawing.
- `context.ParseReused` gives back the same `MermaidDocument` each time, with the new diagram in it. Finish with one diagram before you
  read the next. A tree node from the earlier diagram throws `ObjectDisposedException`, and so does a document whose context is disposed.
- Several threads may draw one `MermaidDocument` at the same time, as long as no context reads another text into it.
- Several threads may draw one `PixelScene` at the same time, each with its own `ImageRenderer`. Only `MarkPart` and `MarkAt`
  change a scene: call them while no other thread uses it.
- `MermaidDiagram`'s own methods can be called from any thread.
- A `CancellationToken`, the last argument of every call that lays out or draws, [stops the call](limits-and-security.md#stop-a-drawing-yourself).
- The library works with trimming and Native AOT.
- A program that runs for a moment has its first diagram two to three times sooner when it is compiled ahead: publish it for a platform
  with `<PublishReadyToRun>true</PublishReadyToRun>` in its project, as in `dotnet publish -r win-x64`. `Diagramma.dll` is about 11 MB larger then.
