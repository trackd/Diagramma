#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/BuildPlan.cs [file]   a flowchart: which step of a build waits for which, and how long each took
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;

Step[] steps = [
    new("restore", 12, []), new("library", 41, ["restore"]), new("editor", 25, ["library"]), new("tests", 190, ["library", "editor"]),
    new("docs", 8, ["library"]), new("package", 6, ["tests", "docs"]),
];

var diagram = MermaidDiagram.Flowchart(DiagramDirection.LeftToRight)
    .Nodes(steps, step => step.Name, step => $"{step.Name}\n{step.Seconds} s");
foreach (Step step in steps) {
    foreach (string needed in step.Needs)
        diagram.Edge(needed, step.Name);
    if (step.Seconds > 60)
        diagram.Style(new MermaidStyle { Fill = 0xffe0b0, Stroke = 0xc06000 }, step.Name);
}

File.WriteAllText(args.Length > 0 ? args[0] : "buildplan.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());

internal sealed record Step(string Name, int Seconds, string[] Needs);
