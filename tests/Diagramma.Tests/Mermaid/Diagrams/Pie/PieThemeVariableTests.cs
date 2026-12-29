using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Pie;

/// <summary>
/// The pie's size and outline theme variables as Mermaid 13.0.0 draws them in Edge (diagram-pie theme/table.ts SIZES, read by
/// layout/layout.ts and render/render.ts), in the classic and the default theme.
/// </summary>
public sealed class PieThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "pie title Key elements\n  \"Calcium\" : 42.96\n  \"Potassium\" : 50.05\n  \"Iron\" : 5\n";

    private static string Themed(string body, params string[] variables) => "---\nconfig:\n  themeVariables:\n"
        + string.Concat(variables.Select(static v => "    " + v + "\n")) + "---\n" + body;

    /// <summary>pieTitleTextSize, pieSectionTextSize and pieLegendTextSize set their texts' sizes.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextSizes_SizeTheTitleThePercentagesAndTheLegend(bool classic) {
        XElement svg = Draw(Themed(Body, "pieTitleTextSize: 40px", "pieSectionTextSize: 22px", "pieLegendTextSize: 24px"), classic);
        Assert.Equal(40, Size(svg, "Key elements"));
        Assert.Equal(22, Size(svg, "51%"));
        Assert.Equal(24, Size(svg, "Calcium"));
        XElement plain = Draw(Body, classic);
        Assert.Equal(25, Size(plain, "Key elements"));
        Assert.Equal(17, Size(plain, "Calcium"));
    }

    /// <summary>pieStrokeWidth sizes the slices' outlines and pieOuterStrokeWidth the outer circle, which grows to hold it.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StrokeWidths_SizeTheOutlines(bool classic) {
        XElement svg = Draw(Themed(Body, "pieStrokeColor: '#ff0000'", "pieStrokeWidth: 5px", "pieOuterStrokeColor: '#0000ff'", "pieOuterStrokeWidth: 8px"), classic);
        Assert.Contains(svg.Descendants().Where(static e => e.Name == Svg + "line" || e.Name == Svg + "path"),
            static mark => (string?)mark.Attribute("stroke") == "#ff0000" && (string?)mark.Attribute("stroke-width") == "5");
        XElement outer = svg.Descendants(Svg + "circle").Single(static c => (string?)c.Attribute("stroke") == "#0000ff");
        Assert.Equal("8", (string?)outer.Attribute("stroke-width"));
        Assert.Equal(185 + 4, float.Parse((string)outer.Attribute("r")!, CultureInfo.InvariantCulture), 0.5f);
    }

    /// <summary>A slice's outline is drawn at the slice's opacity: pieOpacity fades both; a legend swatch keeps its own.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Opacity_FadesTheOutlinesWithTheSlices(bool classic) {
        XElement svg = Draw(Themed(Body, "pieStrokeColor: '#ff0000'", "pieOpacity: 0.3"), classic);
        XElement[] outlines = [.. svg.Descendants().Where(static e => e.Name != Svg + "rect" && (string?)e.Attribute("stroke") == "#ff0000")];
        Assert.NotEmpty(outlines);
        Assert.All(outlines, static mark => Assert.Equal(0.3, double.Parse((string)mark.Attribute("stroke-opacity")!, CultureInfo.InvariantCulture), 0.01));
    }

    /// <summary>A pie with no slices is its empty circle in pieEmptyStrokeColor, with the side legend's lead: 512 by 450.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoSlices_DrawsTheEmptyCircle(bool classic) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Themed("pie title Empty\n", "pieEmptyStrokeColor: '#ff0000'"), Options(classic)));
        Assert.Equal((512, 450), (scene.GetSize().Width, scene.GetSize().Height));
        XElement svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!;
        Assert.Equal("#ff0000", (string?)Assert.Single(svg.Descendants(Svg + "circle")).Attribute("stroke"));
    }

    private static float Size(XElement svg, string label) =>
        float.Parse((string)svg.Descendants(Svg + "text").First(text => text.Value.StartsWith(label, StringComparison.Ordinal)).Attribute("font-size")!, CultureInfo.InvariantCulture);

    private static PixelLayoutOptions Options(bool classic) => new() { Theme = classic ? DiagramTheme.Classic : DiagramTheme.Mermaid13 };

    private static XElement Draw(string source, bool classic) =>
        XDocument.Parse(SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, Options(classic))), new RasterOptions())).Root!;
}
