using Diagramma.Mermaid;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

/// <summary>
/// Architecture's theme variables as Mermaid 13.0.0 draws them in Edge (diagram-architecture theme/table.ts), in the classic
/// and the default theme (verify-16): the edge's colour, head colour and width, and the group border's colour and width.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class ArchitectureThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "architecture-beta\ngroup api(cloud)[API]\nservice db(database)[Database] in api\nservice server(server)[Server] in api\n"
        + "service gw(internet)[Gateway]\ndb:L -- R:server\ngw:R --> L:server\n";

    /// <summary>archEdgeColor strokes the edges and, unless archEdgeArrowColor is set, their heads.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EdgeColours_PaintTheLinesAndTheHeads(bool classic) {
        XElement edges = Draw(Variables("archEdgeColor: '#cc0000'"), classic);
        Assert.Contains(edges.Descendants(), static e => (string?)e.Attribute("stroke") == "#cc0000");
        Assert.Contains(edges.Descendants(), static e => (string?)e.Attribute("fill") == "#cc0000");
        XElement heads = Draw(Variables("archEdgeColor: '#cc0000'\n    archEdgeArrowColor: '#00aa00'"), classic);
        Assert.Contains(heads.Descendants(), static e => (string?)e.Attribute("fill") == "#00aa00");
        Assert.DoesNotContain(heads.Descendants(), static e => (string?)e.Attribute("fill") == "#cc0000");
    }

    /// <summary>
    /// archEdgeWidth sizes the edges (3 unset) and archGroupBorderWidth the dashed group border (2 unset). Fixed in verify-16:
    /// Diagramma kept 3 and 2.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Widths_SizeTheEdgesAndTheGroupBorder(bool classic) {
        string[] plain = Widths(Draw(Body, classic)), wide = Widths(Draw(Variables("archEdgeWidth: '6'\n    archGroupBorderWidth: '5'"), classic));
        Assert.Contains("3", plain);
        Assert.Contains("2", plain);
        Assert.Contains("6", wide);
        Assert.Contains("5", wide);
        Assert.DoesNotContain("3", wide);
    }

    /// <summary>
    /// The group border is archGroupBorderColor, else the author's primaryBorderColor, else the theme's: authoring another
    /// variable leaves it (13.0.0: `#171717` in default). Fixed in verify-16: Diagramma's default theme took the node border
    /// as soon as any variable was written.
    /// </summary>
    [Fact]
    public void GroupBorder_KeepsTheThemesUnlessItsOwnIsWritten() {
        Assert.Equal("#171717", Border(Draw(Body, classic: false)));
        Assert.Equal("#171717", Border(Draw(Variables("archEdgeColor: '#cc0000'"), classic: false)));
        Assert.Equal("#0000cc", Border(Draw(Variables("archGroupBorderColor: '#0000cc'"), classic: false)));
        Assert.Equal("#0000cc", Border(Draw(Variables("archGroupBorderColor: '#0000cc'"), classic: true)));
        Assert.Equal("#00cc00", Border(Draw(Variables("primaryBorderColor: '#00cc00'"), classic: false)));
    }

    /// <summary>The callout border of the redux themes and the dark default, unset (13.0.0 theme/table.ts), and a service without an icon takes it too.</summary>
    [Theory]
    [InlineData("dark", "#cccccc")]
    [InlineData("redux", "#171717")]
    [InlineData("redux-color", "#171717")]
    [InlineData("redux-dark", "#cccccc")]
    public void DashedOutlines_AreTheThemesCalloutBorder(string theme, string expected) {
        Assert.Equal(expected, Border(Draw("---\nconfig:\n  theme: " + theme + "\n---\n" + Body, classic: false)));
        Assert.Equal(expected, Border(Draw("---\nconfig:\n  theme: " + theme + "\n---\narchitecture-beta\nservice a", classic: false)));
    }

    /// <summary>
    /// 13.0.0 (render/render.ts `drawService`): no icon is an 80 px dashed outline with the title below it and none when there
    /// is no title, an icon nothing draws is the blue square with a white `?`, and text is written white in that square.
    /// </summary>
    [Theory]
    [InlineData("service a", null, 160)]
    [InlineData("service a[Alpha]", null, 182.55)]
    [InlineData("service a(nope)[Alpha]", "?", 182.55)]
    [InlineData("service a \"Words\"[Alpha]", "Words", 182.55)]
    [InlineData("service a \"Words\"", "Words", 160)]
    public void Services_AreAnOutlineOrASquareOverTheirTitle(string service, string? inside, double height) {
        XElement svg = Draw("architecture-beta\n" + service, classic: false);
        Assert.Equal(height, double.Parse(((string)svg.Attribute("viewBox")!).Split(' ')[3], System.Globalization.CultureInfo.InvariantCulture), 0.5);
        // The outline has round corners at its top alone.
        XElement square = Assert.Single(svg.Descendants(), e => inside is null ? e.Attribute("stroke-dasharray") is not null
            : (string?)e.Attribute("width") == "80" && (string?)e.Attribute("height") == "80");
        if (inside is null)
            Assert.Matches("^40,120 40,45 .* 120,45 120,120$", (string)square.Attribute("points")!);
        Assert.Equal(inside is null ? "none" : "#087ebf", (string?)square.Attribute("fill"));
        XElement[] texts = [.. svg.Descendants().Where(static e => e.Name.LocalName == "text")];
        string[] expected = [.. inside is null ? [] : new[] { inside }, .. service.Contains("Alpha", StringComparison.Ordinal) ? new[] { "Alpha" } : []];
        Assert.Equal(expected, texts.Select(static e => e.Value));
        if (inside is not null)
            Assert.Equal("#ffffff", (string?)texts[0].Attribute("fill"));
    }

    private static string Variables(string lines) => "---\nconfig:\n  themeVariables:\n    " + lines + "\n---\n" + Body;
    private static string? Border(XElement svg) =>
        (string?)svg.Descendants().First(static e => e.Attribute("stroke-dasharray") is not null && e.Attribute("stroke") is not null).Attribute("stroke");
    private static string[] Widths(XElement svg) => [.. svg.Descendants().Select(static e => (string?)e.Attribute("stroke-width")).OfType<string>()];
    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
