using Diagramma.Mermaid;
using System.Globalization;
using System.Xml.Linq;
using Diagramma.Tests.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

/// <summary>
/// Wardley's text and dashes as Mermaid 13.0.0 draws them in Edge (diagram-wardley layout/layout.ts fontsOf and linksOf,
/// layout/metrics.ts): link labels along their line, notes 11 px bold, (de)accelerator labels and annotation numbers 10 px bold,
/// the annotation box's lines 11 px in a box 105 px wider than its widest line and padding, and links, trends and pipeline joins
/// dashed 6 6, 4 4 and 4 4.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class WardleyTextTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    /// <summary>A link's label is turned along its line and set 8 px off it, the right way up past ±90°, without a backing box.</summary>
    [Fact]
    public void LinkLabels_RunAlongTheirLine() {
        XElement svg = Draw("wardley\ncomponent A [0.9, 0.2]\ncomponent C [0.4, 0.6]\ncomponent E [0.7, 0.8]\nA -> C; uses\nC +'flows'> E\n");
        float Rotation(string text) {
            string transform = (string)Svg2Text(svg, text).Attribute("transform")!;
            return float.Parse(transform["rotate(".Length..transform.IndexOf(' ')], CultureInfo.InvariantCulture);
        }
        Assert.InRange(Rotation("uses"), 1, 89); // down to the right
        Assert.InRange(Rotation("flows"), -89, -1); // up to the right
        Assert.Single(svg.Descendants(Svg + "rect")); // the page alone
    }

    /// <summary>Notes, (de)accelerator labels and annotation numbers are bold; the box's lines are not.</summary>
    [Fact]
    public void MarksAndNotes_TakeMermaid13sFonts() {
        XElement svg = Draw("wardley\nnote \"A note\" [0.3, 0.6]\naccelerator Faster [0.7, 0.2]\ndeaccelerator Slower [0.3, 0.7]\n"
            + "annotations [0.9, 0.1]\nannotation 1,[0.6, 0.4] \"first point\"\n");
        foreach ((string text, string size, bool bold) in ((string, string, bool)[])[("A note", "11", true), ("Faster", "10", true), ("Slower", "10", true),
            ("1", "10", true), ("1. first point", "11", false)]) {
            XElement element = Svg2Text(svg, text);
            Assert.Equal(size, (string?)element.Attribute("font-size"));
            Assert.Equal(bold, (string?)element.Attribute("font-weight") == "bold");
        }
    }

    /// <summary>The annotation box is its widest line plus 2 × 10 padding plus 105 wide.</summary>
    [Fact]
    public void AnnotationBox_IsMermaid13sWidth() {
        XElement svg = Draw("wardley\nannotations [0.9, 0.1]\nannotation 1,[0.6, 0.4] \"first point\"\n");
        XElement box = svg.Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("stroke") is not null);
        float width = float.Parse((string)box.Attribute("width")!, CultureInfo.InvariantCulture);
        LabelFont font = new PixelLayoutOptions().Font;
        float text = (font with { Size = font.Size * 11f / 16 }).Measure("1. first point");
        Assert.Equal(text + 125, width, 0.5f);
    }

    /// <summary>A dashed link is dashed 6 6, a trend and a pipeline's join 4 4.</summary>
    [Fact]
    public void Dashes_AreMermaid13s() {
        XElement svg = Draw("wardley\ncomponent A [0.9, 0.2]\ncomponent B [0.4, 0.6]\nA -.-> B\nevolve B 0.8\n"
            + "component P [0.3, 0.5]\npipeline P {\n  component X [0.2]\n  component Y [0.6]\n}\n");
        string[] dashes = [.. svg.Descendants().Select(static e => (string?)e.Attribute("stroke-dasharray")).OfType<string>().Distinct()];
        Assert.Contains("6 6", dashes);
        Assert.Contains("4 4", dashes);
        Assert.Equal(2, svg.Descendants().Count(static e => (string?)e.Attribute("stroke-dasharray") == "4 4")); // the trend and the join
    }

    /// <summary>labelFontSize sizes the component labels, not the stage names, which stay 2 px under the axis font.</summary>
    [Fact]
    public void StageNames_FollowTheAxisFontAlone() {
        XElement svg = Draw("---\nconfig:\n  wardley-beta:\n    labelFontSize: 16\n---\nwardley\ncomponent Tea [0.7, 0.6]\n");
        Assert.Equal("16", (string?)Svg2Text(svg, "Tea").Attribute("font-size"));
        Assert.Equal("10", (string?)Svg2Text(svg, "Genesis").Attribute("font-size"));
        svg = Draw("---\nconfig:\n  wardley-beta:\n    axisFontSize: 20\n---\nwardley\ncomponent Tea [0.7, 0.6]\n");
        Assert.Equal("18", (string?)Svg2Text(svg, "Genesis").Attribute("font-size"));
    }

    private static XElement Svg2Text(XElement svg, string text) => svg.Descendants(Svg + "text").First(e => e.Value == text);

    private static XElement Draw(string source) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })), new RasterOptions())).Root!;
}
