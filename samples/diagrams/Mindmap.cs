#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Mindmap.cs [file]   a mindmap: the parts of a product, from nested data
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Mindmap;

Area[] areas = [
    new("Shop", [new("Search", []), new("Cart", []), new("Checkout", [new("Card", []), new("Invoice", [])])]),
    new("Stock", [new("Suppliers", []), new("Warehouse", [])]),
];

var diagram = MermaidDiagram.Mindmap("Product", MindmapNodeShape.Circle)
    .Topics(areas, area => area.Name, area => area.Parts)
    .Topic("Later", MindmapNodeShape.Cloud, later => later.Topics("Gift cards", "Returns"));

File.WriteAllText(args.Length > 0 ? args[0] : "mindmap.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());

internal sealed record Area(string Name, Area[] Parts);
