# Diagramma.EntityFrameworkCore

Makes an entity relationship diagram of your [Entity Framework Core](https://learn.microsoft.com/ef/core/) model, as SVG, PNG, [Mermaid](https://mermaid.js.org) text or text in a terminal.

```csharp
using Diagramma.EntityFrameworkCore;

using var context = new ShopContext(); // your own DbContext
string svg = context.Model.ToEntityDiagram().ToSvg();
File.WriteAllText("model.svg", svg);
```

It shows your classes or the tables of the database, all of them or those you choose. The database need not exist.

The guide: <https://github.com/trackd/diagramma/blob/main/docs/guide/entity-framework.md>
