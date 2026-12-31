using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

/// <summary>
/// Wardley's theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-wardley theme/table.ts, render/paint.ts and
/// render/render.ts): each variable, flat or under the <c>wardley</c> section, takes its role in the classic and the default
/// theme, and unset each falls back to the canvas colours the theme gives a map.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class WardleyThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";
    private const string Body = "wardley-beta\ntitle Tea Shop\nsize [800, 600]\nanchor Business [0.95, 0.63]\n"
        + "component \"Cup of Tea\" [0.79, 0.61] label [19, -4]\ncomponent Kettle [0.43, 0.35] (build)\ncomponent Tea [0.63, 0.81] (market)\n"
        + "component Water [0.38, 0.82] inertia\nBusiness -> \"Cup of Tea\"\n\"Cup of Tea\" -> Tea\nevolve Kettle 0.62\n"
        + "pipeline Kettle {\n  component Electric [0.62]\n  component Gas [0.38]\n}\nnote \"Standardising\" [0.25, 0.4]\n"
        + "accelerator Speed [0.6, 0.1]\nannotation 1,[0.48, 0.12] \"Hot\"\nannotations [0.05, 0.05]\n";

    /// <summary>
    /// Each variable's role: the background a fill behind the map, the axis the axes, dividers and pipeline box, the axis text the
    /// title, axes, stages, notes, anchors and accelerator labels, the component fill and stroke the glyphs, the component label the
    /// component names, the link the links and pipeline joins, the evolution stroke (or wardleyEvolutionColor under it) the trend,
    /// and the three annotation variables the markers and the box.
    /// </summary>
    [Theory]
    [InlineData("wardleyBackgroundColor", true)]
    [InlineData("wardleyBackgroundColor", false)]
    [InlineData("wardleyAxisColor", true)]
    [InlineData("wardleyAxisColor", false)]
    [InlineData("wardleyAxisTextColor", true)]
    [InlineData("wardleyAxisTextColor", false)]
    [InlineData("wardleyGridColor", true)]
    [InlineData("wardleyGridColor", false)]
    [InlineData("wardleyComponentFill", true)]
    [InlineData("wardleyComponentFill", false)]
    [InlineData("wardleyComponentStroke", true)]
    [InlineData("wardleyComponentStroke", false)]
    [InlineData("wardleyComponentLabelColor", true)]
    [InlineData("wardleyComponentLabelColor", false)]
    [InlineData("wardleyLinkStroke", true)]
    [InlineData("wardleyLinkStroke", false)]
    [InlineData("wardleyEvolutionStroke", true)]
    [InlineData("wardleyEvolutionStroke", false)]
    [InlineData("wardleyEvolutionColor", true)]
    [InlineData("wardleyEvolutionColor", false)]
    [InlineData("wardleyAnnotationStroke", true)]
    [InlineData("wardleyAnnotationStroke", false)]
    [InlineData("wardleyAnnotationTextColor", true)]
    [InlineData("wardleyAnnotationTextColor", false)]
    [InlineData("wardleyAnnotationFill", true)]
    [InlineData("wardleyAnnotationFill", false)]
    public void Variables_TakeTheirMermaid13Roles(string variable, bool classic) {
        XElement svg = Draw(Settings("    " + variable + ": '" + Ink + "'\n", variable == "wardleyGridColor"), classic);
        Assert.Equal(svg.ToString(), Draw(Settings("    wardley:\n      " + Nested(variable) + ": '" + Ink + "'\n", variable == "wardleyGridColor"), classic).ToString(),
            ignoreLineEndingDifferences: true);
        XElement[] texts = [.. svg.Descendants(Svg + "text")];
        string? Text(string value) {
            return (string?)texts.First(text => text.Value == value).Attribute("fill");
        }

        string[] fills = [.. svg.Descendants().Where(static e => (string?)e.Attribute("fill") == Ink).Select(static e => e.Name.LocalName)];
        string[] strokes = [.. svg.Descendants().Where(static e => (string?)e.Attribute("stroke") == Ink).Select(static e => e.Name.LocalName)];
        Assert.NotEmpty(fills.Concat(strokes));
        switch (variable) {
            case "wardleyBackgroundColor":
                Assert.Equal(["rect"], fills.Distinct());
                Assert.Empty(strokes);
                break;
            case "wardleyAxisColor":
                Assert.Empty(fills);
                Assert.True(strokes.Length >= 6, string.Join(' ', strokes)); // two axes, three dividers, the pipeline box
                break;
            case "wardleyAxisTextColor":
                foreach (string text in (string[])["Tea Shop", "Visibility", "Evolution", "Genesis", "Business", "Standardising", "Speed"])
                    Assert.Equal(Ink, Text(text));
                Assert.NotEqual(Ink, Text("Kettle"));
                break;
            case "wardleyGridColor":
                Assert.Equal(6, strokes.Length);
                Assert.Empty(fills);
                break;
            case "wardleyComponentFill":
                Assert.Contains("circle", fills);
                Assert.Empty(strokes);
                break;
            case "wardleyComponentStroke":
                Assert.True(strokes.Length >= 4, string.Join(' ', strokes));
                Assert.Empty(texts.Where(static text => (string?)text.Attribute("fill") == Ink));
                break;
            case "wardleyComponentLabelColor":
                Assert.Equal(Ink, Text("Kettle"));
                Assert.Equal(Ink, Text("Cup of Tea"));
                Assert.NotEqual(Ink, Text("Business"));
                break;
            case "wardleyLinkStroke":
                Assert.True(strokes.Length >= 3, string.Join(' ', strokes)); // two links and the pipeline join
                break;
            case "wardleyEvolutionStroke":
            case "wardleyEvolutionColor":
                Assert.Single(strokes);
                Assert.NotEmpty(fills); // its head
                break;
            case "wardleyAnnotationStroke":
                Assert.Equal(2, strokes.Length);
                Assert.Empty(fills);
                break;
            case "wardleyAnnotationTextColor":
                Assert.Equal(Ink, Text("1"));
                Assert.Equal(Ink, Text("1. Hot"));
                break;
            case "wardleyAnnotationFill":
                Assert.Equal(2, fills.Length);
                Assert.Empty(strokes);
                break;
        }

        static string Settings(string variables, bool grid) {
            return "---\nconfig:\n" + (grid ? "  wardley-beta:\n    showGrid: true\n" : "") + "  themeVariables:\n" + variables + "---\n" + Body;
        }

        static string Nested(string variable) {
            return variable switch {
                "wardleyEvolutionColor" => "evolutionStroke",
                _ => char.ToLowerInvariant(variable["wardley".Length]) + variable["wardley".Length..][1..],
            };
        }
    }

    /// <summary>
    /// Unset, a map is drawn on the theme's canvas: in classic #ffffff glyphs stroked #333333 with #131300 text (core/src/theme
    /// specs/classic.ts pins them), in default #ffffff stroked and inked #1f2240; trends #dc3545; the (de)accelerators and market
    /// dots white; the build overlay stroked black.
    /// </summary>
    [Theory]
    [InlineData(true, "#ffffff", "#333333", "#131300")]
    [InlineData(false, "#ffffff", "#1f2240", "#1f2240")]
    public void Unset_DrawsOnTheThemesCanvas(bool classic, string fill, string line, string text) {
        XElement svg = Draw(Body, classic);
        XElement kettle = svg.Descendants(Svg + "text").First(static e => e.Value == "Kettle");
        Assert.Equal(text, (string?)kettle.Attribute("fill"));
        Assert.Contains(svg.Descendants(Svg + "circle"), e => (string?)e.Attribute("fill") == fill && (string?)e.Attribute("r") == "6");
        Assert.Contains(svg.Descendants(Svg + "circle"), e => (string?)e.Attribute("stroke") == line && (string?)e.Attribute("r") == "6");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#dc3545");
        Assert.Contains(svg.Descendants(Svg + "circle"), static e => (string?)e.Attribute("fill") == "#eeeeee");
        Assert.Contains(svg.Descendants(Svg + "circle"), static e => (string?)e.Attribute("stroke") == "#000000" && (string?)e.Attribute("r") == "12");
        Assert.DoesNotContain(svg.Descendants(), static e => (string?)e.Attribute("stroke") is "#9370db" or "#6a6fdc");
    }

    /// <summary>A dark theme fills the glyphs and the annotations from mainBkg and draws trends #ff6b6b (theme/table.ts families).</summary>
    [Fact]
    public void DarkTheme_FillsFromMainBkg() {
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
            MermaidDiagram.Arrange(Body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.ClassicDark })), new RasterOptions())).Root!;
        Assert.Contains(svg.Descendants(Svg + "circle"), static e => (string?)e.Attribute("fill") == "#1f2020");
        Assert.Contains(svg.Descendants(Svg + "circle"), static e => (string?)e.Attribute("stroke") == "#d3d3d3");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ff6b6b");
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
