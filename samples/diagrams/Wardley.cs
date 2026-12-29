#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Wardley.cs [file]   a Wardley map: what a coffee cart needs
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Wardley;

// How visible a part is to the guest, and how common it is by now.
(string Name, double Visibility, double Evolution, string[] Needs)[] parts = [
    ("Cup of coffee", 0.80, 0.62, ["Beans", "Machine"]), ("Beans", 0.60, 0.70, []), ("Machine", 0.52, 0.48, ["Water", "Power"]), ("Water", 0.35, 0.88, []),
];

var diagram = MermaidDiagram.Wardley()
    .Title("Coffee cart")
    .Anchor("Guest", visibility: 0.95, evolution: 0.60)
    .Components(parts, part => part.Name, part => part.Visibility, part => part.Evolution)
    .Dependencies(parts, part => part.Name, part => part.Needs)
    .Depends("Guest", "Cup of coffee", "orders")
    .Pipeline("Power", visibility: 0.15, evolution: 0.70, power => power
        .Component("Generator", 0.45)
        .Component("Mains", 0.92))
    .Component("Card reader", visibility: 0.70, evolution: 0.85, WardleyStrategy.Buy)
    .Depends("Guest", "Card reader")
    .Evolve("Machine", 0.66)
    .Note("Try a lighter machine", visibility: 0.45, evolution: 0.15);

File.WriteAllText(args.Length > 0 ? args[0] : "wardley.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
