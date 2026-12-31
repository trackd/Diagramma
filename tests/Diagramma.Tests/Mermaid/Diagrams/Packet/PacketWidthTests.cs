using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Packet;

public sealed class PacketWidthTests {
    private const string Fields = "0-7: \"Version\"\n8-15: \"Length\"\n16-31: \"Payload\"";

    [Theory]
    // `modern` picks the redux or the classic theme: Mermaid 13 draws a packet alike in both, at its 10, 12 and 14 px fonts.
    [InlineData(false, 300, false)]
    [InlineData(false, 600, true)]
    [InlineData(true, 300, true)]
    [InlineData(true, 600, false)]
    public void ImplicitCells_FitOrdinaryHostWidthsWithoutChangingFieldsOrFonts(bool modern, int width, bool incremental) {
        string fields = incremental ? "+8: \"Version\"\n+8: \"Length\"\n+16: \"Payload\"" : Fields;
        string source = "packet-beta\ntitle Header\n" + fields;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = width };
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, width / 2f, width + 0.1f);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(["0-7: Version", "8-15: Length", "16-31: Payload"], scene.Parts.Select(part => part.Text));
        PixelCommand[] boxes = builder.Commands.Where(command => command.Kind == PixelCommandKind.StrokeRectangle).ToArray();
        Assert.Equal(3, boxes.Length);
        Assert.Equal(boxes[0].A.Y, boxes[2].A.Y);
        Assert.True(boxes[0].A.X < boxes[1].A.X && boxes[1].A.X < boxes[2].A.X);
        Assert.Equal(["0", "7", "8", "15", "16", "31"], builder.Labels.Where(IsNumber).Select(label => label.Value));
        foreach (string text in new[] { "Version", "Length", "Payload" })
            Assert.Equal(12, Assert.Single(builder.Labels, label => label.Value == text).FontSize);
        for (int i = 0; i < scene.Parts.Count; i++) {
            SourceSpan span = Assert.IsType<SourceSpan>(scene.Parts[i].SourceSpan);
            Assert.Equal(fields.Split('\n')[i], source.Substring(span.Start, span.Length));
            (Vector2 min, Vector2 max) = scene.PartBounds(i);
            Assert.Equal(i, scene.HitTest((min + max) / 2, 0));
        }
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    [InlineData(true, true, 0)]
    [InlineData(false, false, 96)]
    [InlineData(false, true, 996)]
    [InlineData(true, false, 996)]
    [InlineData(true, true, 96)]
    public void AdjacentFields_SeparateEndpointNumbersInBothBitOrders(bool modern, bool descending, int first) {
        string fields = first == 0 ? Fields : $"0-{first - 1}: \"Earlier\"\n{first}-{first + 3}: \"First\"\n{first + 4}-{first + 11}: \"Second\"";
        string source = "%%{init: {\"packet\": {\"paddingX\":0,\"bitOrder\":\"" + (descending ? "descending" : "ascending") + "\"}}}%%\npacket-beta\n" + fields;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic });
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        foreach (IGrouping<float, GeometryLabel> row in builder.Labels.Where(IsNumber).GroupBy(label => label.Y)) {
            GeometryLabel[] labels = row.OrderBy(label => label.Left).ToArray();
            for (int i = 1; i < labels.Length; i++) {
                Assert.True(labels[i].Left - labels[i - 1].Left - labels[i - 1].Width >= labels[i].FontSize / 4,
                    $"Adjacent bit numbers {labels[i - 1].Value}/{labels[i].Value} need distinct visual space.");
            }
        }
        // With no padding an end number meets the next field's start number in its row, and Mermaid 13 drops the end number.
        int meetings = first == 0 ? 2 : 1 + (first % 32 == 0 ? 0 : 1);
        Assert.Equal((first == 0 ? 6 : (2 * ((first + 31) / 32)) + 4) - meetings, builder.Labels.Count(IsNumber));
    }

    private static bool IsNumber(GeometryLabel label) => label.Value.Length > 0 && label.Value.All(char.IsDigit);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NarrowHints_MeasureFourDigitEndpointsAtTheSupportedBitLimit(bool modern) {
        const string source = "packet-beta\n0-4091: \"Earlier\"\n4092-4095: \"Last field\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 300 };
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(258, builder.Labels.Count(IsNumber));
        Assert.Contains(builder.Labels, label => label.Value == "4092");
        Assert.Contains(builder.Labels, label => label.Value == "4095");
        Assert.All(builder.Labels.Where(IsNumber), label => Assert.Equal(10, label.FontSize));
        Assert.Equal(2, builder.Build(size.X, size.Y).Parts.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MixedSingleBitFields_KeepEveryEndpointReadableAtSixHundredPixels(bool modern) {
        const string source = "packet-beta\n0-95: \"Earlier\"\n96-99: \"Offset\"\n100-105: \"Reserved\"\n106: \"URG\"\n107: \"ACK\"\n108: \"PSH\"\n109: \"RST\"\n110: \"SYN\"\n111: \"FIN\"\n112-127: \"Window\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 600 };
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(18, builder.Labels.Count(IsNumber));
        Assert.True(builder.Labels.Min(label => label.FontSize) * MathF.Min(1, 600 / size.X) >= 8);
        Assert.Equal(10, builder.Build(size.X, size.Y).Parts.Count);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitCellsAndFittingHints_RetainTheirNaturalGeometry(bool modern, bool explicitWidth) {
        string source = (explicitWidth ? "%%{init: {\"packet\": {\"bitWidth\":40,\"bitsPerRow\":8,\"paddingX\":6}}}%%\n" : "") + "packet-beta\n" + Fields;
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        PixelScene natural = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
        PixelScene hinted = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options with { Width = explicitWidth ? 200 : 8192 }));
        Assert.Equal(FlatSvg.EncodeToString(natural, new RasterOptions()), FlatSvg.EncodeToString(hinted, new RasterOptions()));
        Assert.Equal(natural.Parts.Select(part => part.SourceSpan), hinted.Parts.Select(part => part.SourceSpan));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TightHints_KeepDenseSingleBitNumbersAndFullLegendsReadable(bool modern, bool descending) {
        string fields = string.Join('\n', Enumerable.Range(0, 32).Select(bit => $"{bit}: \"Flag {bit}\""));
        string source = "%%{init: {\"packet\": {\"bitOrder\":\"" + (descending ? "descending" : "ascending") + "\"}}}%%\npacket-beta\n" + fields;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, Width = 160 });
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        GeometryLabel[] numbers = builder.Labels.Where(IsNumber).ToArray();
        Assert.Equal(Enumerable.Range(0, 32).Select(bit => bit.ToString(System.Globalization.CultureInfo.InvariantCulture)), numbers.Select(label => label.Value));
        Assert.All(numbers, number => Assert.Equal(10, number.FontSize));
        Assert.True(descending ? numbers[0].Left > numbers[^1].Left : numbers[0].Left < numbers[^1].Left);
        Assert.True(size.X > 160, "An impossible width keeps readable text instead of changing bit grouping or shrinking fonts.");
        string text = string.Join(' ', builder.Labels.Select(label => label.Value));
        Assert.Contains("Flag 0", text);
        Assert.Contains("Flag 31", text);
        Assert.Equal(32, builder.Build(size.X, size.Y).Parts.Count);
        Assert.All(builder.Labels, label => Assert.True(label.FontSize >= 10));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WidthPolicy_UsesFontMetricsAndRetainsRequestedNumberVisibility(bool modern, bool showBits) {
        string source = "%%{init: {\"packet\": {\"showBits\":" + (showBits ? "true" : "false") + "}}}%%\npacket-beta\n" + Fields;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            Font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 20 },
            Width = 400,
        });
        Assert.True(PacketLayout.Arrange(document, options, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.InRange(size.X, 200, 400.1f);
        Assert.Equal(showBits ? 6 : 0, builder.Labels.Count(IsNumber));
        foreach (string value in new[] { "Version", "Length", "Payload" }) {
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == value);
            // Mermaid 13 draws packet labels at its theme size, 12 px, whatever the host font.
            Assert.Equal(12, label.FontSize);
            Assert.Equal(options.Font.Family, label.FontFamily);
        }
    }

    /// <summary>A label with an emoji, which a reader's font may draw wider than it is measured, is held at the middle of its field.</summary>
    [Fact]
    public void EmojiLabels_AreAnchoredInTheMiddleOfTheirField() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("packet\n0-7: \"a\U0001F600b\"\n8-15: \"ab\"", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains(System.Xml.Linq.XDocument.Parse(svg).Descendants(), element => element.Value == "a\U0001F600b" && element.Attribute("text-anchor")?.Value == "middle");
    }
}
