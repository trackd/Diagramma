using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Conformance;

/// <summary>
/// Library-level counterpart of TextMate's PublishedExamples test: the same examples/mermaid.md,
/// parsed directly instead of through the markdown pipeline.
/// </summary>
public sealed class PublishedExampleTests {
    private static readonly string[] Families = ["flowchart TD", "stateDiagram-v2", "sequenceDiagram", "classDiagram", "erDiagram", "mindmap", "timeline",
        "pie showData title Work distribution", "xychart", "requirementDiagram", "journey", "packet", "gantt", "kanban", "quadrantChart",
        "block-beta", "gitGraph", "architecture-beta", "treemap-beta", "C4Context", "radar-beta", "sankey-beta"];

    private static List<string> Blocks() {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n");
        var blocks = new List<string>();
        int index = 0;
        while ((index = text.IndexOf("```mermaid\n", index, StringComparison.Ordinal)) >= 0) {
            int start = index + "```mermaid\n".Length;
            int end = text.IndexOf("\n```", start, StringComparison.Ordinal);
            blocks.Add(text[start..end]);
            index = end + 4;
        }
        return blocks;
    }

    [Fact]
    public void EveryFamily_ParsesWithLabelsAndEncodesAsSixel() {
        List<string> blocks = Blocks();
        var scenes = blocks.Select(block => MermaidDiagram.ArrangeText(block)).ToList();
        Assert.All(scenes, scene => Assert.NotNull(scene));
        Assert.Equal(Families, scenes.Select(scene => scene!.Source.Split('\n')[0]).ToArray());
        foreach (TextScene scene in scenes!) {
            Assert.NotEmpty(scene.Labels.ToArray());
            Raster raster = scene.Rasterize(4, 8);
            SixelImage image = SixelDecoder.Decode(SixelRenderer.EncodeSixel(raster));
            Assert.Equal(raster.Pixels.ToArray(), image.Pixels);
        }
    }
}
