# Diagramma.EntityFrameworkCore

Generate an entity relationship diagram from an EF Core 10 model in a .NET 10 application. Diagramma reads model metadata, so you can document relationships before creating a database or applying migrations.

```sh
dotnet add package Diagramma.EntityFrameworkCore
```

## Document the model

Pass a configured `DbContext` from your application to this method. It saves an SVG for readers and a Mermaid file for reviewing changes in source control.

```csharp
using Diagramma.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

public static class ModelDocs
{
    public static void Write(DbContext context)
    {
        var diagram = context.Model.ToEntityDiagram();
        File.WriteAllText("model.svg", diagram.ToSvg());
        File.WriteAllText("model.mmd", diagram.ToMermaid());
    }
}
```

## Focus on database keys

The default view uses CLR class and property names. With a relational provider, replace the `var diagram` declaration above to show mapped table and column names and limit the fields to keys.

```csharp
var diagram = context.Model.ToEntityDiagram(new ModelDiagramOptions
{
    Names = ModelNames.Tables,
    Fields = ModelFields.Keys
});
```

For a large model, set `Filter` to a predicate such as `entity => entity.ClrType.Namespace == "Shop.Orders"` to focus on one part of your application.

[Mapping rules and filters](https://x64.se/lib/diagramma/entity-framework/) · [API reference](https://x64.se/lib/diagramma/reference/)
