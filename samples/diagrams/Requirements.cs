#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Requirements.cs [file]   a requirement diagram: needs from a list, and the tests that cover them
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Requirement;
using Diagramma.Mermaid.Syntax;

(string Id, string Name, string Text, RequirementRisk Risk, string[] Tests)[] needs = [
    ("1.1", "Sign in", "A user signs in with a passkey", RequirementRisk.High, ["LoginTests", "PasskeyTests"]),
    ("1.2", "Sign out", "A session ends after a day", RequirementRisk.Medium, ["LoginTests"]),
    ("2.1", "Export", "Data can be taken out as CSV", RequirementRisk.Low, []),
];

var diagram = MermaidDiagram.Requirements(DiagramDirection.LeftToRight)
    .Requirements(needs, need => need.Name, need => need.Text, need => need.Id, need => need.Risk, need => need.Tests.Length > 0 ? RequirementMethod.Test : null)
    .Elements(needs.SelectMany(need => need.Tests).Distinct(), test => test, type: _ => "test class");
foreach (var need in needs) {
    diagram.Relations(need.Tests, test => test, _ => need.Name, RequirementRelationKind.Verifies);
    if (need.Tests.Length == 0)
        diagram.Style(new MermaidStyle { Stroke = 0xcc3333, StrokeWidth = 3 }, need.Name); // nothing covers it
}

File.WriteAllText(args.Length > 0 ? args[0] : "requirements.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
