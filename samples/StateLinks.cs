#:project ../src/Diagramma/Diagramma.csproj
#:property PublishAot=false
// dotnet run samples/StateLinks.cs -- [output-directory]
// Exports pixels and SVG, and inspects declarative links without opening them.
using Diagramma.Imaging;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;

if (args.Length > 1) {
    Console.Error.WriteLine("Usage: StateLinks [output-directory]");
    return 1;
}
string directory = args.Length == 0 ? "." : args[0];
Directory.CreateDirectory(directory);
const string source = """
    stateDiagram-v2
      Draft --> Review: Submit
      Review --> Published: Approve
      click Draft "https://example.test/draft" "Draft details"
      click Review href "https://example.test/review"
    """;
using var context = new MermaidParserContext();
var document = context.Parse(source);
var scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Mermaid13 });
if (scene is null)
    throw new InvalidOperationException("The sample could not be arranged.");
var renderer = new ImageRenderer();
File.WriteAllText(Path.Combine(directory, "state-links.svg"), renderer.RenderSvg(scene, new ImageOptions()));
File.WriteAllBytes(Path.Combine(directory, "state-links.png"), renderer.RenderPng(scene, new ImageOptions()));
foreach (ScenePart part in scene.Parts)
    if (part.Link is { } link)
        Console.WriteLine($"{part.Id}: {link.Url}, target {link.Target}, source {link.SourceSpan}");
return 0;
