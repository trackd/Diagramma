# Themes

A theme sets the colours, the lines and the look of the boxes. [Options in pictures](options.md#themes) shows them side by side.

## Pick a theme

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

var layout = new PixelLayoutOptions { Theme = DiagramTheme.Dark };
PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", layout);
File.WriteAllText("dark.svg", new ImageRenderer().RenderSvg(scene));
```

| `DiagramTheme` | Look | Page colour |
|---|---|---|
| `Default` | Mermaid 13's own look, light | white |
| `Dark` | Mermaid 13's own look, dark | `#13141f` |
| `Classic` | the look of older Mermaid versions, with lavender boxes | white |
| `ClassicDark` | the dark look of older versions | `#333333` |
| `Forest` | green | white |
| `Neutral` | grey, good for printing | white |
| `Base` | made to be changed: most colours follow from one | `#f4f4f4` |

`Default` is used when you don't say otherwise.

These and all other themes of Mermaid 13 are there by name. The picture is the same as for a diagram that names the theme itself:

```csharp
using Diagramma;
using Diagramma.Mermaid;

var named = new PixelLayoutOptions { Theme = DiagramTheme.FromMermaid(MermaidTheme.Neo) };
```

For a picture in a dark terminal you can also set `Theme = DiagramTheme.Terminal`. The drawing then has light grey lines and no background, so the
terminal's own colour shows through. On a white page you can hardly see it.

Terminal text has no theme.

## A theme written in the diagram

A diagram can name its theme in the block at its top:

```text
---
config:
  theme: forest
---
flowchart LR
A --> B
```

It draws when you set no `Theme` of your own, for `Theme` always wins. For a theme that only draws diagrams without one, set `DefaultTheme`:

```csharp
using Diagramma;

var layout = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Dark };
```

Diagrams can use these names: `default`, `base`, `dark`, `forest`, `neutral`, `classic`, `classic-dark`, `neo`, `neo-dark`,
`redux`, `redux-dark`, `redux-color`, `redux-dark-color` and `auto`. They have their Mermaid 13 look when your
`DefaultTheme` is `Default`, as it is if you don't set one, or `Dark`. With any other, `Terminal` too, `default`, `neo` and
`redux` all have the older look.

`auto` is dark if your `DefaultTheme` is dark, and light otherwise.

## Change colours

Start from a theme and change what you need. A colour is a number, red, green and blue. Where you have it as text, `RgbaColor.Parse` reads
`#FFF3E0` and CSS names such as `steelblue`:

```csharp
using Diagramma;

DiagramTheme shop = DiagramTheme.Default with {
    NodeFill = 0xFFF3E0,
    NodeStroke = 0xE65100,
    Line = RgbaColor.Parse("#5D4037"),
};
var layout = new PixelLayoutOptions { Theme = shop };
```

For a diagram that you build in C#, you can also use Mermaid's own names. They become part of the Mermaid text, so other tools
show the same colours:

```csharp
using Diagramma.Mermaid;

var settings = new MermaidSettings {
    Theme = MermaidTheme.Base,
    ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = "#ffe0b2" },
};
var flow = MermaidDiagram.Flowchart(settings: settings).Node("Cart");
Console.WriteLine(flow.ToMermaid());
```

It prints:

```text
---
config:
  theme: base
  themeVariables:
    primaryColor: "#ffe0b2"
---
flowchart TB
Cart
```

`DiagramTheme.FromMermaid` takes the same names for the colours of a theme. `DiagramTheme.VariableNames` lists them all. Names that are no
colours, such as `fontSize`, work only in the diagram's text.

To change the page alone, set `Background` in `PixelLayoutOptions`: `Background = 0xFFFFFF`, or `RgbaColor.Transparent` for no page. That also works when the diagram names a theme.

## Not supported yet

The hand-drawn look. A diagram that asks for it is drawn in the normal look, with a warning.
