# Build diagrams in C#

A builder makes a diagram from your code and your data. You don't write any Mermaid, and no text you pass in can break the
diagram: quotes, brackets and line breaks are drawn as they are.

There are builders for eight types: `Flowchart`, `Sequence`, `ClassDiagram`, `StateDiagram`, `EntityDiagram`, `Gantt`,
`PieChart` and `XyChart`. All start at `MermaidDiagram`.

To write a diagram that lives in a document, use a builder. To draw data, above all data that changes, use a
[`ChartModel`](charts.md).

## The first one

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

You can connect two things before you have added them. If a name is still missing when you write the diagram, you get an error
that suggests the closest name.

## With `if` and loops

You don't have to write one long chain. Keep the builder in a variable. The variable decides where a new box goes:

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

## Other types

```csharp
using Diagramma.Mermaid;

var classes = MermaidDiagram.ClassDiagram()
    .Class("Order", order => order.Attribute("Id", "int"))
    .Class("Line")
    .Relation("Order", "Line", "has");

var states = MermaidDiagram.StateDiagram()
    .Start("Open")
    .State("Open")
    .State("Paid")
    .Transition("Open", "Paid", "pay")
    .End("Paid");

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

## Get the result

| Call | You get |
|---|---|
| `ToSvg()` | an SVG, as a string |
| `ToPng()` | a PNG, as bytes |
| `ToTerminal()` | a picture for a terminal, sixel if you don't say otherwise |
| `ToText()` | a drawing in characters |
| `ToMermaid()` | the Mermaid text |

`ToSvg`, `ToPng` and `ToTerminal` take a [theme](themes.md) and a width in pixels:
`flow.ToSvg(DiagramTheme.Mermaid13Dark, width: 800)`. The width counts only for the types that can fit one.

You can add more after a call and write the diagram again.

## Settings, links and the rest

- `MermaidSettings` sets the theme, the font and the shape of lines. Every start method takes one, for example
  `MermaidDiagram.Flowchart(settings: settings)`.
- `Link` puts a link on something, in flowcharts and in class, state, Gantt and sequence diagrams. Web, mail and relative
  addresses are kept. Any other becomes `about:blank`.
- `Raw` adds a line of Mermaid as you wrote it, for what a builder doesn't have. Don't pass text from other people to it.
