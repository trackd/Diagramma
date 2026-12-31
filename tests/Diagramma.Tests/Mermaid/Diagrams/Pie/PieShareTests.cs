using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Mermaid;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

/// <summary>
/// Mermaid 13 writes each share alone as <c>toFixed(0)</c> of <c>value / sum * 100</c>, ties up, over the plain sum (the largest
/// value is divided out only when the sum overflows). The pie leaves out the slices under 1%; its text output lists every share.
/// The expectations are what mermaid@13.0.0 draws for these sources, in SVG and in its ascii output.
/// </summary>
public sealed partial class PieShareTests {
    private static readonly string Nines = new('9', 308), Threes = new('3', 308);

    public static TheoryData<string, string, string> Cases() => new() {
        // Halves round up, so the written shares can add up to 101.
        { "\"A\": 3\n\"B\": 5", "38% 63%", "38% 63%" },
        { "\"A\": 12.5\n\"B\": 87.5", "13% 88%", "13% 88%" },
        { "\"A\": 16.5\n\"B\": 83.5", "17% 84%", "17% 84%" },
        { "\"A\": 1.5\n\"B\": 98.5", "2% 99%", "2% 99%" },
        { "\"A\": 2.5\n\"B\": 97.5", "3% 98%", "3% 98%" },
        // Thirds add up to 99.
        { "\"A\": 1\n\"B\": 1\n\"C\": 1", "33% 33% 33%", "33% 33% 33%" },
        { string.Concat(Enumerable.Range(0, 7).Select(static i => $"\"S{i}\": 1\n")), "14% 14% 14% 14% 14% 14% 14%", "14% 14% 14% 14% 14% 14% 14%" },
        // Under 1% the slice is not drawn, but the text output still writes its share, rounded.
        { "\"A\": 0.5\n\"B\": 99.5", "100%", "1% 100%" },
        { "\"A\": 0.995\n\"B\": 99.005", "99%", "1% 99%" },
        { "\"A\": 1\n\"B\": 99", "1% 99%", "1% 99%" },
        { "\"A\": 0\n\"B\": 1", "100%", "0% 100%" },
        { "\"A\": 0.001\n\"B\": 1", "100%", "0% 100%" },
        // Very large values: the sum overflows, so each is first divided by the largest; below that the plain sum is used.
        { $"\"A\": {Nines}\n\"B\": {Nines}\n\"C\": {Threes}", "43% 43% 14%", "43% 43% 14%" },
        { "\"A\": 30000000000000000000\n\"B\": 50000000000000000000", "38% 63%", "38% 63%" },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Shares_AreWrittenAsMermaid13WritesThem(string body, string drawn, string listed) {
        string source = "pie\n" + body;
        Assert.Equal(drawn, Shares(source, DiagramTheme.Default));
        Assert.Equal(drawn, Shares("pie showData\n" + body, DiagramTheme.Default));
        Assert.Equal(listed, Listed(MermaidDiagram.ArrangeText(source)!.ToText()));
    }

    [Fact]
    public void EmbeddedPie_WritesTheSameSharesAsAPlainOne() {
        const string pie = "pie\n  \"A\": 3\n  \"B\": 5\n";
        Assert.Equal("38% 63%", Shares("flowchart LR\n  a --> p\n  mermaid p {\n  " + pie.Replace("\n", "\n  ", StringComparison.Ordinal) + "}\n", DiagramTheme.Default));
        TextScene text = MermaidDiagram.ArrangeText("flowchart LR\n  a --> p\n  mermaid p {\n" + pie + "}\n", new TextLayoutOptions { Width = 120 })!;
        Assert.Equal("38% 63%", Listed(text.ToText()));
    }

    [Fact]
    public void ClassicPie_WritesWholePercentsToo() {
        // The classic appearance draws the slices under 1% as well, but writes the shares the way Mermaid writes them.
        Assert.Equal("38% 63%", Shares("pie\n\"A\": 3\n\"B\": 5", DiagramTheme.Classic));
    }

    private static string Shares(string source, DiagramTheme theme) {
        XNamespace svg = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(SvgEncoder.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
        return string.Join(' ', root.Descendants(svg + "text").Select(static text => text.Value).Where(static text => text.EndsWith('%')));
    }

    private static string Listed(string cells) =>
        string.Join(' ', ListedShare().Matches(cells).Select(static match => match.Groups[1].Value));

    [System.Text.RegularExpressions.GeneratedRegex(@"\((?:[^()]*: )?(\d+%)\)")]
    private static partial System.Text.RegularExpressions.Regex ListedShare();
}
