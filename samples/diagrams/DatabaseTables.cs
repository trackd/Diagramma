#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/DatabaseTables.cs [file]   an entity diagram: tables and foreign keys, as a database lists them
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.Entity;

(string Table, string Column, string Type, bool IsKey, string? References)[] columns = [
    ("customer", "id", "int", true, null), ("customer", "email", "text", false, null),
    ("order", "id", "int", true, null), ("order", "customer_id", "int", false, "customer"), ("order", "placed", "date", false, null),
    ("line", "id", "int", true, null), ("line", "order_id", "int", false, "order"), ("line", "price", "decimal", false, null),
];

var diagram = MermaidDiagram.EntityDiagram();
foreach (var table in columns.GroupBy(column => column.Table)) {
    diagram.Entity(table.Key, entity => entity.Fields(table, column => column.Column, column => column.Type,
        column => column.IsKey ? EntityKeys.Primary : column.References is null ? EntityKeys.None : EntityKeys.Foreign));
}
foreach (var column in columns.Where(column => column.References is not null))
    diagram.OneToMany(column.References!, column.Table, column.Column);

File.WriteAllText(args.Length > 0 ? args[0] : "databasetables.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
