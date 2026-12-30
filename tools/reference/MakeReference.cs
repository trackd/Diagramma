#:project ../../src/Diagramma/Diagramma.csproj
#:project ../../src/Diagramma.Editor/Diagramma.Editor.csproj
#:project ../../src/Diagramma.Markdig/Diagramma.Markdig.csproj
#:project ../../src/Diagramma.Blazor/Diagramma.Blazor.csproj
#:project ../../src/Diagramma.AspNetCore/Diagramma.AspNetCore.csproj
#:project ../../src/Diagramma.EntityFrameworkCore/Diagramma.EntityFrameworkCore.csproj
#:property PublishAot=false
// Writes the API reference as Markdown: an index by task, and a page for each public type of the packages, from their assemblies and XML docs:
//   dotnet run --no-cache --file tools/reference/MakeReference.cs -- <new or empty folder>
// Without --no-cache it runs what it built last, also after a change in src or in ApiReference.cs.
// ApiReference.cs beside this file makes the pages; tests/Diagramma.Tests/Guide/ReferencePageTests.cs tests them.
using Diagramma.Tools;

if (args.Length != 1) {
    Console.Error.WriteLine("Name a new or empty folder.");
    return 2;
}
string folder = Path.GetFullPath(args[0]);
if (File.Exists(folder) || (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())) {
    Console.Error.WriteLine($"{folder} is not an empty folder.");
    return 2;
}
var reference = new ApiReference([
    typeof(Diagramma.Mermaid.MermaidDiagram).Assembly,
    typeof(Diagramma.Editor.DiagramEditor).Assembly,
    typeof(Diagramma.Markdig.DiagrammaMarkdownOptions).Assembly,
    typeof(Diagramma.Blazor.Diagram).Assembly,
    typeof(Diagramma.AspNetCore.DiagramHttpResult).Assembly,
    typeof(Diagramma.EntityFrameworkCore.ModelDiagramOptions).Assembly,
]);
_ = Directory.CreateDirectory(folder);
foreach ((string name, string text) in reference.Pages)
    File.WriteAllText(Path.Combine(folder, name), text);
foreach (string problem in reference.Problems)
    Console.Error.WriteLine(problem);
Console.WriteLine($"{reference.Pages.Count} pages in {folder}");
return reference.Problems.Count == 0 ? 0 : 1;
