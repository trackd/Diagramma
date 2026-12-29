# Building Mermaid diagrams from C#

Builders for the diagram types of Mermaid. [The other types](#the-other-types) sketches all that came after the first eight. This page
shows the calling code first, then why it looks this way, what it costs, and the defaults I chose. `samples/GenerateMermaid.cs`
runs most of it.

## What it looks like

### One chain

```csharp
string svg = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Node("Cart")
    .Decision("paid", "Paid?")
    .Subgraph("Fulfilment", fulfilment => fulfilment.Database("Orders"))
    .Edge("Cart", "paid", "check out")
    .Edge("paid", "Orders", "yes")
    .Edge("paid", "Cart", "no", FlowchartArrow.Dotted)
    .ToSvg();
```

```
flowchart LR
Cart
paid{"Paid?"}
subgraph Fulfilment ["Fulfilment"]
  Orders[("Orders")]
end
Cart -->|"check out"| paid
paid -->|"yes"| Orders
paid -.->|"no"| Cart
```

Four rules cover every type:

1. **Elements are known by name.** The first string is the name, the second the label. With one string, it is both.
2. **Every call returns the builder it was called on**, so the next line can be anything.
3. **A lambda is a container or a block**, and its parameter is the builder of that container.
4. **Looks are values**: `FlowchartArrow.Dotted`, `new MermaidStyle { Fill = 0xE8F5E9 }`.

### Not one chain: `if`, loops, and any container at any time

The chain is optional. The builder is an ordinary variable, and **the variable decides where an element stands**:

```csharp
var deployment = MermaidDiagram.Flowchart();
var shop = deployment.InSubgraph("Shop");              // the subgraph's builder, to keep
shop.Node("api", "Order API");

if (hasFraudCheck)
    shop.Node("fraud", "Fraud check").Edge("api", "fraud");
else
    deployment.Node("unchecked", "No fraud check").Edge("api", "unchecked");

foreach (string region in regions) {
    shop.Subgraph(region, inner => {
        inner.Database(region + " orders");            // in the region
        deployment.Node(region + " bank")              // steps out: stands outside of Shop
            .Edge(region + " orders", region + " bank");
    });
    deployment.Edge("api", region);
}

shop.Node("Cache").Edge("api", "Cache");               // goes on in Shop, long after it began
```

- `Subgraph(name, lambda)` is for the chain, `InSubgraph(name)` gives a variable. Both go on with a container that exists.
- Nothing has to be closed, also not after an exception in a lambda.
- The same holds for `Namespace`/`InNamespace` (class), `Composite`/`InComposite` (state), `Section`/`InSection` (Gantt) and
  `Box`/`InBox` (sequence).

### A sequence diagram

```csharp
MermaidDiagram.Sequence()
    .Actor("user", "User")
    .Participant("api", "Order API")
    .Database("db", "Orders")
    .Call("user", "api", "GET /orders/42", call => call
        .Call("api", "db", "Find(42)", find => find.Reply("db", "api", "order"))
        .Alt("found", found => found.Reply("api", "user", "200 order"))
        .Else("missing", missing => missing.Reply("api", "user", "404")));
```

Messages are a script: the order of the code is the order of the diagram. So here a message always goes to the current
position, whichever variable it is called on. A `Call` with a body shows its target as active for as long as the body lasts.
For `await` or other code that a lambda does not suit, `using (sequence.OpenBlock(SequenceBlockKind.Loop, "every minute"))`
does the same.

### Classes, states, plans, charts and tables

```csharp
MermaidDiagram.ClassDiagram()
    .Interface("IRepository", repository => repository.Method("Find", "Order", "int id"))
    .Class("OrderRepository")
    .Namespace("Shop.Orders", orders => orders
        .Class("Order", order => order.Attribute("Id", "int").Attribute("_lines", "List<Line>", ClassMemberVisibility.Private))
        .Class("Line", "Order line"))
    .Implements("OrderRepository", "IRepository")
    .Relation("Order", "Line", "has", ClassRelationKind.Composition, "1", "1..*");

MermaidDiagram.StateDiagram()
    .Start("Open")
    .State("Open")
    .Composite("Shipping", shipping => shipping
        .Start("Packing")
        .States("Packing", "In transit")
        .Transition("Packing", "In transit", "picked up"))
    .Transition("Open", "Shipping", "pay")
    .End("Shipping", "delivered");

MermaidDiagram.Gantt()
    .Exclude(weekends: true)
    .Section("Build", build => build
        .Task("code", "Write it", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5), GanttTags.Done)
        .Task("test", "Test it", GanttStart.After("code"), TimeSpan.FromDays(3)))
    .Section("Ship", ship => ship.Milestone("Out", GanttStart.After("test")));

MermaidDiagram.XyChart()
    .XAxis("Month", "Jan", "Feb", "Mar")
    .YAxis("Orders", 0, 60)
    .Bar("2026", 31, 42, 55)
    .Line("2025", 28, 35, 40);

MermaidDiagram.EntityDiagram()
    .Entity("Customer", customer => customer.PrimaryKey("id", "int").Field("email", "varchar(200)"))
    .Entity("Order", order => order.PrimaryKey("id", "int").ForeignKey("customer_id", "int"))
    .OneToMany("Customer", "Order", "places");
```

### Your data

The methods in the plural take any collection and say what each item is, as `ToDictionary` does:

```csharp
MermaidDiagram.Flowchart()
    .Subgraphs(projects.GroupBy(p => p.Layer), layer => layer.Key, (group, layer) => group.Nodes(layer, p => p.Name))
    .Edges(projects, p => p.Name, p => p.Uses);

MermaidDiagram.PieChart().Slices(orders.CountBy(o => o.Status), s => s.Key, s => s.Value);
MermaidDiagram.Gantt().Sections(jobs.GroupBy(j => j.Team), t => t.Key, (section, team) => section.Tasks(team, j => j.Name, j => j.Start, j => j.Length));
MermaidDiagram.XyChart().XAxis("Month", months, m => m.Name).Bar("Orders", months, m => m.Orders);
```

Also: `Transitions`, `Entities`, `Fields`, `OneToMany` and `Classes`.

### What every builder can do

| Call | Result |
|---|---|
| `ToMermaid()`, `ToString()` | the source |
| `WriteTo(TextWriter)`, `WriteTo(IBufferWriter<char>)` | the source without a string, for example into an `ArrayBufferWriter<char>` |
| `ToSvg()`, `ToPng()`, `ToTerminal()` | a picture |
| `ToText(width, charset)` | terminal text in character cells, Unicode box drawing or ASCII |
| `Arrange()` | the `PixelScene`, for other renderers |
| `Title(text)`, `Raw(source)` | a title; Mermaid source as written, for what a builder does not have |
| `Settings(settings)` | Mermaid settings, also given when the diagram is created |
| `Link(...)` | a link on an element, for the types that have one (below) |
| `Clear()` | empties the builder, to build the next diagram in the same memory |

A final call does not end the builder: more can be added, and the next output has it.

### Pictures

The four outputs take the same optional arguments, in the same order:

```csharp
string svg = flow.ToSvg();                                   // Mermaid's look, readable on a white page
string dark = flow.ToSvg(DiagramTheme.Mermaid13Dark, width: 800);
string kitty = flow.ToTerminal(protocol: ImageProtocol.Kitty);
PixelScene scene = flow.Arrange(layout: new PixelLayoutOptions { MaxDepth = 8 });
```

| Argument | Meaning |
|---|---|
| `theme` | colours and fonts; Mermaid's own look (`DiagramTheme.Mermaid13`) when left out |
| `width` | the width in pixels to fit into; only the types that can fit a width use it, the others ignore it |
| `protocol` | `ToTerminal()` only: what the terminal shows, sixel when left out |
| `layout` | everything else of `PixelLayoutOptions`; `theme` and `width` win over its own |

`ToText(width, charset, layout)` draws character cells instead of pixels, as Mermaid 13's text output: `width` is in
columns, and `charset` is `CellCharset.Unicode` or `CellCharset.Ascii`; when left out, the diagram's `ascii.charset` setting
decides, or else Unicode. `layout` is a `TextLayoutOptions` with everything else.

The theme is chosen in this order: the `theme` argument, then the theme in the diagram's settings, then the one in `layout`,
then Mermaid's look. A `layout` with `UseSourceTheme = false` leaves out the settings' theme.

### Settings

```csharp
var settings = new MermaidSettings {
    Theme = MermaidTheme.Base,
    FontFamily = "monospace",
    FontSize = 16,
    Curve = MermaidCurve.Step,
    ThemeVariables = new Dictionary<string, string> { ["primaryColor"] = "#ffe0b2", ["lineColor"] = "#5d4037" },
};
var flow = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight, settings);
```

The settings are written as `config` in the front matter, with the title, so mermaid.js shows the diagram the same way:

```
---
config:
  theme: base
  fontFamily: "monospace"
  themeVariables:
    primaryColor: "#ffe0b2"
    lineColor: "#5d4037"
    fontSize: "16px"
  flowchart:
    curve: step
---
flowchart LR
```

| Setting | Mermaid key | Drawn by Diagramma in |
|---|---|---|
| `Theme` | `theme` | every type |
| `ThemeVariables` | `themeVariables` | every type; Mermaid changes most of them only in the `Base` theme |
| `FontFamily` | `fontFamily` | sequence and class diagrams, for `monospace` and `sans-serif` or a family a font resolver knows |
| `FontSize` | `themeVariables.fontSize` | sequence and class diagrams, Gantt charts |
| `Curve` | `flowchart.curve`, `state.curve` | flowcharts and state diagrams; not written for other types |

Each value is a YAML string on one line, so no value can add a setting or end the front matter. mermaid.js itself drops a theme
variable with characters other than letters, digits, blanks and `#%(),.;"`, and a font family with `<` or `>`. No
settings, or settings with nothing a type has, write no front matter at all. `Clear()` keeps the settings.

### Links

| Builder | Call | Mermaid |
|---|---|---|
| Flowchart | `Link(name, url, tooltip?, target?)` | `click a href "url" "tooltip" _blank` |
| Class diagram | `Link(name, url, tooltip?, target?)` | `link a "url" "tooltip" _blank` |
| State diagram | `Link(name, url, tooltip?)` | `click a "url" "tooltip"`; Mermaid needs a tooltip, so the URL is used when there is none |
| Gantt chart | `Link(name, url)` | `click a href "url"` |
| Sequence diagram | `Link(name, label, url)` | `link a: label @ url`, an entry in the participant's menu |

`MermaidLinkTarget` is `Default` (no target), `Self`, `Blank`, `Parent` or `Top`. Entity diagrams, pie charts and XY charts
have no links in Mermaid.

A URL is checked when it is written, as the SVG writer checks links: http, https, mailto and relative URLs stay; anything else,
such as `javascript:` in any case, with entity or percent codes, or with control characters inside, is written as
`about:blank`, as Mermaid's own sanitizer does, and never throws. What could end the statement (quotes, line breaks, blanks)
is percent-encoded. In a sequence diagram the URL has no quotes, so `#` and `;` are encoded too and a fragment does not work
there. A tooltip or label is text like any other: it is shown literally. Click callbacks (`click a call f()`) stay with `Raw`,
because Diagramma never runs them.

## The other types

The calls for every type that had no builder. The rules above hold for all of them; what follows is only what differs. Every
entry point also takes `settings`, every plural method also takes a collection with selectors, and every container has both
forms, `Group(name, lambda)` and `InGroup(name)`.

**Trees.** Nothing refers to an entry of a tree, so its texts are no names: they may repeat, every call adds, and `In...` is the
way to go on with one later. `Topics`, `Causes` and `Entries` also take a selector for the children, for a tree you have already.

```csharp
MermaidDiagram.Mindmap("Project", MindmapNodeShape.Circle)
    .Topic("Design", design => design.Topics("Model", "Layout"))
    .Topic("Build", MindmapNodeShape.Hexagon, build => build.Topic("Tests"));
MermaidDiagram.Ishikawa("Blurry photo").Cause("User", user => user.Causes("Shaky hands", "In a hurry"));
MermaidDiagram.TreeView().Folder("src", src => src.File("index.ts", "entry point").File("app.ts", highlight: true));
MermaidDiagram.Treemap().Group("Budget", budget => budget.Leaf("Salaries", 700).Leaf("Events", 100));
```

**Sections and columns.** As in the Gantt chart, what the diagram itself holds stands above its sections.

```csharp
MermaidDiagram.Timeline(DiagramDirection.LeftToRight).Section("Web", web => web.Period("2004", "Facebook", "Google"));
MermaidDiagram.Journey().Section("Work", work => work.Task("Make tea", 5, "Me", "Cat"));
MermaidDiagram.Kanban().Column("Todo", todo => todo.Card("docs", "Write docs", assigned: "Ann", ticket: "MC-1", KanbanPriority.High));
```

**A script.** The order of the code is the order of the commits. A builder stands for a branch, so there is no `Checkout`: a
commit goes to the branch it is called on. `Branch` starts one here, or goes on with it.

```csharp
MermaidDiagram.GitGraph()
    .Commit("init")
    .Branch("develop", develop => develop.Commit("work", tag: "v0.1").Commit(kind: GitCommitType.Highlight))
    .Merge("develop", "merged", tag: "v1.0")
    .Branch("hotfix", hotfix => hotfix.CherryPick("work"));
MermaidDiagram.EventModeling()
    .Ui("cart", "Shop.Cart").Command("add", "Shop.AddItem").Event("added", "Shop.ItemAdded", data: "{ id: 42 }")
    .ReadModel("items", "Shop.Items", from: "added");
MermaidDiagram.ZenUml()
    .Actor("Client").Database("Store")
    .Call("Client", "Api", "read", ["id"], read => read
        .If("found", found => found.Return("order")).Else(missing => missing.Return("nothing")))
    .Send("Api", "Client", "done");
```

**Charts.** Labels are names only where something refers to them: radar axes, sets of a Venn diagram, Wardley components.

```csharp
MermaidDiagram.Quadrant().XAxis("Low reach", "High reach").YAxis("Low", "High")
    .Quadrants("Expand", "Promote", "Re-evaluate", "Improve").Point("Campaign A", 0.3, 0.6);
MermaidDiagram.Radar().Axes("Speed", "Memory", "Ease").Curve("First", 8, 6, 9).Range(0, 10).Graticule(RadarGraticule.Polygon);
MermaidDiagram.Sankey().Flow("Source", "Build", 6).Flow("Build", "Release", 6);          // naming a node adds it
MermaidDiagram.Packet().Field("Version", 4).Field("Length", 12);                           // widths in bits
MermaidDiagram.Venn().Set("ui", "Design", 20, ui => ui.Text("Figma")).Set("code", "Code", 12).Union(["ui", "code"], "Both", 3);
MermaidDiagram.Cynefin().Items(CynefinDomainKind.Complex, "Discovery").Transition(CynefinDomainKind.Complex, CynefinDomainKind.Complicated, "learn");
MermaidDiagram.Wardley().Anchor("User", 0.95, 0.63)
    .Component("Kettle", 0.43, 0.35, WardleyStrategy.Buy, inertia: true).Depends("User", "Kettle", "boils").Evolve("Kettle", 0.62)
    .Pipeline("Data", 0.4, 0.6, data => data.Component("Files", 0.25)).Note("Standard power", 0.3, 0.49);
```

**Boxes and lines.** `Edge`, `Style`, `Link` and `Subgraph` as in the flowchart, with the words of the type.

```csharp
MermaidDiagram.Swimlane(DiagramDirection.LeftToRight).Subgraph("Client", lane => lane.Node("Ask"));   // a FlowchartBuilder
MermaidDiagram.Block(columns: 3).Block("a", "Input").Space().Arrow("go", "Next", BlockArrowDirection.Right)
    .Group("g", 2, inner => inner.Blocks("b", "c"), span: 2).Edge("a", "b", "then");
MermaidDiagram.Architecture().Group("api", "API", "cloud", api => api.Service("db", "Data", "database").Service("web", "Web", "server"))
    .Junction("j").Edge("web", ArchitecturePort.Right, "db", ArchitecturePort.Left, ArchitectureArrows.End).AlignRow("web", "db");
MermaidDiagram.Requirements().Requirement("safe", "Keep the data", id: "1", risk: RequirementRisk.High, verify: RequirementMethod.Test)
    .Element("store", "software").Relation("store", "safe", RequirementRelationKind.Satisfies);
MermaidDiagram.C4(C4DiagramKind.Container).Person("user", "User", "Buys things")
    .Boundary("shop", "Shop", shop => shop.Container("web", "Web shop", "C#", "Takes orders").ContainerDatabase("db", "Orders", "SQL"))
    .System("mail", "Mail", external: true).Relation("user", "web", "Orders", "HTTPS");
MermaidDiagram.UseCase().Actor("Customer").Boundary("Shop", shop => shop.UseCases("Browse", "Pay"))
    .Edge("Customer", "Browse").Include("Browse", "Pay").Extend("Pay", "Browse").Inherits("Guest", "Customer");
MermaidDiagram.Agentflow().Flow("review", "Review agent", review => review
        .Input("diff", "The diff").Task("read", "Read it").Tool("lint", "Run linter").Decision("ok", "Clean?").Reference("guide", "Style guide"))
    .Edge("diff", "read").Failure("lint", "read").Consults("read", "guide");
```

**Grammar.** A lambda is a part of the rule. The parts in it follow each other; in `Choice` each one is an alternative.

```csharp
MermaidDiagram.Railroad()
    .Rule("number", number => number.Optional(sign => sign.Terminal("-")).OneOrMore(digits => digits.Rule("digit")))
    .Rule("digit", digit => digit.Choice(any => any.Terminals("0", "1", "2")));
```

| Type | Decision | Reason |
|---|---|---|
| JSON | `MermaidDiagram.Json(text)`, with the outputs, title and settings every builder has | the data is the diagram, and .NET writes JSON already. The text is read as JSON first, so nothing after it can become a statement |
| YAML | no builder | no .NET library reads YAML, so text from others could not be checked; give the source to `ToSvg`, or use JSON |
| `info` | none | it shows a version number |
| Railroad | written in Mermaid's own notation, not as EBNF, ABNF or PEG | it is the only one of the four that has every part, and it has no operators to escape |
| Swimlane | the flowchart's builder with another keyword | Mermaid reads it as a flowchart |
| Repeated names | an error, except in trees and where nothing refers to the text (tasks of a journey, points, fields) | the rule for names is about what an edge means |

## Paths and C# types

`Path("Cart", "Pay", "Ship")` on a flowchart, a swimlane and a state diagram connects names in a row. It is the one call that adds
names: `Edge` stays strict, because a misspelt name in it should be an error and not a new box. A name that is there keeps its label,
shape and place. Classes and entities have no `Path`: their lines need a kind or a count.

`ClassDiagram().Type<Order>().Type<OrderLine>()` reads the public members of C# types. A property keeps its place in the class even
when its type is added too, and one line without a text joins the two; otherwise the members would depend on the order of the
calls. `Type<T>()` and `Type(typeof(X))` are safe for trimming. `Types(…)` takes a list and cannot be, so it says so and names the
other. The `?` of a class is not known in a trimmed program and is left out there.

## Why this style

### What .NET developers know

I read the public documentation of these APIs (no code):

| API | Entry point | Nesting | Words | A call returns | Ends with | State is in |
|---|---|---|---|---|---|---|
| FluentAssertions | `value.Should()` | chain (`.And`, `.Which`); `using` scope | verbs | a constraint to go on from | nothing; throws | the assertion |
| Serilog | `new LoggerConfiguration()` | lambda (`WriteTo.Logger(lc => ...)`) | nouns, then a verb | the configuration | `CreateLogger()` | the configuration |
| Minimal APIs, options | `WebApplication.CreateBuilder()` | `MapGroup` gives a group as a variable; `Configure(o => ...)` | verb + noun | the child's builder | `Build()`, `Run()` | the app |
| System.CommandLine | `new RootCommand()` | initializers, `Subcommands.Add` | nouns | no chain; variables | `Parse(args).Invoke()` | the command objects |
| EF Core `ModelBuilder` | given to you | `Entity<T>(e => ...)` or the returned child | nouns | the model with a lambda, the child without | none | the model; entities by type or name |
| QuestPDF | `Document.Create(container => ...)` | lambdas in lambdas | nouns | the container | `GeneratePdf()` | the document |
| MAUI and Avalonia markup | `new Grid { ... }` | initializers, extension methods | nouns | the control | none | the controls |

Not checked: Serilog's source page could not be opened, some pages do not name their return types, and none of them says what
it allocates. QuestPDF's "getting started" page only leads to its quick start.

Most share four things: one entry point, a chain that returns what is being configured, a lambda with an inner builder for
nesting, and a named final call. Names or types say which element is meant. That is what people expect, so that is what this
does. `InSubgraph` is `MapGroup`, and adding or finding a container by name is EF Core's `Entity`.

They differ from a diagram in one point: a page, a command line and a logger are trees. A diagram is a graph, and an edge must
reach nodes in any container. Names do that; nesting alone does not.

### The three candidates, with the same diagram

**One chain with names** (chosen)

```csharp
MermaidDiagram.Flowchart()
    .Node("Cart")
    .Decision("paid", "Paid?")
    .Subgraph("Fulfilment", fulfilment => fulfilment.Database("Orders"))
    .Edge("Cart", "paid", "check out")
    .Edge("paid", "Orders", "yes")
    .Edge("paid", "Cart", "no", FlowchartArrow.Dotted);
```

**Handles** (my first design)

```csharp
var flow = new FlowchartBuilder();
var cart = flow.Node("Cart");
var paid = flow.Decision("Paid?");
var orders = flow.Subgraph("Fulfilment").Database("Orders");
cart.To(paid, "check out").To(orders, "yes");
paid.To(cart, "no").Dotted();
```

**Configuration lambdas**

```csharp
Flowchart.Create(flow => {
    flow.Node(node => node.Name("cart").Label("Cart"));
    flow.Node(node => node.Name("paid").Label("Paid?").Shape(Rhombus));
    flow.Subgraph(group => {
        group.Title("Fulfilment");
        group.Node(node => node.Name("orders").Label("Orders").Shape(Cylinder));
    });
    flow.Edge(edge => edge.From("cart").To("paid").Label("check out"));
    flow.Edge(edge => edge.From("paid").To("orders").Label("yes"));
    flow.Edge(edge => edge.From("paid").To("cart").Label("no").Dotted());
});
```

| | One chain | Handles | Configuration lambdas |
|---|---|---|---|
| Understood at first sight | yes: one line for each thing in the drawing | is `a.To(b).To(c)` a path or two arrows? | yes, but long |
| Completion list after `.` | all that can be added | differs by variable; four handle types | short lists, one level down |
| The compiler finds | wrong kinds of argument | misspelled nodes too | wrong kinds of argument |
| Misspelled node | an error with the closest name | does not compile | an error, or a silent new node |
| 5 nodes | 7 lines | 6 lines | 13 lines |
| 50 nodes | the same list, longer | up to 50 variables | about 130 lines |
| From data | selectors give names | needs a second way, by key | closures for each item |
| Allocates for each element | nothing | nothing | a delegate, unless it is static |

The chain won on reading and on data. It gives up one thing that handles had: a wrong name is found when the diagram is
written, not by the compiler. The error makes up for most of that:
`'piad' (did you mean 'paid'?) is used but never added. Add it with Node or Subgraph.`

Handles were built and measured. The configuration lambdas were compared as code on paper only.

## Names

- **Name first, label second, everywhere.** `.Node("Cart")` is name and label; `.Participant("api", "Order API")` has both.
- **Two elements cannot have one name; they can have one label.** The error says how:
  `The diagram already has 'Review'. Names must differ but labels need not: give this one a name of its own and 'Review' as its label.`
  Silently drawing two nodes would leave `Edge("Review", ...)` without a meaning.
- **An edge may come before its nodes**, but each name must be added before the diagram is written. This also holds for data: a
  link to something outside the collection is an error, because it cannot be told from a misspelling. Add the node or filter the links.
- **Names are known in the whole diagram**, not only in their container. `Edge("api", "Orders")` works from anywhere.
- **A container goes on when it is named again.** Another title, direction or place for it is an error. An entity, a class or
  a plain state with a used name is an error too, because merging two tables would be a guess.
- **Any text is a name.** Ids in the source are made from it: `Order API` becomes `Order_API`, `end` becomes `end_`.

## Text is literal

Every string is drawn as it is. Quotes, HTML, markdown, `%%`, entity codes, keywords and line breaks cannot become syntax, so
text from users is safe. 48 such texts were tried in 51 places in Diagramma, and in Mermaid 13's own SVG: 2,448 sources, all
drawn literally. 1,229 more sources, with every option and 98 awkward names such as `constructor` and `end`, were all accepted.

Markdown is a choice in the type, `MermaidLabel.Markdown("**bold**")`, for flowchart labels. `Raw` is the only way to write source.

A tab becomes a blank, line breaks of every kind become a line break, and other control characters and broken surrogate pairs
become U+FFFD. Blanks at the ends of some texts are not drawn.

## What it costs

### How it works

Nothing is kept as an object for each node. A call checks its arguments and writes its line into a character buffer; a small
table holds the names. Subgraphs that are filled in turns are pieces of that buffer, put in order when the source is written.

One set of buffers per thread is lent to the next builder and comes back with the first final call; the builder then keeps a
compact copy. If a builder is shared between threads, or never finished, its buffers are not reused. `Clear()` makes a
builder keep its buffers, and building again in it allocates nothing (tests hold this at zero bytes).

### Against the old builder

100 nodes and 99 labelled edges, then 100 `alt`/`else` blocks with 300 messages. BenchmarkDotNet, .NET 10, short runs, two
rounds that alternate the versions. Read differences below a third as noise; the bytes are exact.

| | Old builder | Handles (first design) | This design |
|---|---|---|---|
| Flowchart, 10 nodes, to a string | 2.4–3.1 µs, 2.2 KB | 2.4–3.4 µs, 2.4 KB | 3.5–4.0 µs, **1.5 KB** |
| Flowchart, 100 nodes, to a string | 31 µs, 19.4 KB | 22–33 µs, 21.4 KB | 27–37 µs, **13.6 KB** |
| the same, to a buffer | 26–27 µs, 9.5 KB | 30–31 µs, 11.1 KB | 27–38 µs, **8.5 KB** |
| the same, in a cleared builder | not measured | not measured | 26–36 µs, **0** |
| the same, names that need an id of their own | no such feature | 40–42 µs, 32.7 KB | 44–57 µs, 28.0 KB |
| the same, from a collection | no such feature | 45–48 µs, 35.8 KB | 23–29 µs, 15.2 KB |
| Sequence, 100 blocks, lambdas | 62–66 µs, 36.3 KB (`using`) | 39–42 µs, 34.5 KB | **32–46 µs, 20.1 KB** |

The string itself is about 10 KB of the 13.6. Concatenating the same source with `StringBuilder`, without any escaping or checking,
takes 5–7 µs and 27 KB.

**Where it costs more than the old one:** small flowcharts take 1 to 2 µs longer, and large ones are at best as fast, up to
40% slower to a buffer. Every edge looks up two names, which handles did not have to. Drawing the same flowchart as an SVG takes
milliseconds, so nobody will notice; only a program that writes source and never draws could. A builder that is filled but
never written costs 34 KB for 100 nodes, because its buffers do not come back. The first diagram on a thread allocates its
buffers, about the same amount.

### What to know for hot paths

| Convenience | Costs |
|---|---|
| A name that is a plain word, such as `api` | nothing |
| Another name, such as `Order API` | a string for its id |
| A lambda that uses only its parameter | nothing after the first time; write `static` to have the compiler check it |
| A lambda that uses local variables | a closure; `InSubgraph`, `InBox` and `OpenBlock` do the same without one |
| `Namespace` and `Section` | one short string for each call |
| Plural methods of XyChart | one array for the values, and two small objects |

## Decided

Decided by the owner on 2026-12-20. Each is confined to a few places.

| Choice | Decision | Reason |
|---|---|---|
| Words for blocks | Mermaid's: `Alt`, `Opt`, `Par` | its documentation stays useful; `If` would be in none of it |
| Entry point | `MermaidDiagram.Flowchart()` | one place that lists all types; `FlowchartBuilder` is rarely typed, so it keeps the usual suffix |
| Nesting | lambdas; `In...` gives a variable, and `OpenBlock` a `using` for sequence blocks | the chain needs lambdas, loops and conditions need variables |
| Unknown name | an error that names the closest one | a silent extra node is the worst outcome of a misspelling |
| LINQ | plural methods only; no `ToFlowchart()` and no walking of object graphs | `.Nodes(items, ...)` says the same within the chain, and one way is easier to find |
| Look of pictures | every output uses Mermaid's theme unless given another, or the settings name one | the same diagram looks the same everywhere, and like it does in mermaid.js |
| Outputs | `(theme, width, [protocol,] layout)`, all optional | the common arguments first, the rare ones by name |
| Settings | `MermaidSettings`, an optional last argument of each entry point, written as front matter | the source stays portable to mermaid.js |
| Direction of `Inherits(a, b)` | from the derived class to its base | as it is spoken, and as `class A : B` |
| Members of a class | public unless said otherwise | diagrams mostly show the public side |
| Reflection | none | stays AOT and trimming compatible; `Classes(items, ...)` takes a model you read yourself |
| Links | `Link` on flowchart, class, state, Gantt and sequence builders; unsafe URLs become `about:blank` | the same rule as the SVG writer and Mermaid; callbacks stay with `Raw` |

## Limits

- A misspelled name is found when the diagram is written, not by the compiler. Use constants for names that are used a lot.
- `DiagramDirection` and `FlowchartNodeShape` are in namespaces of their own (`.Syntax`, `.Diagrams.Flowchart`).
- Mermaid has no nested or empty class namespaces. The builder throws with an explanation.
- A Gantt chart's own tasks stand above its sections, because Mermaid has no end of a section.
- Mermaid keeps one `excludes` line, so `Exclude` can be called once.
- `ToTerminal()` uses sixel unless told otherwise; it does not ask the terminal.
- Diagramma draws the font settings only in some types (see Settings); mermaid.js draws them everywhere.
- A sequence diagram's links have no fragment (`#top`), because `#` cannot stand there unencoded.
- A mistake in `Raw` is found when the diagram is drawn. The error names the problem, the line number and the line.
- The flowchart fits this style best, the Gantt chart least: a task has four or five arguments, and the two strings in front
  of them need the rule "name first".

What breaks against the old builders is in the [list of changes before the preview](history/changelog-before-0.1.md).
