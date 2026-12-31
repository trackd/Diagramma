using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Entity;

/// <summary>
/// ER's theme variables as Mermaid 13.0.0 draws them in Edge (diagram-er theme/table.ts, render/render.ts and edges.ts), in the
/// classic and the default theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class EntityThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "erDiagram\n  CUSTOMER ||--o{ ORDER : places\n  CUSTOMER {\n    string name\n    string custNumber PK\n    int age\n  }\n";

    private static string Themed(params string[] variables) => "---\nconfig:\n  themeVariables:\n"
        + string.Concat(variables.Select(static v => "    " + v + "\n")) + "---\n" + Body;

    /// <summary>erEdgeLabelBackground fills the tag and erEdgeLabelColor inks it; a dark tag alone is inked white.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EdgeLabelVariables_PaintTheTag(bool classic) {
        XElement svg = Draw(Themed("erEdgeLabelBackground: '#ffd0d0'", "erEdgeLabelColor: '#0a5c36'"), classic);
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffd0d0");
        Assert.Equal("#0a5c36", Ink(svg, "places"));
        Assert.Equal("#ffffff", Ink(Draw(Themed("erEdgeLabelBackground: '#202060'"), classic), "places"));
    }

    /// <summary>
    /// In the classic family rowOdd and rowEven fill the attribute rows, and their text is erRowOddTextColor and erRowEvenTextColor,
    /// or by contrast where those are not set. The default (redux) family fills no rows, as 13.0.0 draws it.
    /// </summary>
    [Fact]
    public void RowVariables_FillTheClassicRows() {
        XElement svg = Draw(Themed("rowOdd: '#ffe0a0'", "rowEven: '#d0e0ff'", "erRowOddTextColor: '#aa0000'", "erRowEvenTextColor: '#0000aa'"), classic: true);
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffe0a0");
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#d0e0ff");
        Assert.Equal("#aa0000", Ink(svg, "name"));
        Assert.Equal("#0000aa", Ink(svg, "custNumber"));
        Assert.Equal("#aa0000", Ink(svg, "age"));
        XElement dark = Draw(Themed("rowOdd: '#202060'"), classic: true);
        Assert.Equal("#ffffff", Ink(dark, "name"));
        XElement modern = Draw(Themed("rowOdd: '#ffe0a0'"), classic: false);
        Assert.DoesNotContain(modern.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffe0a0");
    }

    /// <summary>erMarkerFill fills the zero circle; erZeroOrMoreCircleOffset moves its centre out from the tip.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MarkerVariables_FillAndPlaceTheZeroCircle(bool classic) {
        XElement Circle(XElement svg) {
            return svg.Descendants(Svg + "circle").Single(static c => (string?)c.Attribute("fill") == "#ff0000");
        }

        float Y(XElement circle) {
            return float.Parse((string)circle.Attribute("cy")!, CultureInfo.InvariantCulture);
        }

        float near = Y(Circle(Draw(Themed("erMarkerFill: '#ff0000'"), classic)));
        float far = Y(Circle(Draw(Themed("erMarkerFill: '#ff0000'", "erZeroOrMoreCircleOffset: 60"), classic)));
        // ORDER is below CUSTOMER: the circle at the ORDER end moves up, away from it.
        Assert.True(near - far > 25, $"{near} {far}");
    }

    /// <summary>Without the variable the zero circle has the boxes' fill, but in the classic family, forest, neutral and base, which draw it white (diagram-er theme/table.ts).</summary>
    [Theory]
    [InlineData("default", "#f0f1fe")]
    [InlineData("dark", "#23254a")]
    [InlineData("redux-dark", "#111113")]
    [InlineData("classic", "#ffffff")]
    [InlineData("classic-dark", "#ffffff")]
    [InlineData("forest", "#ffffff")]
    [InlineData("neutral", "#ffffff")]
    [InlineData("base", "#ffffff")]
    public void ZeroCircle_IsFilledAsTheThemeFillsIt(string theme, string fill) {
        XElement svg = Draw($"---\nconfig:\n  theme: {theme}\n---\nerDiagram\nA ||--o{{ B : has\n", classic: false);
        Assert.Contains(svg.Descendants(Svg + "circle"), circle => (string?)circle.Attribute("fill") == fill);
    }

    /// <summary>An unreadable row colour or circle offset warns at its value and keeps the theme's.</summary>
    [Fact]
    public void UnreadableValue_IsReportedAndDropped() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Themed("rowOdd: 'nope'", "erZeroOrMoreCircleOffset: far"));
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }));
        Assert.Equal(2, document.Diagnostics.ToArray().Count(static d => d.Code == DiagnosticCode.ThemeVariableDropped));
    }

    private static string? Ink(XElement svg, string label) => (string?)svg.Descendants(Svg + "text").First(text => text.Value == label).Attribute("fill");

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>Under neo an entity's outline and rules are stroked with the theme's gradient, and an upright rule takes its color there (diagram-er render/render.ts).</summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesEntitiesInTheGradient() {
        XElement svg = Draw("---\nconfig:\n  theme: neo\n---\nerDiagram\n  A {\n    int id PK\n  }\n", false);
        // The box and the rule under the name; the two rules between the columns are one color each, between the gradient's two.
        Assert.Equal(2, Graded(svg));
        int[] reds = [.. svg.Descendants(Svg + "line").Select(static e => (string)e.Attribute("stroke")!).Where(static ink => ink[0] == '#').Select(static ink => Convert.ToInt32(ink[1..3], 16))];
        Assert.Equal(2, reds.Length);
        Assert.True(reds[0] > 0 && reds[1] > reds[0] && reds[1] < 0xeb, string.Join(' ', reds));
    }
}
