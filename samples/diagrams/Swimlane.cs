#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Swimlane.cs [file]   a swimlane diagram: the steps of a process, each in the lane of who does it
using Diagramma.Mermaid;

(string Who, string Step)[] steps = [
    ("Customer", "Order"),
    ("Shop", "Check stock"),
    ("Shop", "Take payment"),
    ("Warehouse", "Pack"),
    ("Warehouse", "Ship"),
    ("Customer", "Receive"),
];

var diagram = MermaidDiagram.Swimlane()
    .Subgraphs(steps.GroupBy(step => step.Who), lane => lane.Key, (lane, own) => {
        foreach (var (_, step) in own)
            lane.Node(step);
    })
    .Edges(steps.Zip(steps.Skip(1)), pair => pair.First.Step, pair => pair.Second.Step);

File.WriteAllText(args.Length > 0 ? args[0] : "swimlane.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
