using System.Globalization;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

/// <summary>
/// State's role variables and configuration, as Mermaid 13.0.0 draws them in Edge (diagram-state theme/table.ts,
/// render/render.ts): each variable, set to its own colour, takes the same role in the classic and the default theme.
/// </summary>
[Collection(SerialImaging.Name)]
public sealed class StateThemeVariableTests {
    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";
    private const string Ink = "#13579b";
    private const string Body = "stateDiagram-v2\n  [*] --> Idle\n  Idle --> Busy : start job\n  state Busy {\n    [*] --> Work\n    Work --> Check\n"
        + "    state Inner {\n      [*] --> Deep\n    }\n    Check --> Inner\n  }\n  state pick <<choice>>\n  Busy --> pick\n  pick --> Done : ok\n  Done --> [*]\n";

    /// <summary>A note's line is drawn among the transitions, in transitionColor under every theme.</summary>
    [Theory]
    [InlineData("default")]
    [InlineData("neo")]
    [InlineData("neo-dark")]
    [InlineData("forest")]
    public void TransitionColor_DrawsTheLineOfANote(string theme) {
        XElement svg = Draw("---\nconfig:\n  theme: " + theme + "\n  themeVariables:\n    transitionColor: '" + Ink + "'\n---\nstateDiagram-v2\nA --> B\nnote right of A : beside\n", false);
        XElement line = Assert.Single(svg.Descendants(), static e => (string?)e.Attribute("stroke-dasharray") is not null);
        Assert.Equal(Ink, (string?)line.Attribute("stroke"));
    }

    /// <summary>The classic theme pins the node fill of a composite's title band (core theme/specs/classic.ts canvasNodeBkg); the neutral one does not.</summary>
    [Theory]
    [InlineData("classic", "#ececff")]
    [InlineData("neutral", Ink)]
    public void MainBkg_LeavesTheTitleBandOfTheClassicTheme(string theme, string band) {
        XElement svg = Draw("---\nconfig:\n  theme: " + theme + "\n  themeVariables:\n    mainBkg: '" + Ink + "'\n---\nstateDiagram-v2\nstate S {\nA --> B\n}\n", false);
        Assert.Equal(band, (string?)svg.Descendants(Svg + "rect").First(static e => e.Attribute("x") is not null).Attribute("fill"));
    }

    /// <summary>
    /// stateBkg fills the states, the choice and the end ring; stateLabelColor inks the states' text (and, in the classic family,
    /// a composite's title); compositeBackground fills a top-level composite's body and altBackground a nested one's;
    /// compositeTitleBackground is the title band and compositeTitleColor the title; transitionColor draws the lines and the
    /// label borders but not the arrowheads (arrowheadColor), and transitionLabelColor (or stateEdgeLabelColor) the label text on
    /// its stateEdgeLabelBackground.
    /// </summary>
    [Theory]
    [InlineData("stateBkg", true)]
    [InlineData("stateBkg", false)]
    [InlineData("stateLabelColor", true)]
    [InlineData("stateLabelColor", false)]
    [InlineData("compositeBackground", true)]
    [InlineData("compositeBackground", false)]
    [InlineData("altBackground", true)]
    [InlineData("altBackground", false)]
    [InlineData("compositeTitleBackground", true)]
    [InlineData("compositeTitleBackground", false)]
    [InlineData("compositeTitleColor", true)]
    [InlineData("compositeTitleColor", false)]
    [InlineData("transitionColor", true)]
    [InlineData("transitionColor", false)]
    [InlineData("transitionLabelColor", true)]
    [InlineData("transitionLabelColor", false)]
    [InlineData("stateEdgeLabelColor", true)]
    [InlineData("stateEdgeLabelColor", false)]
    [InlineData("stateEdgeLabelBackground", true)]
    [InlineData("stateEdgeLabelBackground", false)]
    public void RoleVariables_TakeTheirMermaid13Roles(string variable, bool classic) {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    " + variable + ": '" + Ink + "'\n---\n" + Body, classic);
        XElement[] texts = [.. svg.Descendants(Svg + "text")];
        string? Text(string value) {
            return (string?)texts.First(text => text.Value == value).Attribute("fill");
        }

        string[] fills = [.. svg.Descendants().Where(static e => (string?)e.Attribute("fill") == Ink).Select(static e => e.Name.LocalName)];
        string[] strokes = [.. svg.Descendants().Where(static e => (string?)e.Attribute("stroke") == Ink).Select(static e => e.Name.LocalName)];
        switch (variable) {
            case "stateBkg":
                Assert.Contains("rect", fills);
                Assert.Contains("circle", fills);
                Assert.True(fills.Any(static name => name is "path" or "polygon"), string.Join(' ', fills));
                break;
            case "stateLabelColor":
                Assert.Equal(Ink, Text("Idle"));
                Assert.Equal(classic, Text("Busy") == Ink);
                break;
            case "compositeBackground":
            case "altBackground":
            case "compositeTitleBackground":
                Assert.Equal(variable == "compositeTitleBackground" ? 2 : 1, fills.Count(static name => name == "rect"));
                break;
            case "compositeTitleColor":
                Assert.Equal(Ink, Text("Busy"));
                Assert.Equal(Ink, Text("Inner"));
                Assert.NotEqual(Ink, Text("Idle"));
                break;
            case "transitionColor":
                Assert.Contains("path", strokes);
                Assert.Contains("rect", strokes);
                Assert.DoesNotContain("polygon", fills);
                break;
            case "stateEdgeLabelBackground":
                Assert.Equal(2, fills.Count(static name => name == "rect"));
                break;
            default:
                Assert.Equal(Ink, Text("start job"));
                Assert.Equal(Ink, Text("ok"));
                break;
        }
    }

    /// <summary>The two composites' bodies: the top-level one takes compositeBackground, the nested one altBackground.</summary>
    [Fact]
    public void NestedComposites_TakeTheAlternateBody() {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    compositeBackground: '#111111'\n    altBackground: '#222222'\n---\n" + Body, true);
        XElement outer = svg.Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("fill") == "#111111");
        XElement inner = svg.Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("fill") == "#222222");
        Assert.True(F(inner, "width") < F(outer, "width"));
    }

    /// <summary>neo's composites (diagram-state theme/table.ts neo): the body in the canvas, a nested one in its altBackground, the band in mainBkg.</summary>
    [Theory]
    [InlineData("neo", new[] { "#ffffff", "#f0f0f0" })]
    [InlineData("neo-dark", new[] { "#333333", "#404040", "#2a2020" })]
    public void Neo_FillsNestedCompositesInTurn(string theme, string[] fills) {
        XElement svg = Draw($"---\nconfig:\n  theme: {theme}\n---\nstateDiagram-v2\n  state A {{\n    x --> y\n    state B {{\n      p --> q\n    }}\n  }}\n", false);
        string[] drawn = [.. svg.Descendants().Select(static element => (string?)element.Attribute("fill")).OfType<string>()];
        Assert.All(fills, fill => Assert.Contains(fill, drawn));
        Assert.DoesNotContain("#1f1f1f", drawn);
    }

    /// <summary>
    /// The classic themes' dark ink gives way on a dark box or title band of the author's (a deliberate difference: 13.0.0 keeps it,
    /// #111111 on #336699 at 3.1:1), and stays on the theme's own beside it.
    /// </summary>
    [Theory]
    [InlineData("neutral", "mainBkg", "#ffffff", "#ffffff")]
    [InlineData("neutral", "stateBkg", "#ffffff", "#111111")]
    [InlineData("forest", "stateBkg", "#ffffff", "#321b67")]
    [InlineData("classic", "mainBkg", "#ffffff", "#131300")]
    [InlineData("neutral", "compositeTitleBackground", "#111111", "#ffffff")]
    public void ClassicInk_GivesWayOnADarkFill(string theme, string variable, string state, string title) {
        XElement svg = Draw($"---\nconfig:\n  theme: {theme}\n  themeVariables:\n    {variable}: '#336699'\n---\n{Body}", false);
        Assert.Equal(state, InkOf("Idle"));
        Assert.Equal(title, InkOf("Busy"));

        string? InkOf(string label) {
            return (string?)svg.Descendants(Svg + "text").First(text => text.Value == label).Attribute("fill");
        }
    }

    /// <summary>An authored class or style still wins over stateBkg and stateLabelColor.</summary>
    [Fact]
    public void AuthoredStyles_BeatTheRoleVariables() {
        XElement svg = Draw("---\nconfig:\n  themeVariables:\n    stateBkg: '" + Ink + "'\n---\n" + Body + "  classDef hot fill:#ff9966,color:#000000\n  class Idle hot\n", true);
        XElement idle = svg.Descendants(Svg + "text").First(static text => text.Value == "Idle");
        Assert.Equal("#000000", (string?)idle.Attribute("fill"));
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ff9966");
        Assert.Contains(svg.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == Ink);
    }

    /// <summary>stateChoiceRadius rounds a choice's corners (13.0.0: 9 px draws the `Q` corners 6.4 px from the tips).</summary>
    [Fact]
    public void ChoiceRadius_RoundsTheChoice() {
        // stateBkg marks the choice's outline among the drawing's shapes.
        const string choice = "stateDiagram-v2\n  state pick <<choice>>\n  [*] --> pick\n  pick --> A\n";
        static string Settings(string radius) {
            return "---\nconfig:\n  themeVariables:\n    stateBkg: '" + Ink + "'\n" + radius + "---\n" + choice;
        }

        string plain = Diamond(Draw(Settings(""), false)), rounded = Diamond(Draw(Settings("    stateChoiceRadius: 9\n"), false));
        Assert.NotEmpty(plain);
        Assert.NotEqual(plain, rounded);

        static string Diamond(XElement svg) {
            return string.Join('|', svg.Descendants().Where(static e => (string?)e.Attribute("fill") == Ink
            && e.Name.LocalName is "path" or "polygon").Select(static e => (string?)e.Attribute("d") ?? (string?)e.Attribute("points")));
        }
    }

    /// <summary>
    /// The state.* keys Mermaid 13 no longer reads draw nothing different (render-diff SAME in Node, and no read in diagram-state
    /// outside generated/ and the specs: config-key-gaps.txt); Diagramma draws the same SVG with each of them set.
    /// </summary>
    [Theory]
    [InlineData("dividerMargin")]
    [InlineData("sizeUnit")]
    [InlineData("padding")]
    [InlineData("textHeight")]
    [InlineData("titleShift")]
    [InlineData("noteMargin")]
    [InlineData("forkWidth")]
    [InlineData("forkHeight")]
    [InlineData("miniPadding")]
    [InlineData("fontSizeFactor")]
    [InlineData("fontSize")]
    [InlineData("labelHeight")]
    [InlineData("edgeLengthFactor")]
    [InlineData("compositTitleSize")]
    [InlineData("radius")]
    public void InertKeys_ChangeNothing(string key) {
        string source = Body + "  state fork_state <<fork>>\n  Idle --> fork_state\n  note right of Idle : a note\n";
        string value = key == "edgeLengthFactor" ? "\"50\"" : "57";
        Assert.Equal(Text(source), Text("---\nconfig:\n  state:\n    " + key + ": " + value + "\n---\n" + source));

        static string Text(string source) {
            return Draw(source, false).ToString(SaveOptions.DisableFormatting);
        }
    }

    /// <summary>
    /// Unset, the default theme fills a top-level composite's body with the canvas, a nested one's with #f9f9fb and the band with
    /// the box fill; the dark theme draws every body and band #16141f (diagram-state theme/table.ts, the redux family's values
    /// beneath indigo). Probed with 13.0.0 in Edge.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DefaultComposites_TakeTheThemesBodies(bool dark) {
        XElement svg = Draw((dark ? "---\nconfig:\n  theme: dark\n---\n" : "") + Body, false);
        string[] fills = [.. svg.Descendants(Svg + "rect").Select(static e => (string?)e.Attribute("fill")).OfType<string>()];
        if (dark) {
            Assert.Contains("#16141f", fills);
            Assert.DoesNotContain("#141422", fills);
        }
        else {
            Assert.Contains("#f9f9fb", fills);
            Assert.Contains("#f0f1fe", fills);
        }
    }

    private const string Composites = "stateDiagram-v2\n  classDef hot fill:#ffdddd\n  state A {\n    a1\n    state Inner {\n      i1\n    }\n  }\n"
        + "  state B {\n    b1\n  }\n  state C {\n    c1\n    --\n    c2\n  }\n  A --> B\n  B --> C\n";

    /// <summary>
    /// stateCompositePalette: true gives each composite the next Tailwind slot in declaration order under the default theme, its
    /// outline the border (fuchsia, teal, orange, cyan) and its band the fill; a styled composite spends its slot unpainted; the
    /// dark theme has no fills, so only the outlines change. Unset (the default and dark themes turn it off) or false, and in the
    /// classic family (which has no palette), no composite is painted; redux-color and redux-dark-color leave it on. Probed with 13.0.0.
    /// </summary>
    [Theory]
    [InlineData("default", "true", true, true)]
    [InlineData("dark", "true", true, false)]
    [InlineData("default", "false", false, false)]
    [InlineData("default", null, false, false)]
    [InlineData("classic", "true", false, false)]
    [InlineData("redux-color", null, true, true)]
    [InlineData("redux-dark-color", null, true, false)]
    [InlineData("redux-color", "false", false, false)]
    public void CompositePalette_PaintsEachCompositeInItsSlot(string theme, string? flag, bool outlines, bool bands) {
        string settings = "---\nconfig:\n  theme: " + theme + "\n" + (flag is null ? "" : "  themeVariables:\n    stateCompositePalette: " + flag + "\n") + "---\n";
        XElement svg = Draw(settings + Composites + "  class B hot\n", theme == "classic");
        string[] strokes = [.. svg.Descendants().Select(static e => (string?)e.Attribute("stroke")).OfType<string>()];
        string[] fills = [.. svg.Descendants().Select(static e => (string?)e.Attribute("fill")).OfType<string>()];
        // A, Inner and C take slots 0, 1 and 3; B, styled, spends slot 2 unpainted.
        foreach (string slot in (string[])["#e879f9", "#2dd4bf", "#22d3ee"])
            Assert.Equal(outlines, strokes.Contains(slot));
        Assert.DoesNotContain("#fb923c", strokes);
        foreach (string band in (string[])["#fdf4ff", "#f0fdfa", "#ecfeff"])
            Assert.Equal(bands, fills.Contains(band));
        Assert.Contains("#ffdddd", fills);
    }

    /// <summary>
    /// stateEmbedFrameBkg fills an embedded diagram's frame in any theme; currentColor leaves the frame the state's fill (the
    /// default theme's own is the canvas, embedBkg). An author's style still wins. Probed with 13.0.0 in Edge.
    /// </summary>
    [Theory]
    [InlineData(false, "'#ffcc00'", "#ffcc00")]
    [InlineData(true, "'#ffcc00'", "#ffcc00")]
    [InlineData(false, "currentColor", "#f0f1fe")]
    public void EmbedFrameBackground_FillsTheFrame(bool classic, string value, string frame) {
        const string embed = "stateDiagram-v2\n  [*] --> E\n  mermaid E[\"Pie\"] {\n    pie\n      \"a\": 1\n      \"b\": 2\n  }\n";
        string settings = "---\nconfig:\n  themeVariables:\n    stateEmbedFrameBkg: " + value + "\n---\n";
        Assert.Contains(Draw(settings + embed, classic).Descendants(Svg + "rect"), rect => (string?)rect.Attribute("fill") == frame);
        Assert.DoesNotContain(Draw(embed, false).Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#f0f1fe");
        XElement styled = Draw(settings + embed + "  style E fill:#123456\n", classic);
        Assert.Contains(styled.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#123456");
        Assert.DoesNotContain(styled.Descendants(Svg + "rect"), static rect => (string?)rect.Attribute("fill") == "#ffcc00");
    }

    private static XElement Draw(string source, bool classic) => XDocument.Parse(FlatSvg.EncodeToString(Assert.IsType<PixelScene>(
        MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = classic ? DiagramTheme.Classic : DiagramTheme.Default })), new RasterOptions())).Root!;
    private static float F(XElement element, string name) => float.Parse((string)element.Attribute(name)!, CultureInfo.InvariantCulture);

    // A state's bar has both of a style's colours, a flowchart's fork only the stroke's, as 13.0.0 draws them.
    [Theory]
    [InlineData(true, "fill:#ff0000,stroke:#00ff00", "#ff0000", "#00ff00")]
    [InlineData(true, "fill:#ff0000", "#ff0000", "#1f2240")]
    [InlineData(true, "stroke:#00ff00", "#1f2240", "#00ff00")]
    [InlineData(false, "fill:#ff0000,stroke:#00ff00", "#00ff00", null)]
    [InlineData(false, "fill:#ff0000", "#1f2240", null)]
    public void Mermaid13_AStyledForkBar_TakesItsColours(bool state, string style, string fill, string? stroke) {
        string source = state ? $"stateDiagram-v2\nstate f <<fork>>\n[*] --> f\nf --> A\nf --> B\nclassDef x {style}\nclass f x\n"
            : $"flowchart TD\nA --> f@{{shape: fork}}\nf --> B\nstyle f {style}\n";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement[] bars = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect").Where(rect => (string?)rect.Attribute("width") == "70").ToArray();
        Assert.Equal(fill, (string?)bars[0].Attribute("fill"));
        Assert.Equal(stroke, bars.Length > 1 ? (string?)bars[1].Attribute("stroke") : null);
    }

    private static int Graded(XElement svg) => svg.Descendants().Count(static e => ((string?)e.Attribute("stroke"))?.StartsWith("url(#", StringComparison.Ordinal) == true);

    /// <summary>
    /// Under neo a state, a composite and its title rule, a note, a choice, a fork bar and the start and end marks are outlined in the
    /// theme's gradient; a region's divider keeps the border color and a class its own stroke (diagram-state render/render.ts).
    /// </summary>
    [Fact]
    public void Mermaid13_Neo_OutlinesStatesInTheGradient() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\nconfig:\n  theme: neo\n---\nstateDiagram-v2\n  [*] --> A\n  state A {\n    x --> y\n    --\n    z\n  }\n"
            + "  state f <<fork>>\n  A --> f\n  state c <<choice>>\n  f --> c\n  c --> [*]\n  B\n  note left of B: hi\n  classDef r stroke:#ff0000\n  class B r\n",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Root!;
        // The composite and its rule, x, y, z, the fork, the choice, the note, the start, and the end's ring and dot.
        Assert.Equal(11, Graded(svg));
        Assert.Contains(svg.Descendants(Svg + "line"), static e => e.Attribute("stroke-dasharray") is not null && (string?)e.Attribute("stroke") == "#000000");
        Assert.Contains(svg.Descendants(Svg + "rect"), static e => (string?)e.Attribute("stroke") == "#ff0000");
    }

    /// <summary>A state's fork bar has square corners, a flowchart's 2 px ones (diagram-state render/shapes.ts, shared/src/shapes).</summary>
    [Theory]
    [InlineData("stateDiagram-v2\nstate f <<fork>>\n[*] --> f\n", null)]
    [InlineData("flowchart TD\nf@{shape: fork}\n", "2")]
    public void Mermaid13_AForkBar_HasTheTypesCorners(string source, string? radius) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        XElement bar = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions())).Descendants(Svg + "rect").First(static rect => (string?)rect.Attribute("width") == "70");
        Assert.Equal(radius, (string?)bar.Attribute("rx"));
    }
}
