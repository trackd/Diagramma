# Diagramma.Editor

Inspect and edit Mermaid source in a .NET 10 application. Use it to implement rename actions, connect nodes or generate C# from an existing diagram. The package includes the [Diagramma renderer](https://www.nuget.org/packages/Diagramma) as a dependency.

```sh
dotnet add package Diagramma.Editor
```

## Rename a node without rewriting the file

This console example lists each element's ID and position, then changes the label on `cart`. The ID, comment and link to the payment decision stay in place.

```csharp
using Diagramma.Editor;

const string source = """
    flowchart LR
    %% Ask first
    cart[Cart] --> paid{Paid?}
    """;

using var editor = new DiagramEditor();
foreach (var element in editor.Read(source).Elements)
    Console.WriteLine($"{element.Id} at {element.Span.Start}");

var result = editor.Apply(source, DiagramEdit.Rename("cart", "Basket"));
if (result.IsApplied)
    Console.WriteLine(result.Source);
else
    Console.Error.WriteLine(result.Error);
```

The edited line is `cart["Basket"] --> paid{Paid?}`. When an edit fails, `Source` still holds the original text. On success, use `Selection` to highlight the change.

## Building an editing UI

Check each element's `Actions` before offering commands. A flowchart node can accept connections, while a pie slice has a different set of edits. Use the [live editor](https://x64.se/lib/diagramma/editor/) to try the interactions.

[Editing guide](https://x64.se/lib/diagramma/editor-guide/) · [API reference](https://x64.se/lib/diagramma/reference/)
