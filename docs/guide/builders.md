# Build diagrams in C#

A builder makes a diagram from your code and your data. You don't write any Mermaid, and no text you pass in can break the
diagram: quotes, brackets and line breaks are drawn as they are.

All builders start at `MermaidDiagram`: `Flowchart`, `Swimlane`, `Sequence`, `ClassDiagram`, `StateDiagram`, `EntityDiagram`,
`Block`, `Architecture`, `Requirements`, `C4`, `UseCase`, `Agentflow`, `Gantt`, `Timeline`, `Journey`, `Kanban`, `GitGraph`,
`EventModeling`, `ZenUml`, `Mindmap`, `TreeView`, `Treemap`, `Ishikawa`, `PieChart`, `XyChart`, `Quadrant`, `Radar`,
`Sankey`, `Packet`, `Venn`, `Cynefin`, `Wardley`, `Railroad` and `Json`. **[A short example of each type](builder-examples.md)** is the
quickest way in: copy the one you need. The folder
[samples/diagrams](https://github.com/trackd/diagramma/tree/main/samples/diagrams) has a larger program for each type, which
`dotnet run` starts as it is. The [editor](editor.md) also turns Mermaid text into a C# program.

To write a diagram that lives in a document, use a builder. To draw data, above all data that changes, use a
[`ChartModel`](charts.md).

## The shortest one

```csharp
using Diagramma.Mermaid;

var flow = MermaidDiagram.Flowchart().Path("Cart", "Pay", "Ship");
Console.WriteLine(flow.ToMermaid());
```

```text
flowchart TB
Cart
Pay
Ship
Cart --> Pay
Pay --> Ship
```

`ToSvg()`, `ToPng()` and `ToText()` draw it. Where to begin with what you have:

| I have | Use |
|---|---|
| steps in a row | `Path("Cart", "Pay", "Ship")` on a flowchart, a state diagram or an agentflow |
| a list of objects | the call in the plural: `Nodes(items, item => item.Name)`, `Edges(…)`, `Cards(…)`, `Slices(…)` |
| a tree | `Topics(items, item => item.Name, item => item.Children)` on a mindmap; `Entries` and `Causes` do the same |
| C# types | `ClassDiagram().Type<Order>()` |
| Mermaid text | `MermaidDiagram.ToSvg(text)`; the [editor](editor.md) makes a C# program of it |

## Names and labels

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Node("Cart")
    .Decision("paid", "Paid?")
    .Subgraph("Shipping", shipping => shipping.Database("Orders"))
    .Edge("Cart", "paid", "check out")
    .Edge("paid", "Orders", "yes");

Console.WriteLine(flow.ToMermaid());
```

It prints the Mermaid text that it made:

```text
flowchart LR
Cart
paid{"Paid?"}
subgraph Shipping ["Shipping"]
  Orders[("Orders")]
end
Cart -->|"check out"| paid
paid -->|"yes"| Orders
```

Three rules hold for every type:

- **Things have names.** The first text is the name, the second is what is shown. With one text, it is both.
- **Every call returns the builder you called.** So the next line can add anything.
- **What stands inside something else goes into a lambda.**

`Path` is the one call that adds names that are not there yet. With the others you can connect two things before you have added
them. If a name is still missing when you write the diagram, you get an error that suggests the closest name.

## Build it dynamically

A diagram can grow while your program runs. Keep the builder in a variable and add to it when you know more. The variable decides where a new box goes:

```csharp
using Diagramma.Mermaid;

bool checksFraud = true;
string[] regions = ["Europe", "Asia"];

var plan = MermaidDiagram.Flowchart();
var shop = plan.InSubgraph("Shop");
shop.Node("api", "Order API");

if (checksFraud)
    shop.Node("fraud", "Fraud check").Edge("api", "fraud");
else
    plan.Node("unchecked", "No fraud check").Edge("api", "unchecked");

foreach (string region in regions) {
    shop.Subgraph(region, inner => {
        inner.Database(region + " orders");
        plan.Node(region + " bank").Edge(region + " orders", region + " bank");
    });
}

shop.Node("Cache").Edge("api", "Cache");
```

- `Subgraph` takes a lambda. `InSubgraph` gives you the inner builder as a variable, to use as long as you like.
- Inside a lambda you can still use the outer builder. Here each bank is added to `plan`, so it stands outside the shop.
- You can go back to a group later, as the last line does. Nothing has to be closed.

The other types have the same pair: `Namespace` and `InNamespace` for classes, `Composite` and `InComposite` for states,
`Section` and `InSection` for Gantt charts, `Box` and `InBox` for sequence diagrams.

## From a list

Methods with a name in the plural take a collection, and ask what to use from each item:

```csharp
using Diagramma.Mermaid;

var projects = new[] {
    (Name: "Web", Uses: new[] { "Orders", "Billing" }),
    (Name: "Orders", Uses: new[] { "Billing" }),
    (Name: "Billing", Uses: Array.Empty<string>()),
};

var flow = MermaidDiagram.Flowchart()
    .Nodes(projects, project => project.Name)
    .Edges(projects, project => project.Name, project => project.Uses);
```

## Sequence diagrams

The order of your code is the order of the messages:

```csharp
using Diagramma.Mermaid;

var login = MermaidDiagram.Sequence()
    .Actor("user", "User")
    .Participant("api", "Order API")
    .Call("user", "api", "GET /orders/42", call => call
        .Alt("found", found => found.Reply("api", "user", "200 order"))
        .Else("missing", missing => missing.Reply("api", "user", "404")));
```

`AutoNumber()` numbers the messages.

## Other types

```csharp
using Diagramma.Mermaid;

var classes = MermaidDiagram.ClassDiagram()
    .Class("Order", order => order.Attribute("Id", "int"))
    .Class("Line")
    .Relation("Order", "Line", "has");

var states = MermaidDiagram.StateDiagram()
    .Start("Open")
    .Path("Open", "Paid", "Sent")
    .Transition("Open", "Cancelled", "after 30 days")
    .State("Cancelled")
    .End("Sent");

var tables = MermaidDiagram.EntityDiagram()
    .Entity("Customer", customer => customer.PrimaryKey("id", "int"))
    .Entity("Order", order => order.PrimaryKey("id", "int").ForeignKey("customer_id", "int"))
    .OneToMany("Customer", "Order", "places");

var plan = MermaidDiagram.Gantt()
    .Section("Build", build => build
        .Task("code", "Write it", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5))
        .Task("test", "Test it", GanttStart.After("code"), TimeSpan.FromDays(3)));

var shares = MermaidDiagram.PieChart()
    .Slice("Paid", 42)
    .Slice("Open", 8);

var orders = MermaidDiagram.XyChart()
    .XAxis("Month", "Jan", "Feb", "Mar")
    .YAxis("Orders", 0, 60)
    .Bar("2026", 31, 42, 55);
```

## From C# types

`Type<T>()` adds a class with the public members of a type. Types that you add are joined by lines: to a base class, to the
interfaces, and to what the properties hold. With `record Order(int Id, DateTime? Paid, List<OrderLine> Lines)` and
`record OrderLine(string Product, decimal Price)`:

```csharp
using Diagramma.Mermaid;

var model = MermaidDiagram.ClassDiagram()
    .Type<Order>()
    .Type<OrderLine>();
Console.WriteLine(model.ToMermaid());
```

```text
classDiagram
direction TB
class Order {
  <<record>>
  +Id : int
  +Paid : DateTime?
  +Lines : List#lt;OrderLine#gt;
}
class OrderLine {
  <<record>>
  +Product : string
  +Price : decimal
}
Order --> "#42;" OrderLine
```

`TypesFrom` finds the types itself: it adds the one you name, what its members hold, its base class and its interfaces, and so on, but
none of .NET. The builder for entity relationship diagrams has it too:

```csharp
using Diagramma.Mermaid;

var tables = MermaidDiagram.EntityDiagram().TypesFrom(typeof(Order));
Console.WriteLine(tables.ToMermaid());
```

```text
erDiagram
"Order" {
  int Id PK
  `DateTime?` Paid
}
"OrderLine" {
  string Product
  decimal Price
}
"Order" ||--o{ "OrderLine" : "Lines"
```

The key is the property with a `[Key]` attribute, or else `Id` or `OrderId`. To stop earlier, or to leave types out, call
`TypeGraph.From` and give the result to `Types`:

```csharp
using Diagramma.Mermaid;

var near = TypeGraph.From([typeof(Order)], depth: 1).Where(type => !type.IsEnum);
var part = MermaidDiagram.ClassDiagram().Types(near);
```

`Types(…)` takes a list, such as all types of a namespace. In a trimmed program use `Type<T>()` in place of these: trimming then keeps the members.

Choose the members with a condition, and show those that are not public with `nonPublic`:

```csharp
using Diagramma.Mermaid;

var chosen = MermaidDiagram.ClassDiagram()
    .Type<Order>(member => member.Name != "Id")
    .Type<OrderLine>(nonPublic: true);
```

## Trees

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Mindmap;

var map = MermaidDiagram.Mindmap("Product", MindmapNodeShape.Circle)
    .Topic("Shop", shop => shop.Topics("Search", "Cart"))
    .Topic("Stock");

var files = MermaidDiagram.TreeView()
    .Folder("src", src => src.File("index.ts", "starts here").File("app.ts"))
    .File("README.md");

var costs = MermaidDiagram.Treemap()
    .Group("People", people => people.Leaf("Salaries", 700).Leaf("Training", 40))
    .Leaf("Rent", 120);

var causes = MermaidDiagram.Ishikawa("Blurry photo")
    .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
    .Cause("Too dark");
```

If your data is a tree already, give the list and say where the children are. `InTopic` (and `InFolder`, `InGroup`, `InCause`)
gives you a part of the tree in a variable, which reads better than a lambda when a loop or an `if` is involved:

```csharp
Part[] parts = [
    new("Engine", [new("Pump", []), new("Belt", [])]),
    new("Wheels", []),
];

var map = MermaidDiagram.Mindmap("Car")
    .Topics(parts, part => part.Name, part => part.Parts);

var later = map.InTopic("Later");
foreach (string idea in ideas)
    later.Topic(idea);
```

Nothing refers to an entry of a tree, so its text may repeat and every call adds one.

## Sections and columns

```csharp
using Diagramma.Mermaid;

var history = MermaidDiagram.Timeline()
    .Period("2004", "Facebook", "Google")
    .Period("2005", "YouTube");

var day = MermaidDiagram.Journey()
    .Section("Work", work => work
        .Task("Make tea", 5, "Me")
        .Task("Go upstairs", 3, "Me", "Cat"));

var board = MermaidDiagram.Kanban()
    .Column("To do", todo => todo
        .Card("docs", "Write the docs", assigned: "Ann", priority: KanbanPriority.High))
    .Columns("Doing", "Done");
```

A section or column with the same title is the same one: `InSection("Work")` and `InColumn("Done")` go on with it.

A lambda and `InSection` cost the same, except that a lambda that uses a variable from outside costs one small object more.

## Steps, grammars, JSON and calls in calls

```csharp
using Diagramma.Mermaid;

var model = MermaidDiagram.EventModeling()
    .Ui("BookPage")
    .Command("Library.BorrowBook", "{ book: 42 }")
    .Event("Library.BookBorrowed")
    .ReadModel("MyBooks")
    .Processor("DueDateClock", from: "Library.BookBorrowed");

var number = MermaidDiagram.Railroad()
    .Rule("number", number => number
        .Optional(sign => sign.Terminal("-"))
        .OneOrMore(digits => digits.Rule("digit")))
    .Rule("digit", digit => digit.Special("0 to 9"));

var settings = MermaidDiagram.Json("""{ "service": "checkout", "retry": { "attempts": 3 } }""")
    .Collapse("retry");

var checkout = MermaidDiagram.ZenUml()
    .Actor("Customer").Participants("Shop", "Payment")
    .Call("Customer", "Shop", "checkout()", shop => shop
        .Call("Shop", "Payment", "charge(total)", returns: "receipt")
        .If("receipt.isPaid", then => then.Return("confirmation"))
        .Else(otherwise => otherwise.Return("try another card")));
```

- A step of an event model comes from the step before it. Name another with `from`; `NewFlow()` starts without one.
- `Json` takes the JSON as text, for example from `JsonSerializer.Serialize(…)`. A path such as `regions[0]` names a part of it.
- In ZenUML, what a call leads to stands in its lambda.

## Git graphs

```csharp
using Diagramma.Mermaid;

var graph = MermaidDiagram.GitGraph()
    .Commit("start")
    .Branch("search", search => search.Commit("index").Commit("ranking"))
    .Commit("fix a typo")
    .Merge("search", tag: "v2.0");
```

A builder stands for a branch, and a commit goes to the branch you call it on. After the lambda of `Branch` the chain is on the
outer branch again. `InBranch` gives you a branch in a variable, and you can go on with any of them at any time. The order of your
code is the order of the commits.

## Points, curves and flows

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Radar;

var ideas = MermaidDiagram.Quadrant()
    .XAxis("Little effort", "Much effort")
    .YAxis("Little value", "Much value")
    .Quadrants(topRight: "Plan well", topLeft: "Do now", bottomLeft: "Later", bottomRight: "Leave out")
    .Point("Search", x: 0.25, y: 0.82)
    .Point("Phone app", x: 0.86, y: 0.88);

var teams = MermaidDiagram.Radar()
    .Axes("Code", "Tests", "Design")
    .Curve("Web team", 8, 6, 9)
    .Curve("Core team", 9, 9, 2)
    .Range(max: 10)
    .Graticule(RadarGraticule.Polygon);

var energy = MermaidDiagram.Sankey()
    .Flow("Sun", "House", 6)
    .Flow("Grid", "House", 9)
    .Flow("House", "Heating", 8);

var header = MermaidDiagram.Packet()
    .Field("Version", 4)
    .Field("Kind", 4)
    .Field("Length", 24);
```

- A point of a quadrant chart has its **x before its y**, both from 0 to 1.
- The values of a curve stand in the order of the axes.
- A Sankey diagram has no call for a node: a flow adds the nodes that it names. Flows in a circle are an error.
- A field has a width in bits. You don't count where it starts.

## Maps

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;

var skills = MermaidDiagram.Venn()
    .Set("Design", design => design.Text("Colours"))
    .Set("Code")
    .Union(["Design", "Code"], both => both.Text("Prototypes"));

var problems = MermaidDiagram.Cynefin()
    .Items(CynefinDomainKind.Clear, "Disk is full")
    .Items(CynefinDomainKind.Complex, "Slow now and then")
    .Transition(CynefinDomainKind.Complex, CynefinDomainKind.Clear, "learn");

var tea = MermaidDiagram.Wardley()
    .Anchor("Guest", visibility: 0.95, evolution: 0.63)
    .Component("Tea", visibility: 0.79, evolution: 0.61)
    .Pipeline("Kettle", visibility: 0.43, evolution: 0.35, kettle => kettle
        .Component("Campfire", 0.2)
        .Component("Electric", 0.63))
    .Depends("Guest", "Tea")
    .Depends("Tea", "Kettle", "hot water")
    .Evolve("Kettle", 0.62);
```

- Add the sets of a Venn diagram before their union.
- On a Wardley map, **visibility comes before evolution**, as in Mermaid. In a chart that would be y before x, so name the
  arguments.

## Boxes, groups and edges

These work like the flowchart. A swimlane diagram is a flowchart whose outer subgraphs are lanes. A block diagram is a grid
that you set out yourself: it fills up row by row, in the order of your calls. In an architecture diagram, each edge says at
which side it leaves and enters, and that places the services. A requirement diagram shows which parts meet which needs.
A C4 diagram has people, systems, containers and components; name the arguments when several texts follow each other.
A use case diagram shows who does what with a system; `Include`, `Extend` and `Inherits` join its parts.
An agentflow shows agents and what they use: `Edge` is the usual way, `Failure` the one after an error, and `Consults` a look into a document.
`Metadata` says what is not drawn, for programs that read the diagram.

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;
using Diagramma.Mermaid.Diagrams.Block;
using Diagramma.Mermaid.Diagrams.C4;
using Diagramma.Mermaid.Diagrams.Requirement;

var process = MermaidDiagram.Swimlane()
    .Subgraph("Shop", shop => shop.Nodes("Order", "Pay"))
    .Subgraph("Warehouse", warehouse => warehouse.Nodes("Pack", "Ship"))
    .Edge("Order", "Pay")
    .Edge("Pay", "Pack")
    .Edge("Pack", "Ship");

var rack = MermaidDiagram.Block(columns: 3)
    .Block("Router", span: 3)
    .Blocks("web 1", "web 2")
    .Block("Orders", shape: BlockShape.Cylinder)
    .Edge("Router", "Orders");

var cloud = MermaidDiagram.Architecture()
    .Group("API", api => api
        .Service("web", "Web", "server")
        .Service("db", "Orders", "database"))
    .Edge("web", "db", arrows: ArchitectureArrows.End);

var needs = MermaidDiagram.Requirements()
    .Requirement("Keep orders", "No order is lost", id: "1.1", risk: RequirementRisk.High, verify: RequirementMethod.Test)
    .Element("Orders", "database")
    .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies);

var systems = MermaidDiagram.C4(C4DiagramKind.Container)
    .Person("user", "Customer", "Buys things")
    .Boundary("shop", "Shop", shop => shop
        .Container("web", "Web shop", technology: "C#", description: "Takes orders")
        .ContainerDatabase("orders", "Orders", technology: "PostgreSQL"))
    .System("mail", "Mail", external: true)
    .Relation("user", "web", "Orders", technology: "HTTPS")
    .Relation("web", "orders", "Writes")
    .Relation("web", "mail", "Sends");

var uses = MermaidDiagram.UseCase()
    .Actors("Customer", "Guest")
    .Boundary("Shop", shop => shop.UseCases("Browse", "Order", "Pay"))
    .Edge("Customer", "Order")
    .Edge("Guest", "Browse")
    .Include("Order", "Pay");

var agents = MermaidDiagram.Agentflow()
    .Flow("review", "Review agent", review => review
        .Input("diff", "The diff").Task("read", "Read it").Tool("lint", "Run linter").Decision("ok", "Clean?").Reference("guide", "Style guide"))
    .Edge("diff", "read").Edge("read", "lint").Edge("lint", "ok")
    .Failure("lint", "read")
    .Consults("read", "guide")
    .Metadata("review", ("model", "claude-opus"), ("instruction", "Be brief."));
```

## Get the result

| Call | You get |
|---|---|
| `ToSvg()` | an SVG, as a string |
| `ToPng()` | a PNG, as bytes |
| `WriteSvg(output)`, `WritePng(output)` | the same, written into a buffer of your own |
| `ToTerminal()` | a picture for a terminal, sixel if you don't say otherwise |
| `ToText()` | a drawing in characters |
| `ToMermaid()` | the Mermaid text |

`ToSvg`, `ToPng` and `ToTerminal` take a [theme](themes.md) and a width in pixels:
`flow.ToSvg(DiagramTheme.Dark, width: 800)`. The width counts only for the types that can fit one.
`ToPng` also takes a scale: `flow.ToPng(scale: 2)` is twice as large, for a screen of high resolution.

You can add more after a call and write the diagram again.

## Settings, links and the rest

- `MermaidSettings` sets the theme, the font and the shape of lines. Every start method takes one, for example
  `MermaidDiagram.Flowchart(settings: settings)`.
- `Style` colours elements: `.Style(new MermaidStyle { Fill = 0xE8F5E9 }, "api")`. A number is an opaque colour. For a half transparent one,
  give the opacity from 0 to 255 too: `Fill = new(0xE8F5E9, 128)`. The background of a box in a sequence diagram is given the same way.
- `Link` puts a link on something, in flowcharts and in class, state, Gantt and sequence diagrams. Web, mail and relative
  addresses are kept. Any other becomes `about:blank`.
- `Raw` adds a line of Mermaid as you wrote it, for what a builder doesn't have. Don't pass text from other people to it.
