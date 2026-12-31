using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid.Diagrams.Mindmap;

/// <summary><c>mindmap.colorBy</c>: by top-level branch (the default) or, with <c>depth</c>, by level across every branch.</summary>
public sealed class MindmapColorByTests {
    private const string Tree = "mindmap\n  root((Project))\n    Design\n      Model\n    Build\n      Tests\n        Unit";

    private static int[] Fills(string preamble) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(preamble + Tree);
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }, ref caption)!;
        return [.. graph.Boxes.Select(static box => box.Fill!.Value)];
    }

    [Fact]
    public void Depth_ColoursEachLevelAlike() {
        int[] scale = [.. DiagramTheme.Classic.Scale.Select(static color => color.Rgb)];
        // Root, Design, Model, Build, Tests, Unit: depth 1 takes cScale1, depth 2 cScale2, depth 3 cScale3.
        Assert.Equal([DiagramTheme.Classic.Git[0].Rgb, scale[1], scale[2], scale[1], scale[2], scale[3]],
            Fills("---\nconfig:\n  mindmap:\n    colorBy: depth\n---\n"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%%{init: {\"mindmap\": {\"colorBy\": \"branch\"}}}%%\n")]
    [InlineData("%%{init: {\"mindmap\": {\"colorBy\": \"other\"}}}%%\n")]
    public void Branch_IsTheDefaultAndAnyOtherString(string preamble) {
        int[] scale = [.. DiagramTheme.Classic.Scale.Select(static color => color.Rgb)];
        Assert.Equal([DiagramTheme.Classic.Git[0].Rgb, scale[1], scale[1], scale[2], scale[2], scale[2]], Fills(preamble));
    }

    [Theory]
    [InlineData("theme: base\n  themeVariables:\n    git0: '#374151'", 0x374151, 0xffffff)]
    [InlineData("theme: neutral", 0xb4b4b4, -1)]
    [InlineData("theme: forest", 0x9bc834, -1)]
    [InlineData("theme: base", 0xffcb5d, -1)]
    public void Root_FillsGit0InTheFilledLook(string config, int fill, int text) {
        // Mermaid 13 (diagram-mindmap paint.ts, the classic rules): the root fills git0, an author's too (mindmap.md's
        // colorBy example sets #374151), with text that reads on it.
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  " + config + "\n---\n" + Tree);
        var options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string? caption = null;
        PixelGraph graph = MindmapLayout.Arrange(document, options, ref caption)!;
        Assert.Equal(fill, graph.Boxes[0].Fill!.Value);
        if (text >= 0)
            Assert.Equal(text, graph.Boxes[0].Style.Color.Rgb);
    }
}
