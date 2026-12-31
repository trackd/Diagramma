using System.Globalization;
using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyTaskTypographyTests {
    private const string Body = "journey\ntitle Working day\nsection Work\nPlan: 5: User\nBuild: 2: Reviewer";
    private static string Init(string settings, string body = Body) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + body;
    private static (PixelScene Scene, XElement Svg) Render(string source, bool modern, float size = 16) {
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Font = new LabelFont { Size = size } });
        Assert.NotNull(scene);
        return (scene, XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!);
    }
    private static XElement Text(XElement svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
    private static float Number(XElement element, string key) => float.Parse(element.Attribute(key)!.Value, CultureInfo.InvariantCulture);
    private static XElement[] Boxes(XElement svg) => svg.Descendants().Where(element => element.Name.LocalName == "rect" && element.Attribute("fill") is { Value: not "none" } && (string?)element.Attribute("width") != "100%").ToArray();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TaskSize_ChangesTasksAndSectionsButKeepsLegendAndTitleFonts(bool modern) {
        (PixelScene Scene, XElement Svg) baseline = Render(Body, modern);
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"taskFontSize\":40"), modern);
        foreach (string value in new[] { "Work", "Plan", "Build" })
            Assert.Equal(40, Number(Text(actual.Svg, value), "font-size"));
        foreach (string value in new[] { "Working day", "User", "Reviewer" })
            Assert.Equal(Number(Text(baseline.Svg, value), "font-size"), Number(Text(actual.Svg, value), "font-size"));
        Assert.Equal(baseline.Scene.Parts.Select(part => part.Text), actual.Scene.Parts.Select(part => part.Text));
        XElement card = Boxes(actual.Svg)[1];
        int hit = actual.Scene.HitTest(new Vector2(Number(card, "x") + (Number(card, "width") / 2), Number(card, "y") + (Number(card, "height") / 2)));
        Assert.True(hit >= 0);
        Assert.Equal("Plan: 5 (User)", actual.Scene.Parts[hit].Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelativeTaskSizes_UseTheLegendFontAsBasis(bool modern) {
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"taskFontSize\":\"2em\""), modern, 24);
        Assert.Equal(Number(Text(actual.Svg, "User"), "font-size") * 2, Number(Text(actual.Svg, "Plan"), "font-size"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeTaskFont_GrowsCardsAndKeepsActivityAndFacesClear(bool modern) {
        (PixelScene Scene, XElement Svg) actual = Render(Init("\"taskFontSize\":64"), modern);
        XElement[] boxes = Boxes(actual.Svg);
        // A 64 px task name is one 1.15 em line, 73.6 tall: Mermaid 13 grows the box to it (diagram-journey layout/layout.ts, max(height, text.height)).
        Assert.All(boxes, box => Assert.True(Number(box, "height") >= 73.5f));
        Assert.True(Number(boxes[1], "y") >= Number(boxes[0], "y") + Number(boxes[0], "height"));
        XElement axis = actual.Svg.Descendants().Last(element => element.Name.LocalName == "line");
        Assert.True(Number(axis, "y1") > Number(boxes[1], "y") + Number(boxes[1], "height"));
        XElement[] faces = actual.Svg.Descendants().Where(element => element.Name.LocalName == "circle" && (string?)element.Attribute("fill") is "#fff8dc" or "#54a24b" or "#e45756").ToArray();
        Assert.Equal(2, faces.Length);
        float cardBottom = boxes.Skip(1).Max(box => Number(box, "y") + Number(box, "height"));
        Assert.All(faces, face => Assert.True(Number(face, "cy") - Number(face, "r") > cardBottom));
        var raster = new RgbaRaster();
        actual.Scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.InRange(raster.Width, 1, 8192);
        Assert.InRange(raster.Height, 1, 8192);
        bool ink = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 4; i < pixels.Length && !ink; i += 4)
            ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
        Assert.True(ink);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("257")]
    [InlineData("{}")]
    [InlineData("\"100em\"")]
    public void InvalidTaskSize_WarnsAtItsSourceAndRetainsFallback(string value) {
        using var context = new MermaidParserContext();
        string source = Init("\"taskFontSize\":" + value);
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(JourneyConfiguration.JourneyGeometry(document).TaskFontSize);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
    }

    [Theory]
    [InlineData("4e1", 40)]
    [InlineData("\"30pt\"", 40)]
    [InlineData("\"2rem\"", 32)]
    [InlineData("\"150%\"", 30)]
    public void TaskSizeUnits_ResolveWithoutChangingOtherRoles(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"taskFontSize\":" + value + ",\"titleFontSize\":48"));
        JourneyConfiguration.JourneyMetrics metrics = JourneyConfiguration.JourneyGeometry(document, 20);
        Assert.Equal(expected, metrics.TaskFontSize);
        Assert.Equal(48, metrics.TitleFontSize);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void TaskSizeMerge_NullPreservesFrontMatterAndAuthoredSource(string newline) {
        string source = ("---\nconfig:\n  journey:\n    taskFontSize: '2em'\n---\n" + Init("\"taskFontSize\":null,\"titleFontSize\":48")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        JourneyConfiguration.JourneyMetrics metrics = JourneyConfiguration.JourneyGeometry(document, 20);
        Assert.Equal(40, metrics.TaskFontSize);
        Assert.Equal(48, metrics.TitleFontSize);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedTaskSize_ParsesWithoutAllocating() {
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++)
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTaskFontSize, "2em", true, default);
        long allocated = Allocations.Measure(() => {
            for (int i = 0; i < 100; i++)
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTaskFontSize, "2em", true, default);
        });
        Assert.Equal(0, allocated);
        Assert.Equal(ConfigurationFontSize.Unit.Em, settings[(int)ConfigurationNumbers.Key.JourneyTaskFontSize].Font.Units);
    }
}
