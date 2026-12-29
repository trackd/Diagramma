#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Sankey.cs [file]   a Sankey diagram: where the visitors of a shop go
using Diagramma.Mermaid;

(string From, string To, int Visits)[] visits = [
    ("Newsletter", "Start page", 1800), ("Search", "Start page", 4200), ("Search", "Product page", 2600),
    ("Start page", "Product page", 3100), ("Start page", "Left", 2900), ("Product page", "Basket", 1500), ("Product page", "Left", 4200),
];
const int Orders = 900;

var diagram = MermaidDiagram.Sankey()
    .Flows(visits, visit => visit.From, visit => visit.To, visit => visit.Visits)
    .Flow("Basket", "Order", Orders)
    .Flow("Basket", "Left", visits.Where(visit => visit.To == "Basket").Sum(visit => visit.Visits) - Orders);

File.WriteAllText(args.Length > 0 ? args[0] : "sankey.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
