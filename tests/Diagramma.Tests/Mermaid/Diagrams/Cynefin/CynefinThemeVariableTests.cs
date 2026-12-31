using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

/// <summary>
/// Cynefin's fifteen theme variables, as Mermaid 13.0.0 draws them in Edge (diagram-cynefin theme/table.ts, render/paint.ts and
/// render/render.ts): each, flat or under the <c>cynefin</c> section, takes its role in the classic and the default theme, and
/// unset each falls back to the theme's rule over the canvas colours.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class CynefinThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";
    private const string Body = "cynefin-beta\ntitle Decisions\ncomplex \"Experiment\"\ncomplicated \"Analyze\"\nclear \"Routine\"\n"
        + "chaotic \"Act\"\nconfusion \"Investigate\"\ncomplex --> complicated: \"Learn\"\n";

    /// <summary>
    /// The five backgrounds fill their quadrant (or the ellipse) and its badges; the boundary colour strokes the fold, the horizon,
    /// the ellipse and the badges; the cliff colour the cliff; the arrow colour a transition's line and head; the text colour the
    /// item text and the transition label; the label colour the domain labels and the title.
    /// </summary>
    [Theory]
    [InlineData("cynefinComplexBg", true)]
    [InlineData("cynefinComplexBg", false)]
    [InlineData("cynefinComplicatedBg", true)]
    [InlineData("cynefinComplicatedBg", false)]
    [InlineData("cynefinChaoticBg", true)]
    [InlineData("cynefinChaoticBg", false)]
    [InlineData("cynefinClearBg", true)]
    [InlineData("cynefinClearBg", false)]
    [InlineData("cynefinConfusionBg", true)]
    [InlineData("cynefinConfusionBg", false)]
    [InlineData("cynefinBoundaryColor", true)]
    [InlineData("cynefinBoundaryColor", false)]
    [InlineData("cynefinCliffColor", true)]
    [InlineData("cynefinCliffColor", false)]
    [InlineData("cynefinArrowColor", true)]
    [InlineData("cynefinArrowColor", false)]
    [InlineData("cynefinTextColor", true)]
    [InlineData("cynefinTextColor", false)]
    [InlineData("cynefinLabelColor", true)]
    [InlineData("cynefinLabelColor", false)]
    public void Colors_TakeTheirMermaid13Roles(string variable, bool classic) {
        XElement svg = Draw(Settings("    " + variable + ": '" + Ink + "'\n"), classic);
        Assert.Equal(svg.ToString(), Draw(Settings("    cynefin:\n      " + Nested(variable) + ": '" + Ink + "'\n"), classic).ToString(),
            ignoreLineEndingDifferences: true);
        string[] texts = [.. svg.Descendants(Svg + "text").Where(static e => (string?)e.Attribute("fill") == Ink).Select(static e => e.Value)];
        int fills = svg.Descendants().Count(static e => e.Name.LocalName != "text" && (string?)e.Attribute("fill") == Ink);
        int strokes = svg.Descendants().Count(static e => (string?)e.Attribute("stroke") == Ink);
        switch (variable) {
            case "cynefinBoundaryColor":
                // The fold and the horizon (each broken around the labels it crosses), the ellipse and the five badges.
                Assert.Equal(0, fills);
                Assert.InRange(strokes, 8, 16);
                Assert.Empty(texts);
                break;
            case "cynefinCliffColor":
                Assert.Equal((0, 1), (fills, strokes));
                Assert.Empty(texts);
                break;
            case "cynefinArrowColor":
                Assert.Equal((1, 1), (fills, strokes));
                Assert.Empty(texts);
                break;
            case "cynefinTextColor":
                Assert.Equal((0, 0), (fills, strokes));
                // The items, the transition label and the subtitles (descriptions are shown unset); no domain label or title.
                Assert.Subset(texts.ToHashSet(), new HashSet<string>(["Act", "Analyze", "Experiment", "Investigate", "Learn", "Routine"]));
                Assert.DoesNotContain("Complex", texts);
                Assert.DoesNotContain("Decisions", texts);
                break;
            case "cynefinLabelColor":
                Assert.Equal((0, 0), (fills, strokes));
                Assert.Equal(6, texts.Length);
                Assert.Contains("Decisions", texts);
                Assert.Contains("Confusion", texts);
                break;
            default:
                // A domain's quadrant (or the ellipse) and its badge.
                Assert.Equal((2, 0), (fills, strokes));
                Assert.Empty(texts);
                break;
        }

        static string Nested(string variable) {
            return char.ToLowerInvariant(variable["cynefin".Length]) + variable["cynefin".Length..][1..];
        }
    }

    /// <summary>
    /// Unset, the boundaries, arrows and badge outlines are canvasLineColor, item text textColor and the labels canvasTextColor:
    /// in classic #333333, #333333 and #131300 (core/src/theme specs/classic.ts pins them), in default all #1f2240. The cliff is
    /// #8b0000.
    /// </summary>
    [Theory]
    [InlineData(true, "#333333", "#333333", "#131300")]
    [InlineData(false, "#1f2240", "#1f2240", "#1f2240")]
    public void Unset_TakesTheCanvasColours(bool classic, string line, string text, string label) {
        XElement svg = Draw(Body, classic);
        Assert.Equal(label, Fill(svg, "Complex"));
        Assert.Equal(label, Fill(svg, "Decisions"));
        Assert.Equal(text, Fill(svg, "Experiment"));
        Assert.Equal(text, Fill(svg, "Learn"));
        // The fold, the horizon, the ellipse, the five badges, and the transition's line and head.
        Assert.InRange(svg.Descendants().Count(e => (string?)e.Attribute("stroke") == line), 9, 17);
        Assert.Single(svg.Descendants(), e => (string?)e.Attribute("fill") == line && e.Name.LocalName != "text");
        Assert.Single(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#8b0000");
    }

    /// <summary>
    /// The dark theme takes v12 dark's backgrounds and a #ff6b6b cliff (diagram-cynefin theme/table.ts <c>dark</c>), in the classic
    /// family as in the default one.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DarkThemes_TakeTheDarkBackgrounds(bool classic) {
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(Body,
            new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.ClassicDark : DiagramTheme.Dark })), new RasterOptions())).Root!;
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#1b5e20");
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#4a148c");
        Assert.Single(svg.Descendants(), static e => (string?)e.Attribute("stroke") == "#ff6b6b");
    }

    /// <summary>
    /// The five lengths: domain labels at cynefinDomainFontSize and the title 2 px larger, badges at cynefinItemFontSize and the
    /// transition label 1 px smaller; the fold and the horizon cynefinBoundaryWidth wide, the cliff cynefinCliffWidth and a
    /// transition cynefinArrowWidth, its head six arrow widths long.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lengths_SizeTheirRoles(bool classic) {
        string lengths = "    cynefinDomainFontSize: 20\n    cynefinItemFontSize: 15\n    cynefinBoundaryWidth: 3\n    cynefinCliffWidth: 7\n"
            + "    cynefinArrowWidth: 5\n    cynefinBoundaryColor: '#000001'\n    cynefinCliffColor: '#000002'\n    cynefinArrowColor: '#000003'\n";
        XElement svg = Draw(Settings(lengths), classic);
        string nested = "    cynefin:\n      domainFontSize: 20\n      itemFontSize: 15\n      boundaryWidth: 3\n      cliffWidth: 7\n      arrowWidth: 5\n"
            + "      boundaryColor: '#000001'\n      cliffColor: '#000002'\n      arrowColor: '#000003'\n";
        Assert.Equal(svg.ToString(), Draw(Settings(nested), classic).ToString(), ignoreLineEndingDifferences: true);
        Assert.Equal("20", FontSize(svg, "Complex"));
        Assert.Equal("22", FontSize(svg, "Decisions"));
        Assert.Equal("15", FontSize(svg, "Experiment"));
        Assert.Equal("14", FontSize(svg, "Learn"));
        // Each width against the theme's (2, 4 and 2), as the SVG writes them.
        XElement plain = Draw(Settings("    cynefinBoundaryColor: '#000001'\n    cynefinCliffColor: '#000002'\n    cynefinArrowColor: '#000003'\n"), classic);
        Assert.Equal(1.5, Width(svg, "#000001", dashed: true) / Width(plain, "#000001", dashed: true), 3);
        Assert.Equal(1.75, Width(svg, "#000002") / Width(plain, "#000002"), 3);
        Assert.Equal(2.5, Width(svg, "#000003") / Width(plain, "#000003"), 3);
        // The head is six arrow widths long and wide (v12's markerWidth 6 over its 10 unit box).
        Assert.Equal(2.5, Extent(svg) / Extent(plain), 2);

        static double Width(XElement svg, string stroke, bool dashed = false) {
            return double.Parse((string)svg.Descendants().First(e => (string?)e.Attribute("stroke") == stroke
            && (!dashed || ((string?)e.Attribute("stroke-dasharray"))?.StartsWith('6') == true)).Attribute("stroke-width")!, CultureInfo.InvariantCulture);
        }

        static double Extent(XElement svg) {
            double[] points = [.. ((string)svg.Descendants().First(static e => (string?)e.Attribute("fill") == "#000003").Attribute("points")!)
                .Split([' ', ','], StringSplitOptions.RemoveEmptyEntries).Select(static p => double.Parse(p, CultureInfo.InvariantCulture))];
            double longest = 0;
            for (int i = 0; i < points.Length; i += 2) {
                for (int j = 0; j < points.Length; j += 2)
                    longest = Math.Max(longest, Math.Sqrt(Math.Pow(points[i] - points[j], 2) + Math.Pow(points[i + 1] - points[j + 1], 2)));
            }

            return longest;
        }

        static string? FontSize(XElement svg, string value) {
            return (string?)svg.Descendants(Svg + "text").First(text => text.Value == value).Attribute("font-size");
        }
    }

    private static string Settings(string variables) => "---\nconfig:\n  themeVariables:\n" + variables + "---\n" + Body;

    private static string? Fill(XElement svg, string value) =>
        (string?)svg.Descendants(Svg + "text").First(text => text.Value == value).Attribute("fill");

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
}
