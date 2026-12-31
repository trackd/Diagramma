using Diagramma.Mermaid;
using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

/// <summary>Mermaid 13's packet theme variables, as rendered against mermaid 13.0.0.</summary>
public sealed class PacketThemeTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "packet-beta\ntitle Hdr\n0-15: \"Source Port\"\n16-31: \"Destination Port\"\n32-63: \"Sequence\"\n64-71: \"Flags\"\n72-95: \"Window\"";

    private static XElement Render(string variables, string? theme = null) {
        string init = "%%{init:{" + (theme is null ? string.Empty : "\"theme\":\"" + theme + "\",") + "\"themeVariables\":{" + variables + "}}}%%\n";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(init + Body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        return XDocument.Parse(svg).Root!;
    }

    private static XElement[] Outlines(XElement root) => [.. root.Descendants(Svg + "rect").Where(static rect => (string?)rect.Attribute("fill") == "none")];
    private static XElement[] Fills(XElement root) => [.. root.Descendants(Svg + "rect").Skip(1).Where(static rect => rect.Attribute("stroke") is null)];
    private static string Size(XElement root, string text) => (string)root.Descendants(Svg + "text").First(element => element.Value == text).Attribute("font-size")!;

    [Fact]
    public void DefaultTintsEachSlotAndOutlinesItAtOneAndAHalfPixels() {
        XElement root = Render(string.Empty);
        Assert.Equal(["#e879f9", "#2dd4bf", "#fb923c", "#22d3ee", "#4ade80"], Outlines(root).Select(static rect => (string)rect.Attribute("stroke")!));
        Assert.All(Outlines(root), static rect => Assert.Equal("1.5", (string?)rect.Attribute("stroke-width")));
        Assert.All(Outlines(Render(string.Empty, "forest")), static rect => Assert.Equal("1", (string?)rect.Attribute("stroke-width")));
    }

    [Fact]
    public void SlotVariablesRepaintOnlyTheirSlotInTheTintedFamily() {
        XElement root = Render("\"packetBlockFill0\":\"#ff0000\",\"packetBlockStroke1\":\"#00ff00\"");
        Assert.Equal(["#ff0000", "#f0fdfa", "#fff7ed"], Fills(root).Take(3).Select(static rect => (string)rect.Attribute("fill")!));
        Assert.Equal(["#e879f9", "#00ff00", "#fb923c"], Outlines(root).Take(3).Select(static rect => (string)rect.Attribute("stroke")!));
        // The classic families draw every field in the one fill, so a slot paint changes nothing there.
        XElement forest = Render("\"packetBlockFill0\":\"#ff0000\",\"packetBlockStroke1\":\"#00ff00\"", "forest");
        Assert.All(Fills(forest), static rect => Assert.Equal("#efefef", (string?)rect.Attribute("fill")));
        Assert.All(Outlines(forest), static rect => Assert.Equal("#000000", (string?)rect.Attribute("stroke")));
    }

    [Fact]
    public void SlotColorsOffDrawsTheOneFillAndStrokeAtTheFamilyWidth() {
        XElement root = Render("\"packetSlotColors\":false,\"packetBlockFill0\":\"#ff0000\"");
        Assert.All(Fills(root), static rect => Assert.Equal("#efefef", (string?)rect.Attribute("fill")));
        Assert.All(Outlines(root), static rect => {
            Assert.Equal("#000000", (string?)rect.Attribute("stroke"));
            Assert.Equal("1.5", (string?)rect.Attribute("stroke-width"));
        });
    }

    [Fact]
    public void SizesApplyFlatOrNestedWithTheFlatNameWinning() {
        XElement root = Render("\"packetByteFontSize\":20,\"packetLabelFontSize\":22,\"packetTitleFontSize\":30,\"packetBlockStrokeWidth\":5");
        Assert.Equal("20", Size(root, "0"));
        Assert.Equal("22", Size(root, "Source Port"));
        Assert.Equal("30", Size(root, "Hdr"));
        Assert.All(Outlines(root), static rect => Assert.Equal("5", (string?)rect.Attribute("stroke-width")));
        // A label still fits its field at the larger size: no reference legend.
        Assert.DoesNotContain(root.Descendants(Svg + "text"), static text => text.Value.StartsWith("A: ", StringComparison.Ordinal));
        XElement nested = Render("\"packet\":{\"labelFontSize\":18,\"titleFontSize\":24},\"packetTitleFontSize\":28");
        Assert.Equal("18", Size(nested, "Source Port"));
        Assert.Equal("28", Size(nested, "Hdr"));
        // Bit numbers taller than their band push the rows down rather than off the page.
        Assert.All(root.Descendants(Svg + "text"), static text => Assert.True(float.Parse((string)text.Attribute("y")!, CultureInfo.InvariantCulture) > 15));
    }

    [Fact]
    public void UnreadableValuesWarnAndKeepTheDefaults() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("%%{init:{\"themeVariables\":{\"packetByteFontSize\":\"big\",\"packetBlockFill0\":\"nope\"}}}%%\n" + Body);
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Equal(2, document.Diagnostics.ToArray().Count(static d => d.Code == DiagnosticCode.NotRendered));
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal("10", Size(root, "0"));
        Assert.Equal("#fdf4ff", (string?)Fills(root)[0].Attribute("fill"));
    }

    /// <summary>Mermaid 13.0.0 shrinks a label to its field, down to the bit numbers' 10 px (diagram-packet layout/layout.ts `fitted`); a longer one stands in the legend.</summary>
    [Theory]
    [InlineData("URG", 12f, 12f, false)]
    [InlineData("SYNC", 10f, 12f, true)]
    [InlineData("Host", 10f, 12f, false)]
    [InlineData("Reserved", 0f, 0f, true)]
    [InlineData("ab cdef", 0f, 0f, null)] // words under each other
    public void NarrowField_ShrinksItsLabelToTheBitNumberSize(string label, float least, float most, bool? legend) {
        using var context = new MermaidParserContext();
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused($"packet\n0: \"{label}\""), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Equal(legend is true, svg.Contains($": 0-0 {label}<", StringComparison.Ordinal));
        if (legend is not false)
            return;
        var size = System.Text.RegularExpressions.Regex.Match(svg, $"font-size=\"([0-9.]+)\"[^>]*>{label}<");
        Assert.InRange(float.Parse(size.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), least, most);
    }

    /// <summary>Bit numbers that have no room beside each other leave a label that fits its field alone: the number is dropped, not the label (D747).</summary>
    [Fact]
    public void CrowdedBitNumbers_KeepTheLabelsThatFit() {
        const string source = "---\nconfig:\n  packet:\n    bitWidth: 12\n    bitsPerRow: 16\n---\npacket\n0-95: \"Filler\"\n96-97: \"a\"\n98-99: \"b\"\n100: \"c\"\n101-111: \"d\"";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source), new RasterOptions());
        foreach (string label in (ReadOnlySpan<string>)["a", "b", "c", "d"])
            Assert.Contains($">{label}<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(": 96-97", svg, StringComparison.Ordinal);
    }
}
