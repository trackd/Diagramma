using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

public sealed class TreemapValueFormatTests {
    [Theory]
    [InlineData(".2f", 1234.567, "1234.57")]
    [InlineData(",.2f", 1234.567, "1,234.57")]
    [InlineData("$0,0", 1234.567, "$1,234.567")]
    [InlineData("$.2f", 1234.567, "$1234.57")]
    [InlineData(".1%", 0.125, "12.5%")]
    [InlineData(".3p", 0.125, "12.5%")]
    [InlineData(".3s", 0.00001234, "12.3µ")]
    [InlineData(".3s", 999500, "1.00M")]
    [InlineData(".3s", 999999, "1.00M")]
    [InlineData(".3s", 1e24, "1.00Y")]
    [InlineData(".2e", 1234, "1.23e+3")]
    [InlineData(".3g", 0.00000123, "0.00000123")]
    [InlineData(".3g", 0.000000123, "1.23e-7")]
    [InlineData(".3r", 12340, "12300")]
    [InlineData(".3~r", 12, "12")]
    [InlineData("d", 12.5, "13")]
    [InlineData("#x", 255, "0xff")]
    [InlineData("#X", 255, "0xFF")]
    [InlineData("+08.2f", 12.5, "+0012.50")]
    [InlineData("*>10.2f", 12.5, "*****12.50")]
    [InlineData("^10.2f", 12.5, "  12.50   ")]
    [InlineData("($.2f", -12.5, "($12.50)")]
    [InlineData(".2f", -0.001, "0.00")]
    [InlineData("012,.2f", 1234.5, "0,001,234.50")]
    [InlineData("c", 1234.56789, "1234.56789")]
    [InlineData(".0g", 1.25, "1")]
    public void NumericFormats_ProduceReadableLabels(string source, double value, string expected) {
        Assert.True(TreemapValueFormat.TryParse(source, out TreemapValueFormat format));
        Span<char> buffer = stackalloc char[1024];
        Assert.True(format.TryFormat(value, buffer, out int written));
        Assert.Equal(expected, buffer[..written].ToString());
        Assert.Equal(expected, format.Format(value, null));
        Assert.False(format.TryFormat(value, buffer[..(written - 1)], out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AuthoredFormat_ChangesLabelsWithoutChangingWeightsOrSource(bool modern) {
        using var context = new MermaidParserContext();
        const string body = "treemap\n\"Group\"\n  \"Alpha\": 1234.567\n  \"Beta\": 765.433";
        PixelScene plain = Arrange(context.ParseReused(body), modern);
        string source = "%%{init:{\"treemap\":{\"valueFormat\":\",.2f\"}}}%%\n" + body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene formatted = Arrange(document, modern);
        string[] texts = Xml(formatted).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value).ToArray();
        Assert.Contains("1,234.57", texts);
        Assert.Contains("765.43", texts);
        Assert.Contains("2,000.00", texts);
        Assert.Equal(plain.Parts.Select(part => (part.Kind, part.Id, part.Text)), formatted.Parts.Select(part => (part.Kind, part.Id, part.Text)));
        static IEnumerable<string> Tiles(PixelScene scene) {
            return Xml(scene).Descendants().Where(element => element.Name.LocalName == "rect")
            .Select(element => string.Join("/", new[] { "x", "y", "width", "height" }.Select(name => (string?)element.Attribute(name))));
        }

        Assert.Equal(Tiles(plain), Tiles(formatted));
        Assert.Equal(source, document.Source.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("\"bad format\"")]
    [InlineData("\"99999999f\"")]
    [InlineData("2")]
    public void InvalidFormat_WarnsOnceAtItsValueAndKeepsTheTreemapReadable(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treemap\":{\"valueFormat\":" + value + "}}}%%\ntreemap\n\"Alpha\": 1234.5");
        for (int retry = 0; retry < 2; retry++) {
            Assert.Contains(Xml(Arrange(document, true)).Descendants(), element => element.Name.LocalName == "text" && element.Value == "1,234.5");
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(value, document.Text(warning.Span).ToString());
        }
    }

    [Fact]
    public void WarmedFormatParsingAndFormatting_DoNotAllocateTemporaryStrings() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  treemap:\n    valueFormat: ',.2f'\n---\n%%{init:{\"treemap\":{\"valueFormat\":null}}}%%\ntreemap\n\"Alpha\": 1234.567");
        char[] buffer = new char[1024];
        for (int i = 0; i < 100; i++)
            TreemapConfiguration.TreemapGeometry(document).ValueFormat!.Value.TryFormat(1234.567, buffer, out _);
        int total = 0;
        long allocated = Allocations.Measure(() => {
            total = 0;
            for (int i = 0; i < 1000; i++) {
                TreemapValueFormat format = TreemapConfiguration.TreemapGeometry(document).ValueFormat!.Value;
                format.TryFormat(1234.567, buffer, out int written);
                total += written;
            }
        });
        Assert.Equal(8000, total);
        Assert.Equal(0, allocated);
        Assert.Equal("1,234.57", buffer.AsSpan(0, 8).ToString());
        document = context.ParseReused("treemap\n\"Beta\": 5");
        Assert.Null(TreemapConfiguration.TreemapGeometry(document).ValueFormat);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern) => Assert.IsType<PixelScene>(
        OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
}
