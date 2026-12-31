using System.Numerics;
using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialImaging.Name)]
public sealed class ZenUmlDenseLayoutTests {
    [Theory]
    [InlineData(false, 5, 300)]
    [InlineData(true, 5, 300)]
    [InlineData(false, 10, 600)]
    [InlineData(true, 10, 600)]
    public void NarrowImplicitColumns_ReclaimUnusedMinimumWidthAndGapWithoutShrinkingFonts(bool modern, int count, int width) {
        string source = Source(count);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(ZenUmlPixelLayout.Arrange(document, options, null, out PixelSceneBuilder? drawing, out Vector2 size));
        Assert.True(MathF.Min(1, width / size.X) >= 0.8125f, "Implicit minima must leave the ordinary fitted labels readable.");
        ZenUmlFonts.AreWhole(drawing.Labels, modern);
        Assert.Equal(count - 1, drawing.Labels.Count(label => label.Value == "Read"));
        PixelScene scene = drawing.Build(size.X, size.Y, theme: options.DefaultTheme);
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        Assert.Equal(count, nodes.Length);
        for (int i = 0; i < nodes.Length; i++) {
            (Vector2 min, Vector2 max) = scene.PartBounds(nodes[i].index);
            Assert.Equal("P" + i, nodes[i].part.Id);
            Assert.InRange(max.X - min.X, 50, 95);
            Assert.Equal(nodes[i].index, scene.HitTest((min + max) / 2, 0));
            if (i > 0) {
                (Vector2 _, Vector2 previous) = scene.PartBounds(nodes[i - 1].index);
                Assert.True(min.X - previous.X >= 4);
            }
        }
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(count - 1, edges.Length);
        for (int i = 0; i < edges.Length; i++) {
            Assert.Equal("P" + i, scene.Parts[edges[i].From].Id);
            Assert.Equal("P" + (i + 1), scene.Parts[edges[i].To].Id);
            Assert.Equal("Read", edges[i].Text);
            SourceSpan span = Assert.IsType<SourceSpan>(edges[i].SourceSpan);
            Assert.Equal("P" + i + "->P" + (i + 1) + ": Read", document.Text(span).ToString());
        }
        _ = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void ExplicitWidthsAndActorMargins_RemainLowerBoundsInNarrowHosts() {
        string source = "%%{init: {'zenuml':{'actorMargin':75}}}%%\n" + Source(5).Replace("P0\n", "P0 160\n", StringComparison.Ordinal);
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Width = 300 }));
        (ScenePart part, int index)[] nodes = scene.Parts.Select((part, index) => (part, index)).Where(item => item.part.Kind == ScenePartKind.Node).ToArray();
        (Vector2 firstMin, Vector2 firstMax) = scene.PartBounds(nodes[0].index);
        Assert.True(firstMax.X - firstMin.X >= 160);
        for (int i = 1; i < nodes.Length; i++) {
            (Vector2 _, Vector2 previous) = scene.PartBounds(nodes[i - 1].index);
            (Vector2 min, Vector2 _) = scene.PartBounds(nodes[i].index);
            Assert.True(min.X - previous.X >= 75);
        }
    }

    [Fact]
    public void UnconstrainedAndGenerousHosts_RetainIntrinsicPresentation() {
        string source = Source(5);
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        PixelScene generous = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Width = 2000 }));
        Assert.Equal(SvgEncoder.EncodeToString(natural, new RasterOptions()), SvgEncoder.EncodeToString(generous, new RasterOptions()));
    }

    private static string Source(int count) => "zenuml\n" + string.Join('\n', Enumerable.Range(0, count).Select(i => "P" + i))
        + "\n" + string.Join('\n', Enumerable.Range(0, count - 1).Select(i => "P" + i + "->P" + (i + 1) + ": Read"));
}
