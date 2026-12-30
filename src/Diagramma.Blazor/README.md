# Diagramma.Blazor

A [Blazor](https://learn.microsoft.com/aspnet/core/blazor/) component that draws [Mermaid](https://mermaid.js.org) diagrams as SVG in the page. It needs no JavaScript, and works on the server, in WebAssembly and in pages without interactivity.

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

`Source` is Mermaid text, and a diagram wider than its place on the page shrinks to fit. `Builder` takes a diagram that your program built in C#.

The guide: <https://github.com/trackd/diagramma/blob/main/docs/guide/blazor.md>
