using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.C4;

[Collection(SerialImaging.Name)]
public sealed class C4RelationshipOffsetTests {
    private const string Body = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nRel(a,b,\"Target\")\n";

    [Fact]
    public void EffectiveOffsetFields_PreserveSpansAndReuseWithoutAllocations() {
        const string source = Body + "UpdateRelStyle(a,b,$offsetX=\"-0x10tail\",$offsetY=\"12.5\")";
        using var context = new MermaidParserContext();
        SourceSpan x = default, y = default;
        float actualX = 0, actualY = 0;
        bool read = false;
        void Read() {
            MermaidDocument document = context.ParseReused(source);
            int row = 1;
            while (document.Row(row).Kind != SyntaxKind.C4Relationship)
                row++;
            Span<SourceSpan> fields = stackalloc SourceSpan[(int)C4Arguments.Role.Count];
            read = C4Arguments.Read(document, row, fields, out _, out _, includeStyles: true);
            x = fields[(int)C4Arguments.Role.OffsetX];
            y = fields[(int)C4Arguments.Role.OffsetY];
            actualX = C4Arguments.Offset(document, x);
            actualY = C4Arguments.Offset(document, y);
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.True(read);
        Assert.Equal(-16, actualX);
        Assert.Equal(12, actualY);
        MermaidDocument parsed = context.ParseReused(source);
        Assert.Equal("\"-0x10tail\"", parsed.Text(x).ToString());
        Assert.Equal("\"12.5\"", parsed.Text(y).ToString());
        Assert.Empty(parsed.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Offsets_MoveOnlyLabelTextAndPreserveAuthoredRoutes(bool modern) {
        using var baselineContext = new MermaidParserContext();
        using var actualContext = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(baselineContext, Body, modern);
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(actualContext, Body + "UpdateRelStyle(a,b,$offsetX=\"20\",$offsetY=\"15\")", modern);
        GeometryLabel before = Assert.Single(baseline.Builder.Labels, label => label.Value == "Target");
        GeometryLabel after = Assert.Single(actual.Builder.Labels, label => label.Value == "Target");
        // The label slides 10 px back along its line, clear of the arrowhead, as in Mermaid 13.
        Assert.Equal(10, after.X - before.X, 3);
        Assert.Equal(15, after.Y - before.Y, 3);
        Assert.Equal(baseline.Graph.Graph.Route(0).ToArray(), actual.Graph.Graph.Route(0).ToArray());
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("20.9px", 20)]
    [InlineData("-15tail", -15)]
    [InlineData("+0x10", 16)]
    [InlineData("0b10", 0)]
    [InlineData("\ufeff -0Xfpx", -15)]
    [InlineData("\u200720", 20)]
    [InlineData("999999999999999999999999", 2000)]
    [InlineData("-999999999999999999999999", -2000)]
    public void OffsetValues_UseBoundedIntegerPrefixes(string value, float expected) {
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Body + "UpdateRelStyle(a,b,$offsetY=\"" + value + "\")", true);
        GeometryLabel target = Assert.Single(actual.Builder.Labels, label => label.Value == "Target");
        GeometryLabel node = Assert.Single(actual.Builder.Labels, label => label.Value == "A");
        using var baselineContext = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(baselineContext, Body, true);
        GeometryLabel before = Assert.Single(baseline.Builder.Labels, label => label.Value == "Target");
        GeometryLabel oldNode = Assert.Single(baseline.Builder.Labels, label => label.Value == "A");
        Assert.Equal(expected, target.Y - node.Y - (before.Y - oldNode.Y), 3);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("")]
    [InlineData("0x")]
    [InlineData("\u008520")]
    public void InvalidFinalOffset_ResetsAndReportsItsOriginalSpan(string value) {
        using var context = new MermaidParserContext();
        string reset = value.Length == 0 ? "UpdateRelStyle(a,b,\"\",\"\",\"\")" : "UpdateRelStyle(a,b,$offsetX=\"" + value + "\")";
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, Body + "UpdateRelStyle(a,b,$offsetX=\"20\")\n" + reset, true);
        Diagnostic warning = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, actual.Document.Text(warning.Span).ToString());
        using var baselineContext = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(baselineContext, Body, true);
        Assert.Equal(Assert.Single(baseline.Builder.Labels, label => label.Value == "Target").X,
            Assert.Single(actual.Builder.Labels, label => label.Value == "Target").X);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EffectiveOffsets_RespectEarlierAuthoredPairsAndIndependentZeroReset(bool modern) {
        const string source = "C4Context\nSystem(a,\"A\")\nSystem(b,\"B\")\nUpdateRelStyle(a,b,$offsetX=\"99\")\nRel_Back(a,b,\"Earlier\",$offsetY=\"15\")\nUpdateRelStyle(a,b,$offsetX=\"20\")\nUpdateRelStyle(b,a,$offsetX=\"88\")\nRel_Back(a,b,\"Later\")\nUpdateRelStyle(a,b,$offsetY=\"0\")";
        using var context = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) actual = Draw(context, source, modern);
        using var baselineContext = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) baseline = Draw(baselineContext, source.Replace("$offsetX=\"20\"", "$offsetX=\"0\""), modern);
        foreach (string value in new[] { "Earlier", "Later" }) {
            GeometryLabel before = Assert.Single(baseline.Builder.Labels, label => label.Value == value);
            GeometryLabel after = Assert.Single(actual.Builder.Labels, label => label.Value == value);
            // The label slides 10 px back along its line, clear of the arrowhead, as in Mermaid 13.
            Assert.Equal(value == "Earlier" ? 10 : 0, after.X - before.X, 3);
            Assert.Equal(before.Y, after.Y, 3);
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, -1)]
    [InlineData(true, -1)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    public void LargeSignedOffsets_ExtendSceneAndPreserveSvgCpuAndSourceParts(bool modern, int sign) {
        using var context = new MermaidParserContext();
        string source = Body + $"UpdateRelStyle(a,b,\"\",\"\",\"{sign * 350}\",\"{sign * 180}\")";
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        ScenePart part = Assert.Single(scene.Parts, item => item.Kind == ScenePartKind.Edge);
        Assert.Contains("Rel(a,b", document.Text(part.SourceSpan!.Value).ToString());
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("Target", svg);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        Assert.Empty(document.Diagnostics.ToArray());
        (int Width, int Height) pixelSize = scene.GetSize();
        foreach (SceneArea area in scene.PartAreas) {
            Assert.InRange(area.Min.X, 0, pixelSize.Width);
            Assert.InRange(area.Min.Y, 0, pixelSize.Height);
            Assert.InRange(area.Max.X, 0, pixelSize.Width);
            Assert.InRange(area.Max.Y, 0, pixelSize.Height);
        }
        int edgeIndex = scene.Parts.ToList().IndexOf(part);
        SceneArea labelArea = Assert.Single(scene.PartAreas.ToArray(), area => area.Part == edgeIndex && area.Points is null && !area.Line);
        Assert.Equal(edgeIndex, scene.HitTest((labelArea.Min + labelArea.Max) / 2));
        using var boundsContext = new MermaidParserContext();
        (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) drawn = Draw(boundsContext, source, modern);
        GeometryLabel target = Assert.Single(drawn.Builder.Labels, label => label.Value == "Target");
        Vector2 size = drawn.Graph.Draw(new PixelSceneBuilder(), null);
        Assert.InRange(target.X, 0, size.X);
        Assert.InRange(target.Y, 0, size.Y);
    }

    private static (PixelGraph Graph, PixelSceneBuilder Builder, MermaidDocument Document) Draw(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        string? title = null;
        PixelGraph graph = Assert.IsType<PixelGraph>(C4Layout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, ref title));
        var builder = new PixelSceneBuilder();
        graph.Draw(builder, title, keep: true);
        return (graph, builder, document);
    }
}
