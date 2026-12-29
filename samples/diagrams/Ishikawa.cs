#:project ../../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/diagrams/Ishikawa.cs [file]   a fishbone diagram: why photos are blurry
using Diagramma.Mermaid;

var diagram = MermaidDiagram.Ishikawa("Blurry photo")
    .Cause("User", user => user.Causes("Shaky hands", "In a hurry"))
    .Cause("Camera", camera => camera
        .Cause("Lens", lens => lens.Causes("Dirty", "Scratched"))
        .Cause("Slow shutter"))
    .Cause("Place", place => place.Cause("Too dark"));

File.WriteAllText(args.Length > 0 ? args[0] : "ishikawa.svg", diagram.ToSvg());
Console.WriteLine(diagram.ToMermaid());
