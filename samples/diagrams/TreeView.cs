#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/TreeView.cs [file]   a tree of files: a real folder
using Diagramma.Mermaid;

DirectoryInfo[] top = [new DirectoryInfo(AppContext.BaseDirectory)];
var diagram = MermaidDiagram.TreeView()
    .Entries<FileSystemInfo>(top, entry => entry.Name, entry => (entry as DirectoryInfo)?.EnumerateFileSystemInfos().OrderBy(inner => inner.Name).Take(12));

File.WriteAllText(args.Length > 0 ? args[0] : "treeview.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
