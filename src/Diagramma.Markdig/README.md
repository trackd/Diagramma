# Diagramma.Markdig

Draws the [Mermaid](https://mermaid.js.org) diagrams of your Markdown as SVG, while [Markdig](https://github.com/xoofx/markdig) writes the HTML. The page needs no JavaScript.

```csharp
using Markdig;

MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();
string html = Markdown.ToHtml(markdown, pipeline);
```

A diagram with a mistake shows its message and its text, and the rest of the page is written as usual.

The guide: <https://github.com/trackd/diagramma/blob/main/docs/guide/markdown.md>
