# Diagramma.Editor

For programs that let people edit [Mermaid](https://mermaid.js.org/) diagrams, or that change diagrams themselves. It reads the text of
a diagram and tells what is in it and where; it changes the text and leaves the rest as its author wrote it, comments too; and it writes
the C# that builds the same diagram. Drawing is done by [Diagramma](https://www.nuget.org/packages/Diagramma), which comes with it.

```csharp
using Diagramma.Editor;

string source = "flowchart LR\n%% Ask first\ncart[Cart] --> paid{Paid?}";

using var editor = new DiagramEditor();
foreach (DiagramElement element in editor.Read(source).Elements)
    Console.WriteLine($"{element.Id}: {element.Label}, at {element.Span.Start}");

EditResult result = editor.Apply(source, DiagramEdit.Rename("cart", "Basket"));
Console.WriteLine(result.Source);
```

- Flowchart, swimlane, sequence, class, state and entity relationship diagrams: add, connect, rename, change and delete.
- All other types: rename, delete, move or follow a line of the diagram, such as a slice, a task or a topic, as far as its `Actions` say.
- Every type: the theme, look and layout in the diagram's own settings.
- No browser, no Node.js, nothing from the network. .NET 10, trimming and Native AOT.

[How to use it](https://github.com/trackd/diagramma/blob/main/docs/guide/editor.md), also from PowerShell, and the editor for your own web
page, `<diagramma-editor>`, that is made with it.

> Version 0.1: the API can still change before version 1.0.
