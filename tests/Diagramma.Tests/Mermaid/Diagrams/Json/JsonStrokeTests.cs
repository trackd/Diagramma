using System.Numerics;
using System.Xml.Linq;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonStrokeTests {
    private static string Source(bool yaml, string styles) => yaml
        ? "yaml\n" + styles + "\nchild:\n  first: 1\n  nested: {leaf: 42}"
        : "json\n{\"child\":{\"first\":1,\"nested\":{\"leaf\":42}}}\n" + styles;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FractionalWidthsAndStrokeOpacity_ReachOutlinesAndBandsWithoutFadingTextOrPorts(bool yaml) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(yaml, "style child stroke:#123456,stroke-width:1.25px,stroke-opacity:50%\nstyle child.first stroke:#654321,stroke-width:2.75,stroke-opacity:0.25,stroke-dasharray:6 4"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand outline = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456));
        Assert.Equal(1.25f * PixelScene.LinePixel, outline.Width);
        Assert.Equal(128, outline.Ink.Alpha);
        PixelCommand band = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x654321));
        Assert.Equal(2.75f * PixelScene.LinePixel, band.Width);
        Assert.Equal(64, band.Ink.Alpha);
        Assert.Equal((6f, 4f), band.Pattern);
        Assert.All(builder.Labels, l => Assert.True(l.Color.IsOpaque));
        Assert.All(builder.Commands.Where(c => c.Kind is PixelCommandKind.StrokeLine or PixelCommandKind.StrokePolyline or PixelCommandKind.StrokeEllipse), c => Assert.Equal(255, c.Ink.Alpha));
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeEllipse && c.Ink.Rgb == 0x123456));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), e => (string?)e.Attribute("stroke") == "#123456" && (string?)e.Attribute("stroke-width") == "1.25" && e.Attribute("stroke-opacity") is not null);
    }

    [Fact]
    public void StrokeCascade_DefaultClassAndDirectPrecedenceRemainIndependent() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(false, "classDef default stroke-width:0.5,stroke-opacity:80%\nclassDef heavy stroke-width:7,stroke-opacity:10%\nstyle child stroke:#123456,stroke-width:0.75\nclass child heavy\nstyle child stroke-opacity:0.6"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand[] outlines = builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle).ToArray();
        Assert.Equal(3, outlines.Length);
        Assert.Equal(2, outlines.Count(c => c.Width == 0.5f * PixelScene.LinePixel && c.Ink.Alpha == 204));
        PixelCommand child = Assert.Single(outlines.Where(c => c.Ink.Rgb == 0x123456));
        Assert.Equal(0.75f * PixelScene.LinePixel, child.Width);
        Assert.Equal(153, child.Ink.Alpha);
    }

    /// <summary>Mermaid 13 drops an opacity below 0, in JSON as in every other type.</summary>
    [Fact]
    public void NegativeStrokeOpacity_IsReportedAndKeepsTheOutline() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(false, "style child stroke:#123456,stroke-opacity:-1"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.NotEmpty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456 && c.Ink.Alpha == 255);
    }

    [Theory]
    [InlineData("stroke-width:0")]
    [InlineData("stroke-opacity:0")]
    public void HiddenOutlines_KeepReadableRowsConnectionsAndPortMarkers(string hidden) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(false, "style child stroke:#123456," + hidden));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.DoesNotContain(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456);
        Assert.Contains(builder.Labels, l => l.Value == "42");
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeEllipse && c.Ink.Rgb == 0x123456 && c.Ink.Alpha == 255);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokePolyline && c.Ink.Alpha == 255);
    }

    [Fact]
    public void RowOpacityAlone_DoesNotIntroduceANewBandOutline() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(false, "style child.first stroke-opacity:0.5"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(3, builder.Commands.Count(c => c.Kind == PixelCommandKind.StrokeRectangle));
        Assert.All(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle), c => Assert.Equal(255, c.Ink.Alpha));
    }

    [Theory]
    [InlineData("stroke-width:-1")]
    [InlineData("stroke-width:65")]
    [InlineData("stroke-width:calc(2px)")]
    [InlineData("stroke-opacity:NaN")]
    [InlineData("stroke-opacity:var(--fade)")]
    public void InvalidStrokeValues_WarnAtTheirOriginalSpanAndPreserveValidDeclarations(string invalid) {
        using var context = new MermaidParserContext();
        string source = Source(false, "style child stroke:#123456,stroke-width:1.5,stroke-opacity:0.5," + invalid);
        MermaidDocument document = context.ParseReused(source);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out _));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(invalid, document.Text(warning.Span).ToString());
        PixelCommand border = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456));
        Assert.Equal(1.5f * PixelScene.LinePixel, border.Width);
        Assert.Equal(128, border.Ink.Alpha);
        Assert.Equal(source, document.SourceText.ToString());
    }

    [Fact]
    public void WideOutlines_ExpandTheCanvasAndKeepBandStrokesInsideTheirRows() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(false, "style child stroke:#123456,stroke-width:64\nstyle child.first stroke:#654321,stroke-width:64"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        PixelCommand outline = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456));
        Assert.Equal(64 * PixelScene.LinePixel, outline.Width);
        Assert.True(outline.A.X - 32 >= 0 && outline.A.Y - 32 >= 0);
        Assert.True(outline.B.X + 32 <= size.X && outline.B.Y + 32 <= size.Y);
        PixelCommand band = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x654321));
        Assert.True(band.Width < 64 * PixelScene.LinePixel);
        Assert.True(band.A.Y < band.B.Y);
        Assert.True(band.A.X - (band.Width / 2) > outline.A.X);
        Assert.True(band.B.X + (band.Width / 2) < outline.B.X);
    }

    [Fact]
    public void CpuOutput_CompositesStrokeAlphaOverTheActualBackground() {
        foreach (string opacity in new[] { "1", "0.5" }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused("json\n{\"a\":1}\nclassDef default stroke:#ff0000,stroke-width:4,stroke-opacity:" + opacity);
            Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions(), null, out PixelSceneBuilder? builder, out Vector2 size));
            Assert.Empty(document.Diagnostics.ToArray());
            PixelCommand border = Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle));
            int x = (int)border.A.X - 1;
            int y = (int)((border.A.Y + border.B.Y) / 2);
            var raster = new RgbaRaster();
            builder.Build(size.X, size.Y).Rasterize(raster, new RasterOptions { Background = 0xffffff, Labels = RasterLabels.Overlay });
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4);
            Assert.Equal(255, pixel[0]);
            Assert.Equal(255, pixel[3]);
            if (opacity == "1") {
                Assert.Equal(0, pixel[1]);
                Assert.Equal(0, pixel[2]);
            }
            else {
                Assert.InRange(pixel[1], 126, 128);
                Assert.InRange(pixel[2], 126, 128);
            }
        }
    }

    /// <summary>In the SVG a rule is 1 px, a link 1.5 px, and a port's ring and a box's outline 2 px (13.0.0 layout/metrics.ts).</summary>
    [Fact]
    public void Lines_HaveMermaidsWidths() {
        var svg = XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("json\n{\"a\":1,\"b\":{\"c\":2,\"d\":3}}")), new RasterOptions()));
        Assert.Equal(["1", "1.5", "2"], svg.Descendants().Select(static e => (string?)e.Attribute("stroke-width")).OfType<string>().Distinct().Order());
    }
}
