using System.Xml.Linq;
using Diagramma.Imaging;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Venn;

/// <summary>
/// Venn's ten theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-venn render/paint.ts, theme/table.ts): venn1 to
/// venn8 colour the sets in order, vennTitleTextColor inks the title and vennSetTextColor an overlap's label and a text node.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class VennThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Body = "venn-beta\ntitle Interests\nset A[Alpha]: 10\nset B[Beta]: 8\nunion A,B[Both]: 3\n  text \"note\"\n";
    private const string Eight = "venn-beta\nset A\nset B\nset C\nset D\nset E\nset F\nset G\nset H\n";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Slots_ColourTheSetsInOrder(bool classic) {
        string variables = "";
        for (int k = 1; k <= 8; k++)
            variables += "    venn" + k + ": '#0000" + (k * 16).ToString("x2", System.Globalization.CultureInfo.InvariantCulture) + "'\n";
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n" + variables + "---\n" + Eight, classic);
        for (int k = 1; k <= 8; k++) {
            string colour = "#0000" + (k * 16).ToString("x2", System.Globalization.CultureInfo.InvariantCulture);
            Assert.Contains(svg.Descendants(), e => (string?)e.Attribute("fill") == colour && e.Name.LocalName != "text");
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TextColours_InkTheTitleOverlapsAndTexts(bool classic) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    vennTitleTextColor: '#aa5500'\n    vennSetTextColor: '#0088aa'\n---\n" + Body, classic);
        Assert.Equal("#aa5500", Fill(svg, "Interests"));
        Assert.Equal("#0088aa", Fill(svg, "Both"));
        Assert.Equal("#0088aa", Fill(svg, "note"));
        // A set's label stays the set's colour, darkened (paint.ts labelOn).
        Assert.NotEqual("#0088aa", Fill(svg, "Alpha"));
    }

    /// <summary>
    /// <c>style</c> paints a set's fill, fill-opacity, stroke, stroke-width and label, an overlap's fill and label, not a text node's
    /// ink, as 13.0.0 draws them in Edge (paint.ts: a styled overlap fill is opaque).
    /// </summary>
    [Fact]
    public void Style_PaintsSetsOverlapsAndTexts() {
        XElement svg = Draw(Body + "style A fill: #ff8800, fill-opacity: 0.5, stroke: #884400, stroke-width: 3, color: #112233\n"
            + "style A,B fill: #00ff00, color: #445566\n", classic: false);
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ff8800" && (string?)e.Attribute("fill-opacity") == "0.5");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#884400");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#00ff00" && e.Attribute("fill-opacity") is null);
        Assert.Equal("#112233", Fill(svg, "Alpha"));
        Assert.Equal("#445566", Fill(svg, "Both"));
        // A text node keeps its own ink: the overlap's colour is not its (paint.ts textNode).
        Assert.NotEqual("#445566", Fill(svg, "note"));
    }

    private static string? Fill(XElement svg, string value) => (string?)svg.Descendants(Svg + "text").First(e => e.Value == value).Attribute("fill");

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    /// <summary>13.0.0's dark theme draws the sets in the light theme's colours, their labels lightened 30 points.</summary>
    [Fact]
    public void Dark_KeepsTheSetColours() {
        string svg = FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: dark\n---\nvenn-beta\n  set A\n  set B\n  union A, B\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions());
        XElement[] circles = [.. XDocument.Parse(svg).Descendants(Svg + "circle")];
        Assert.Equal(["#e879f9", "#2dd4bf"], circles.Select(static c => (string)c.Attribute("stroke")!));
        Assert.Equal(["#ffffff", "#aceee6"], XDocument.Parse(svg).Descendants(Svg + "text").Select(static t => (string)t.Attribute("fill")!));
    }

    /// <summary>
    /// Labels and outlines scale with the authored canvas width, as 13.0.0 scales its 1600 px lengths (layout.ts): at 400 wide a
    /// set's label is 12 px and its outline 1.25 px, at 1600 wide 48 and 5.
    /// </summary>
    [Theory]
    [InlineData(400, 300, "12", "1.25")]
    [InlineData(1600, 900, "48", "5")]
    public void LabelsAndOutlines_ScaleWithTheCanvas(int width, int height, string font, string stroke) {
        string source = $"---\nconfig:\n  venn:\n    width: {width}\n    height: {height}\n---\nvenn-beta\n  set A\n  set B\n";
        XDocument svg = XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions()));
        Assert.All(svg.Descendants(Svg + "circle"), c => Assert.Equal(stroke, (string?)c.Attribute("stroke-width")));
        Assert.All(svg.Descendants(Svg + "text"), t => Assert.Equal(font, (string?)t.Attribute("font-size")));
    }

    /// <summary>
    /// A title takes <c>titleColor</c>, which the light themes do not write, then <c>tertiaryTextColor</c>, then <c>tertiaryColor</c>
    /// inverted: black in the default and redux themes (diagram-venn theme/table.ts). It stands as high with no set under it.
    /// </summary>
    [Theory]
    [InlineData("theme: default", "#000000")]
    [InlineData("theme: redux", "#000000")]
    [InlineData("theme: base", "#090600")]
    [InlineData("theme: classic", "#333333")]
    [InlineData("theme: dark", "#e8e9f7")]
    [InlineData("themeVariables:\n    titleColor: '#ff0000'", "#ff0000")]
    [InlineData("themeVariables:\n    tertiaryColor: '#112233'", "#eeddcc")]
    [InlineData("themeVariables:\n    tertiaryTextColor: '#123456'", "#123456")]
    public void Title_InvertsTheTertiaryColour(string config, string expected) {
        foreach (string sets in (string[])["", "set A\nset B\n"]) {
            PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange($"---\nconfig:\n  {config}\n---\nvenn\ntitle Overlap\n{sets}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
            XElement title = svg.Descendants().Single(static element => element.Name.LocalName == "text" && element.Value == "Overlap");
            Assert.Equal(expected, (string?)title.Attribute("fill"));
            Assert.InRange(scene.GetSize().Height, 452, 455);
        }
    }
}
