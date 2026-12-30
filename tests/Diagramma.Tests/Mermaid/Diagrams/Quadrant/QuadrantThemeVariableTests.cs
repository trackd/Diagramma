using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

/// <summary>
/// The quadrant chart's fifteen theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-quadrant theme/table.ts): each
/// takes its role in the classic and the default theme, and unset both borders are primaryBorderColor.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class QuadrantThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";
    private const string Body = "quadrantChart\n  title Reach and engagement\n  x-axis Low Reach --> High Reach\n"
        + "  y-axis Low Engagement --> High Engagement\n  quadrant-1 Expand\n  quadrant-2 Promote\n  quadrant-3 Re-evaluate\n"
        + "  quadrant-4 Improve\n  Campaign A: [0.3, 0.6]\n  Campaign B:::hot: [0.45, 0.23]\n"
        + "  Campaign C: [0.7, 0.8] radius: 9, color: #00aa00, stroke-color: #004400, stroke-width: 3px\n  classDef hot color: #ff3300, radius: 12\n";

    [Theory]
    [InlineData("quadrant1Fill", "fill:1")]
    [InlineData("quadrant2Fill", "fill:1")]
    [InlineData("quadrant3Fill", "fill:1")]
    [InlineData("quadrant4Fill", "fill:1")]
    [InlineData("quadrant1TextFill", "Expand")]
    [InlineData("quadrant2TextFill", "Promote")]
    [InlineData("quadrant3TextFill", "Re-evaluate")]
    [InlineData("quadrant4TextFill", "Improve")]
    [InlineData("quadrantPointFill", "fill:1")]
    [InlineData("quadrantPointTextFill", "Campaign A|Campaign B|Campaign C")]
    [InlineData("quadrantXAxisTextFill", "High Reach|Low Reach")]
    [InlineData("quadrantYAxisTextFill", "High Engagement|Low Engagement")]
    [InlineData("quadrantInternalBorderStrokeFill", "stroke:2")]
    [InlineData("quadrantExternalBorderStrokeFill", "stroke:1")]
    [InlineData("quadrantTitleFill", "Reach and engagement")]
    public void Variables_TakeTheirMermaid13Roles(string variable, string role) {
        foreach (bool classic in (ReadOnlySpan<bool>)[true, false]) {
            XElement svg = Draw("---\nconfig:\n  themeVariables:\n    " + variable + ": '" + Ink + "'\n---\n" + Body, classic);
            string texts = string.Join("|", svg.Descendants(Svg + "text").Where(static e => (string?)e.Attribute("fill") == Ink)
                .Select(static e => e.Value).Order(StringComparer.Ordinal));
            int fills = svg.Descendants().Count(static e => e.Name.LocalName != "text" && (string?)e.Attribute("fill") == Ink);
            int strokes = svg.Descendants().Count(static e => (string?)e.Attribute("stroke") == Ink);
            string drawn = role.StartsWith("fill:", StringComparison.Ordinal) ? "fill:" + fills
                : role.StartsWith("stroke:", StringComparison.Ordinal) ? "stroke:" + strokes : texts;
            Assert.Equal(role, drawn);
        }
    }

    /// <summary>Unset, the outer border and the dividers are primaryBorderColor: classic #c7c7f1, default #6a6fdc.</summary>
    [Theory]
    [InlineData(true, "#c7c7f1")]
    [InlineData(false, "#6a6fdc")]
    public void Borders_AreThePrimaryBorderColour(bool classic, string border) =>
        Assert.Equal(3, Draw(Body, classic).Descendants().Count(e => (string?)e.Attribute("stroke") == border));

    /// <summary>
    /// <c>classDef hot color: #ff3300, radius: 12</c> and <c>:::hot</c> paint Campaign B's point, and a point's own styles win, as
    /// 13.0.0 draws them in Edge over the theme's point fill.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ClassDef_PaintsItsPoints(bool classic) {
        XElement[] points = [.. Draw(Body, classic).Descendants(Svg + "circle")];
        Assert.Contains(points, static p => (string?)p.Attribute("fill") == "#ff3300");
        Assert.Contains(points, static p => (string?)p.Attribute("fill") == "#00aa00");
        double Radius(string fill) => double.Parse((string)points.First(p => (string?)p.Attribute("fill") == fill).Attribute("r")!, System.Globalization.CultureInfo.InvariantCulture);
        Assert.True(Radius("#ff3300") > Radius("#00aa00"));
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
