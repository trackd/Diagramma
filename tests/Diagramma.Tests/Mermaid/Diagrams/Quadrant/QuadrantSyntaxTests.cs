using System.Globalization;
using System.Text;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.Quadrant;

public sealed class QuadrantSyntaxTests {
    [Fact]
    public void Mermaid13_UsesNeutralQuadrantsAndPointsButRespectsPointStyles() {
        const string source = "quadrantChart\nquadrant-1 Plan\nA: [0.2, 0.3]\nB: [0.8, 0.6] color: #123456";
        static string Render(DiagramTheme theme) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        }

        string svg = Render(DiagramTheme.Default);
        foreach (string fill in new[] { "#ececfe", "#f1f1ff", "#f6f6ff", "#fbfbff", "#1f2240", "#123456" })
            Assert.Contains($"fill=\"{fill}\"", svg);
        Assert.Contains("stroke=\"#6a6fdc\" stroke-width=\"2", svg);
        // The classic default theme derives its fills from its primaryColor, #ececff (diagram-quadrant theme/table.ts).
        string classic = Render(DiagramTheme.Classic);
        Assert.DoesNotContain("fill=\"#ececfe\"", classic);
        Assert.Contains("fill=\"#ececff\"", classic);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void Mermaid13_BorderWidthsAndTopLabelsFollowReference(float fontSize) {
        const string source = "quadrantChart\nquadrant-2 Review\nItem: [0.3, 0.8]";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = fontSize } }), new RasterOptions())).Root!;
        XElement quadrant = Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("fill") == "#f1f1ff");
        XElement label = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Review");
        // Mermaid 13 hangs the label quadrantTextTopPadding (5 px at 16 px to the em) below the quadrant's top; a browser's
        // hanging baseline is 0.8 of the ascent over the alphabetic one, so the line's middle is 0.2 of the ascent higher.
        float em = fontSize / 16, middle = (5 * em) + (fontSize * 1.15f / 2) - (fontSize * 0.905f * 0.2f);
        Assert.Equal(middle, (float)label.Attribute("y")! - (float)quadrant.Attribute("y")!, 2);
        Assert.Contains(root.Descendants(ns + "rect"), element => (string?)element.Attribute("stroke-width") == "2");
        Assert.Equal(2, root.Descendants(ns + "line").Count(element => (string?)element.Attribute("stroke-width") == "1"));
    }

    [Fact]
    public void Mermaid13_QuadrantLabelRemainsCenteredWithoutPoints() {
        const string source = "quadrantChart\nquadrant-2 Review";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        XElement quadrant = Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("fill") == "#f1f1ff");
        XElement label = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Review");
        Assert.Equal((float)quadrant.Attribute("y")! + ((float)quadrant.Attribute("height")! / 2), (float)label.Attribute("y")!, 2);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    public void Mermaid13_UsesReferenceProportionsAndScaledText(float fontSize) {
        const string source = "quadrantChart\ntitle Priorities\nquadrant-1 Plan\nA: [0.25, 0.75]";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Font = new LabelFont { Size = fontSize } };
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
        XElement quadrant = Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("fill") == "#f1f1ff");
        float width = Number(quadrant, "width"), height = Number(quadrant, "height");
        // Mermaid 13's 500 px chart, less 5 px of padding each way and the 40 px title band, at 16 px to the em
        // (diagram-quadrant layout/layout.ts square).
        Assert.Equal(fontSize * 245 / 16, width, 2);
        Assert.Equal(fontSize * 225 / 16, height, 2);
        XElement point = Assert.Single(root.Descendants(ns + "circle"));
        Assert.Equal(fontSize * 0.3125f, Number(point, "r"), 2);
        Assert.Equal(Number(quadrant, "x") + (width / 2), Number(point, "cx"), 2);
        Assert.Equal(Number(quadrant, "y") + (height / 2), Number(point, "cy"), 2);
        Assert.Equal(fontSize * 1.25f, Number(Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Priorities"), "font-size"), 2);
        Assert.Equal(fontSize * 0.75f, Number(Assert.Single(root.Descendants(ns + "text"), element => element.Value == "A"), "font-size"), 2);

        static float Number(XElement element, string name) {
            return float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mermaid13_YAxisLabelsAreRotatedAndRespectTheme(bool split) {
        string source = "quadrantChart\ny-axis Difficult" + (split ? " --> Easy" : "") + "\nPoint: [0.5, 0.5]";
        DiagramTheme theme = DiagramTheme.Default with { QuadrantYAxisText = 0x123456 };
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions())).Root!;
        XElement low = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Difficult");
        Assert.StartsWith("rotate(-90 ", (string)low.Attribute("transform")!, StringComparison.Ordinal);
        Assert.Equal("middle", (string?)low.Attribute("text-anchor"));
        Assert.Equal("#123456", (string?)low.Attribute("fill"));
        if (split) {
            XElement high = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Easy");
            Assert.StartsWith("rotate(-90 ", (string)high.Attribute("transform")!, StringComparison.Ordinal);
            Assert.True((float)high.Attribute("y")! < (float)low.Attribute("y")!);
        }
        // Every theme turns them: the layout does not follow the theme.
        string classic = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Classic }), new RasterOptions());
        Assert.StartsWith("rotate(-90 ", (string)Assert.Single(XDocument.Parse(classic).Descendants(ns + "text"), element => element.Value == "Difficult").Attribute("transform")!, StringComparison.Ordinal);
    }

    [Fact]
    public void Mermaid13_LongVerticalAxisLabelsStayInsideTheCanvas() {
        string low = new('W', 100), high = new('M', 100);
        string source = $"quadrantChart\ny-axis {low} --> {high}\nPoint: [0.5, 0.5]";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        float height = (float)root.Attribute("height")!;
        var font = new LabelFont();
        // A word longer than its half of the axis breaks, as in 13.0.0: every line is inside, and no letter is lost.
        foreach (string value in new[] { low, high }) {
            XElement[] lines = [.. root.Descendants(ns + "text").Where(element => element.Value.Trim(value[0]).Length == 0)];
            Assert.Equal(value, string.Concat(lines.Select(static line => line.Value)));
            foreach (XElement text in lines) {
                float y = (float)text.Attribute("y")!, halfWidth = font.Measure(text.Value) / 2;
                Assert.True(y - halfWidth >= 0);
                Assert.True(y + halfWidth <= height);
            }
        }
    }

    [Fact]
    public void Mermaid13_QuadrantColorsRespectSourceHostAndPointStyles() {
        const string body = "quadrantChart\nA: [0.2, 0.3]\nB: [0.8, 0.6] color: #fedcba";
        const string init = "%%{init: {'theme': 'base', 'themeVariables': {'quadrant1Fill': '#123456', 'quadrant2Fill': '#345678', 'quadrant3Fill': '#56789a', 'quadrant4Fill': '#789abc', 'quadrantPointFill': '#ef1234', 'quadrantExternalBorderStrokeFill': '#abc123', 'quadrantInternalBorderStrokeFill': '#456789'}}}%%\n";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        static string Render(string source, PixelLayoutOptions layout) {
            return FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, layout), new RasterOptions());
        }

        string svg = Render(init + body, options);
        foreach (string fill in new[] { "#123456", "#345678", "#56789a", "#789abc", "#ef1234", "#fedcba" })
            Assert.Contains($"fill=\"{fill}\"", svg);
        Assert.Contains("stroke=\"#abc123\"", svg);
        Assert.Contains("stroke=\"#456789\"", svg);

        DiagramTheme theme = DiagramTheme.Default with {
            QuadrantFills = [0x123456, 0x345678, 0x56789a, 0x789abc],
            QuadrantPoint = 0xef1234,
            QuadrantExternalBorder = 0xabc123,
            QuadrantInternalBorder = 0x456789
        };
        string host = Render(body, options with { Theme = theme });
        foreach (string color in new[] { "#123456", "#345678", "#56789a", "#789abc", "#ef1234", "#abc123", "#456789" })
            Assert.Contains(color, host);
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Arrange(body, options with { DefaultTheme = theme with { QuadrantFills = [0] } }));
    }

    [Fact]
    public void Mermaid13_QuadrantFillsStepFromTheThemesColor() {
        const string source = "%%{init: {'theme': 'base', 'themeVariables': {'quadrant1Fill': '#f0f8fc'}}}%%\nquadrantChart\nA: [0.5, 0.5]";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        foreach (string color in new[] { "#f0f8fc", "#fff9e2", "#fffee7", "#ffffec" })
            Assert.Contains($"fill=\"{color}\"", svg);
    }

    [Fact]
    public void Mermaid13_QuadrantTextColorsRespectSourceAndHost() {
        const string body = "quadrantChart\ntitle Priority\nx-axis Low --> High\ny-axis Less --> More\n"
            + "quadrant-1 Plan\nquadrant-2 Review\nquadrant-3 Defer\nquadrant-4 Start\nItem: [0.3, 0.8]";
        const string init = "%%{init: {'theme': 'base', 'themeVariables': {'quadrant1TextFill': '#a10001', 'quadrant2TextFill': '#a20002', "
            + "'quadrant3TextFill': '#a30003', 'quadrant4TextFill': '#a40004', 'quadrantPointTextFill': '#b10001', "
            + "'quadrantXAxisTextFill': '#b20002', 'quadrantYAxisTextFill': '#b30003', 'quadrantTitleFill': '#b40004'}}}%%\n";
        DiagramTheme theme = DiagramTheme.Default with {
            QuadrantTexts = [0xa10001, 0xa20002, 0xa30003, 0xa40004],
            QuadrantPointText = 0xb10001,
            QuadrantXAxisText = 0xb20002,
            QuadrantYAxisText = 0xb30003,
            QuadrantTitle = 0xb40004
        };
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        Check(init + body, options);
        Check(body, options with { Theme = theme });
        // A classic host reads them too: every theme takes the quadrant variables.
        Check(init + body, options with { DefaultTheme = DiagramTheme.Classic });
        Assert.Throws<ArgumentException>(() => MermaidDiagram.Arrange(body, options with { DefaultTheme = theme with { QuadrantTexts = [0] } }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MermaidDiagram.Arrange(body, options with { DefaultTheme = theme with { QuadrantTexts = [0x1000000, null, null, null] } }));

        static void Check(string source, PixelLayoutOptions options) {
            XNamespace ns = "http://www.w3.org/2000/svg";
            XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, options), new RasterOptions())).Root!;
            var colors = new Dictionary<string, string> {
                ["Plan"] = "#a10001",
                ["Review"] = "#a20002",
                ["Defer"] = "#a30003",
                ["Start"] = "#a40004",
                ["Item"] = "#b10001",
                ["Low"] = "#b20002",
                ["High"] = "#b20002",
                ["Less"] = "#b30003",
                ["More"] = "#b30003",
                ["Priority"] = "#b40004"
            };
            foreach ((string text, string color) in colors)
                Assert.Equal(color, (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
        }
    }

    [Fact]
    public void Mermaid13_QuadrantTextColorsDeriveFromCanvasTextColor() {
        const string source = "%%{init: {'theme': 'base', 'themeVariables': {'canvasTextColor': '#507090', 'quadrant2TextFill': '#abcdef'}}}%%\n"
            + "quadrantChart\nquadrant-1 One\nquadrant-2 Two\nquadrant-3 Three\nquadrant-4 Four";
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        foreach ((string text, string color) in new[] { ("One", "#507090"), ("Two", "#abcdef"), ("Three", "#466686"), ("Four", "#416181") })
            Assert.Equal(color, (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Mermaid13_QuadrantLabelsUseReferenceShadesAndEmptyChartCenters(bool hasPoints) {
        string source = "quadrantChart\nquadrant-1 One\nquadrant-2 Two\nquadrant-3 Three\nquadrant-4 Four"
            + (hasPoints ? "\nItem: [0.2, 0.8]" : "");
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(FlatSvg.EncodeToString(MermaidDiagram.Arrange(source,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions())).Root!;
        XElement quadrant = Assert.Single(root.Descendants(ns + "rect"), element => (string?)element.Attribute("fill") == "#ececfe");
        XElement label = Assert.Single(root.Descendants(ns + "text"), element => element.Value == "One");
        float y = float.Parse(label.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        float top = float.Parse(quadrant.Attribute("y")!.Value, CultureInfo.InvariantCulture);
        float height = float.Parse(quadrant.Attribute("height")!.Value, CultureInfo.InvariantCulture);
        if (hasPoints)
            Assert.True(y < top + (height / 4));
        else
            Assert.Equal(top + (height / 2), y, 1);
        foreach ((string text, string color) in new[] { ("One", "#1f2240"), ("Two", "#1a1d3b"), ("Three", "#151836"), ("Four", "#101331") })
            Assert.Equal(color, (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == text).Attribute("fill"));
    }

    [Fact]
    public void Mermaid13_DefaultQuadrantShadesFollowHostTextColor() {
        const string source = "quadrantChart\nquadrant-1 One\nquadrant-2 Two";
        DiagramTheme theme = DiagramTheme.Default with { Text = 0x507090 };
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = theme }), new RasterOptions());
        XNamespace ns = "http://www.w3.org/2000/svg";
        XElement root = XDocument.Parse(svg).Root!;
        Assert.Equal("#507090", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == "One").Attribute("fill"));
        Assert.Equal("#4b6b8b", (string?)Assert.Single(root.Descendants(ns + "text"), element => element.Value == "Two").Attribute("fill"));
    }

    [Theory]
    [InlineData("default", "#ececfe")]
    [InlineData("dark", "#1f2020")]
    [InlineData("forest", "#cde498")]
    [InlineData("neutral", "#eeeeee")]
    [InlineData("base", "#fff4dd")]
    public void Mermaid13_QuadrantFillsUseNamedThemeCanvas(string theme, string fill) {
        string source = $"%%{{init: {{'theme': '{theme}'}}}}%%\nquadrantChart\nA: [0.5, 0.5]";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains($"fill=\"{fill}\"", svg);
    }

    [Fact]
    public void Mermaid13_QuadrantCanvasColorOverridesPrimaryColor() {
        const string source = "%%{init: {'theme': 'base', 'themeVariables': {'primaryColor': '#123456', 'canvasItemBkg': '#abcdef', 'quadrant2Fill': '#345678'}}}%%\nquadrantChart\nA: [0.5, 0.5]";
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("fill=\"#abcdef\"", svg);
        Assert.Contains("fill=\"#345678\"", svg);
        Assert.Contains("fill=\"#b5d7f9\"", svg);
    }

    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static string Text(MermaidDocument document, SourceSpan span) => document.Text(span).ToString();

    private static QuadrantDiagram Diagram(MermaidDocument document) => document.Root.Children().GetEnumerator() is var e && e.MoveNext() ? e.Current.As<QuadrantDiagram>() : default;

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        var list = new List<T>();
        foreach (T item in document.Descendants<T>())
            list.Add(item);
        return list;
    }

    private static List<SyntaxKind> Kinds(SyntaxNode node) {
        var kinds = new List<SyntaxKind>();
        foreach (SyntaxNode child in node.Children())
            kinds.Add(child.Kind);
        return kinds;
    }

    private static DiagnosticCode[] Codes(MermaidDocument document) => [.. document.Diagnostics.ToArray().Select(diagnostic => diagnostic.Code)];

    [Fact]
    public void Tree_HoldsAxesQuadrantsAndPoints() {
        const string source = "quadrantChart\ntitle Reach\nx-axis Low Reach --> High Reach\ny-axis Engagement\nquadrant-1 Expand\nquadrant-4 Improve\nCampaign A: [0.3, 0.6]\n\"B: c\" : [ 1 , 0 ] %% c";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        QuadrantDiagram diagram = Diagram(document);
        Assert.Equal("quadrantChart", Text(document, diagram.KeywordSpan));
        Assert.Contains(QuadrantParser.Instance, MermaidPipeline.Default.Parsers);
        Assert.Equal([SyntaxKind.Title, SyntaxKind.QuadrantAxis, SyntaxKind.QuadrantAxis, SyntaxKind.QuadrantLabel, SyntaxKind.QuadrantLabel, SyntaxKind.QuadrantPoint, SyntaxKind.QuadrantPoint], Kinds(diagram.Node));
        List<QuadrantAxis> axes = All<QuadrantAxis>(document);
        Assert.Equal((QuadrantAxisKind.X, "Low Reach", "-->", "High Reach"), (axes[0].Axis, Text(document, axes[0].LowSpan), Text(document, axes[0].ArrowSpan), Text(document, axes[0].HighSpan)));
        Assert.Equal((QuadrantAxisKind.Y, "Engagement", false), (axes[1].Axis, Text(document, axes[1].LowSpan), axes[1].HasHigh));
        Assert.Equal([(1, "Expand"), (4, "Improve")], All<QuadrantLabel>(document).Select(label => (label.Index, label.Text.ToString())));
        List<QuadrantPoint> points = All<QuadrantPoint>(document);
        Assert.Equal([("Campaign A", 0.3, 0.6), ("\"B: c\"", 1, 0)], points.Select(point => (point.Name.ToString(), point.X, point.Y)));
        Assert.Equal(("1", "0"), (Text(document, points[1].XSpan), Text(document, points[1].YSpan)));
    }

    [Fact]
    public void PointsOutsideTheChart_AreLeftOutWithAWarning() {
        // As Mermaid 13 reads them: `0x5` is 5, `0a5` NaN and `0b1` 1; a point not in [0, 1] is not drawn (D226).
        const string source = "quadrantChart\nA: [0, 1]\nD: [0x5, 0.5]\nE: [0a5, 0b1]\nF: [0.000, 0.999]";
        using MermaidDocument document = Parse(source);
        Assert.Equal([5, double.NaN, 0], All<QuadrantPoint>(document).Skip(1).Select(point => point.X));
        PixelScene scene = MermaidDiagram.Arrange(document);
        Assert.Equal(["A", "F"], Assert.IsType<QuadrantContent>(scene.Chart!.Model.Content).Items.Select(item => item.Name));
        Diagnostic[] warnings = document.Diagnostics.ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.All(warnings, warning => Assert.Equal((DiagnosticSeverity.Warning, DiagnosticCode.ValueOutOfRange), (warning.Severity, warning.Code)));
        Assert.Equal(["D: [0x5, 0.5]", "E: [0a5, 0b1]"], warnings.Select(warning => Text(document, warning.Span)));
    }

    [Fact]
    public void StylesAndClasses_AreInTheTreeAndDrawnAsText() {
        const string source = "quadrantChart\nclassDef hot color: #ff0000, radius : 6\nA:::hot: [0.1, 0.2]\nB: [0.5, 0.5] radius: 12, stroke-width: 5px";
        using MermaidDocument document = Parse(source);
        Assert.Empty(document.Diagnostics.ToArray());
        StyleClassDefinition classDef = All<StyleClassDefinition>(document).Single();
        Assert.Equal("hot", Text(document, classDef.NamesSpan));
        List<QuadrantPoint> points = All<QuadrantPoint>(document);
        Assert.Equal("hot", Text(document, points[0].ClassSpan));
        Assert.Equal(("A", 0.1), (points[0].Name.ToString(), points[0].X));
        Assert.Equal([("color", "#ff0000"), ("radius", "6"), ("radius", "12"), ("stroke-width", "5px")], All<StyleDeclaration>(document).Select(style => (style.Property.ToString(), style.Value.ToString())));
        // Mermaid 13's text draws the points and drops the radius and stroke it cannot draw, with a warning (ascii.ts droppedStyle).
        Assert.True(QuadrantLayout.Arrange(document, 80, null, null, out _));
        Assert.Equal(DiagnosticCode.AsciiDropped, Assert.Single(Codes(document)));
        Assert.True(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("quadrantChart\nno colon", DiagnosticCode.InvalidPoint)]
    [InlineData("quadrantChart\nA: 0.1, 0.2", DiagnosticCode.InvalidPoint)]
    [InlineData("quadrantChart\nA: [0.1 0.2]", DiagnosticCode.InvalidPoint)]
    [InlineData("quadrantChart\nA: [0.1, 0.2] radius", DiagnosticCode.InvalidStyle)]
    [InlineData("quadrantChart\nA: [1.5, 0.2]", DiagnosticCode.InvalidValue)]
    [InlineData("quadrantChart\nA: [x, 0.2]", DiagnosticCode.InvalidValue)]
    [InlineData("quadrantChart\nclassDef", DiagnosticCode.InvalidStyle)]
    [InlineData("quadrantChart\nclassDef c color", DiagnosticCode.InvalidStyle)]
    public void MalformedLines_ReportOnceAndResume(string source, DiagnosticCode code) {
        using MermaidDocument document = new MermaidParserContext().ParseReused(source + "\nLater: [0.5, 0.5]", QuadrantParser.Instance);
        Assert.Equal(code, Assert.Single(Codes(document)));
        Assert.Equal("Later", All<QuadrantPoint>(document).Last().Name.ToString());
        Assert.False(MermaidDiagram.TryArrangeText(source, out _));
    }

    [Theory]
    [InlineData("quadrantChart\nX-AXIS Low --> High\nQUADRANT-2 C\nTitle T")]
    [InlineData("quadrantChartx-axis a")]
    [InlineData("quadrantChart\ntitle\nA: [0, 1]")]
    [InlineData("quadrantChart\nx-axis \"Urgent(* +=[\" -->")]
    [InlineData("quadrantChart\nquadrant-1 \"`md **b**`\" tail")]
    [InlineData("quadrantChart\nquadrant-1 a #amp; b")]
    [InlineData("quadrantChart\nquadrant-1 \"<b class=\"x\">y</b>\"")]
    public void InMermaidsGrammar_IsRead(string source) {
        using var context = new MermaidParserContext();
        Assert.Empty(Codes(context.ParseReused(source)));
        Assert.NotNull(MermaidDiagram.Arrange(source));
    }

    [Theory]
    [InlineData("quadrantChart\naccTitle:", DiagnosticCode.UnexpectedToken)]
    [InlineData("quadrantChart\nquadrant-1 \"open", DiagnosticCode.UnterminatedString)]
    [InlineData("quadrantChart\nquadrant-1 \"`a\"", DiagnosticCode.UnterminatedString)]
    [InlineData("quadrantChart\nquadrant-1 <b>y</b>", DiagnosticCode.UnexpectedToken)]
    [InlineData("quadrantChart\nclassDef c fill:#ff0000", DiagnosticCode.InvalidStyle)]
    [InlineData("quadrantChart\nA: [0.1, 0.2] color: #12", DiagnosticCode.InvalidStyle)]
    [InlineData("quadrantChart\nA: [.5, 0.5]", DiagnosticCode.InvalidValue)]
    [InlineData("quadrantChart\nclassDef  c radius: 1", DiagnosticCode.InvalidStyle)]
    [InlineData("quadrantChart\naccDescr { open", DiagnosticCode.UnclosedBlock)]
    [InlineData("quadrantChart\ntitle a\nquadrantChart", DiagnosticCode.UnexpectedToken)]
    [InlineData("quadrantChart\nquadrant-1 a: b", DiagnosticCode.UnexpectedToken)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        Assert.Equal(code, Codes(context.ParseReused(source))[0]);
    }

    [Theory]
    [InlineData("quadrantChart", 19, DiagnosticCode.LayoutFailed)]
    public void Layout_ReportsRendererLimits(string source, int width, DiagnosticCode code) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, QuadrantParser.Instance);
        Assert.False(document.HasErrors);
        Assert.False(QuadrantLayout.Arrange(document, width, null, null, out _));
        Assert.Equal(code, Assert.Single(Codes(document)));
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        var builder = new StringBuilder("quadrantChart\ntitle Big\nx-axis Low --> High\ny-axis Low --> High\nquadrant-1 A\nclassDef c color: #fff, radius: 3\n");
        for (int i = 0; i < 100; i++)
            builder.Append(CultureInfo.InvariantCulture, $"Point {i}:::c: [{i / 100.0}, {1 - (i / 100.0)}] radius: {(i % 9) + 1}\n");
        string source = builder.ToString();
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(100, All<QuadrantPoint>(document).Count);
        Assert.Equal(102, All<StyleDeclaration>(document).Count);
    }
    [Fact]
    public void Points_CountAgainstTheNodeBudget() {
        // diagram-quadrant limits.spec.ts: four points fit a budget of 4, and a budget of 2 refuses the third at its entry.
        const string chart = "quadrantChart\n  A: [0.1, 0.2]\n  B: [0.3, 0.4]\n  C: [0.5, 0.6]\n  D: [0.7, 0.8]\n";
        foreach ((int budget, string at) in new[] { (4, ""), (2, "C:") }) {
            using var context = new MermaidParserContext();
            MermaidDocument document = context.ParseReused(chart);
            PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = budget });
            if (at.Length == 0) {
                Assert.NotNull(scene);
                continue;
            }
            Assert.Null(scene);
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
            Assert.Equal(DiagnosticCode.TooManyNodes, error.Code);
            Assert.Equal(chart.IndexOf(at, StringComparison.Ordinal), error.Span.Start);
        }
    }

    [Fact]
    public void ManyPoints_DrawUpToMermaidsNodeLimit() {
        // Mermaid 13 takes 10,000 points (core maxNodes) and refuses the 10,001st; the text drawing numbers every point too.
        var source = new StringBuilder("quadrantChart\n");
        for (int i = 0; i < 10_000; i++)
            source.Append('p').Append(i).Append(": [").Append((i % 100 / 100.0).ToString(CultureInfo.InvariantCulture)).Append(", 0.5]\n");
        using (MermaidDocument document = SceneParser.Parse(source.ToString())) {
            Assert.True(QuadrantLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000 }, null, out PixelSceneBuilder scene, out _));
            Assert.False(document.HasErrors);
            Assert.Equal(10_000, scene.Labels.Count(label => label.Value.StartsWith('p')));
        }
        source.Append("over: [0.5, 0.5]\n");
        using (MermaidDocument over = SceneParser.Parse(source.ToString())) {
            Assert.False(QuadrantLayout.Arrange(over, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 10_000 }, null, out _, out _));
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(over.Diagnostics.ToArray(), diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Code);
        }
        var text = new StringBuilder("quadrantChart\n");
        for (int i = 0; i < 100; i++)
            text.Append('p').Append(i).Append(": [0.5, 0.5]\n");
        using (MermaidDocument document = SceneParser.Parse(text.ToString()))
            Assert.True(QuadrantLayout.Arrange(document, 80, null, CultureInfo.InvariantCulture, out _));
    }

    [Fact]
    public void AClassDefinedTwice_IsItsLastDefinition() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("quadrantChart\nP:::c: [0.1, 0.2]\nclassDef c color: #ff0000, radius: 9\nclassDef c radius: 6",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.DoesNotContain("#ff0000", svg, StringComparison.Ordinal);
        Assert.Contains("r=\"6\"", svg, StringComparison.Ordinal);
    }

    /// <summary>A point's ring is as wide as its author writes it, and a label with a glyph a reader's font may draw wider is held at its anchor, as in Mermaid 13.</summary>
    [Fact]
    public void RingsAndArrowLabels_AreDrawnAsWritten() {
        string svg = FlatSvg.EncodeToString(MermaidDiagram.Arrange("quadrantChart\nx-axis C -->\ny-axis D -->\nP: [0.1, 0.2] stroke-color: #00ff00, stroke-width: 5px, radius: 10",
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }), new RasterOptions());
        Assert.Contains("stroke=\"#00ff00\" stroke-width=\"5\"", svg, StringComparison.Ordinal);
        var texts = XDocument.Parse(svg).Descendants().Where(element => element.Name.LocalName == "text").ToDictionary(element => element.Value, element => element);
        Assert.Null(texts["D \u27f6"].Attribute("text-anchor"));
        Assert.Equal("469", texts["D \u27f6"].Attribute("y")!.Value);
        Assert.Null(texts["C \u27f6"].Attribute("text-anchor"));
        Assert.Equal("31", texts["C \u27f6"].Attribute("x")!.Value);
    }
}
