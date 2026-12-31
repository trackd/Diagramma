# Options in pictures

What a setting changes, side by side. The line above each picture is all that was added to the diagram, which is the
last Mermaid text above it. The [gallery](gallery.md) shows each type of diagram.

There are two places for a setting:

- **In the diagram**, under `config` in the block at its top. It goes along with the text, so other Mermaid tools see it too. These lines
  look like `theme: forest`.
- **In C#**, in `PixelLayoutOptions`, for the diagrams that you draw. These lines look like `NodeSpacing = 20`. A spacing or a width that the
  diagram sets itself wins over yours.

```text
---
config:
  theme: forest
  flowchart: { curve: linear }
---
flowchart LR
Order --> Ship
```

```csharp
using Diagramma.Mermaid;

string source = "flowchart LR\nOrder --> Ship";
File.WriteAllText("order.svg", MermaidDiagram.ToSvg(source, layout: new() { NodeSpacing = 20, WrapWidth = 70 }));
```

## Themes

A theme sets the colours, the lines and the look of the boxes.

```text
flowchart TB
  order([Order]) --> stock{In stock?}
  subgraph Warehouse
    stock --> pack[Pack]
  end
  subgraph Maker
    stock --> build[Build]
    build --> pack
  end
```

[Themes](themes.md) says how to choose one in C#, how to change its colours, and what `auto` and `DiagramTheme.Terminal` are for.

| `theme: default` | `theme: neo` | `theme: redux` |
|---|---|---|
| ![The theme default](images/options/theme-default.svg) | ![The theme neo](images/options/theme-neo.svg) | ![The theme redux](images/options/theme-redux.svg) |

| `theme: redux-color` | `theme: base` | `theme: classic` |
|---|---|---|
| ![The theme redux-color](images/options/theme-redux-color.svg) | ![The theme base](images/options/theme-base.svg) | ![The theme classic](images/options/theme-classic.svg) |

| `theme: forest` | `theme: neutral` | `theme: dark` |
|---|---|---|
| ![The theme forest](images/options/theme-forest.svg) | ![The theme neutral](images/options/theme-neutral.svg) | ![The theme dark](images/options/theme-dark.svg) |

| `theme: neo-dark` | `theme: redux-dark` | `theme: redux-dark-color` |
|---|---|---|
| ![The theme neo-dark](images/options/theme-neo-dark.svg) | ![The theme redux-dark](images/options/theme-redux-dark.svg) | ![The theme redux-dark-color](images/options/theme-redux-dark-color.svg) |

| `theme: classic-dark` | `Background = 0xFFF8E1` |
|---|---|
| ![The theme classic-dark](images/options/theme-classic-dark.svg) | ![The default theme on a cream page](images/options/background.svg) |

## Lines

`curve` says how the lines of a flowchart bend. `rounded` is the default. For a state diagram, write `state` in place of `flowchart`.

```text
flowchart TB
  order[Order] --> stock{In stock?}
  stock -->|yes| pack[Pack the parcel]
  stock -->|no| buy[Buy it from the maker]
  stock -->|not sure| look[Look on the shelf]
  buy --> pack
  look --> pack
```

| `flowchart: { curve: rounded }` | `flowchart: { curve: step }` |
|---|---|
| ![Right angles with round corners](images/options/curve-rounded.svg) | ![Right angles with sharp corners](images/options/curve-step.svg) |

| `flowchart: { curve: linear }` | `flowchart: { curve: basis }` |
|---|---|
| ![Straight lines](images/options/curve-linear.svg) | ![Smooth curves](images/options/curve-basis.svg) |

## Direction

The first line of a flowchart says which way it runs. Many other types have a line `direction LR`.

| `flowchart TB` | `flowchart BT` |
|---|---|
| ![From top to bottom](images/options/direction-tb.svg) | ![From bottom to top](images/options/direction-bt.svg) |

| `flowchart LR` |
|---|
| ![From left to right](images/options/direction-lr.svg) |

| `flowchart RL` |
|---|
| ![From right to left](images/options/direction-rl.svg) |

## Spacing, text and title

`NodeSpacing` is the room between neighbours, `RankSpacing` the room between one row and the next; both are 50 if you don't set them. In the diagram they are
`flowchart: { nodeSpacing: 20 }` and `rankSpacing`.

| `NodeSpacing = 20` | `NodeSpacing = 100` |
|---|---|
| ![Boxes close together](images/options/node-spacing-20.svg) | ![Boxes far apart](images/options/node-spacing-100.svg) |

| `RankSpacing = 25` | `RankSpacing = 100` |
|---|---|
| ![Rows close together](images/options/rank-spacing-25.svg) | ![Rows far apart](images/options/rank-spacing-100.svg) |

Texts wrap at `WrapWidth`, 200 for a flowchart. A title is not part of `config`: it stands in the same block, one level higher.

| `WrapWidth = 70` | `title: How an order leaves` |
|---|---|
| ![Texts on two or three lines](images/options/wrap.svg) | ![A title above the diagram](images/options/title.svg) |

## Layouts

A layout decides where the boxes stand. `layered` is the default of most types.

```text
flowchart TB
  subgraph Shop
    order[Order] --> pay[Pay]
  end
  subgraph Stock
    pick[Pick] --> pack[Pack]
  end
  pay --> pick
  pay --> bill[Send the bill]
  pack --> ship([Ship])
```

| `layout: layered` | `layout: swimlane` |
|---|---|
| ![Rows from top to bottom, with a frame round each group](images/options/layout-layered.svg) | ![A lane for each group](images/options/layout-swimlane.svg) |

| `layout: compass` | `layout: tidy-tree` |
|---|---|
| ![The main way in one straight line](images/options/layout-compass.svg) | ![A tree, with children centred below their parent](images/options/layout-tidy-tree.svg) |

| `layout: grid` |
|---|
| ![Rows and columns](images/options/layout-grid.svg) |

## Width

`Width` is a wish: the drawing gets as narrow as its type allows, and the letters keep their size.
[A picture that should fit a width](diagram-types.md#a-picture-that-should-fit-a-width) says what each type does.

```text
timeline
  title A parcel
  Mon : Ordered : Paid
  Tue : Packed
  Wed : On its way
  Thu : At the door
```

| `Width = 700` |
|---|
| ![A timeline 700 pixels wide](images/options/width-700.svg) |

| `Width = 400` |
|---|
| ![The same with narrower columns, 400 pixels wide](images/options/width-400.svg) |

## Settings of one type

Many types have settings of their own. [The editor](editor.md#theme-layout-and-other-settings) lists those that change the diagram at hand.

### Sequence diagram

Leave out the second row of participants, or number the messages.

```text
sequenceDiagram
  actor Customer
  Customer->>Shop: Order a lamp
  Shop->>Bank: Charge 40
  Bank-->>Shop: Paid
  Shop-->>Customer: On its way
```

| `sequence: { mirrorActors: false }` | `sequence: { showSequenceNumbers: true }` |
|---|---|
| ![Participants at the top only](images/options/sequence-mirror.svg) | ![Numbered messages](images/options/sequence-numbers.svg) |

### Pie chart

A hole in the middle, or the percentages nearer to it.

```text
pie
  "Paid" : 64
  "Open" : 21
  "Late" : 15
```

| `pie: { donutHole: 0.5 }` | `pie: { textPosition: 0.5 }` |
|---|---|
| ![A ring](images/options/pie-donut.svg) | ![Percentages half way out](images/options/pie-text.svg) |

### XY chart

Write the values at the bars, or turn the chart.

```text
xychart
  x-axis [Q1, Q2, Q3, Q4]
  y-axis 0 --> 40
  bar [12, 18, 27, 35]
```

| `xyChart: { showDataLabel: true }` | `xyChart: { chartOrientation: horizontal }` |
|---|---|
| ![A number in each bar](images/options/xy-labels.svg) | ![Bars from left to right](images/options/xy-horizontal.svg) |

### Gantt chart

`compact` puts tasks of a section that do not overlap in one row.

```text
gantt
  dateFormat YYYY-MM-DD
  section Kitchen
    Paint :a, 2027-03-01, 3d
    Floor :b, after a, 4d
  section Bath
    Tiles :c, 2027-03-02, 5d
    Taps :d, after c, 2d
```

| `gantt: { useWidth: 700 }` |
|---|
| ![Four tasks in four rows](images/options/gantt.svg) |

| `gantt: { useWidth: 700, displayMode: compact }` |
|---|
| ![Four tasks in two rows](images/options/gantt-compact.svg) |

### Sankey diagram

The bands take the colour of where they come from (`source`), of where they go (`target`), or one colour. The default, `gradient`, runs from one to the other.

```text
sankey
Sun,Battery,4
Sun,House,6
Battery,House,3
Battery,Losses,1
```

| `sankey: { linkColor: source }` | `sankey: { linkColor: "#b0bec5" }` |
|---|---|
| ![Bands in the colour of their source](images/options/sankey-source.svg) | ![Grey bands](images/options/sankey-grey.svg) |

## SVG, PNG or text

An SVG stays sharp at every size. A PNG has a fixed number of pixels, and `scale` multiplies it: `MermaidDiagram.ToPng(source, scale: 2)`.

```text
flowchart LR
  A[Cart] --> B{Paid?}
```

| `scale: 1` | `scale: 2` |
|---|---|
| ![The PNG at its own size](images/options/scale-1.png) | ![The PNG with twice as many pixels each way](images/options/scale-2.png) |

In a terminal, a diagram can also be text, with line characters or with those that every font has:

```csharp
using Diagramma;
using Diagramma.Mermaid;
using Diagramma.Rendering;

TextScene scene = MermaidDiagram.ArrangeText("""
    flowchart LR
    Cart --> Paid{Paid?}
    Paid -->|yes| Ship
    Paid -->|no| Remind
    """);
Console.WriteLine(scene.ToText(CellCharset.Unicode));
Console.WriteLine(scene.ToText(CellCharset.Ascii));
```

It prints:

```text
                                     ┌──────┐
              ◇───────◇         ┌───▶│ Ship │
┌──────┐      │       │─── yes ─┘    └──────┘
│ Cart │─────▶│ Paid? │
└──────┘      │       │──┐
              ◇───────◇  │          ┌────────┐
                         └── no ───▶│ Remind │
                                    └────────┘
                                     +------+
              *-------*         +--->| Ship |
+------+      |       |--- yes -+    +------+
| Cart |----->| Paid? |
+------+      |       |--+
              *-------*  |          +--------+
                         +-- no --->| Remind |
                                    +--------+
```

[Output formats](output-formats.md) has the rest, pictures in a terminal too.

## Limits

A diagram that is larger than a limit is not drawn. The call throws a `MermaidException`, whose message names the limit:

```csharp
using Diagramma.Mermaid;

try {
    MermaidDiagram.ToSvg("flowchart LR\nA --> B --> C --> D", layout: new() { MaxNodes = 3 });
}
catch (MermaidException error) {
    Console.WriteLine($"{error.Code}: {error.ShortMessage}");
}
```

It prints:

```text
LIMIT: At most 3 nodes are drawn (MaxNodes).
```

[Limits and security](limits-and-security.md) lists the limits and their sizes.
