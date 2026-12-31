# Diagramma.Markdig

Render Mermaid code blocks as inline SVG when Markdig converts Markdown to HTML. The resulting page can display diagrams offline without loading a JavaScript renderer.

```sh
dotnet add package Diagramma.Markdig
```

## Render a Markdown document

Add this to a .NET 10 console project and run `dotnet run`. Open `orders.html` to see the heading and flowchart.

````csharp
using Markdig;

const string markdown = """
    # Orders

    ```mermaid
    flowchart LR
    Cart --> Order --> Invoice
    ```
    """;

var pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();
File.WriteAllText("orders.html", Markdown.ToHtml(markdown, pipeline));
````

## Add it to an existing pipeline

Call `UseDiagramma()` before `Build()` and reuse the pipeline across documents. It recognizes fences labeled `mermaid`, `{.mermaid}` or `{mermaid}`. Other code blocks keep their existing rendering.

If a diagram contains a syntax error, the page shows the diagnostic and source for that block and continues rendering the rest of the document.

[Themes, layout and ASP.NET Core examples](https://x64.se/lib/diagramma/markdown/) · [API reference](https://x64.se/lib/diagramma/reference/)
