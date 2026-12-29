#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Cynefin.cs [file]   a Cynefin diagram: tickets by the kind of problem they are
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Cynefin;

(string Problem, bool IsUrgent, string? Runbook, bool HasExpert)[] tickets = [
    ("Everything is down", true, null, false), ("Disk is full", false, "clean-up.md", true), ("Query plan changed", false, null, true), ("Slow now and then", false, null, false),
];

var diagram = MermaidDiagram.Cynefin()
    .Title("Which kind of problem is it?")
    .Items(tickets, ticket => ticket switch {
        { IsUrgent: true } => CynefinDomainKind.Chaotic,
        { Runbook: not null } => CynefinDomainKind.Clear,
        { HasExpert: true } => CynefinDomainKind.Complicated,
        _ => CynefinDomainKind.Complex,
    }, ticket => ticket.Problem)
    .Transition(CynefinDomainKind.Chaotic, CynefinDomainKind.Complex, "calm down")
    .Transition(CynefinDomainKind.Complicated, CynefinDomainKind.Clear, "write it down");

File.WriteAllText(args.Length > 0 ? args[0] : "cynefin.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
