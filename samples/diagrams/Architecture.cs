#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Architecture.cs [file]   an architecture diagram: services from a list, in their networks
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Architecture;

(string Name, string Network, string Icon)[] services = [
    ("Gateway", "Public", "internet"),
    ("Shop", "Private", "server"),
    ("Orders", "Private", "database"),
    ("Backup", "Private", "disk"),
];

var diagram = MermaidDiagram.Architecture()
    .Groups(services.GroupBy(service => service.Network), network => network.Key, (group, network) =>
        group.Services(network, service => service.Name, icon: service => service.Icon))
    .Edge("Gateway", "Shop", arrows: ArchitectureArrows.End)
    .Edge("Shop", "Orders", arrows: ArchitectureArrows.Both)
    .Edge("Orders", "Backup", "nightly", ArchitecturePort.Bottom, ArchitecturePort.Top, ArchitectureArrows.End);

File.WriteAllText(args.Length > 0 ? args[0] : "architecture.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
