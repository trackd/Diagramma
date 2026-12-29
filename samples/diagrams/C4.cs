#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/C4.cs [file]   a C4 container diagram: services from a list, each in the boundary of its team
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.C4;

(string Name, string Technology, string Does, string Team, string[] Calls)[] services = [
    ("Web shop", "Blazor", "Shows products and takes orders", "Sales", ["Orders", "Search"]),
    ("Search", "Go", "Finds products", "Sales", []),
    ("Orders", "ASP.NET Core", "Checks and keeps orders", "Back office", ["Order data", "Payment firm"]),
];

var diagram = MermaidDiagram.C4(C4DiagramKind.Container, shapesPerRow: 2)
    .Person("Customer", description: "Buys things")
    .Boundaries(services.GroupBy(service => service.Team), team => team.Key, (boundary, team) => boundary
        .Containers(team, service => service.Name, technology: service => service.Technology, description: service => service.Does))
    .System("Payment firm", description: "Takes the money", external: true)
    .Relation("Customer", "Web shop", "Orders", technology: "HTTPS");
diagram.InBoundary("Back office").ContainerDatabase("Order data", technology: "PostgreSQL");
foreach (var service in services)
    diagram.Relations(service.Calls, _ => service.Name, call => call, _ => "Calls");

File.WriteAllText(args.Length > 0 ? args[0] : "c4.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
