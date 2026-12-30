# Diagrams in Markdown

`Diagramma.Markdig` draws the Mermaid diagrams of a Markdown text while [Markdig](https://github.com/xoofx/markdig) turns the text
into HTML. The diagrams are SVG in the page. The page needs no JavaScript, and nothing is loaded from elsewhere.

```
dotnet add package Diagramma.Markdig
```

## Draw the diagrams of a text

Add `UseDiagramma()` to the pipeline:

```csharp
using Markdig;

string markdown = """
    # Orders

    ```mermaid
    flowchart LR
    Cart --> Order --> Invoice
    ```
    """;

MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma().Build();
string html = Markdown.ToHtml(markdown, pipeline);
```

Write `html` to a file that ends in `.html` and open it in a browser. The drawing is in the page.

Build the pipeline once and use it for every text, from any thread.

A block is a diagram when its fence says `mermaid`, `{.mermaid}` or `{mermaid}`. All other code goes where it went before, so a
highlighter for code keeps working. The order of the extensions doesn't matter.

## On a web site

With ASP.NET Core, a page from a Markdown file. Make a project with `dotnet new web`, add the package, put your text into `index.md`, and this
into `Program.cs`:

```csharp
using Markdig;

WebApplication app = WebApplication.CreateBuilder(args).Build();
MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseAdvancedExtensions().UseDiagramma().Build();

app.MapGet("/", async () => {
    string markdown = await File.ReadAllTextAsync("index.md");
    return Results.Content(Markdown.ToHtml(markdown, pipeline), "text/html; charset=utf-8");
});
```

End the file with `app.Run();`, as every web app. `dotnet run` then shows the address to open.

In Razor, write `@Html.Raw(Markdown.ToHtml(text, pipeline))`.

Markdig itself lets HTML in the text through. If the text comes from somebody you don't know, call `DisableHtml()` on the pipeline too.

Each diagram stands in a `<div class="diagramma">`. One that is wider than its place shrinks to fit, unless it sets `useMaxWidth` to `false`. If the
page's `Content-Security-Policy` forbids inline styles, put this in its style sheet instead:

```css
.diagramma svg { max-width: 100%; height: auto; }
```

## Settings

```csharp
using Diagramma.Layout;
using Diagramma.Markdig;
using Markdig;

var options = new DiagrammaMarkdownOptions {
    Theme = DiagramTheme.Default,
    DarkTheme = DiagramTheme.Dark,
    Layout = new PixelLayoutOptions { WrapWidth = 160 },
    CssClass = "wide",
};
MarkdownPipeline pipeline = new MarkdownPipelineBuilder().UseDiagramma(options).Build();
```

| Setting | What it does |
|---|---|
| `Theme` | the [theme](themes.md) of every diagram, also of one that names its own |
| `DarkTheme` | a second theme for dark pages, see below |
| `Layout` | widths, distances, fonts and icons, as for every other drawing. `IncludeSource` has no effect here |
| `Security` | what a diagram may do and how large it may get, see [below](#diagrams-from-strangers) |
| `CssClass` | more classes for the `<div>` around each diagram |

Classes, ids and other attributes that the text gives a block, as in `{#overview .wide}`, stand on that `<div>` too. That takes Markdig's
generic attributes, which `UseAdvancedExtensions()` turns on.

### Light and dark pages

With a `DarkTheme`, each diagram is written twice, which doubles the HTML of the diagrams. The dark one is hidden until the style sheet
of your page shows it. This follows the setting of the reader's system:

```css
@media (prefers-color-scheme: dark) {
  .diagramma-light { display: none; }
  .diagramma-dark { display: block; }
}
```

If your site has a switch of its own, use its class or attribute in place of the `@media` line.

## A diagram with a mistake

It never costs the page. The message and the text of the diagram stand in its place, and the rest is written as usual:

```html
<div class="diagramma-error">
<p>Line 2: Expected an identifier of 1-512 letters, digits, '_' or '-'.</p>
<pre><code class="language-mermaid">flowchart LR
Cart --&gt;
</code></pre>
</div>
```

## Diagrams from strangers

`Security` is `SecurityProfile.Strict` unless you change it: [Limits and security](limits-and-security.md) says what it allows. All
diagrams of one text together may take ten times its `Deadline`, so 20 seconds. Those that come after that are shown as text.

If all the text is your own, you can turn the limits off:

```csharp
using Diagramma.Layout;
using Diagramma.Markdig;
using Markdig;

MarkdownPipeline pipeline = new MarkdownPipelineBuilder()
    .UseDiagramma(new DiagrammaMarkdownOptions { Security = SecurityProfile.Standard })
    .Build();
```

## What the page gives away

A picture of its own holds [the Mermaid text that it was drawn from](output-formats.md#a-picture-that-holds-its-diagram). The drawings in a
page don't, whatever `Layout` says. So comments (`%%`) stay with you, except in a diagram with a mistake, which is shown as text.

## Two texts on one page

The ids in the drawings come from the diagrams of the text and from the settings. The same text always gives the same HTML, and different
texts can stand on one page.
