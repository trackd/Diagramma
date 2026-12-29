using Diagramma.Layout.Pixels;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4BetaMinimaTests {
    [Theory]
    [InlineData(false, 50)]
    [InlineData(false, 200)]
    [InlineData(true, 50)]
    [InlineData(true, 200)]
    public void Compaction_HalvesTheHostsSpacingAndKeepsReadableRoleFonts(bool modern, int spacing) {
        const string source = "c4-beta\nlegend off\nperson a \"Customer\"\nperson b \"Operator\"\ncontainer c \"API\"\na --> c : \"Uses\"\nb --> c : \"Manages\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300, NodeSpacing = spacing };
        string? title = null;
        var graph = Assert.IsType<PixelGraph>(C4BetaLowering.Arrange(document, options, ref title));
        var first = graph.Graph.Items[0];
        var second = graph.Graph.Items[1];
        float gap = MathF.Max(second.Left - first.Right, first.Left - second.Right);
        // As in every layered type: half the gap on a page too narrow, and no less.
        Assert.True(gap >= (spacing / 2f) - 0.1f, $"The gap is {gap}.");
        Assert.Equal(14, graph.Boxes[0].Text.Font.Size);
        Assert.Equal(14, graph.Boxes[1].Text.Font.Size);
        Assert.Single(graph.Boxes[0].Text.Lines.ToArray());
        Assert.Single(graph.Boxes[1].Text.Lines.ToArray());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnhintedAndAlreadyFittingCards_RetainTheirOriginalGeometry(bool modern) {
        const string source = "c4-beta\nlegend off\nperson a \"Customer\"\nperson b \"Operator\"\ncontainer c \"API\"\na --> c : \"Uses\"\nb --> c : \"Manages\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var natural = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };
        var first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, natural));
        foreach (int width in new[] { 600, 1600 }) {
            var other = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, natural with { AvailableWidth = width }));
            Assert.Equal(SvgEncoder.EncodeToString(first, new RasterOptions()), SvgEncoder.EncodeToString(other, new RasterOptions()));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactedPeople_KeepWholePartsSvgCpuGlyphsAndOriginalHitRanges(bool modern) {
        const string source = "c4-beta\nlegend off\nperson a \"Customer\"\nperson b \"Operator\"\ncontainer c \"API\"\na --> c : \"Uses\"\nb --> c : \"Manages\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 };
        Assert.True(C4BetaLowering.Lower(document, options, null, out var drawing, out var size));
        var scene = drawing.Build(size.X, size.Y);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        foreach (string value in new[] { "Customer", "Operator", "API", "Uses", "Manages" })
            Assert.Contains(">" + value + "</text>", svg);
        for (int i = 0; i < scene.Parts.Count; i++) {
            var (min, max) = scene.PartBounds(i);
            Assert.True(min.X >= 0 && min.Y >= 0 && max.X <= size.X + 0.1f && max.Y <= size.Y + 0.1f);
        }
        foreach ((string text, string id, string declaration) in new[] { ("Customer", "a", "person a \"Customer\""), ("Operator", "b", "person b \"Operator\"") }) {
            var label = Assert.Single(drawing.Labels, label => label.Value == text);
            int hit = scene.HitTest(new(label.Left + label.Width / 2, label.Y), 0);
            Assert.InRange(hit, 0, scene.Parts.Count - 1);
            Assert.Equal(id, scene.Parts[hit].Id);
            var span = Assert.IsType<SourceSpan>(scene.Parts[hit].SourceSpan);
            Assert.Equal(declaration, source.Substring(span.Start, span.Length));
        }
        var noText = new PixelScene(drawing.Commands.Where(command => command.Kind != PixelCommandKind.Label).ToArray(), drawing.Points.ToArray(), [], size.X, size.Y);
        var shapes = new RgbaRaster();
        var glyphs = new RgbaRaster();
        noText.Rasterize(shapes);
        scene.Rasterize(glyphs, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(shapes.Width, glyphs.Width);
        Assert.Equal(shapes.Height, glyphs.Height);
        Assert.False(shapes.Pixels.Span.SequenceEqual(glyphs.Pixels.Span));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(false, "BT")]
    [InlineData(false, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "TB")]
    [InlineData(true, "BT")]
    [InlineData(true, "LR")]
    [InlineData(true, "RL")]
    public void ParallelPeople_KeepReadableFontsAndMeaningAtNarrowWidths(bool modern, string direction) {
        string source = "c4-beta\nlegend off\ndirection " + direction + "\nperson customer \"Customer\"\nperson operator \"Operator\"\ncontainer api \"API\"\ncustomer --> api : \"Uses\"\noperator --> api : \"Manages\"";
        using var context = new MermaidParserContext();
        var document = context.Parse(source);
        var options = new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic, AvailableWidth = 300 };
        Assert.True(C4BetaLowering.Lower(document, options, null, out var drawing, out var size));
        Assert.True(size.X <= 301, $"Measured heads, text and label reserves should fit 301 px; actual {size.X}.");
        var scene = drawing.Build(size.X, size.Y);
        Assert.Equal(5, scene.Parts.Count);
        Assert.Equal(new[] { "Customer\n[Person]", "Operator\n[Person]", "API\n[Container]", "Uses", "Manages" }, scene.Parts.Select(part => part.Text));
        string? title = null;
        var graph = Assert.IsType<PixelGraph>(C4BetaLowering.Arrange(document, options, ref title));
        var api = graph.Graph.Items[2].Center;
        foreach (int i in new[] { 0, 1 }) {
            var person = graph.Graph.Items[i];
            Assert.True(person.Width >= 99.36f, "The person head's diameter remains a geometric minimum.");
            Assert.True(direction == "BT" ? person.Center.Y > api.Y : person.Center.Y < api.Y);
            Assert.Equal(14, graph.Boxes[i].Text.Font.Size);
            Assert.Single(graph.Boxes[i].Text.Lines.ToArray());
            Assert.True(person.Width >= graph.Boxes[i].LabelSize.X + options.Padding * 4 - 0.1f);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
