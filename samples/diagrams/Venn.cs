#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Venn.cs [file]   a Venn diagram: what two teams do, and what they share
using Diagramma.Mermaid;

(string Task, string[] Teams)[] tasks = [
    ("Features", ["Development"]), ("Servers", ["Operations"]), ("Backups", ["Operations"]), ("Releases", ["Development", "Operations"]), ("On call", ["Development", "Operations"]),
];

var diagram = MermaidDiagram.Venn()
    .Title("Who looks after what")
    .Sets("Development", "Operations")
    .Union(["Development", "Operations"], "Both", style: new MermaidStyle { Fill = 0xffcc00 });

foreach (var (task, teams) in tasks) {
    VennPartBuilder part = teams.Length == 1 ? diagram.InSet(teams[0]) : diagram.InUnion(teams);
    part.Text(task);
}

File.WriteAllText(args.Length > 0 ? args[0] : "venn.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
