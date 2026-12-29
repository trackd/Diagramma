#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Treemap.cs [file]   a treemap: what a year cost
using Diagramma.Mermaid;

(string Area, string What, decimal Cost)[] costs = [
    ("People", "Salaries", 700m), ("People", "Training", 40m), ("Office", "Rent", 120m), ("Office", "Power", 35.5m), ("Tools", "Licences", 60m),
];

var diagram = MermaidDiagram.Treemap()
    .Groups(costs.GroupBy(cost => cost.Area), area => area.Key, (group, area) => group.Leaves(area, cost => cost.What, cost => cost.Cost));

File.WriteAllText(args.Length > 0 ? args[0] : "treemap.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
