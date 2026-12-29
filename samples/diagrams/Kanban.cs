#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Kanban.cs [file]   a Kanban board: work items from a list, in columns
using Diagramma.Mermaid;

(string Key, string Title, string State, string? Who, KanbanPriority Priority)[] items = [
    ("WEB-1", "Search by tag", "Ready", null, KanbanPriority.High),
    ("WEB-2", "Export as CSV", "In progress", "Mira", KanbanPriority.None),
    ("WEB-3", "Stay signed in", "In progress", "Jon", KanbanPriority.VeryHigh),
    ("WEB-4", "New icons", "Done", "Jon", KanbanPriority.None),
];

var diagram = MermaidDiagram.Kanban().Columns("Ready", "In progress", "Done"); // the order, also for a column without cards
foreach (var item in items)
    diagram.InColumn(item.State).Card(item.Key, item.Title, assigned: item.Who, ticket: item.Key, priority: item.Priority);

File.WriteAllText(args.Length > 0 ? args[0] : "kanban.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
