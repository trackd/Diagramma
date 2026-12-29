#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Journey.cs [file]   a user journey: how a first order goes
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Journey().Title("First order")
    .Section("Find", find => find
        .Task("Search for a lamp", 4, "Customer")
        .Task("Compare three", 3, "Customer"))
    .Section("Buy", buy => buy
        .Task("Make an account", 1, "Customer")
        .Task("Pay", 4, "Customer", "Bank"));

File.WriteAllText(args.Length > 0 ? args[0] : "journey.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
