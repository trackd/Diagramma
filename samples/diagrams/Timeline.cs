#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Timeline.cs [file]   a timeline: releases, grouped by year
using Diagramma.Mermaid;

(string Version, int Year, string News)[] releases = [
    ("1.0", 2024, "First release"), ("1.1", 2024, "Search"), ("2.0", 2025, "New editor"), ("2.1", 2025, "Offline"), ("3.0", 2026, "Plugins"),
];

var diagram = MermaidDiagram.Timeline().Title("Releases")
    .Periods(releases.GroupBy(release => release.Year), year => $"{year.Key}", year => year.Select(release => $"{release.Version} {release.News}"));

File.WriteAllText(args.Length > 0 ? args[0] : "timeline.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
