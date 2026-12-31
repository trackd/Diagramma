using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// Flowchart's own theme variables as Mermaid 13.0.0 draws them in Edge (diagram-flowchart theme/table.ts, render/render.ts),
/// in the classic and the default theme: the edge-label tag's fill and ink, and the solid symbols' ink.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class FlowchartThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";

    /// <summary>flowchartEdgeLabelBackground fills each edge label's tag and flowchartEdgeLabelColor inks its text.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EdgeLabelVariables_PaintTheTag(bool classic) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    flowchartEdgeLabelBackground: '#ffd0d0'\n    flowchartEdgeLabelColor: '" + Ink
            + "'\n---\nflowchart LR\n  A -->|go on| B\n  B -- yes --> C\n", classic);
        Assert.Equal(2, svg.Descendants(Svg + "rect").Count(static rect => (string?)rect.Attribute("fill") == "#ffd0d0"));
        foreach (string label in (string[])["go on", "yes"])
            Assert.Equal(Ink, (string?)svg.Descendants(Svg + "text").First(text => text.Value == label).Attribute("fill"));
    }

    /// <summary>
    /// flowchartSymbolColor inks the solid symbols, the filled circle, the stop circle and the fork bar, in every theme where the
    /// author sets it, but not the small start circle or an ordinary node; a style still wins.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SymbolColor_InksTheSolidSymbols(bool classic) {
        const string body = "flowchart TD\n  s@{ shape: sm-circ }\n  j@{ shape: f-circ }\n  f@{ shape: fork }\n  e@{ shape: fr-circ }\n  n[Node]\n"
            + "  s --> j --> f --> e --> n\n";
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    flowchartSymbolColor: '" + Ink + "'\n---\n" + body, classic);
        XElement plain = Draw(body, classic);
        static int Inked(XElement drawing) {
            return drawing.Descendants().Count(static e => (string?)e.Attribute("fill") == Ink || (string?)e.Attribute("stroke") == Ink);
        }

        Assert.Equal(0, Inked(plain));
        Assert.True(Inked(svg) >= 3, Inked(svg).ToString(System.Globalization.CultureInfo.InvariantCulture));
        XElement styled = Draw("---\nconfig:\n  themeVariables:\n    flowchartSymbolColor: '" + Ink + "'\n---\n" + body + "  style f stroke:#00aa00,fill:#00aa00\n", classic);
        Assert.Contains(styled.Descendants(), static e => (string?)e.Attribute("fill") == "#00aa00");
        Assert.True(Inked(styled) < Inked(svg));
    }

    /// <summary>
    /// flowchartEmbedFrameBkg fills the frame of an embedded diagram in every theme where the author sets it (render.ts themeOwn,
    /// D909; the classic themes otherwise leave it unset); a style still wins. Fixed in verify-16: Diagramma did not read it.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmbedFrameBkg_FillsTheFrame(bool classic) {
        const string body = "flowchart LR\n  A --> emb\n  mermaid emb[\"Inner\"] {\nflowchart TB\nX --> Y\n}\n";
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    flowchartEmbedFrameBkg: '#ffddee'\n---\n" + body, classic);
        Assert.Contains(svg.Descendants(), static e => (string?)e.Attribute("fill") == "#ffddee");
        Assert.DoesNotContain(Draw(body, classic).Descendants(), static e => (string?)e.Attribute("fill") == "#ffddee");
        XElement styled = Draw("---\nconfig:\n  themeVariables:\n    flowchartEmbedFrameBkg: '#ffddee'\n---\n" + body + "  style emb fill:#00aa00\n", classic);
        Assert.DoesNotContain(styled.Descendants(), static e => (string?)e.Attribute("fill") == "#ffddee");
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;

    private const string Neo = "---\nconfig:\n  theme: neo\n---\n";

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>
    /// neo and neo-dark stroke node and cluster outlines, not edges or text, with one gradient from gradientStart to gradientStop,
    /// left to right across each outline's own box; the other themes only with useGradient (core/src/theme/theme.ts outline).
    /// </summary>
    [Theory]
    [InlineData("theme: neo", 3, "#0042eb", "#eb0042")]
    [InlineData("theme: neo-dark", 3, "#0042eb", "#eb0042")]
    [InlineData("theme: redux", 0, null, null)]
    [InlineData("theme: neo\n  themeVariables:\n    useGradient: false", 0, null, null)]
    [InlineData("theme: neo\n  themeVariables:\n    gradientStart: '#112233'\n    gradientStop: 'rgba(255, 0, 0, 0.5)'", 3, "#112233", "#ff0000")]
    [InlineData("theme: classic\n  themeVariables:\n    useGradient: true", 3, "#c7c7f1", "#eeeebc")]
    // The default theme's cluster takes its palette slot, which wins over the gradient.
    [InlineData("themeVariables:\n    useGradient: true", 2, "#0042eb", "#eb0042")]
    public void Gradient_StrokesTheOutlines(string config, int outlines, string? from, string? to) {
        XElement svg = Draw("---\nconfig:\n  " + config + "\n---\nflowchart LR\n  subgraph g\n    A[a] -->|x| B{b}\n  end\n", false);
        Assert.Equal(outlines, Graded(svg));
        Assert.Equal(from, (string?)svg.Descendants(Svg + "stop").FirstOrDefault()?.Attribute("stop-color"));
        Assert.Equal(to, (string?)svg.Descendants(Svg + "stop").LastOrDefault()?.Attribute("stop-color"));
        Assert.Equal(outlines > 0 ? 1 : 0, svg.Descendants(Svg + "linearGradient").Count());
        Assert.DoesNotContain(svg.Descendants(), static e => ((string?)e.Attribute("fill"))?.StartsWith("url(", StringComparison.Ordinal) == true);
        if (svg.Descendants(Svg + "linearGradient").FirstOrDefault() is { } gradient) {
            Assert.Equal("objectBoundingBox", (string?)gradient.Attribute("gradientUnits"));
            Assert.Equal(("0", "0", "1", "0"), ((string?)gradient.Attribute("x1"), (string?)gradient.Attribute("y1"), (string?)gradient.Attribute("x2"), (string?)gradient.Attribute("y2")));
        }
    }

    /// <summary>A gradient variable that is not a flag or a color is reported, and the theme keeps its own.</summary>
    [Theory]
    [InlineData("useGradient: maybe")]
    [InlineData("gradientStart: 'bogus('")]
    public void Gradient_AnUnreadableVariableIsReported(string variable) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  theme: neo\n  themeVariables:\n    " + variable + "\n---\nflowchart LR\n  A\n");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Contains("#0042eb", FlatSvg.EncodeToString(scene, new RasterOptions()));
    }

    /// <summary>An authored stroke wins, a class that sets no stroke keeps the gradient, and so do its dashes and its shadow.</summary>
    [Fact]
    public void Gradient_YieldsToAnAuthoredStroke() {
        XElement svg = Draw(Neo + "flowchart LR\n  a\n  b:::dashed\n  c\n  style a stroke:#ff0000\n  classDef dashed stroke-dasharray:4 2\n"
            + "  classDef green stroke:#00ff00\n  class c green\n", false);
        Assert.Equal(1, svg.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("stroke") == "#ff0000"));
        Assert.Equal(1, svg.Descendants(Svg + "rect").Count(static e => (string?)e.Attribute("stroke") == "#00ff00"));
        Assert.Equal(1, Graded(svg));
        XElement dashed = Assert.Single(svg.Descendants(Svg + "rect"), static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);
        Assert.NotNull(dashed.Attribute("stroke-dasharray"));
        Assert.NotNull(dashed.Attribute("filter"));
    }

    /// <summary>
    /// A lone rule inside a shape, a browser's dots and a solid symbol's fill keep the node border's color (shared/src/svg/node-paint.ts
    /// plainStroke); a subroutine's two bars, one path in 13.0.0, take the gradient's color where they stand.
    /// </summary>
    [Fact]
    public void Gradient_LeavesLoneRulesAndFillsPlain() {
        XElement lined = Draw(Neo + "flowchart LR\n  a@{ shape: lin-rect }\n", false), fork = Draw(Neo + "flowchart LR\n  a@{ shape: fork }\n", false),
            bars = Draw(Neo + "flowchart LR\n  a[[sub]]\n", false);
        Assert.Equal("#000000", (string?)Assert.Single(lined.Descendants(Svg + "line")).Attribute("stroke"));
        Assert.Contains(fork.Descendants(Svg + "rect"), static e => (string?)e.Attribute("fill") == "#000000");
        Assert.Equal(1, Graded(fork));
        int[] reds = [.. bars.Descendants(Svg + "line").Select(static e => Convert.ToInt32(((string)e.Attribute("stroke")!)[1..3], 16))];
        Assert.Equal(2, reds.Length);
        Assert.True(reds[0] < 0x20 && reds[1] > 0xc0, string.Join(' ', reds));
    }

    /// <summary>A swimlane is outlined in clusterBorder, never in the gradient, which its nodes keep (render/render.ts laneStroke).</summary>
    [Fact]
    public void Gradient_LeavesTheLanesPlain() =>
        Assert.Equal(3, Graded(Draw(Neo + "swimlane-beta LR\n  subgraph l1\n    a --> b\n  end\n  subgraph l2\n    c\n  end\n  b --> c\n", false)));

    /// <summary>
    /// The painter runs the same gradient, blue at a box's left edge and red at its right, mixed half and half in the middle, and an
    /// SVG's gradient id holds its colors, so SVGs in one page share an id only for one and the same gradient.
    /// </summary>
    [Fact]
    public void Gradient_IsTheSameInTheRasterAndSafeInOnePage() {
        static PixelScene Scene(string variables) {
            return Assert.IsType<PixelScene>(MermaidDiagram.Arrange(
            "---\nconfig:\n  theme: neo\n  themeVariables:\n    dropShadow: none\n" + variables + "---\nflowchart LR\n  A[a wide enough label]\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        }

        static string Id(PixelScene scene) {
            return (string)XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "linearGradient").Single().Attribute("id")!;
        }

        PixelScene blue = Scene("");
        Assert.Equal(Id(blue), Id(Scene("")));
        Assert.NotEqual(Id(blue), Id(Scene("    gradientStart: '#00ff00'\n")));

        XElement box = XDocument.Parse(FlatSvg.EncodeToString(blue, new RasterOptions { Scale = 4 })).Descendants(Svg + "rect").Single(static e => e.Attribute("stroke") is not null);
        float Number(string name) {
            return float.Parse((string)box.Attribute(name)!, System.Globalization.CultureInfo.InvariantCulture);
        }

        var raster = new RgbaRaster();
        blue.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 4 });
        (int R, int G, int B) At(float x, float y) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice((((int)y * raster.Width) + (int)x) * 4, 4);
            return (pixel[0], pixel[1], pixel[2]);
        }
        float middle = Number("y") + (Number("height") / 2);
        (int R, int G, int B) left = At(Number("x"), middle), right = At(Number("x") + Number("width") - 0.5f, middle), top = At(Number("x") + (Number("width") / 2), Number("y"));
        Assert.True(left is { R: < 8, G: > 58 and < 74, B: > 225 }, left.ToString());
        Assert.True(right is { R: > 225, G: < 8, B: > 58 and < 74 }, right.ToString());
        Assert.True(top is { R: > 110 and < 125, G: > 28 and < 38, B: > 143 and < 157 }, top.ToString());
    }

    /// <summary>
    /// A collapsed subgraph takes the next subgraph slot, its card has the theme's corners, and its rule and dots are in the
    /// slot's border, whatever its style; without slots they are in clusterBorder (diagram-flowchart render/render.ts lineAttrsOf).
    /// </summary>
    [Theory]
    [InlineData("", "#fdf4ff", "#e879f9", "#e879f9")]
    [InlineData("  style S stroke:#ff0000\n", "#fdf4ff", "#ff0000", "#e879f9")]
    public void CollapsedSubgraph_TakesItsSlot(string style, string fill, string stroke, string rule) {
        XElement svg = Draw("flowchart LR\n  subgraph S\n    x\n  end\n  subgraph T\n    y\n  end\n" + style + "  S@{ view: collapsed }\n", false);
        XElement card = Assert.Single(svg.Descendants(Svg + "rect"), static rect => rect.Attribute("rx") is not null);
        Assert.Equal((fill, stroke, "12"), ((string?)card.Attribute("fill"), (string?)card.Attribute("stroke"), (string?)card.Attribute("rx")));
        Assert.Equal(rule, (string?)svg.Descendants(Svg + "polyline").Single().Attribute("stroke"));
        Assert.All(svg.Descendants(Svg + "circle"), dot => Assert.Equal((rule, "0.6"), ((string?)dot.Attribute("fill"), (string?)dot.Attribute("fill-opacity"))));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("stroke") == "#2dd4bf");
    }

    /// <summary>The rule of an agentflow card is in secondaryBorderColor, which Mermaid 13's default theme mixes from its secondaryColor.</summary>
    [Fact]
    public void CollapsedAgentflow_RuleIsReadable() {
        XElement svg = Draw("agentflow LR\n  flow f[Title]\n    a\n  end\n  f@{ view: collapsed }\n", false);
        Assert.Equal("#adadad", (string?)svg.Descendants(Svg + "polyline").Single().Attribute("stroke"));
    }

    /// <summary>13.0.0 grows a shape by the theme's padding variables: <c>padding</c> is the diagram's own 15, a number is px a side (a total for the stadium).</summary>
    [Theory]
    [InlineData("nodePaddingX", "10", -12)]
    [InlineData("nodePaddingX", "20px", 8)]
    [InlineData("nodePaddingX", "padding", -2)]
    [InlineData("nodePaddingX", "x", 0)]
    [InlineData("nodePaddingX", "-4", 0)]
    [InlineData("nodePaddingX", "999999", 0)]
    [InlineData("stadiumPaddingX", "10", 0)]
    public void PaddingVariables_SizeTheBox(string name, string value, float grown) {
        static float Width(string source) {
            return MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }).GetSize().Width;
        }

        const string body = "flowchart LR\nA[A label wider than the least width of a box]";
        Assert.Equal(Width(body) + grown, Width($"---\nconfig:\n  themeVariables:\n    {name}: \"{value}\"\n---\n" + body), 1f);
    }

    /// <summary><c>none</c> and <c>transparent</c> paint nothing, in SVG and in pixels, and cast no shadow through the box.</summary>
    [Theory]
    [InlineData("none")]
    [InlineData("transparent")]
    public void UnpaintedNodeFill_ShowsTheGroupBehind(string value) {
        PixelScene scene = MermaidDiagram.Arrange($"---\nconfig: {{\"themeVariables\": {{\"mainBkg\": \"{value}\"}}}}\n---\nflowchart LR\nsubgraph G\nA[Order]\nend",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string svg = FlatSvg.EncodeToString(scene, new RasterOptions());
        Assert.Contains("fill-opacity=\"0\"", svg, StringComparison.Ordinal);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        // Beside the label, inside the box: the group's fill.
        System.Numerics.Vector2 box = scene.PartBounds(scene.Parts.Select(static part => part.Id).ToList().IndexOf("A")).Min;
        int at = 4 * ((((int)box.Y + 12) * raster.Width) + (int)box.X + 8);
        ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(at, 3);
        Assert.Equal(0xfdf4ff, (pixel[0] << 16) | (pixel[1] << 8) | pixel[2]);
    }
}
