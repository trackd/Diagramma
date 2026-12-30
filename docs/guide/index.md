# Diagramma

Diagramma is a .NET library that reads [Mermaid](https://mermaid.js.org/) diagrams and draws them. You give it the text of a
diagram, and you get an SVG, a PNG, an image in the terminal, or a drawing made of text characters.

It runs inside your own program. It needs no browser, no Node.js and no internet connection.

The same diagram as a picture and as text:

![A flowchart: Start leads to the question Ready?, and yes leads to Go](images/first.svg)

```text
┌───────┐      ◇────────◇             ┌────┐
│ Start │─────▶│ Ready? │──── yes ───▶│ Go │
└───────┘      ◇────────◇             └────┘
```

> Diagramma is at version 0.1. Its API can still change before version 1.0.

## What it can do

- Draw diagrams that are written in Mermaid.
- Build diagrams in C#, from your own data, without writing Mermaid yourself.
- Tell you where the mistake is when a diagram can't be read.
- [Limit](limits-and-security.md) what a diagram from a stranger may do and how large it may get.

## What to expect

Diagramma follows Mermaid 13. A diagram should say the same in both: the same boxes, texts, links, order and colours. It
doesn't look the same to the pixel. Sizes, places and the paths of lines can differ. In a few places Diagramma does something
else on purpose: see [Diagram types](diagram-types.md).

Not supported yet: math in labels, and the hand-drawn look.

## Pages

- [Gallery](gallery.md): a picture of every type of diagram and every kind of chart.
- [Getting started](getting-started.md): draw your first diagram and read its errors.
- [Troubleshooting](troubleshooting.md): common messages and mistakes, and what to do.
- [The C# API](csharp-api.md): the calls, their settings, and messages.
- [Build diagrams in C#](builders.md): make a diagram from your own code and data.
- [A short example of each type](builder-examples.md): copy a few lines of C# and go on from there.
- [Charts from data](charts.md): lines, bars, points, histograms and pies of your numbers, also live.
- [Options in pictures](options.md): themes, layouts, lines, spacing and more, side by side.
- [Themes](themes.md): colours, dark pages, and your own look.
- [Output formats](output-formats.md): SVG, PNG, pictures in a terminal, and text.
- [What changed between two versions](compare.md): a list and a picture of the changes.
- [Diagram types](diagram-types.md): what is supported, and what differs from Mermaid.
- [Gallery: steps and calls](gallery-steps.md): flowchart, swimlane, state, sequence and their like, with their Mermaid text and C#.
- [Gallery: software and data](gallery-software.md): class, entity relationship, architecture, C4 and their like.
- [Gallery: plans, ideas and maps](gallery-plans.md): Gantt, timeline, Git, mindmap and their like.
- [Gallery: charts](gallery-charts.md): pie, XY, radar, Sankey and their like, and charts of your own data.
- [Limits and security](limits-and-security.md): how large a diagram may get, and diagrams from strangers.
- [Diagrams in Markdown](markdown.md): draw the diagrams of a Markdown text with Markdig, also on a web site.
- [Diagrams in Blazor](blazor.md): the component `<Diagram>`, on the server and in WebAssembly.
- [Diagrams from ASP.NET Core](aspnet-core.md): answer a request with an SVG or PNG, also of a text from outside.
- [A diagram of your EF Core model](entity-framework.md): the entities or tables of a `DbContext`, with their keys and relationships.
- [The command line](command-line.md): draw files, keep the pictures of your documents up to date, and draw your projects.
- [PowerShell](powershell.md): the commands of the module.
- [The library in PowerShell](powershell-library.md): call the library from a script.
- [VS Code](vscode.md): preview diagrams while you write them, and change them by mouse.
- [The editor](editor.md): let people edit diagrams on your own web page, or change them from C#.
