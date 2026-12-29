#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Agentflow.cs [file]   two agents that answer a question, from a list of the tools they may call
using Diagramma.Mermaid;

(string Agent, string Tool, string Label, string Returns)[] tools = [
    ("Researcher", "search", "Search the web", "Results"),
    ("Researcher", "fetch", "Fetch a page", "Text"),
    ("Writer", "publish", "Publish the answer", "Link"),
];

var diagram = MermaidDiagram.Agentflow()
    .Input("question", "The question")
    .Connector("web", "Web API", protocol: "http", endpoint: "https://api.example.com")
    .Flow("Researcher", agent => agent.Task("plan", "Plan the search").Decision("enough", "Enough?"))
    .Flow("Writer", agent => agent.Task("write", "Write it down").Reference("style", "Style guide"));
foreach (var tool in tools)
    diagram.InFlow(tool.Agent).Tool(tool.Tool, tool.Label, returns: tool.Returns, connector: "web." + tool.Tool);

diagram
    .Edge("question", "plan").Edge("plan", "search").Edge("search", "fetch").Edge("fetch", "enough")
    .Failure("fetch", "search", "not found")
    .Edge("enough", "write", "yes").Edge("enough", "plan", "no")
    .Consults("write", "style")
    .Edge("write", "publish").Edge("publish", "web")
    .Metadata("Researcher", ("model", "claude-opus"), ("instruction", "Cite every source."));

File.WriteAllText(args.Length > 0 ? args[0] : "agentflow.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
