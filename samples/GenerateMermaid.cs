#:project ../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/GenerateMermaid.cs                prints the Mermaid source and writes the SVG files
// dotnet run samples/GenerateMermaid.cs -- terminal    draws the diagrams in a terminal with sixel support
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Class;
using Diagramma.Mermaid.Diagrams.Gantt;
using Diagramma.Mermaid.Syntax;

// A flowchart in one chain. Elements are known by their name, and edges may name what comes later. The settings are written
// as front matter, so mermaid.js shows the same look; a link opens in a new tab, and an unsafe URL would become about:blank.
Show("checkout", MermaidDiagram.Flowchart(DiagramDirection.LeftToRight, new MermaidSettings { Theme = MermaidTheme.Forest, Curve = MermaidCurve.Step })
    .Node("Cart")
    .Link("Cart", "https://example.com/cart", "Open the cart", MermaidLinkTarget.Blank)
    .Decision("paid", "Paid?")
    .Subgraph("Fulfilment", fulfilment => fulfilment.Database("Orders"))
    .Edge("Cart", "paid", "check out")
    .Edge("paid", "Orders", "yes")
    .Edge("paid", "Cart", "no", FlowchartArrow.Dotted));

// The same without a chain: conditions, loops, and any container at any time. The variable decides where a node stands.
bool hasFraudCheck = true;
string[] regions = ["Europe", "Asia"];
var deployment = MermaidDiagram.Flowchart();
var shop = deployment.InSubgraph("Shop");
shop.Node("api", "Order API");
if (hasFraudCheck)
    shop.Node("fraud", "Fraud check").Edge("api", "fraud");
else
    deployment.Node("unchecked", "No fraud check").Edge("api", "unchecked");
foreach (string region in regions) {
    shop.Subgraph(region, inner => {
        inner.Database(region + " orders");
        deployment.Node(region + " bank").Edge(region + " orders", region + " bank"); // stands outside of Shop
    });
    deployment.Edge("api", region);
}
shop.Node("Cache").Edge("api", "Cache");
Show("deployment", deployment.Style(new MermaidStyle { Fill = 0xE8F5E9, Stroke = 0x2E7D32 }, "api"));

// A sequence diagram: the code has the order and the indentation of the diagram.
Show("reading", MermaidDiagram.Sequence()
    .Title("Reading an order")
    .Actor("user", "User")
    .Participant("api", "Order API")
    .Database("db", "Orders")
    .Call("user", "api", "GET /orders/42", call => call
        .Call("api", "db", "Find(42)", find => find.Reply("db", "api", "order"))
        .Alt("found", found => found.Reply("api", "user", "200 order"))
        .Else("missing", missing => missing.Reply("api", "user", "404"))));

// Your data: the methods in the plural take any collection.
(string Name, string Layer, string[] Uses)[] projects = [
    ("Shop.Web", "Apps", ["Shop.Orders", "Shop.Payments"]),
    ("Shop.Worker", "Apps", ["Shop.Orders"]),
    ("Shop.Orders", "Core", ["Shop.Data"]),
    ("Shop.Payments", "Core", ["Shop.Data"]),
    ("Shop.Data", "Core", []),
];
Show("projects", MermaidDiagram.Flowchart()
    .Subgraphs(projects.GroupBy(project => project.Layer), layer => layer.Key, (group, layer) => group.Nodes(layer, project => project.Name))
    .Edges(projects, project => project.Name, project => project.Uses));
Show("layers", MermaidDiagram.PieChart(showValues: true)
    .Title("Projects per layer")
    .Slices(projects.CountBy(project => project.Layer), layer => layer.Key, layer => layer.Value));

// A data model and a class model.
Show("tables", MermaidDiagram.EntityDiagram()
    .Entity("Customer", customer => customer.PrimaryKey("id", "int").Field("email", "varchar(200)"))
    .Entity("Order", order => order.PrimaryKey("id", "int").ForeignKey("customer_id", "int"))
    .OneToMany("Customer", "Order", "places"));
Show("classes", MermaidDiagram.ClassDiagram()
    .Interface("IRepository", repository => repository.Method("Find", "Order", "int id"))
    .Class("OrderRepository")
    .Namespace("Shop.Orders", orders => orders
        .Class("Order", order => order.Attribute("Id", "int").Attribute("_lines", "List<Line>", ClassMemberVisibility.Private))
        .Class("Line", "Order line"))
    .Implements("OrderRepository", "IRepository")
    .Relation("Order", "Line", "has", ClassRelationKind.Composition, "1", "1..*"));

// States, a plan and a chart.
Show("states", MermaidDiagram.StateDiagram(DiagramDirection.LeftToRight)
    .Start("Open")
    .State("Open")
    .Composite("Shipping", shipping => shipping
        .Start("Packing")
        .States("Packing", "In transit")
        .Transition("Packing", "In transit", "picked up"))
    .Transition("Open", "Shipping", "pay")
    .End("Shipping", "delivered"));
Show("plan", MermaidDiagram.Gantt()
    .Title("Release")
    .Exclude(weekends: true)
    .Section("Build", build => build
        .Task("code", "Write it", new DateOnly(2026, 1, 5), TimeSpan.FromDays(5), GanttTags.Done)
        .Task("test", "Test it", GanttStart.After("code"), TimeSpan.FromDays(3), GanttTags.Active))
    .Section("Ship", ship => ship.Milestone("Out", GanttStart.After("test"))));
Show("sales", MermaidDiagram.XyChart()
    .Title("Sales")
    .XAxis("Month", "Jan", "Feb", "Mar")
    .YAxis("Orders", 0, 60)
    .Bar("2026", 31, 42, 55)
    .Line("2025", 28, 35, 40));

void Show(string name, MermaidBuilder diagram) {
    if (args is ["terminal"]) {
        Console.WriteLine(diagram.ToTerminal(width: 800));
        return;
    }
    Console.WriteLine(diagram.ToMermaid());
    File.WriteAllText(name + ".svg", diagram.ToSvg());
}
