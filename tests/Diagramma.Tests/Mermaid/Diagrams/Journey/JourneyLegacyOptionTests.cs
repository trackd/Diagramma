using System.Security.Cryptography;
using System.Xml.Linq;
using Diagramma.Tests.Mermaid.Parsing.Configuration;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyLegacyOptionTests {
    private const string Body = "journey\ntitle Working day\nsection Work<br/>Morning\nPlan<br/>Review: 5: User\nBuild: 2: Reviewer\nsection Rest\nRelax: 4: User";
    private static string Init(string settings, string body = Body) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + body;
    private static (PixelScene Scene, string Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        return (scene, FlatSvg.EncodeToString(scene, new RasterOptions()), document);
    }
    private static byte[] RasterHash(PixelScene scene) {
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        return SHA256.HashData(raster.Pixels.Span);
    }

    public static TheoryData<bool, string> Backends() {
        var cases = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string backend in new[] { "old", "fo", "tspan" })
                cases.Add(modern, backend);
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Backends))]
    public void LegacyDomSelectors_KeepMeasuredTextAndLineBreaksAcrossOutputs(bool modern, string backend) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, Body, modern);
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, Init("\"textPlacement\":\"" + backend + "\""), modern);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(RasterHash(baseline.Scene), RasterHash(actual.Scene));
        var svg = XDocument.Parse(actual.Svg);
        foreach (string value in new[] { "Work", "Morning", "Plan", "Review", "Build", "Relax", "User", "Reviewer" })
            Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
        Assert.DoesNotContain(svg.Descendants(), element => element.Name.LocalName == "foreignObject");
        Assert.Contains(actual.Scene.Parts, part => part.Text.Contains("Plan", StringComparison.Ordinal) && part.Text.Contains("Review", StringComparison.Ordinal));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("42")]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("\"unknown\"")]
    public void BackendSelectors_DoNotDiscardDiagramContentForNonStringValues(string value) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, Body, true);
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, Init("\"textPlacement\":" + value), true);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(baseline.Scene.Parts.Select(part => part.Text), actual.Scene.Parts.Select(part => part.Text));
        Assert.False(actual.Document.HasErrors);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(Backends))]
    public void LegacyDomSelectors_DoNotDisableAuthoredTaskTypography(bool modern, string backend) {
        using var context = new MermaidParserContext();
        const string typography = "\"taskFontSize\":24,\"taskFontFamily\":\"monospace\"";
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, Init(typography), modern);
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, Init(typography + ",\"textPlacement\":\"" + backend + "\""), modern);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(RasterHash(baseline.Scene), RasterHash(actual.Scene));
        var svg = XDocument.Parse(actual.Svg);
        foreach (string value in new[] { "Work", "Morning", "Plan", "Review" }) {
            XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
            Assert.Equal("24", (string?)label.Attribute("font-size"));
            Assert.Equal(LabelFont.MonospaceFamily, (string?)label.Attribute("font-family"));
        }
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void BackendSelectorMerge_DoesNotChangeTaskDataOrSource(string newline) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, Body, true);
        string source = ("---\nconfig:\n  journey:\n    textPlacement: old\n---\n" + Init("\"textPlacement\":null")).Replace("\n", newline, StringComparison.Ordinal);
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, source, true);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(baseline.Scene.Parts.Select(part => part.Text), actual.Scene.Parts.Select(part => part.Text));
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, string> Margins() {
        var cases = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string margin in new[] { "0", "90", "10000", "-1", "\"invalid\"" })
                cases.Add(modern, margin);
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(Margins))]
    public void InertBoxMargin_DoesNotMoveTasksSectionsOrScoreGeometry(bool modern, string value) {
        using var context = new MermaidParserContext();
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, Body, modern);
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, Init("\"boxMargin\":" + value), modern);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(baseline.Scene.Parts.Select(part => part.Text), actual.Scene.Parts.Select(part => part.Text));
        Assert.Equal(RasterHash(baseline.Scene), RasterHash(actual.Scene));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(false, 3)]
    [InlineData(false, 9)]
    [InlineData(true, 1)]
    [InlineData(true, 3)]
    [InlineData(true, 9)]
    public void LegacySourceFills_DoNotOverrideThemeSlotsOrChangeSectionOrder(bool modern, int count) {
        using var context = new MermaidParserContext();
        string body = "journey\n" + string.Join('\n', Enumerable.Range(0, 9).Select(index => $"section Section {index}\nTask {index}: 3: User"));
        (PixelScene Scene, string Svg, MermaidDocument Document) baseline = Render(context, body, modern);
        string palette = string.Join(',', Enumerable.Repeat("\"#123456\"", count));
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, Init("\"sectionFills\":[" + palette + "]", body), modern);
        Assert.Equal(baseline.Svg, actual.Svg);
        Assert.Equal(baseline.Scene.Parts.Select(part => part.Text), actual.Scene.Parts.Select(part => part.Text));
        Assert.DoesNotContain("#123456", actual.Svg, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(actual.Document.Diagnostics.ToArray().WithoutConfigKeys());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThemeFillRoles_KeepPrecedenceOverTheUnusedLegacyPalette(bool modern) {
        using var context = new MermaidParserContext();
        const string source = "%%{init:{\"themeVariables\":{\"fillType0\":\"#123456\"},\"journey\":{\"sectionFills\":[\"#abcdef\"]}}}%%\njourney\nsection Work\nPlan: 5: User";
        (PixelScene Scene, string Svg, MermaidDocument Document) actual = Render(context, source, modern);
        var svg = XDocument.Parse(actual.Svg);
        Assert.Equal(2, svg.Descendants().Count(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#123456"));
        Assert.DoesNotContain("#abcdef", actual.Svg, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(actual.Document.Diagnostics.ToArray().WithoutConfigKeys());
    }
}
