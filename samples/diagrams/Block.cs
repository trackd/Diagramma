#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Block.cs [file]   a block diagram: a rack of servers in a grid that the code sets out
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Block;

(string Name, string Rack, bool IsStore)[] servers = [
    ("web-1", "Rack A", false), ("web-2", "Rack A", false), ("db-1", "Rack A", true),
    ("web-3", "Rack B", false), ("web-4", "Rack B", false), ("db-2", "Rack B", true),
];

var diagram = MermaidDiagram.Block(columns: 1)
    .Block("lb", "Load balancer", BlockShape.Stadium)
    .Arrow("in", "HTTPS", BlockArrowDirection.Down);
foreach (var rack in servers.GroupBy(server => server.Rack))
    diagram.InGroup(rack.Key, columns: 3, label: rack.Key)
        .Blocks(rack, server => server.Name, shape: server => server.IsStore ? BlockShape.Cylinder : BlockShape.Rectangle);
diagram.Edge("db-1", "db-2", "copies");

File.WriteAllText(args.Length > 0 ? args[0] : "block.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
