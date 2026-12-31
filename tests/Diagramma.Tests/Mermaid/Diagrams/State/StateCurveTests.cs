using System.Numerics;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateCurveTests {
    private const string Body = "stateDiagram-v2\nA --> B\nB --> C\nA --> C\nC --> D\nD --> A\nnote right of B: Preserve this note";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LinearCurves_KeepRoutesAndSourceConnectionsWithStraightControlPoints(bool modern) {
        using var context = new MermaidParserContext();
        // Linear and basis share the places of boxes and the ends of lines (Mermaid 13's curveRouting: neither is stepped); a curve
        // may also turn onto a level of its gap.
        PixelGraph baseline = Graph(context.ParseReused(Init("'state':{'curve':'basis'}")), modern);
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':'linear'}"));
        PixelGraph actual = Graph(document, modern);
        Draw(baseline);
        PixelScene scene = Draw(actual);
        Assert.Contains(baseline.Drawn, drawn => HasTurn(drawn.Curve));
        Assert.All(actual.Drawn, drawn => Assert.False(HasTurn(drawn.Curve)));
        for (int i = 0; i < baseline.Graph.Items.Length; i++)
            Assert.Equal(baseline.Graph.Items[i].Center, actual.Graph.Items[i].Center);
        for (int i = 0; i < baseline.Drawn.Count; i++) {
            for (int end = 0; end < 2; end++) {
                Vector2 curved = end == 0 ? baseline.Drawn[i].Route[0] : baseline.Drawn[i].Route[^1], line = end == 0 ? actual.Drawn[i].Route[0] : actual.Drawn[i].Route[^1];
                Assert.Equal(curved.X, line.X, 0.1f);
                Assert.Equal(curved.Y, line.Y, 0.1f);
            }
        }

        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            Assert.True(edge.Directed);
            Assert.Contains("-->", document.Text(edge.SourceSpan!.Value).ToString());
        }
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(scene.GetSize(), (raster.Width, raster.Height));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    public static TheoryData<bool, string> Directions() {
        var data = new TheoryData<bool, string>();
        foreach (bool modern in new[] { false, true }) {
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" })
                data.Add(modern, direction);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Directions))]
    public void StepAndRoundedCurves_UseTheAuthoredOrthogonalTurnsEvenForTwoPointRoutes(bool modern, string direction) {
        using var context = new MermaidParserContext();
        string body = "stateDiagram-v2\ndirection " + direction + "\nA --> B\nA --> C";
        PixelGraph stepped = Graph(context.ParseReused(Init("'state':{'curve':'step'}", body)), modern);
        PixelGraph rounded = Graph(context.ParseReused(Init("'state':{'curve':'rounded'}", body)), modern);
        Draw(stepped);
        Draw(rounded);
        Assert.All(stepped.Drawn, drawn => {
            Assert.False(HasTurn(drawn.Curve));
            for (int i = 0; i + 3 < drawn.Curve.Length; i += 3) {
                Vector2 delta = drawn.Curve[i + 3] - drawn.Curve[i];
                Assert.True(MathF.Abs(delta.X) < 0.01f || MathF.Abs(delta.Y) < 0.01f);
            }
        });
        Assert.Contains(rounded.Drawn, drawn => HasTurn(drawn.Curve));
    }

    [Theory]
    [InlineData("'curve':'linear'")]
    [InlineData("'curve':'basis','state':{'curve':'linear'}")]
    [InlineData("'state':{'curve':'linear'},'curve':'basis'")]
    [InlineData("'curve':'linear','state':{'curve':null}")]
    [InlineData("'flowchart':{'curve':'step'},'swimlane':{'curve':'step'},'curve':'linear'")]
    public void CurveScope_UsesStateThenRootAndKeepsOtherFamiliesSeparate(string settings) {
        using var context = new MermaidParserContext();
        string expected = Svg(Draw(Graph(context.ParseReused(Init("'state':{'curve':'linear'}")), true)));
        MermaidDocument document = context.ParseReused(Init(settings));
        Assert.Equal(expected, Svg(Draw(Graph(document, true))));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("bumpX")]
    [InlineData("bumpY")]
    [InlineData("cardinal")]
    [InlineData("catmullRom")]
    [InlineData("monotoneX")]
    [InlineData("monotoneY")]
    [InlineData("natural")]
    public void NativeCurvedAliases_UseTheSharedBasisDrawing(string name) {
        using var context = new MermaidParserContext();
        string expected = Svg(Draw(Graph(context.ParseReused(Init("'state':{'curve':'basis'}")), true)));
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':'" + name + "'}"));
        Assert.Equal(expected, Svg(Draw(Graph(document, true))));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("'bogus'")]
    [InlineData("'stepping'")]
    [InlineData("'roundish'")]
    [InlineData("false")]
    [InlineData("[1]")]
    [InlineData("{'bad':1}")]
    public void UnsupportedCurves_WarnAtTheirValueAndKeepTheDefaultDrawing(string value) {
        using var context = new MermaidParserContext();
        string expected = Svg(Draw(Graph(context.ParseReused(Body), true)));
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':" + value + "}"));
        Assert.Equal(expected, Svg(Draw(Graph(document, true))));
        _ = Draw(Graph(document, true));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void AbsentOrNullCurves_KeepUnconfiguredPixelsAndCellsUnchanged() {
        using var context = new MermaidParserContext();
        string expected = Svg(Draw(Graph(context.ParseReused(Body), true)));
        foreach (string settings in new[] { "'state':{'curve':null}", "'curve':null", "'flowchart':{'curve':'step'},'swimlane':{'curve':'step'}" }) {
            MermaidDocument document = context.ParseReused(Init(settings));
            Assert.Equal(expected, Svg(Draw(Graph(document, true))));
            Assert.Empty(document.Diagnostics.ToArray());
        }
        string cells = Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Body, new TextLayoutOptions { Width = 160 })).ToText();
        Assert.Equal(cells, Assert.IsType<TextScene>(MermaidDiagram.ArrangeText(Init("'state':{'curve':'linear'}"), new TextLayoutOptions { Width = 160 })).ToText());
    }

    [Theory]
    // A self-transition is drawn rounded whatever the curve (Mermaid 13's drawEdgeRoute); linear routes are not stepped,
    // so its loop is laid out apart from the stepped default and is checked on its own.
    [InlineData("step")]
    [InlineData("rounded")]
    public void SelfTransitions_KeepTheirDefaultLoopShape(string curve) {
        using var context = new MermaidParserContext();
        const string body = "stateDiagram-v2\nA --> A";
        PixelGraph baseline = Graph(context.ParseReused(body), true);
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':'" + curve + "'}", body));
        PixelGraph actual = Graph(document, true);
        Assert.Equal(Svg(Draw(baseline)), Svg(Draw(actual)));
        Assert.True(HasTurn(Assert.Single(actual.Drawn).Curve));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("---\nconfig:\n  state:\n    curve: linear\n---\n")]
    [InlineData("---\nconfig: {curve: step, state: {curve: basis}}\n---\n%%{init:{'state':{'curve':'linear'}}}%%\n")]
    public void YamlAndInitCurvePrecedence_ReachTheSameDrawing(string preamble) {
        using var context = new MermaidParserContext();
        string expected = Svg(Draw(Graph(context.ParseReused(Init("'state':{'curve':'linear'}")), true)));
        MermaidDocument document = context.ParseReused(preamble + Body);
        Assert.Equal(expected, Svg(Draw(Graph(document, true))));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void WarmedCurveReads_KeepTheValueSpanWithoutAllocationsOrHostState() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':'linear'}"));
        ThemeReader.CurveSetting first = StateConfiguration.StateGeometry(document).Curve;
        Assert.Equal(ThemeReader.CurveKind.Linear, first.Kind);
        Assert.Equal("'linear'", document.Text(first.Span).ToString());
        ThemeReader.CurveSetting read = default;
        void Read() {
            read = StateConfiguration.StateGeometry(document).Curve;
        }
        for (int i = 0; i < 10; i++)
            Read();
        Assert.Equal(0, Allocations.Measure(Read));
        Assert.Equal(first, read);
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.Equal(first, StateConfiguration.StateGeometry(document).Curve);
        Assert.Equal(ThemeReader.CurveKind.Absent, StateConfiguration.StateGeometry(context.ParseReused(Body)).Curve.Kind);
    }

    [Fact]
    public void StateCurves_DoNotChangeFlowchartDrawing() {
        const string body = "flowchart TD\nA --> B\nA --> C\nB --> D\nC --> D\nD --> A";
        string baseline = Svg(Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body)));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'state':{'curve':'step'}", body));
        Assert.Equal(baseline, Svg(Assert.IsType<PixelScene>(OrNull.Arrange(document))));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static string Init(string settings, string body = Body) => "%%{init:{" + settings + "}}%%\n" + body;
    private static PixelGraph Graph(MermaidDocument document, bool modern) => Assert.IsType<PixelGraph>(StateLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
    private static PixelScene Draw(PixelGraph graph) {
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        return builder.Build(size.X, size.Y, theme: DiagramTheme.Classic);
    }
    private static string Svg(PixelScene scene) => SvgEncoder.EncodeToString(scene, new RasterOptions());
    private static bool HasTurn(Vector2[] curve) {
        for (int i = 0; i + 3 < curve.Length; i += 3) {
            Vector2 chord = curve[i + 3] - curve[i];
            for (int control = 1; control <= 2; control++) {
                Vector2 arm = curve[i + control] - curve[i];
                if (MathF.Abs((chord.X * arm.Y) - (chord.Y * arm.X)) > 0.01f)
                    return true;
            }
        }
        return false;
    }
}
