using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid.Parsing;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyPaletteTests {
    private const string Body = "journey\ntitle Working day\nBefore: 3: First\nsection Work\nPlan: 5: First, Second\nsection Rest\nRelax: 2: Third\nsection Home\nFinish: 4: First";
    private static string Init(string settings) => "%%{init:{\"journey\":{" + settings + "}}}%%\n" + Body;
    private static (XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source, bool modern) {
        var document = context.Parse(source);
        var scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        return (XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }
    private static string TextColor(XElement svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value).Attribute("fill")!.Value;
    private static int Dots(XElement svg, string color) => svg.Descendants().Count(element => element.Name.LocalName == "circle" && (string?)element.Attribute("fill") == color);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ActorColours_MatchLegendAndTaskDotsAndCycle(bool modern) {
        using var context = new MermaidParserContext();
        var actual = Render(context, Init("\"actorColours\":[\"#123456\",\"#abcdef\"]"), modern);
        Assert.Equal(6, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SectionColours_CycleAcrossTasksAndSectionsWithoutChangingOtherText(bool modern) {
        using var context = new MermaidParserContext();
        var baseline = Render(context, Body, modern);
        var actual = Render(context, Init("\"sectionColours\":[\"#123456\",\"#abcdef\"]"), modern);
        foreach (string value in new[] { "Work", "Plan", "Home", "Finish" })
            Assert.Equal("#123456", TextColor(actual.Svg, value));
        foreach (string value in new[] { "Rest", "Relax" })
            Assert.Equal("#abcdef", TextColor(actual.Svg, value));
        foreach (string value in new[] { "Working day", "Before", "First", "Second" })
            Assert.Equal(TextColor(baseline.Svg, value), TextColor(actual.Svg, value));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidSlots_WarnAtTheirTokensAndKeepFollowingIndices(bool modern) {
        using var context = new MermaidParserContext();
        var baseline = Render(context, Body, modern);
        string source = Init("\"actorColours\":[\"#123456\",12,\"#abcdef\"],\"sectionColours\":[\"bad-color\",\"#112233\"]");
        var actual = Render(context, source, modern);
        Assert.Equal(4, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Equal(TextColor(baseline.Svg, "Work"), TextColor(actual.Svg, "Work"));
        Assert.Equal("#112233", TextColor(actual.Svg, "Rest"));
        Assert.Equal(TextColor(baseline.Svg, "Home"), TextColor(actual.Svg, "Home"));
        var diagnostics = actual.Document.Diagnostics.ToArray();
        Assert.Equal(2, diagnostics.Length);
        Assert.Contains(diagnostics, diagnostic => actual.Document.Text(diagnostic.Span).SequenceEqual("12"));
        Assert.Contains(diagnostics, diagnostic => actual.Document.Text(diagnostic.Span).SequenceEqual("\"bad-color\""));
        _ = MermaidDiagram.Arrange(actual.Document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.Equal(2, actual.Document.Diagnostics.Length);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void FlowYamlAndEscapes_DecodeColorsAndRetainTheOriginalSource(string newline) {
        using var context = new MermaidParserContext();
        string source = ("---\nconfig:\n  journey:\n    actorColours: ['#123456', '#abcdef']\n    sectionColours: [red, blue]\n---\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        var actual = Render(context, source, true);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Equal(6, Dots(actual.Svg, "#123456"));
        Assert.Equal("#ff0000", TextColor(actual.Svg, "Work"));
        Assert.Equal("#0000ff", TextColor(actual.Svg, "Rest"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        var escaped = Render(context, Init("\"actor\\u0043olours\":[\"\\u0023123456\"]"), true);
        Assert.Equal(8, Dots(escaped.Svg, "#123456"));
        Assert.Empty(escaped.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullAndEmptyLists_PreserveEarlierPalettesAfterMerge(bool modern) {
        using var context = new MermaidParserContext();
        string yaml = "---\nconfig: {journey: {actorColours: ['#123456'], sectionColours: ['#abcdef']}}\n---\n";
        var actual = Render(context, yaml + Init("\"actorColours\":null,\"sectionColours\":null"), modern);
        Assert.Equal(8, Dots(actual.Svg, "#123456"));
        Assert.Equal("#abcdef", TextColor(actual.Svg, "Plan"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
        var empty = Render(context, yaml + Init("\"actorColours\":[],\"sectionColours\":[]"), modern);
        Assert.Equal(8, Dots(empty.Svg, "#123456"));
        Assert.Equal("#abcdef", TextColor(empty.Svg, "Plan"));
        Assert.Empty(empty.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("12")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("\"red\"")]
    [InlineData("\"[red]\"")]
    public void NonLists_WarnAndKeepDefaults(string value) {
        using var context = new MermaidParserContext();
        var baseline = Render(context, Body, true);
        var actual = Render(context, Init("\"actorColours\":" + value + ",\"sectionColours\":" + value), true);
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
        Assert.Equal(2, actual.Document.Diagnostics.Length);
        Assert.All(actual.Document.Diagnostics.ToArray(), diagnostic => Assert.Equal(value, actual.Document.Text(diagnostic.Span).ToString()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("false")]
    [InlineData("null")]
    [InlineData("\"url(secret)\"")]
    public void InvalidNestedItems_KeepOneFallbackSlot(string invalid) {
        using var context = new MermaidParserContext();
        var actual = Render(context, Init("\"actorColours\":[" + invalid + ",\"#123456\"]"), true);
        Assert.Equal(2, Dots(actual.Svg, "#123456"));
        var diagnostic = Assert.Single(actual.Document.Diagnostics.ToArray());
        Assert.Equal(invalid, actual.Document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PaletteMerge_UnionsValuesInSourceOrderAndDeduplicatesDecodedStrings(bool modern) {
        using var context = new MermaidParserContext();
        string yaml = "---\nconfig: {journey: {actorColours: ['#123456'], sectionColours: ['#abcdef']}}\n---\n";
        var actual = Render(context, yaml + Init("\"actorColours\":[\"\\u0023123456\",\"#112233\"],\"sectionColours\":[\"#334455\"]"), modern);
        Assert.Equal(6, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#112233"));
        Assert.Equal("#abcdef", TextColor(actual.Svg, "Plan"));
        Assert.Equal("#334455", TextColor(actual.Svg, "Relax"));
        Assert.Equal("#abcdef", TextColor(actual.Svg, "Finish"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("12")]
    [InlineData("\"[red]\"")]
    public void ScalarOverride_DiscardsEarlierListAndWarnsOnlyForTheEffectiveValue(string value) {
        using var context = new MermaidParserContext();
        string yaml = "---\nconfig: {journey: {actorColours: ['bad-color']}}\n---\n";
        var actual = Render(context, yaml + Init("\"actorColours\":" + value), true);
        Assert.Equal(value, actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString());
        var baseline = Render(context, Body, true);
        Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
    }

    [Fact]
    public void LaterLists_ReplaceAScalarWithoutRestoringDiscardedColors() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig: {journey: {actorColours: ['#abcdef']}}\n---\n"
            + "%%{init:{\"journey\":{\"actorColours\":12}}}%%\n" + Init("\"actorColours\":[\"#123456\"]");
        var actual = Render(context, source, true);
        Assert.Equal(8, Dots(actual.Svg, "#123456"));
        Assert.Equal(0, Dots(actual.Svg, "#abcdef"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(65)]
    public void PaletteBounds_AcceptTheLimitAndRejectOverflowAsOneSetting(int count) {
        using var context = new MermaidParserContext();
        string list = "[" + string.Join(',', Enumerable.Repeat("\"#123456\"", count)) + "]";
        var actual = Render(context, Init("\"actorColours\":" + list), true);
        if (count is > 0 and <= 64) {
            Assert.Equal(8, Dots(actual.Svg, "#123456"));
            Assert.Empty(actual.Document.Diagnostics.ToArray());
        }
        else {
            if (count == 0)
                Assert.Empty(actual.Document.Diagnostics.ToArray());
            else
                Assert.Equal(list, actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString());
            var baseline = Render(context, Body, true);
            Assert.Equal(baseline.Svg.ToString(), actual.Svg.ToString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AlphaColors_AgreeInSvgAndCpuPixels(bool modern) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("\"actorColours\":[\"rgba(255, 0, 0, 0.5)\"]"));
        var scene = MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.NotNull(scene);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal(8, Dots(svg, "#ff7f7f"));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool found = false;
        var pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            found |= pixels[i] == 255 && pixels[i + 1] == 127 && pixels[i + 2] == 127 && pixels[i + 3] == 255;
        Assert.True(found);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void PaletteSlotWrites_KeepOnlySourceSpansWithoutAllocating() {
        var settings = new ConfigurationNumbers.Setting[(int)ConfigurationNumbers.Key.Count];
        var span = new SourceSpan(12, 11);
        for (int i = 0; i < 10; i++)
            ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyActorColours, "[\"#123456\"]", true, span);
        Assert.Equal(0, Allocations.Measure(() => {
            for (int i = 0; i < 100; i++) {
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneyActorColours, "[\"#123456\"]", true, span);
                ConfigurationNumbers.Take(settings, ConfigurationNumbers.Key.JourneySectionColours, "[\"#abcdef\"]", true, span);
            }
        }));
        Assert.Equal(ConfigurationNumbers.Kind.Palette, settings[(int)ConfigurationNumbers.Key.JourneyActorColours].Kind);
        Assert.Equal(span, settings[(int)ConfigurationNumbers.Key.JourneySectionColours].Span);
    }
}
