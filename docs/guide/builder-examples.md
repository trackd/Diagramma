# A short example of each type

Copy the one you need and go on from there. Each prints the Mermaid text that it makes; `ToSvg()`, `ToPng()` and `ToText()` draw it.
The [builder guide](builders.md) explains how they work, and
[samples/diagrams](https://github.com/trackd/diagramma/tree/main/samples/diagrams) has a larger program for each type.

| To show | Use |
|---|---|
| steps and the way through them | [Flowchart](#flowchart) |
| a flowchart where each subgraph is a lane | [Swimlane](#swimlane) |
| the states of one thing | [State diagram](#state-diagram) |
| a grid of boxes, filled row by row | [Block diagram](#block-diagram) |
| agents, their steps and their tools | [Agentflow](#agentflow) |
| who does what with a system | [Use case diagram](#use-case-diagram) |
| who says what to whom, in the order of your code | [Sequence diagram](#sequence-diagram) |
| calls that lead to other calls | [ZenUML](#zenuml) |
| the screens, commands, events and views of a system | [Event model](#event-model) |
| types and how they relate | [Class diagram](#class-diagram) |
| database tables and their keys | [Entity diagram](#entity-diagram) |
| services, and the sides at which they are joined | [Architecture diagram](#architecture-diagram) |
| people and the systems they use | [C4 diagram](#c4-diagram) |
| what is needed, and what meets it | [Requirement diagram](#requirement-diagram) |
| the fields of a header, by their width in bits | [Packet diagram](#packet-diagram) |
| the rules of a language | [Railroad diagram](#railroad-diagram) |
| a JSON text as a tree of boxes | [JSON](#json) |
| tasks and how long they take | [Gantt chart](#gantt-chart) |
| what happened when | [Timeline](#timeline) |
| how someone feels at each step, from 1 to 5 | [Journey](#journey) |
| cards in columns | [Kanban board](#kanban-board) |
| commits and branches | [Git graph](#git-graph) |
| a thought and what belongs to it | [Mindmap](#mindmap) |
| folders and files | [Tree view](#tree-view) |
| parts of a whole, in groups | [Treemap](#treemap) |
| a problem and its causes | [Ishikawa diagram](#ishikawa-diagram) |
| shares of a whole | [Pie chart](#pie-chart) |
| bars and lines | [XY chart](#xy-chart) |
| points in four fields, x before y | [Quadrant chart](#quadrant-chart) |
| several values of each thing, in the order of the axes | [Radar chart](#radar-chart) |
| how much goes from where to where | [Sankey diagram](#sankey-diagram) |
| what sets have in common | [Venn diagram](#venn-diagram) |
| problems, by how well they are understood | [Cynefin](#cynefin) |
| parts by how visible and how common they are, visibility first | [Wardley map](#wardley-map) |

## Steps and boxes

### Flowchart

Steps and the way through them.

```csharp
using Diagramma.Mermaid;

var steps = MermaidDiagram.Flowchart()
    .Path("Cart", "Pay", "Ship")
    .Edge("Pay", "Cart", "declined");
Console.WriteLine(steps.ToMermaid());
```

```text
flowchart TB
Cart
Pay
Ship
Cart --> Pay
Pay --> Ship
Pay -->|"declined"| Cart
```

### Swimlane

A flowchart where each subgraph is a lane.

```csharp
using Diagramma.Mermaid;

var lanes = MermaidDiagram.Swimlane()
    .Subgraph("Shop", shop => shop.Path("Order", "Pay"))
    .Subgraph("Warehouse", warehouse => warehouse.Path("Pack", "Ship"))
    .Edge("Pay", "Pack");
Console.WriteLine(lanes.ToMermaid());
```

```text
swimlane TB
subgraph Shop ["Shop"]
  Order
  Pay
end
subgraph Warehouse ["Warehouse"]
  Pack
  Ship
end
Order --> Pay
Pack --> Ship
Pay --> Pack
```

### State diagram

The states of one thing.

```csharp
using Diagramma.Mermaid;

var order = MermaidDiagram.StateDiagram()
    .Start("Open")
    .Path("Open", "Paid", "Sent")
    .End("Sent");
Console.WriteLine(order.ToMermaid());
```

```text
stateDiagram-v2
direction TB
[*] --> Open
Open
Paid
Sent
Sent --> [*]
Open --> Paid
Paid --> Sent
```

### Block diagram

A grid of boxes, filled row by row.

```csharp
using Diagramma.Mermaid;

var rack = MermaidDiagram.Block(columns: 2)
    .Block("Router", span: 2)
    .Blocks("Web 1", "Web 2")
    .Edge("Router", "Web 1");
Console.WriteLine(rack.ToMermaid());
```

```text
block
columns 2
Router:2
Web_1["Web 1"]
Web_2["Web 2"]
Router --> Web_1
```

### Agentflow

Agents, their steps and their tools.

```csharp
using Diagramma.Mermaid;

var agent = MermaidDiagram.Agentflow()
    .Input("Question")
    .Tool("Search")
    .Path("Question", "Search", "Answer");
Console.WriteLine(agent.ToMermaid());
```

```text
agentflow TB
Question@{ shape: input }
Search@{ shape: tool }
Answer@{ shape: task }
Question --> Search
Search --> Answer
```

### Use case diagram

Who does what with a system.

```csharp
using Diagramma.Mermaid;

var uses = MermaidDiagram.UseCase()
    .Actor("Customer")
    .UseCases("Browse", "Order")
    .Edge("Customer", "Browse")
    .Edge("Customer", "Order");
Console.WriteLine(uses.ToMermaid());
```

```text
usecase
actor Customer
Browse("Browse")
Order("Order")
Customer --> Browse
Customer --> Order
```

## Calls and messages

### Sequence diagram

Who says what to whom, in the order of your code.

```csharp
using Diagramma.Mermaid;

var login = MermaidDiagram.Sequence()
    .Participants("Browser", "Server")
    .Call("Browser", "Server", "log in")
    .Reply("Server", "Browser", "welcome");
Console.WriteLine(login.ToMermaid());
```

```text
sequenceDiagram
participant Browser
participant Server
Browser->>Server: log in
Server-->>Browser: welcome
```

### ZenUML

Calls that lead to other calls.

```csharp
using Diagramma.Mermaid;

var checkout = MermaidDiagram.ZenUml()
    .Participants("Customer", "Shop", "Bank")
    .Call("Customer", "Shop", "checkout()", shop => shop
        .Call("Shop", "Bank", "charge()"));
Console.WriteLine(checkout.ToMermaid());
```

```text
zenuml
Customer
Shop
Bank
Customer->Shop.checkout() {
  Shop->Bank.charge()
}
```

### Event model

The screens, commands, events and views of a system.

```csharp
using Diagramma.Mermaid;

var borrow = MermaidDiagram.EventModeling()
    .Ui("BookPage")
    .Command("BorrowBook")
    .Event("BookBorrowed");
Console.WriteLine(borrow.ToMermaid());
```

```text
eventmodeling
tf 01 ui BookPage
tf 02 cmd BorrowBook
tf 03 evt BookBorrowed
```

## Software and data

### Class diagram

Types and how they relate. `Type<T>()` reads them from your code.

```csharp
using Diagramma.Mermaid;

var types = MermaidDiagram.ClassDiagram()
    .Class("Order", order => order.Attribute("Id", "int"))
    .Class("Line")
    .Relation("Order", "Line", "has");
Console.WriteLine(types.ToMermaid());
```

```text
classDiagram
direction TB
class Order {
  +Id : int
}
class Line
Order --> Line : has
```

### Entity diagram

Database tables and their keys.

```csharp
using Diagramma.Mermaid;

var tables = MermaidDiagram.EntityDiagram()
    .Entity("Customer", customer => customer.PrimaryKey("id", "int"))
    .Entity("Order")
    .OneToMany("Customer", "Order", "places");
Console.WriteLine(tables.ToMermaid());
```

```text
erDiagram
"Customer" {
  int id PK
}
"Order"
"Customer" ||--o{ "Order" : "places"
```

### Architecture diagram

Services, and the sides at which they are joined.

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;

var cloud = MermaidDiagram.Architecture()
    .Service("web", "Web", "server")
    .Service("db", "Orders", "database")
    .Edge("web", ArchitecturePort.Right, "db", ArchitecturePort.Left);
Console.WriteLine(cloud.ToMermaid());
```

```text
architecture
service web(server)["Web"]
service db(database)["Orders"]
web:R -- L:db
```

### C4 diagram

People and the systems they use.

```csharp
using Diagramma.Mermaid;

var systems = MermaidDiagram.C4()
    .Person("Customer")
    .System("Shop", description: "Sells things")
    .Relation("Customer", "Shop", "orders");
Console.WriteLine(systems.ToMermaid());
```

```text
C4Context
Person(Customer, "Customer")
System(Shop, "Shop", "Sells things")
Rel(Customer, Shop, "orders")
```

### Requirement diagram

What is needed, and what meets it.

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Requirement;

var needs = MermaidDiagram.Requirements()
    .Requirement("Keep orders", "No order is lost")
    .Element("Orders", "database")
    .Relation("Orders", "Keep orders", RequirementRelationKind.Satisfies);
Console.WriteLine(needs.ToMermaid());
```

```text
requirementDiagram
requirement "Keep orders" {
  text: "No order is lost"
}
element "Orders" {
  type: "database"
}
"Orders" - satisfies -> "Keep orders"
```

### Packet diagram

The fields of a header, by their width in bits.

```csharp
using Diagramma.Mermaid;

var header = MermaidDiagram.Packet()
    .Field("Version", 4)
    .Field("Kind", 4)
    .Field("Length", 24);
Console.WriteLine(header.ToMermaid());
```

```text
packet
+4: "Version"
+4: "Kind"
+24: "Length"
```

### Railroad diagram

The rules of a language.

```csharp
using Diagramma.Mermaid;

var number = MermaidDiagram.Railroad()
    .Rule("number", number => number
        .Optional(sign => sign.Terminal("-"))
        .OneOrMore(digits => digits.Rule("digit")));
Console.WriteLine(number.ToMermaid());
```

```text
railroad
number = sequence(optional(sequence(terminal("-"))), oneOrMore(sequence(nonterminal("digit")))) ;
```

### JSON

A JSON text as a tree of boxes.

```csharp
using Diagramma.Mermaid;

var settings = MermaidDiagram.Json("""{ "service": "checkout", "retries": 3 }""");
Console.WriteLine(settings.ToMermaid());
```

```text
json
{ "service": "checkout", "retries": 3 }
```

## Plans and work

### Gantt chart

Tasks and how long they take.

```csharp
using Diagramma.Mermaid;

var plan = MermaidDiagram.Gantt()
    .Task("Write", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5))
    .Task("Test", GanttStart.After("Write"), TimeSpan.FromDays(3));
Console.WriteLine(plan.ToMermaid());
```

```text
gantt
dateFormat YYYY-MM-DD HH:mm:ss
Write :Write, 2026-01-05 00:00:00, 5d
Test :Test, after Write, 3d
```

### Timeline

What happened when.

```csharp
using Diagramma.Mermaid;

var history = MermaidDiagram.Timeline()
    .Period("2004", "Facebook", "Google")
    .Period("2005", "YouTube");
Console.WriteLine(history.ToMermaid());
```

```text
timeline
2004 : Facebook : Google
2005 : YouTube
```

### Journey

How someone feels at each step, from 1 to 5.

```csharp
using Diagramma.Mermaid;

var day = MermaidDiagram.Journey()
    .Task("Make tea", 5, "Me")
    .Task("Go upstairs", 3, "Me", "Cat");
Console.WriteLine(day.ToMermaid());
```

```text
journey
Make tea: 5: Me
Go upstairs: 3: Me, Cat
```

### Kanban board

Cards in columns.

```csharp
using Diagramma.Mermaid;

var board = MermaidDiagram.Kanban()
    .Column("To do", todo => todo.Cards("Write", "Test"))
    .Columns("Doing", "Done");
Console.WriteLine(board.ToMermaid());
```

```text
kanban
To_do["To do"]
  Write["Write"]
  Test["Test"]
Doing["Doing"]
Done["Done"]
```

### Git graph

Commits and branches.

```csharp
using Diagramma.Mermaid;

var graph = MermaidDiagram.GitGraph()
    .Commit("start")
    .Branch("search", search => search.Commit("index"))
    .Merge("search");
Console.WriteLine(graph.ToMermaid());
```

```text
gitGraph
commit id: "start"
branch search
commit id: "index"
checkout main
merge search
```

## Trees

### Mindmap

A thought and what belongs to it.

```csharp
using Diagramma.Mermaid;

var map = MermaidDiagram.Mindmap("Product")
    .Topic("Shop", shop => shop.Topics("Search", "Cart"))
    .Topic("Stock");
Console.WriteLine(map.ToMermaid());
```

```text
mindmap
Product
  Shop
    Search
    Cart
  Stock
```

### Tree view

Folders and files.

```csharp
using Diagramma.Mermaid;

var files = MermaidDiagram.TreeView()
    .Folder("src", src => src.Files("index.ts", "app.ts"))
    .File("README.md");
Console.WriteLine(files.ToMermaid());
```

```text
treeView-beta
"src/"
  "index.ts"
  "app.ts"
"README.md"
```

### Treemap

Parts of a whole, in groups.

```csharp
using Diagramma.Mermaid;

var costs = MermaidDiagram.Treemap()
    .Group("People", people => people.Leaf("Salaries", 700).Leaf("Training", 40))
    .Leaf("Rent", 120);
Console.WriteLine(costs.ToMermaid());
```

```text
treemap-beta
"People"
  "Salaries": 700
  "Training": 40
"Rent": 120
```

### Ishikawa diagram

A problem and its causes.

```csharp
using Diagramma.Mermaid;

var causes = MermaidDiagram.Ishikawa("Blurry photo")
    .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
    .Cause("Too dark");
Console.WriteLine(causes.ToMermaid());
```

```text
ishikawa-beta
Blurry photo
  User
    Shaky hands
    In a hurry
  Too dark
```

## Numbers

### Pie chart

Shares of a whole.

```csharp
using Diagramma.Mermaid;

var shares = MermaidDiagram.PieChart()
    .Slice("Paid", 42)
    .Slice("Open", 8);
Console.WriteLine(shares.ToMermaid());
```

```text
pie
"Paid" : 42
"Open" : 8
```

### XY chart

Bars and lines.

```csharp
using Diagramma.Mermaid;

var orders = MermaidDiagram.XyChart()
    .XAxis("Month", "Jan", "Feb", "Mar")
    .Bar("Orders", 31, 42, 55);
Console.WriteLine(orders.ToMermaid());
```

```text
xychart
x-axis "Month" ["Jan", "Feb", "Mar"]
bar "Orders" [31, 42, 55]
```

### Quadrant chart

Points in four fields, x before y.

```csharp
using Diagramma.Mermaid;

var ideas = MermaidDiagram.Quadrant()
    .XAxis("Little effort", "Much effort")
    .YAxis("Little value", "Much value")
    .Point("Search", x: 0.25, y: 0.82);
Console.WriteLine(ideas.ToMermaid());
```

```text
quadrantChart
x-axis "Little effort" --> "Much effort"
y-axis "Little value" --> "Much value"
"Search": [0.25, 0.82]
```

### Radar chart

Several values of each thing, in the order of the axes.

```csharp
using Diagramma.Mermaid;

var teams = MermaidDiagram.Radar()
    .Axes("Code", "Tests", "Design")
    .Curve("Web team", 8, 6, 9);
Console.WriteLine(teams.ToMermaid());
```

```text
radar
axis Code
axis Tests
axis Design
curve c1["Web team"]{8, 6, 9}
```

### Sankey diagram

How much goes from where to where.

```csharp
using Diagramma.Mermaid;

var energy = MermaidDiagram.Sankey()
    .Flow("Sun", "House", 6)
    .Flow("Grid", "House", 9);
Console.WriteLine(energy.ToMermaid());
```

```text
sankey
Sun,House,6
Grid,House,9
```

## Maps

### Venn diagram

What sets have in common.

```csharp
using Diagramma.Mermaid;

var skills = MermaidDiagram.Venn()
    .Sets("Design", "Code")
    .Union(["Design", "Code"], "Prototypes");
Console.WriteLine(skills.ToMermaid());
```

```text
venn
set Design
set Code
union Design,Code["Prototypes"]
```

### Cynefin

Problems, by how well they are understood.

```csharp
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;

var problems = MermaidDiagram.Cynefin()
    .Items(CynefinDomainKind.Clear, "Disk is full")
    .Items(CynefinDomainKind.Complex, "Slow now and then");
Console.WriteLine(problems.ToMermaid());
```

```text
cynefin
clear
  "Disk is full"
complex
  "Slow now and then"
```

### Wardley map

Parts by how visible and how common they are, visibility first.

```csharp
using Diagramma.Mermaid;

var tea = MermaidDiagram.Wardley()
    .Anchor("Guest", visibility: 0.95, evolution: 0.63)
    .Component("Tea", visibility: 0.79, evolution: 0.61)
    .Depends("Guest", "Tea");
Console.WriteLine(tea.ToMermaid());
```

```text
wardley
anchor "Guest" [0.95, 0.63]
component "Tea" [0.79, 0.61]
"Guest" -> "Tea"
```
