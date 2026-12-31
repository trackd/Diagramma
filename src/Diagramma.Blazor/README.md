# Diagramma.Blazor

Display Mermaid diagrams as inline SVG in a .NET 10 Blazor app. The `Diagram` component works with static server rendering, interactive server rendering and WebAssembly. It needs no JavaScript setup.

```sh
dotnet add package Diagramma.Blazor
```

## Preview a diagram while typing

Paste this into an interactive Razor page below its `@page` directive. Change `Invoice` in the text box to update the drawing. Try removing a closing bracket to see the error template.

```razor
@using Diagramma.Blazor

<textarea aria-label="Mermaid source" rows="4" @bind="source" @bind:event="oninput"></textarea>

<Diagram Source="@source">
    <ErrorContent Context="mistake">
        <p>Line @mistake.Line: @mistake.ShortMessage</p>
    </ErrorContent>
</Diagram>

@code {
    private string source = "flowchart LR\nCart --> Order --> bill[Invoice]";
}
```

## Display a fixed diagram

For a static page, use `<Diagram Source="@source" />` with the same field and omit the text box. The SVG shrinks to fit its container. Pass a CSS class or style to the component to customize the wrapper.

If you already build diagrams in C#, pass your builder to `Builder` instead of supplying `Source`.

[Blazor guide and builder examples](https://x64.se/lib/diagramma/blazor/) · [API reference](https://x64.se/lib/diagramma/reference/)
