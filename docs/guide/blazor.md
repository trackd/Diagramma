# Diagrams in Blazor

`Diagramma.Blazor` has one component, `<Diagram>`. It draws a Mermaid diagram as SVG in the page. It needs no JavaScript, and it works on
the server, in WebAssembly and in pages without interactivity.

```text
dotnet new blazor -o shop
cd shop
dotnet add package Diagramma.Blazor
```

In an app that you have, only the last line is needed.

## Draw a text

Put this into a page, such as `Components/Pages/Home.razor`, under its line with `@page`:

```razor
@using Diagramma.Blazor

<Diagram Source="@text" />

@code {
    private string text = """
        flowchart LR
        Cart --> Order --> Invoice
        """;
}
```

Around the SVG is a `<div>`. It gets the attributes that the component doesn't know itself, such as `class` and `style`.

A diagram that is wider than its place on the page shrinks to fit. To keep the size of a diagram, set
`useMaxWidth` in its text, such as `%%{init: {"flowchart": {"useMaxWidth": false}}}%%`, and give the component `style="overflow-x: auto"` so that it scrolls.

A page whose content security policy forbids inline styles keeps every drawing at its own size. Put this in the page's style sheet, with the class
that you gave the component:

```css
.shop svg { max-width: 100%; height: auto; }
```

## Draw what your program built

`Builder` takes any [builder](builders.md):

```razor
@using Diagramma.Blazor
@using Diagramma.Layout
@using Diagramma.Mermaid

<Diagram Builder="@shop" Theme="DiagramTheme.Dark" class="shop" />

@code {
    private MermaidBuilder shop = MermaidDiagram.EntityDiagram()
        .Entity("Customer")
        .Entity("Order")
        .OneToMany("Customer", "Order", "places");
}
```

You can add to the builder later. The component looks at its text each time the page around it renders.

## A diagram with a mistake

Without more, the line and the message stand in place of the drawing, in a `<pre class="diagramma-error">`. `ErrorContent` shows what you want
instead. This page draws while somebody types. It has to be interactive, so it needs a render mode, such as `@rendermode InteractiveServer` under its
`@page`:

```razor
@using Diagramma.Blazor

<textarea @bind="text" @bind:event="oninput"></textarea>

<Diagram Source="@text">
    <ErrorContent Context="mistake">
        <p>Line @mistake.Line: @mistake.ShortMessage</p>
    </ErrorContent>
</Diagram>

@code {
    private string text = "flowchart LR\nCart --> Order";
}
```

## Settings

| Parameter | What it does |
|---|---|
| `Source` | the diagram as Mermaid text |
| `Builder` | a diagram from C#, in place of `Source` |
| `Theme` | the [theme](themes.md), which wins over the one that the diagram names |
| `Width` | a width in pixels, for the types of diagram that can fit one |
| `Layout` | every other setting: distances, fonts, icons and [limits](limits-and-security.md) |
| `Id` | a fixed id for the SVG, not for the `<div>`, also when you write it as `id`. Without it, each component has its own, so several on one page never mix |
| `ErrorContent` | what to show in place of a diagram with a mistake |

The component draws again only when one of these has changed, or the text of the builder.

## Diagrams from strangers

A diagram is drawn under `SecurityProfile.Strict` unless `Layout` has a `Security` of its own:
[Limits and security](limits-and-security.md) says what that allows. The text of a `Builder` may have any length, since your own program
wrote it.

## What the page gives away

A picture of its own holds [the Mermaid text that it was drawn from](output-formats.md#a-picture-that-holds-its-diagram). The SVG of this
component doesn't, whatever `Layout` says. So comments (`%%`) stay with you, and the page is smaller.

## Prerendering

With prerendering, Blazor makes a page twice: first as HTML, then again when it becomes interactive. The diagram is drawn both times. If a
page only shows diagrams, leave it without a render mode, and it is drawn once, on the server.

## Outside a page

.NET's `HtmlRenderer` gives the HTML of a component to any program, for example for one that writes the files of a web site:

```csharp
using Diagramma.Blazor;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

await using var renderer = new HtmlRenderer(services, loggers);
string html = await renderer.Dispatcher.InvokeAsync(async () => {
    var parameters = ParameterView.FromDictionary(new Dictionary<string, object?> { ["Source"] = "flowchart LR\nCart --> Order" });
    return (await renderer.RenderComponentAsync<Diagram>(parameters)).ToHtmlString();
});
```

For the SVG alone, `MermaidDiagram.ToSvg` is shorter: [Getting started](getting-started.md).
