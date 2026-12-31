using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyTitleConfigurationTests {
    private const string Body = "journey\ntitle Working day\nsection Work\nPlan: 5: User\nBuild: 2: Reviewer";
    private static string Init(string settings, string body = Body) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + body;
    private static XElement Render(string source, bool modern, float size = 16) => XDocument.Parse(FlatSvg.EncodeToString(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Font = new LabelFont { Size = size } }), new RasterOptions())).Root!;
    private static XElement Text(XElement svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
    private static float Number(XElement element, string key) => float.Parse(element.Attribute(key)!.Value, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TitleSizeAndColor_ChangeOnlyTheTitleRole(bool modern) {
        XElement baseline = Render(Body, modern);
        XElement actual = Render(Init("\"titleFontSize\":40,\"titleColor\":\"#123456\""), modern);
        Assert.Equal(40, Number(Text(actual, "Working day"), "font-size"));
        Assert.Equal("#123456", (string?)Text(actual, "Working day").Attribute("fill"));
        foreach (string value in new[] { "Work", "Plan", "User" }) {
            Assert.Equal(Text(baseline, value).Attribute("font-size")!.Value, Text(actual, value).Attribute("font-size")!.Value);
            Assert.Equal(Text(baseline, value).Attribute("fill")!.Value, Text(actual, value).Attribute("fill")!.Value);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RelativeTitleSizes_UseTheActualHostFont(bool modern) {
        XElement actual = Render(Init("\"titleFontSize\":\"2em\""), modern, 24);
        Assert.Equal(Number(Text(actual, "User"), "font-size") * 2, Number(Text(actual, "Working day"), "font-size"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LargeMultilineTitle_StaysAboveCardsAndInsideCanvas(bool modern) {
        XElement actual = Render(Init("\"titleFontSize\":80", Body.Replace("Working day", "Working day<br/>Second line", StringComparison.Ordinal)), modern);
        XElement first = Text(actual, "Working day");
        XElement last = Text(actual, "Second line");
        Assert.True(Number(first, "y") - 40 >= -0.02f);
        XElement section = actual.Descendants().First(element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") is not ("none" or null) && (string?)element.Attribute("width") != "100%");
        Assert.True(Number(last, "y") + 40 <= Number(section, "y") + 0.02f);
    }

    [Theory]
    [InlineData("40", 40)]
    [InlineData("4e1", 40)]
    [InlineData("\"30PT\"", 40)]
    [InlineData("\"2em\"", 40)]
    [InlineData("\"4ex\"", 40)]
    [InlineData("\"200%\"", 40)]
    [InlineData("\"2rem\"", 32)]
    [InlineData("\"large\"", 18)]
    public void TitleSizes_ResolveTypedUnitsWithoutChangingHostFont(string value, float expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("\"titleFontSize\":" + value));
        Assert.Equal(expected, JourneyConfiguration.JourneyGeometry(document, 20).TitleFontSize);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("titleFontSize", "0")]
    [InlineData("titleFontSize", "-1")]
    [InlineData("titleFontSize", "257")]
    [InlineData("titleFontSize", "{}")]
    [InlineData("titleColor", "12")]
    [InlineData("titleColor", "\"url(secret)\"")]
    public void InvalidTitleSettings_WarnAtTheAuthoredValueAndKeepFallback(string key, string value) {
        using var context = new MermaidParserContext();
        string source = Init("\"" + key + "\":" + value);
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(default, JourneyConfiguration.JourneyGeometry(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, warning.Code);
        Assert.Equal(value, source[warning.Span.Start..warning.Span.End]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void TitleOverrides_NullPreservesEarlierValuesAndEmptyColorResets(string newline) {
        string source = ("---\nconfig:\n  journey:\n    titleFontSize: 40\n    titleColor: '#123456'\n---\n" + Init("\"titleFontSize\":null,\"titleColor\":null")).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        JourneyConfiguration.JourneyMetrics metrics = JourneyConfiguration.JourneyGeometry(document);
        Assert.Equal(40, metrics.TitleFontSize);
        Assert.Equal(0x123456, metrics.TitleColor!.Value.Rgb);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
        MermaidDocument reset = context.ParseReused(source.Replace("\"titleColor\":null", "\"titleColor\":\"\"", StringComparison.Ordinal));
        Assert.Null(JourneyConfiguration.JourneyGeometry(reset).TitleColor);
        Assert.Empty(reset.Diagnostics.ToArray());
    }

    [Fact]
    public void TypedTitleSettings_ParseWithoutAllocating() {
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        for (int i = 0; i < 10; i++) {
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTitleFontSize, "2em", true, default);
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTitleColor, "#123456", true, default);
        }
        long bytes = Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTitleFontSize, "2em", true, default);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyTitleColor, "#123456", true, default);
            }
        });
        Assert.Equal(0, bytes);
        Assert.Equal(ConfigurationFontSize.Unit.Em, settings[(int)ConfigurationNumbers.Key.JourneyTitleFontSize].Font.Units);
        Assert.Equal(0x123456, settings[(int)ConfigurationNumbers.Key.JourneyTitleColor].Color.Rgb);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingTitle_DoesNotReserveSpaceForTitleOptions(bool modern) {
        string body = Body.Replace("title Working day\n", "", StringComparison.Ordinal);
        XElement plain = Render(body, modern);
        XElement configured = Render(Init("\"titleFontSize\":80,\"titleColor\":\"#123456\"", body), modern);
        Assert.Equal(plain.ToString(), configured.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TranslucentTitle_UsesTheBackdropAndRendersOnTheCpu(bool modern) {
        string source = Init("\"titleFontSize\":48,\"titleColor\":\"#ff000080\"");
        PixelScene scene = MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal("#ff7f7f", (string?)Text(svg, "Working day").Attribute("fill"));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool ink = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 4; i < pixels.Length && !ink; i += 4)
            ink = !pixels.Slice(i, 4).SequenceEqual(pixels[..4]);
        Assert.True(ink);
    }
}
