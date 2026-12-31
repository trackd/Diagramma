using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Journey;

[Collection(SerialImaging.Name)]
public sealed class JourneyYamlPaletteTests {
    private const string Body = "journey\ntitle Work\nsection Start\nPlan: 5: First, Second\nsection Finish\nRest: 2: Third";
    private static (XElement Svg, MermaidDocument Document) Render(MermaidParserContext context, string source) {
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        return (XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!, document);
    }
    private static int Dots(XElement svg, string color) => svg.Descendants().Count(node => node.Name.LocalName == "circle" && (string?)node.Attribute("fill") == color);
    private static string TextColor(XElement svg, string text) => Assert.Single(svg.Descendants(), node => node.Name.LocalName == "text" && node.Value == text).Attribute("fill")!.Value;

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void BlockSequences_RespectIndentationCommentsAndSiblingOptions(bool indentless, string newline) {
        using var context = new MermaidParserContext();
        string prefix = indentless ? "    " : "      ";
        string source = ("---\nconfig:\n  journey:\n    actorColours:\n" + prefix + "- '#123456' # first\n\n" + prefix + "# between\n" + prefix + "- '#abcdef'\n    sectionColours:\n" + prefix + "- red\n" + prefix + "- blue # second\n    width: 220\n---\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(4, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Equal("#ff0000", TextColor(actual.Svg, "Start"));
        Assert.Equal("#0000ff", TextColor(actual.Svg, "Rest"));
        Assert.Equal(220, JourneyConfiguration.JourneyGeometry(actual.Document).Width);
        Assert.Equal(source, actual.Document.SourceText);
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("12")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("'bad-color'")]
    public void InvalidBlockItems_RetainTheirSlotAndExactSource(string value) {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n      - '#123456'\n      - " + value + " # invalid\n      - '#abcdef'\n---\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(2, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Equal(value, actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString());
    }

    [Fact]
    public void BlockAndFlowLists_UnionDecodedValuesWithoutReorderingActors() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n      - '#123456'\n      - '#456789'\n---\n%%{init:{\"journey\":{\"actorColours\":[\"\\u0023123456\",\"#abcdef\"]}}}%%\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(2, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#456789"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("-", "-")]
    [InlineData("- 'bad # value' # outside", "'bad # value'")]
    [InlineData("- 're''d'", "'re''d'")]
    [InlineData("- name: value\n        other: nested", "name: value\n        other: nested")]
    [InlineData("-\n        - red", "-\n        - red")]
    public void UnsupportedBlockItems_StayOneSlotAndDoNotConsumeTheFollowingEntry(string entry, string token) {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n      " + entry + "\n      - '#123456'\n---\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(2, Dots(actual.Svg, "#123456"));
        Assert.Equal(token, actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString());
    }

    [Fact]
    public void DoubleQuotedBlockColors_DecodeEscapesBeforeMerging() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n      - \"\\u0023123456\"\n---\n%%{init:{\"journey\":{\"actorColours\":[\"#123456\",\"#abcdef\"]}}}%%\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(4, Dots(actual.Svg, "#123456"));
        Assert.Equal(2, Dots(actual.Svg, "#abcdef"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(64)]
    [InlineData(65)]
    public void BlockListLimits_MatchFlowListLimits(int count) {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n" + string.Join('\n', Enumerable.Repeat("      - '#123456'", count)) + "\n---\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(count == 64 ? 6 : 0, Dots(actual.Svg, "#123456"));
        if (count == 64)
            Assert.Empty(actual.Document.Diagnostics.ToArray());
        else
            Assert.Contains("- '#123456'", actual.Document.Text(Assert.Single(actual.Document.Diagnostics.ToArray()).Span).ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void BlockColors_ReachCpuPixels() {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours:\n      - '#123456'\n---\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.NotNull(scene);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        bool found = false;
        ReadOnlySpan<byte> pixels = raster.Pixels.Span;
        for (int i = 0; i + 3 < pixels.Length; i += 4)
            found |= pixels[i] == 0x12 && pixels[i + 1] == 0x34 && pixels[i + 2] == 0x56 && pixels[i + 3] == 255;
        Assert.True(found);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ColorListTokenReaders_DoNotAllocate() {
        const string flow = "['red', 'rgba(0, 0, 255, 0.5)']";
        const string block = "      - red # first\n      - 'blue'";
        for (int i = 0; i < 10; i++) {
            var warm = new ConfigurationColorList(block, true);
            while (warm.MoveNext(out _, out _)) { }
        }
        int count = 0;
        Assert.Equal(0, Allocations.Measure(() => {
            count = 0;
            for (int i = 0; i < 100; i++) {
                var first = new ConfigurationColorList(flow, true);
                while (first.MoveNext(out _, out bool balanced))
                    count += balanced ? 1 : 0;
                var second = new ConfigurationColorList(block, true);
                while (second.MoveNext(out _, out bool balanced))
                    count += balanced ? 1 : 0;
            }
        }));
        Assert.Equal(400, count);
    }

    [Fact]
    public void PixelMetadataLimits_StillApplyToNonConfigurationEntries() {
        using var context = new MermaidParserContext();
        string source = "---\n" + string.Concat(Enumerable.Range(0, 64).Select(index => $"key{index}: value\n")) + "---\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.MetadataTooLong);
    }

    [Theory]
    [InlineData("# palette")]
    [InlineData("#palette")]
    [InlineData("#")]
    public void CommentsAfterAListKey_DoNotHideItsEntries(string comment) {
        using var context = new MermaidParserContext();
        string source = "---\nconfig:\n  journey:\n    actorColours: " + comment + "\n      - '#123456'\n---\n" + Body;
        (XElement Svg, MermaidDocument Document) actual = Render(context, source);
        Assert.Equal(6, Dots(actual.Svg, "#123456"));
        Assert.Empty(actual.Document.Diagnostics.ToArray());
    }
}
