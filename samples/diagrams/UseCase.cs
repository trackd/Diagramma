#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/UseCase.cs [file]   a use case diagram: who may do what, from a list of rights
using Diagramma.Mermaid;

(string Role, string[] May)[] rights = [
    ("Reader", ["Search", "Borrow"]),
    ("Librarian", ["Search", "Add a book"]),
    ("Admin", ["Close an account"]),
];

var diagram = MermaidDiagram.UseCase()
    .Actors(rights, right => right.Role)
    .Boundary("Library", library => library.UseCases(rights.SelectMany(right => right.May).Distinct(), may => may))
    .UseCase("Check the card", stereotype: "system")
    .Include("Borrow", "Check the card")
    .Inherits("Admin", "Librarian")
    .Note("Borrow", "Up to ten books");
foreach (var right in rights)
    diagram.Edges(right.May, _ => right.Role, may => may);

File.WriteAllText(args.Length > 0 ? args[0] : "usecase.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
