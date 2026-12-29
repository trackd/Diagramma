#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Json.cs [file]   JSON as a tree: the settings of a service, with one part closed and one coloured
using Diagramma.Mermaid;

const string settings = """
    {
      "service": "checkout",
      "regions": ["us-east", "eu-west"],
      "retry": { "attempts": 3, "backoff": "250ms" },
      "database": { "engine": "postgres", "poolSize": 20 }
    }
    """;

var diagram = MermaidDiagram.Json(settings)
    .Collapse("database")
    .Style(new MermaidStyle { Fill = 0xfef3c7, Stroke = 0xd97706 }, "retry");

File.WriteAllText(args.Length > 0 ? args[0] : "json.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
