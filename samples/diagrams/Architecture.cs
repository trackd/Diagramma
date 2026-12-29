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
    .Edge("Gateway", ArchitecturePort.Right, "Shop", ArchitecturePort.Left, ArchitectureArrows.End)
    .Edge("Shop", ArchitecturePort.Right, "Orders", ArchitecturePort.Left, ArchitectureArrows.Both)
    .Edge("Orders", ArchitecturePort.Bottom, "Backup", ArchitecturePort.Top, ArchitectureArrows.End, "nightly");

File.WriteAllText(args.Length > 0 ? args[0] : "architecture.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
