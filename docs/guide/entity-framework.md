# A diagram of your EF Core model

`Diagramma.EntityFrameworkCore` makes an entity relationship diagram of the model of an Entity Framework Core context. It reads the model
only, so the database need not exist.

In the project of your context:

```text
dotnet add package Diagramma.EntityFrameworkCore
```

It takes EF Core 10 or later, and works with every provider.

## Draw the model

```csharp
using Diagramma.EntityFrameworkCore;

using var context = new ShopContext();
string svg = context.Model.ToEntityDiagram().ToSvg();
```

For a shop with customers, orders and products, this is the diagram as Mermaid text:

```text
erDiagram
"Customer" {
  int Id PK
  string Name
  `string?` Email
}
"Order" {
  int Id PK
  DateTime Date
  int CustomerId FK
}
"Product" {
  int Id PK
  string Name
  decimal Price
}
"Customer" ||..o{ "Order" : "Orders"
"Order" }o--o{ "Product" : "Products"
```

`ShopContext` stands for your own `DbContext`. Write `svg` to a file such as `model.svg` and open it in a browser. In a web app, where the app makes the
context, take it as a parameter and [answer with the diagram](aspnet-core.md#answer-with-a-diagram).

`ToEntityDiagram()` gives [a builder like every other](builders.md), so `ToPng()`, `ToText()`, `ToMermaid()`, `Title` and `Settings` are there too.

## Tables, and fewer of them

A big model is easier to read in parts. This shows the tables of one namespace, with their keys:

```csharp
using Diagramma.EntityFrameworkCore;

var tables = context.Model.ToEntityDiagram(new ModelDiagramOptions {
    Names = ModelNames.Tables,
    Fields = ModelFields.Keys,
    Filter = entity => entity.ClrType.Namespace == "Shop.Orders",
});
```

```text
erDiagram
"Customers" {
  INTEGER Id PK
}
"OrderProduct" {
  INTEGER OrdersId PK,FK
  INTEGER ProductsId PK,FK
}
"Orders" {
  INTEGER Id PK
  INTEGER CustomerId FK
}
"Product" {
  INTEGER Id PK
}
"Orders" ||--o{ "OrderProduct" : "OrdersId"
"Product" ||--o{ "OrderProduct" : "ProductsId"
"Customers" ||..o{ "Orders" : "CustomerId"
```

| Option | What it does |
|---|---|
| `Names` | `Classes`, the default: classes, properties and C# types. `Tables`: tables, columns and the types of the database |
| `Fields` | `All`, `Keys` or `None` |
| `Filter` | which entity types to show. A line needs both its ends |
| `Direction` | where the diagram runs, from top to bottom unless you change it |

`Tables` needs a relational provider, such as SQL Server, PostgreSQL or SQLite. With another one, such as Cosmos or the in-memory
provider, it throws an `InvalidOperationException`.

## Add to it

```csharp
using Diagramma.EntityFrameworkCore;
using Diagramma.Layout;

string svg = context.Model.ToEntityDiagram()
    .Entity("Warehouse")
    .OneToMany("Warehouse", "Order", "sends")
    .ToSvg(DiagramTheme.Dark);
```

## What the diagram says

| In the model | With `Classes` | With `Tables` |
|---|---|---|
| Key | `PK`, foreign keys `FK`, and `UK` for an alternate key or a unique index on one property | the same for columns |
| Optional property | `string?` | the type alone |
| Foreign key | a line, named after the property that leads to the other entity | a line, named after the columns |
| Optional foreign key | the end at the principal may be none | the same |
| Foreign key in the primary key | a solid line; every other one is dashed | the same |
| Many to many | one line; the join entity too if it has fields of its own | the join table |
| Owned type | a box of its own. Two of one class are named `Order.Home` and `Order.Billing` | where EF Core puts it: columns, a table, or one JSON column |
| Complex type | fields such as `Address.City` | its columns |
| Derived class | its own fields, and a line `is a` | one table, or several, as the model maps it |

Classes with the same short name are written with their namespace, and tables with the same name with their schema. Views, functions and
queries that entities are mapped to are not among the `Tables`.

## Trimming and Native AOT

The package itself can be trimmed, but EF Core can't build a model in a fully trimmed app: the diagram is empty, or the app stops with an exception.
Publish with `PublishTrimmed` and `<TrimMode>partial</TrimMode>` in the project, which leaves EF Core whole. For Native AOT, EF Core has
[limits of its own](https://learn.microsoft.com/ef/core/performance/nativeaot-and-precompiled-queries).
