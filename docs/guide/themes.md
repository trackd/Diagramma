# Themes

A theme sets the colours, the lines and the look of the boxes.

## Pick a theme

```csharp
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

var layout = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13Dark };
PixelScene scene = MermaidDiagram.Arrange("flowchart LR\nA --> B", layout);
File.WriteAllText("dark.svg", new ImageRenderer().RenderSvg(scene));
```

| `DiagramTheme` | Look | Page colour |
|---|---|---|
| `Mermaid13` | Mermaid 13's own look, light | white |
| `Mermaid13Dark` | Mermaid 13's own look, dark | `#13141f` |
| `Classic` | the look of older Mermaid versions, with lavender boxes | white |
| `ClassicDark` | the dark look of older versions | `#333333` |
| `Forest` | green | white |
| `Neutral` | grey, good for printing | white |
| `Base` | made to be changed: most colours follow from one | `#f4f4f4` |

`Mermaid13` is used when you don't say otherwise.

These and all other themes of Mermaid 13 are there by name. The picture is the same as for a diagram that names the theme itself:

```csharp
using Diagramma.Layout;
using Diagramma.Mermaid;

var named = new PixelLayoutOptions { Theme = DiagramTheme.FromMermaid(MermaidTheme.Neo) };
```

For a picture in a dark terminal you can also set `Theme = null`. The drawing then has light grey lines and no background, so the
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

That theme wins over yours. To always use your own, turn it off:

```csharp
using Diagramma.Layout;

var layout = new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13, UseSourceTheme = false };
```

Diagrams can use these names: `default`, `base`, `dark`, `forest`, `neutral`, `classic`, `classic-dark`, `neo`, `neo-dark`,
`redux`, `redux-dark`, `redux-color`, `redux-dark-color` and `auto`. They have their Mermaid 13 look when your own
theme is `Mermaid13`, as it is if you don't set one, or `Mermaid13Dark`. With any other theme, or with `null`, `default`, `neo` and
`redux` all have the older look.

`auto` is dark if your own theme is dark, and light otherwise.

## Change colours

Start from a theme and change what you need. A colour is a number, red, green and blue:

```csharp
using Diagramma.Layout;

DiagramTheme shop = DiagramTheme.Mermaid13 with {
    NodeFill = 0xFFF3E0,
    NodeStroke = 0xE65100,
    Line = 0x5D4037,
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

To change the page alone, set `Background` in `PixelLayoutOptions`: `Background = new(0xFFFFFF)`, or `RgbaColor.Transparent` for no page. That also works when the diagram names a theme.

## Not supported yet

The hand-drawn look. A diagram that asks for it is drawn in the normal look, with a warning.
