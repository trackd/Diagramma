#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Quadrant.cs [file]   a quadrant chart: ideas by effort and value
using Diagramma.Mermaid;

// From a survey: 1 to 5 points for the effort (x) and for the value (y).
(string Idea, double Effort, double Value, int Votes)[] ideas = [
    ("Search by tag", 2.0, 4.3, 31), ("Phone app", 4.4, 4.5, 54), ("Dark mode", 2.2, 2.7, 22), ("New logo", 3.7, 1.8, 4), ("Export as CSV", 1.7, 3.6, 17),
];

var diagram = MermaidDiagram.Quadrant()
    .Title("What to do next")
    .XAxis("Little effort", "Much effort")
    .YAxis("Little value", "Much value")
    .Quadrants(topRight: "Plan well", topLeft: "Do now", bottomLeft: "Maybe later", bottomRight: "Leave out")
    .Points(ideas, idea => idea.Idea, idea => (idea.Effort - 1) / 4, idea => (idea.Value - 1) / 4, radius: idea => 4 + (idea.Votes / 6));

File.WriteAllText(args.Length > 0 ? args[0] : "quadrant.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
