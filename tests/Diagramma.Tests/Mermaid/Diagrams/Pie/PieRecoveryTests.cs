using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

public sealed class PieRecoveryTests {
    [Theory]
    [InlineData("\"Bad\": 1e2")]
    [InlineData("\"Bad\": 01")]
    [InlineData("\"Bad\": 1; \"Other\": 2")]
    public void InvalidStatements_DoNotCommitPartialNumbersOrConsumeTheFollowingSlice(string invalid) {
        string source = "pie\n" + invalid + "\n\"Recovered\": 2";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(document.HasErrors);
        var slices = new List<PieSlice>();
        foreach (PieSlice slice in document.Descendants<PieSlice>())
            slices.Add(slice);
        PieSlice recovered = Assert.Single(slices);
        Assert.Equal("Recovered", recovered.GetLabelText());
        Assert.Equal(2, recovered.Value);
        Assert.Equal("\"Recovered\": 2", document.Text(recovered.Node.Span).ToString());
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.True(diagnostic.Span.End <= source.IndexOf("\"Recovered\"", StringComparison.Ordinal));
        Assert.Empty(context.ParseReused("pie\n\"Fresh\": 1").Diagnostics.ToArray());
    }

    [Fact]
    public void ReusedContext_OversizedValueParsingAndSpanTraversalDoNotAllocate() {
        string source = "pie\n\"Ignored\": " + new string('9', 400) + "\n\"Visible\": 1";
        using var context = new MermaidParserContext();
        int spanLength = 0;
        void ParseAndRead() {
            MermaidDocument document = context.ParseReused(source);
            spanLength = 0;
            foreach (PieSlice slice in document.Descendants<PieSlice>())
                spanLength += slice.ValueSpan.Length;
        }
        for (int i = 0; i < 10; i++)
            ParseAndRead();
        Assert.Equal(0, Allocations.Measure(ParseAndRead));
        Assert.Equal(401, spanLength);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(context.ParseReused(source).Diagnostics.ToArray()).Severity);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OversizedOnlyValues_RenderTheCaptionWithoutInventedSlices(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie title Empty data\n\"Ignored\": " + new string('9', 400));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        IEnumerable<string> labels = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value);
        Assert.Equal(new[] { "Empty data" }, labels);
        Assert.Empty(scene.Parts);
        Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(document.Diagnostics.ToArray()).Severity);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 1, 2000);
        Assert.InRange(raster.Height, 1, 2000);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeFiniteValues_NormalizeWithoutOverflowingTheirCombinedTotal(bool modern) {
        string value = "1" + new string('0', 308);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"First\": " + value + "\n\"Second\": " + value);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        PixelScene expected = MermaidDiagram.Arrange("pie\n\"First\": 1\n\"Second\": 1", options);
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OversizedValues_WarnWithTheirOriginalSpanAndAllowAValidSameLabel(bool modern) {
        string oversized = new('9', 400);
        string source = "pie\n\"Same\": " + oversized + "\n\"Same\": 2\n\"Other\": 3";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.InvalidValue, warning.Code);
        Assert.Equal(oversized, document.Text(warning.Span).ToString());
        var slices = new List<PieSlice>();
        foreach (PieSlice slice in document.Descendants<PieSlice>())
            slices.Add(slice);
        Assert.Equal(3, slices.Count);
        Assert.True(double.IsPositiveInfinity(slices[0].Value));
        Assert.Equal(oversized, document.Text(slices[0].ValueSpan).ToString());
        Assert.Equal(new[] { 2d, 3d }, slices.Skip(1).Select(slice => slice.Value));
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        string expected = SvgEncoder.EncodeToString(MermaidDiagram.Arrange("pie\n\"Same\": 2\n\"Other\": 3", options), new RasterOptions());
        Assert.Equal(expected, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Single(document.Diagnostics.ToArray());
        Assert.Empty(context.ParseReused("pie\n\"Same\": 1").Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroValues_KeepTheirLegendWithoutDrawingSectorsOrNonfiniteCoordinates(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"First\": 0\n\"Second\": 0");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        string[] labels = XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        Assert.Contains("First", labels);
        Assert.Contains("Second", labels);
        Assert.DoesNotContain("NaN", svg);
        Assert.DoesNotContain("Infinity", svg);
        Assert.True(PieLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }, null, out PixelSceneBuilder? commands, out _));
        Assert.DoesNotContain(commands.Commands, command => command.Kind == PixelCommandKind.FillSector);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void NegativeOverflow_RemainsAnErrorAndTheNextSliceSurvives() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("pie\n\"Bad\": -" + new string('9', 400) + "\n\"Good\": 1");
        Assert.True(document.HasErrors);
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Equal(DiagnosticCode.InvalidValue, error.Code);
        var slices = new List<PieSlice>();
        foreach (PieSlice slice in document.Descendants<PieSlice>())
            slices.Add(slice);
        Assert.Equal("Good", Assert.Single(slices).Label.ToString());
    }
}
