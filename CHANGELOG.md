# Changelog

## Unreleased

## 0.1.0 - 2026-12-31

The first release: a .NET 10 library that reads Mermaid diagrams and draws them, in-process, without a browser or JavaScript.

### Added

- All diagram types of Mermaid 13.0.0, with the same meaning as there: elements, texts, links, grouping, order, values, styling, and which sources
  are valid. The types that are new in Mermaid 13 are previews. [Diagram types](docs/guide/diagram-types.md) lists them and what differs on purpose.
- Output as SVG, PNG, terminal images (sixel, kitty, iTerm2) and terminal text (Unicode or ASCII).
  In an SVG, a run of shapes or labels with the same paint or font has it from the `<g>` around them, so read inherited (computed) values, not an element's own attributes.
- An SVG or PNG holds the Mermaid text it was drawn from, comments too, and `MermaidDiagram.TryReadSource` reads it back.
  `PixelLayoutOptions.IncludeSource = false` leaves it out, on the command line `--no-source`, in the editor's export a box and in VS Code a setting.
  The command line, the editor and `Import-Diagram` open such a picture as its diagram; `Export-Diagram -NoSource` leaves the text out. Terminal pictures, charts, `Diagramma.Markdig` and `Diagramma.Blazor` never write it.
  [A picture that holds its diagram](docs/guide/output-formats.md#a-picture-that-holds-its-diagram)
- `PixelLayoutOptions.IdPrefix` names an SVG in a web page. Without it, several drawings in one page share an id only for what is the same in them.
  A drawing keeps its size where a page's policy drops inline styles, and every SVG says `role="img"`.
- The type of a diagram and the name of a theme are read in any case: `Flowchart`, `gitgraph`, `theme: Dark`. Mermaid 13 refuses such a type, so a warning says so.
- `FontFile` draws PNG and terminal pictures with a font of your own, from a `.ttf`, `.otf` or `.ttc` file on every system: `FontResolver = new FontFile("Inter-Regular.ttf")`.
  `FontFile.FromSystem("Segoe UI", "Helvetica Neue")` takes an installed one.
  [A font of your own](docs/guide/csharp-api.md#a-font-of-your-own)
- One exception for everything that can't be drawn: `MermaidException`, also when an SVG or a PNG is too large.
- XML docs with examples for the main calls, in every package and beside the DLLs of the PowerShell module.
- Mermaid 13's themes and layouts (layered, swimlane, compass, tidy-tree and grid), its configuration, and its front matter and directives.
- Builders that make every type of diagram but `info` from C#, 34 of the 35. `TypesFrom` draws a C# type with all types that it leads to, as classes or as tables.
  Every call that takes a list of values takes an array too, so PowerShell can call it: `$flow.Path('Cart', 'Paid')`.
  An edge of an architecture diagram is `Edge("api", "db")` as in the other diagrams, from the right side to the left one; a label, the sides and the arrows follow.
  A colour is a number, `Fill = 0xE8F5E9`, or a number with its opacity, `Fill = new(0xE8F5E9, 128)`: in styles, boxes, texts of a Venn diagram and `RasterOptions`.
  `Relation` relates two entities as it does classes. A group of a block diagram has its label before its content, and `span` and `columns` after it.
- Charts of your own data without Mermaid: lines, areas, bars, steps, points, histograms and pies, with updates, live histories and hit testing
  ([Charts from data](docs/guide/charts.md)).
- A [gallery](docs/guide/gallery.md) of every diagram type and every kind of chart, light and dark, with its Mermaid text and its C#, and the
  [options in pictures](docs/guide/options.md): themes, layouts, lines, spacing and more, side by side.
- `MermaidDiagram.Compare(before, after)` says what changed between two versions of a diagram and draws it: what was added, removed, changed or moved, each with
  a sign, a colour and a kind of line. On the command line `diagramma compare old.mmd new.mmd`. [What changed between two versions](docs/guide/compare.md)
- A syntax tree with source positions, and a message with a code and a place for every mistake and limit.
- Corrections for many mistakes, such as "Add 'end'" or "Change to 'flowchart'": `MermaidDiagram.GetFixes`, a button at the message in the editor, and
  the light bulb in VS Code. Each was tried before it is offered, and none is made by itself. [Correct a mistake](docs/guide/getting-started.md#correct-a-mistake)
- Suggestions while typing in the editor and in VS Code: keywords, arrows, shapes, icons, settings with their values, and the ids of the diagram.
  `F2` renames an id wherever it is used. For your own editor: `DiagramEditor.Complete`, `FindId` and `DiagramEdit.RenameId`, and `MermaidNames` with the
  words and settings that Mermaid knows. [Suggestions while you type](docs/guide/editor.md#suggestions-while-you-type)
- The settings of a diagram as a list in the editor: every one that changes a diagram of its type, to search, change and check. In C# `DiagramEditor.GetSettings`
  and `DiagramEdit.ChangeSetting`. [Theme, layout and other settings](docs/guide/editor.md#theme-layout-and-other-settings)
- The editor begins with the drawing, and is arranged as you like: the code left, right, below or hidden, and the shapes and the panel on either side.
  **+** adds a connected box or a step on a line, a box is dragged into a group, and a dark editor draws in dark colours.
  [Arrange the editor](docs/guide/editor.md#arrange-the-editor)
- Earlier versions of a diagram in the editor on the site: one a minute while you change it, and those you name. Going back can be undone.
  [Your diagrams and their versions](docs/guide/editor.md#your-diagrams-and-their-versions)
- Share in the editor is a menu: the link, the picture with the link behind it, and HTML for your own page, as an `<img>` or as an editor.
  [Share a diagram](docs/guide/editor.md#share-a-diagram)
- Limits on every input, and `SecurityProfile` for diagrams from strangers. `With` changes one from a hashtable, for PowerShell, and
  `AllowedHosts` keeps links and images to the hosts you list, and `AllowedTypes` draws the types you list. Nothing is ever loaded from the network.
- Trimming and Native AOT.
- `Diagramma.Editor`, a package of its own: reads what is in a diagram and where, changes the text and leaves the rest as it was, and writes the C#
  that builds the same diagram. [The editor](docs/guide/editor.md)
- `<diagramma-editor>`, the live editor as an element for any web page: code, drawing, changes by mouse, templates and export. It is a zip on the
  GitHub release. Every type can be changed in its drawing: rename, delete, add and move, from a bar with what
  the type is made of, and in those with boxes and links also connect. In flowchart, sequence, class, state and entity relationship diagrams also group and
  colour. Cards, topics, tasks and other parts of 13 types are dragged into another column, branch or section. The shape, icon or kind of an element is changed in 16 types. The numbers and dates of charts, plans and maps are changed in a table, or by dragging them in the drawing. A C# view beside the drawing shows the program that builds the diagram, and follows every change. Saved, it runs as
  it is: `dotnet run --file diagram.cs`, with the .NET 10 SDK. [The editor](docs/guide/editor.md)
- An extension for VS Code, "Diagramma for Mermaid": a live preview for `.mmd` files and Markdown blocks, diagrams in place in VS Code's own
  Markdown preview, mistakes in the Problems panel, a designer worked by mouse, templates and export. [VS Code](docs/guide/vscode.md)
- A command line, the .NET tool `Diagramma.Cli`: `diagramma` takes the options of Mermaid's `mmdc`. `diagramma docs` keeps the pictures of Markdown files
  up to date and checks them in a build, `diagramma projects` draws a solution, and `diagramma mcp` serves AI assistants.
  [The command line](docs/guide/command-line.md)
- `Diagramma.Markdig`, a package of its own: `UseDiagramma()` on a Markdig pipeline draws the Mermaid blocks of Markdown as SVG in the HTML, also
  light and dark. A diagram with a mistake shows its message and never costs the page. [Diagrams in Markdown](docs/guide/markdown.md)
- `Diagramma.EntityFrameworkCore`, a package of its own: `context.Model.ToEntityDiagram()` makes an entity relationship diagram of an EF Core model,
  of its classes or its tables, all or those that a filter takes. [A diagram of your EF Core model](docs/guide/entity-framework.md)
- `Diagramma.Blazor`, a package of its own: the component `<Diagram Source="@text" />` draws Mermaid text or a builder as SVG in the page, on the server and
  in WebAssembly, without JavaScript. [Diagrams in Blazor](docs/guide/blazor.md)
- A PowerShell module, `Diagramma`: twelve commands that draw diagrams in the terminal and to files, make them from any objects, types, files,
  processes and solutions, and read, check, change and compare them. They do all that the command line does, the pictures of Markdown files and the
  server for AI assistants too. [PowerShell](docs/guide/powershell.md)
- `diagramma` and `Show-Diagram` ask the terminal which pictures it shows, so Windows Terminal and others with sixel get a picture in place of text. It is
  made for the width of the window and the size of its characters. [I get text and no picture](docs/guide/troubleshooting.md#i-get-text-and-no-picture)

### Changed since the previews

- `PixelLayoutOptions.AvailableWidth` is `Width`, as in `TextLayoutOptions`, and the parameter with the layout options is `layout` in every call.
- `PixelLayoutOptions.Theme` always wins over a theme that the diagram names, as the argument `theme` does. `DefaultTheme` is for diagrams that name none.
  `UseSourceTheme` is gone.
- `DiagramTheme.Default`, `Dark` and `Terminal` in place of `Mermaid13`, `Mermaid13Dark` and null, and `LinkPolicy.Default` in place of `LinkPolicy.Mermaid13`.
  A built-in theme is a new object each time it is read, so a change to one, which PowerShell allows, reaches no other drawing.
- `ToPng` and `WritePng` take a `scale` before the `layout`, and so does `Results.Extensions.Diagram`. The limits hold for the scaled picture.
  `RasterOptions.Scale` can be a fraction now, such as 1.5. The builders have `WriteSvg` and `WritePng` too.
- `MermaidDiagram.Arrange` and `ArrangeText` throw a `MermaidException` for a parsed document that can't be drawn, as they do for a text, and never return null.
  `TryArrange` and `TryArrangeText` take a document too, and return false instead.
- `DiagramType` has the names of the calls that start a diagram: `ClassDiagram`, `StateDiagram`, `EntityDiagram`, `PieChart`, `GitGraph`, `Requirements` and
  `UseCase`. In PowerShell `-Type` takes them, and the short `-Type Pie` still works; the `Type` of a diagram and the file name of one without a name are the new ones.
- `SceneStyle` and `DiagramIcon` are written with an initializer, as in `new DiagramIcon { Glyph = "★" }`, and no longer with a constructor.
  `Diagnostic`, `DiagnosticRelatedInformation` and `DiagnosticFixChange` are for reading: only the library makes them.
- `ImageRenderer.RenderTerminal` in place of `RenderToString`, and `SecurityProfile.UseSourceConfig` in place of `HonourDiagramConfig`.
- A `width` that is not allowed is refused by that name, and the message says what is allowed.

### Not in this version

- Math in labels: the formula is shown as written, with a warning.
- The hand-drawn look: the normal look is drawn, with a warning.
- The ELK and TALA layouts: the default layout is used, with a warning.

