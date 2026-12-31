# Diagramma

**Draw Mermaid diagrams in PowerShell, VS Code and C#.** Turn a pipeline into a chart, edit a flowchart beside its source, or generate diagrams from .NET types. Diagramma renders Mermaid 13 locally, even when you're offline.

[Live editor](https://x64.se/lib/diagramma/editor/) · [PowerShell cmdlets](https://x64.se/Diagramma/) · [VS Code guide](https://x64.se/lib/diagramma/vscode/) · [C# API reference](https://x64.se/lib/diagramma/reference/)

| Start here | Install |
| --- | --- |
| [PowerShell module](#powershell-module) | `Install-PSResource Diagramma` |
| [VS Code extension](#vs-code-extension) | `code --install-extension trackd.diagramma` |
| [.NET library](#net-library) | `dotnet add package Diagramma` |

![Twelve diagrams drawn by Diagramma: flowchart, sequence, class, state, entity relationship, architecture, Sankey, mindmap, Git, radar, XY chart and use case](docs/guide/images/gallery.png)

## PowerShell module

In PowerShell 7.6 or later, draw a release pipeline right in the terminal. The same diagram can feed another command or go straight to an SVG.

```powershell
$plan = 'flowchart LR; Code --> Test; Test -->|pass| Ship; Test -->|fail| Fix'
$plan | Show-Diagram -As Text
```

```text
                                    ┌──────┐
              ┌──────┐          ┌──▶│ Ship │
┌──────┐      │      │─── pass ─┘   └──────┘
│ Code │─────▶│ Test │
└──────┘      │      │──┐
              └──────┘  │           ┌─────┐
                        └─ fail ───▶│ Fix │
                                    └─────┘
```

```powershell
$plan | Get-DiagramElement -Link -From Test
$plan | Export-Diagram ./pipeline.svg
$plan | Set-Content ./pipeline.mmd
```

The [PowerShell guide](https://x64.se/lib/diagramma/powershell/) also covers building charts from objects, comparing diagrams and keeping Markdown illustrations up to date.

## VS Code extension

Open any `.mmd` file, such as `pipeline.mmd` from the PowerShell example, and run **Diagramma: Preview Diagram** from the Command Palette. In the example, change `Ship` to `Deploy` and watch the preview update. To edit with the mouse, choose **Diagramma: Open in the Designer**.

![VS Code showing order.mmd beside its live preview, with a payment decision and a reminder loop](docs/guide/images/vscode.png)

Choose **Share → Copy link** in the designer. The link opens your diagram in the [live editor](https://x64.se/lib/diagramma/editor/). Anyone with the link can read the source, including comments.

**Diagramma for Mermaid** also renders Mermaid blocks in Markdown previews, reports errors in the Problems panel and exports SVG, PNG and C#. [Explore the extension](https://x64.se/lib/diagramma/vscode/).

## .NET library

Render Mermaid text or build diagrams in C# with no browser, JavaScript runtime or extra packages.

```sh
dotnet add package Diagramma
```

- **Every diagram type of Mermaid 13**, from flowcharts and Gantt charts to use cases and Wardley maps. A diagram means the same as in mermaid.js: the same elements, text, order and links, though not the same pixels.
- **Made for C#.** Fluent builders for nearly every type, straight from your lists, records and classes.
- **Fast.** Everyday diagrams take well under a tenth of a millisecond, a flowchart of 200 boxes about half of one. The [benchmarks](https://github.com/trackd/diagramma/tree/main/bench/Comparison) are there to repeat.
- **A real parser.** It gives you the syntax tree, and for each mistake the line, the column and often a correction.
- **Safe with text from strangers.** It fetches nothing and runs nothing, and sizes are limited. `SecurityProfile` narrows that further.
- **Ready for Native AOT** and trimming, on .NET 10 and newer.

### Draw Mermaid text

```csharp
using Diagramma.Mermaid;

string source = """
    flowchart LR
    idea([Friday, 16:55]) --> ask{Deploy?}
    ask -->|no| home([Weekend])
    ask -->|tiny change| prod[(Production)]
    prod --> pager{{Pager goes off}}
    pager -->|roll back| ask
    style home fill:#d3f9d8,stroke:#2f9e44
    style pager fill:#ffe3e3,stroke:#e03131
    """;

File.WriteAllText("friday.svg", MermaidDiagram.ToSvg(source));
File.WriteAllBytes("friday.png", MermaidDiagram.ToPng(source, scale: 2));
Console.WriteLine(MermaidDiagram.ToText(source));
```

![A flowchart: on Friday at 16:55, deploy? No leads to the weekend. A tiny change leads to production, a pager that goes off, and a roll back to the question](docs/guide/images/friday.png)

The last line draws the same in the terminal:

```
                                                        ╭─────────╮
                                    ┌────── no ────────▶│ Weekend │
                                    │                   ╰─────────╯
                       ◇─────────◇  │
                       │         │──┘
╭───────────────╮      │         │                     ╒════════════╕
│ Friday, 16:55 │─────▶│ Deploy? │──── tiny change ───▶│ Production │──┐
╰───────────────╯      │         │                     ╘════════════╛  │   ┌────────────────┐
                       │         │◀─┐                                  └──▶│                │
                       ◇─────────◇  │                                      < Pager goes off >
                                    └─────────────────── roll back ────────│                │
                                                                           └────────────────┘
```

### Build it in C#

Create diagrams dynamically from your own data. Names are always text, never Mermaid syntax, so nothing in the data can break the diagram:

```csharp
using Diagramma.Mermaid;

Step[] morning = [
    new("Coffee", "Stand-up"),
    new("Stand-up", "Write code", "More coffee"),
    new("Write code", "Fix the code"),
    new("More coffee", "Fix the code"),
    new("Fix the code"),
];

var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Nodes(morning, step => step.Name)
    .Edges(morning, step => step.Name, step => step.Then);

Console.WriteLine(flow.ToText());

record Step(string Name, params string[] Then);
```

```
                                  ┌────────────┐
                ┌──────────┐  ┌──▶│ Write code │───┐   ┌──────────────┐
┌────────┐      │          │──┘   └────────────┘   └──▶│              │
│ Coffee │─────▶│ Stand-up │                           │ Fix the code │
└────────┘      │          │──┐                    ┌──▶│              │
                └──────────┘  │   ┌─────────────┐  │   └──────────────┘
                              └──▶│ More coffee │──┘
                                  └─────────────┘
```

`ToSvg()` and `ToPng()` draw the same diagram, and `ToMermaid()` writes its Mermaid text. There is [a short example of each type](https://x64.se/lib/diagramma/builder-examples/), and [charts of your own numbers](https://x64.se/lib/diagramma/charts/) need no Mermaid at all.

### Draw your own types

Name one type, and the ones it leads to come along:

```csharp
File.WriteAllBytes("show.png", MermaidDiagram.ClassDiagram().TypesFrom(typeof(Show)).ToPng());

record Show(TimeOnly Starts, Artist Headliner, Stage Stage, List<Ticket> Sold);
record Artist(string Name, List<Song> Setlist);
record Song(string Title, TimeSpan Length);
record Stage(string Name, int Capacity);
record Ticket(string Holder, decimal Price);
```

![A class diagram: Show leads to Artist, Stage and Ticket, and Artist to Song](docs/guide/images/show.png)

## More than a picture

- **See what changed.** Give two versions of a diagram, and get the list of changes and a picture of them:

  ```csharp
  string lesson = source.Replace("Production", "Staging").Replace("Pager goes off", "Nobody notices");
  File.WriteAllBytes("changes.png", MermaidDiagram.Compare(source, lesson).ToPng(scale: 2));
  ```

  ![The Friday flowchart with the two changed boxes marked in amber: Staging, which was Production, and Nobody notices, which was Pager goes off](docs/guide/images/friday-changes.png)

- **Open a picture again.** An SVG or PNG holds the text it was drawn from. `TryReadSource` reads it back, so an old picture can still be changed. One setting turns it off.
- **Get mistakes corrected.** `GetFixes` suggests a correction for many mistakes, such as a missing `end`, and applies it if you like.
- **Turn Mermaid into C#.** `Diagramma.Editor` writes the C# program that builds a diagram, and changes a diagram in code without touching the author's formatting and comments.
- **Show it anywhere.** The same diagram goes to a web page, a document, a log file or a terminal, as an image or as plain text.
- **Keep documents up to date.** The command line and the PowerShell module redraw the pictures of your Markdown files, and let an AI assistant check and draw diagrams.

## More packages

| Package | Description |
|---|---|
| [Diagramma.Markdig](https://www.nuget.org/packages/Diagramma.Markdig) | Diagrams in the Markdown that Markdig turns into HTML |
| [Diagramma.Blazor](https://www.nuget.org/packages/Diagramma.Blazor) | A `<Diagram>` component for Blazor |
| [Diagramma.EntityFrameworkCore](https://www.nuget.org/packages/Diagramma.EntityFrameworkCore) | A diagram of your Entity Framework Core model |
| [Diagramma.Editor](https://www.nuget.org/packages/Diagramma.Editor) | Reads and changes diagrams, for editors and tools |
| [Diagramma.Cli](https://www.nuget.org/packages/Diagramma.Cli) | The `diagramma` command, with the options of Mermaid's `mmdc` |

## Read on

- [Getting started](https://x64.se/lib/diagramma/getting-started/) and [the whole guide](https://x64.se/lib/diagramma/)
- [The gallery](https://x64.se/lib/diagramma/gallery/): every type, light and dark, with its Mermaid text and its C#
- [Options in pictures](https://x64.se/lib/diagramma/options/): themes, layouts and lines side by side

## Good to know

- This is version 0.1, so the API can still change before 1.0.
- Math in labels is shown as written, and the hand-drawn look is drawn plain. Both come later.
- In a web page that already runs JavaScript, Mermaid itself is the smaller choice.

MIT licensed. [Third-party notices](https://github.com/trackd/diagramma/blob/main/SOURCES.md) come with the package.
