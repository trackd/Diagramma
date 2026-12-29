#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Radar.cs [file]   a radar chart: two teams, from answers to a survey
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Radar;

(string Team, string Skill, int Points)[] answers = [
    ("Web", "Code", 8), ("Web", "Tests", 6), ("Web", "Design", 9), ("Web", "Data", 3), ("Web", "Writing", 7),
    ("Core", "Code", 9), ("Core", "Tests", 9), ("Core", "Design", 2), ("Core", "Data", 8), ("Core", "Writing", 5),
];
string[] skills = [.. answers.Select(answer => answer.Skill).Distinct()];

var diagram = MermaidDiagram.Radar()
    .Title("Skills of two teams")
    .Axes(skills)
    .Range(max: 10)
    .Graticule(RadarGraticule.Polygon);

foreach (var team in answers.GroupBy(answer => answer.Team)) // one value for each axis, in their order
    diagram.Curve(team.Key, skills, skill => team.First(answer => answer.Skill == skill).Points);

File.WriteAllText(args.Length > 0 ? args[0] : "radar.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
