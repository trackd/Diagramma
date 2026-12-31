using System.Globalization;
using System.Numerics;
using System.Text;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

public sealed class RemainingGeometryConfigurationTests {
    private const string Tree = "treemap-beta\n\"Budget\"\n  \"Build\": 6\n  \"Test\": 3\n  \"Docs\": 1";
    private const string Usecase = "usecase-beta\nactor Reader\nB(\"Read documents\")\nReader --> B";
    private const string Wardley = "wardley-beta\ncomponent Tea [0.79, 0.61]\ncomponent Kettle [0.43, 0.35]\nTea -> Kettle";

    [Theory]
    [InlineData("treemap", "padding", Tree)]
    [InlineData("usecase", "actorFontSize", Usecase)]
    [InlineData("wardley-beta", "nodeRadius", Wardley)]
    public void InvalidMetrics_WarnAtTheirValueOnceAndKeepTheSourceDrawable(string family, string key, string body) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"" + family + "\":{\"" + key + "\":-1}}}%%\n" + body);
        for (int retry = 0; retry < 2; retry++) {
            Assert.IsType<PixelScene>(OrNull.Arrange(document));
            Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
            Assert.Equal("-1", document.Text(warning.Span).ToString());
        }
    }

    [Fact]
    public void WardleyExcessivePadding_WarnsAndUsesAUsablePlot() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"wardley-beta\":{\"padding\":500}}}%%\n" + Wardley);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("500", document.Text(warning.Span).ToString());
        XElement circle = Xml(scene).Descendants().First(element => element.Name.LocalName == "circle");
        Assert.InRange(Number(circle, "cx"), 48, 852);
        Assert.InRange(Number(circle, "cy"), 48, 552);
    }

    [Fact]
    public void TreemapGroupDepth_AllowsLeavesInsideTheLastPermittedGroup() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Tree);
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { MaxDepth = 1 }));
        Assert.Empty(document.Diagnostics.ToArray());
        document = context.ParseReused("treemap-beta\n\"Outer\"\n  \"Inner\"\n    \"Leaf\": 1");
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxDepth = 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NestingTooDeep, diagnostic.Code);
        Assert.Contains("Leaf", document.Text(diagnostic.Span).ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreemapShowValues_HidesNumbersWithoutChangingTheData(bool modern) {
        PixelScene shown = Render("treemap", "\"showValues\":true", Tree, modern);
        PixelScene hidden = Render("treemap", "\"showValues\":false", Tree, modern);
        Assert.Contains(Text(shown), value => value == "6");
        Assert.DoesNotContain(Text(hidden), value => double.TryParse(value, CultureInfo.InvariantCulture, out _));
        Assert.Contains("Build", Text(hidden));
        Assert.Equal(Assert.IsType<TreeContent>(shown.Chart!.Model.Content).Items,
            Assert.IsType<TreeContent>(hidden.Chart!.Model.Content).Items);
        Assert.Equal(shown.GetSize(), hidden.GetSize());
    }

    [Theory]
    [InlineData("nodeWidth", false)]
    [InlineData("nodeWidth", true)]
    [InlineData("nodeHeight", false)]
    [InlineData("nodeHeight", true)]
    public void TreemapDimensions_UseTenPixelsPerConfiguredUnit(string key, bool modern) {
        (int Width, int Height) small = Render("treemap", "\"" + key + "\":40", Tree, modern).GetSize();
        (int Width, int Height) large = Render("treemap", "\"" + key + "\":80", Tree, modern).GetSize();
        if (key == "nodeWidth") {
            Assert.Equal(400, large.Width - small.Width);
            Assert.Equal(small.Height, large.Height);
        }
        else {
            Assert.Equal(400, large.Height - small.Height);
            Assert.Equal(small.Width, large.Width);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TreemapPadding_IncreasesLeafInsetsAndDiagramPaddingAddsOuterSpace(bool modern) {
        PixelScene small = Render("treemap", "\"padding\":2,\"diagramPadding\":10", Tree, modern);
        PixelScene inset = Render("treemap", "\"padding\":20,\"diagramPadding\":10", Tree, modern);
        PixelScene outer = Render("treemap", "\"padding\":2,\"diagramPadding\":40", Tree, modern);
        // Mermaid 13's default theme draws leaves opaque in a stronger tint of their section's slot; the classic look, translucent.
        XElement Leaf(PixelScene scene) {
            return Xml(scene).Descendants().First(element => element.Name.LocalName == "rect" && (modern
            ? (string?)element.Attribute("fill") == "#f9dcfd"
            : element.Attribute("fill-opacity") is not null && Number(element, "fill-opacity") is > 0 and < 0.4f));
        }

        Assert.True(Number(Leaf(inset), "width") < Number(Leaf(small), "width"));
        Assert.Equal(60, outer.GetSize().Width - small.GetSize().Width);
        Assert.Equal(60, outer.GetSize().Height - small.GetSize().Height);
    }

    [Fact]
    public void TreemapBudgets_AllowMoreThanSixtyFourAndRetryWithoutDuplicateErrors() {
        var source = new StringBuilder("treemap-beta\n");
        for (int i = 0; i < 65; i++)
            source.Append('"').Append('A').Append(i).Append("\": 1\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, MaxNodes = 64 };
        for (int retry = 0; retry < 2; retry++) {
            Assert.Null(OrNull.Arrange(document, options));
            Assert.Equal(DiagnosticCode.TooManyNodes, Assert.Single(document.Diagnostics.ToArray()).Code);
        }
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options with { MaxNodes = 65 }));
        Assert.Equal(65, Assert.IsType<TreeContent>(scene.Chart!.Model.Content).Items.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UsecaseMinimumWidthAndRankSpacing_ReserveRoomForNodesAndConnections(bool modern) {
        PixelScene scene = Render("usecase", "\"minNodeWidth\":350,\"rankSpacing\":180", Usecase, modern);
        (Vector2 Min, Vector2 Max) actor = Bounds(scene, "Reader");
        (Vector2 Min, Vector2 Max) usecase = Bounds(scene, "B");
        // Hit bounds approximate the ellipse with a polygon rather than its exact extrema.
        Assert.True(usecase.Max.X - usecase.Min.X >= 349.9f, $"Width: {usecase.Max.X - usecase.Min.X}");
        Assert.True(usecase.Min.X - actor.Max.X >= 179.99f, $"Rank gap: {usecase.Min.X - actor.Max.X}");
        PixelScene inset = Render("usecase", "\"diagramPadding\":45", Usecase, modern);
        PixelScene baseline = Render("usecase", "\"diagramPadding\":15", Usecase, modern);
        Assert.Equal(30, Bounds(inset, "Reader").Min.X - Bounds(baseline, "Reader").Min.X, 2);
        Assert.Equal(30, Bounds(inset, "Reader").Min.Y - Bounds(baseline, "Reader").Min.Y, 2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UsecaseRoleFonts_ApplySizeAndWeightToTheCorrectLabels(bool modern) {
        PixelScene scene = Render("usecase", "\"actorFontSize\":28,\"actorFontWeight\":\"bold\",\"usecaseFontSize\":22,\"usecaseFontWeight\":\"normal\"", Usecase, modern);
        XDocument svg = Xml(scene);
        XElement actor = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Reader");
        // At 22 px the label wraps at usecase.wrappingWidth's 120, as Mermaid 13 wraps it: each line takes the font.
        XElement[] usecaseLines = svg.Descendants().Where(element => element.Name.LocalName == "text" && element.Value is "Read" or "documents" or "Read documents").ToArray();
        Assert.Equal("Read documents", string.Join(' ', usecaseLines.Select(element => element.Value)));
        Assert.Equal(28, Number(actor, "font-size"));
        Assert.Equal("bold", (string?)actor.Attribute("font-weight"));
        Assert.All(usecaseLines, usecase => {
            Assert.Equal(22, Number(usecase, "font-size"));
            Assert.Null(usecase.Attribute("font-weight"));
        });
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Node), part => Assert.True(part.SourceSpan.HasValue));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WardleyCanvasAndPadding_ProjectTheAuthoredCoordinates(bool modern) {
        PixelScene scene = Render("wardley-beta", "\"width\":1000,\"height\":700,\"padding\":100", Wardley, modern);
        Assert.Equal((1000, 700), scene.GetSize());
        XDocument svg = Xml(scene);
        XElement tea = svg.Descendants().First(element => element.Name.LocalName == "circle" && Number(element, "r") == 6);
        Assert.Equal(100 + (0.61f * 800), Number(tea, "cx"), 2);
        Assert.Equal(600 - (0.79f * 500), Number(tea, "cy"), 2);
        PixelScene explicitSize = Render("wardley-beta", "\"width\":1000,\"height\":700", "wardley-beta\nsize [600, 400]\ncomponent Tea [0.5, 0.5]", modern);
        Assert.Equal((600, 400), explicitSize.GetSize());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WardleyRadiusAndLabelOffset_ResizeTheGlyphAndMoveOnlyAutomaticLabels(bool modern) {
        PixelScene scene = Render("wardley-beta", "\"nodeRadius\":20,\"nodeLabelOffset\":30", Wardley, modern);
        XDocument svg = Xml(scene);
        XElement circle = svg.Descendants().First(element => element.Name.LocalName == "circle");
        Assert.Equal(20, Number(circle, "r"));
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Tea");
        Assert.Equal(30, Number(label, "x") - Number(circle, "cx"), 2);
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Node), part => Assert.True(part.SourceSpan.HasValue));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WardleyFontRolesAndGrid_AreIndependent(bool modern) {
        PixelScene scene = Render("wardley-beta", "\"axisFontSize\":24,\"labelFontSize\":18,\"showGrid\":true", Wardley, modern);
        PixelScene hidden = Render("wardley-beta", "\"axisFontSize\":24,\"labelFontSize\":18,\"showGrid\":false", Wardley, modern);
        XDocument svg = Xml(scene);
        XElement axis = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Evolution");
        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Tea");
        Assert.Equal(24, Number(axis, "font-size"));
        Assert.Equal(18, Number(label, "font-size"));
        // Mermaid 13 dashes the grid 2 6 (diagram-wardley render.ts drawGrid), which the SVG writes as polylines.
        static int Lines(PixelScene value) {
            return Xml(value).Descendants().Count(element => element.Name.LocalName is "line" or "polyline");
        }

        Assert.Equal(6, Lines(scene) - Lines(hidden));
        Assert.Equal(scene.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)),
            hidden.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)));
    }

    private static PixelScene Render(string family, string settings, string body, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"" + family + "\":{" + settings + "}}}%%\n" + body);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }
    private static XDocument Xml(PixelScene scene) => XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions { LineWidth = 1 }));
    private static IEnumerable<string> Text(PixelScene scene) => Xml(scene).Descendants().Where(element => element.Name.LocalName == "text").Select(element => element.Value);
    private static float Number(XElement element, string attribute) => float.Parse(element.Attribute(attribute)!.Value, CultureInfo.InvariantCulture);
    private static (Vector2 Min, Vector2 Max) Bounds(PixelScene scene, string id) => scene.PartBounds(
        Assert.Single(scene.Parts.Select((part, index) => (part, index)), item => item.part.Id == id).index);
}
