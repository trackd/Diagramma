using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowStrokeSettingsTests {
    private sealed class MetricResolver : IThemeValueResolver {
        internal readonly Dictionary<string, SourceSpan> Spans = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = name == "strokeWidth" ? "2.5px" : "12";
            if (name is not ("strokeWidth" or "radius") || !value.StartsWith("var(", StringComparison.Ordinal))
                return false;
            Spans.Add(name, span);
            return true;
        }
    }
    [Fact]
    public void StrokeAndRadius_ApplyBeforeAuthoredNodeAndLinkStyles() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'default', 'themeVariables': {'strokeWidth': '5px', 'radius': 18}}}%%\nagentflow-beta\nA -->|Edge| B\nstyle A stroke-width:2px\nlinkStyle default stroke-width:7px");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(2 * PixelScene.LinePixel, layout.Boxes[0].StrokeWidth);
        Assert.Equal(5 * PixelScene.LinePixel, layout.Boxes[1].StrokeWidth);
        Assert.All(layout.Boxes, box => Assert.Equal(18, box.CornerRadius));
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Width == 2 * PixelScene.LinePixel && command.Radius == 18);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Width == 5 * PixelScene.LinePixel && command.Radius == 18);
        Assert.Contains(scene.Commands, command => command.Kind is PixelCommandKind.StrokeBezier or PixelCommandKind.StrokePolyline && command.Width == 7 * PixelScene.LinePixel);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ZeroRadius_UsesSquareContoursForGradientDrawingAndHitAreas() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'strokeWidth': 5, 'radius': 0}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes);
        Assert.Equal(0, box.CornerRadius);
        Assert.Equal(4, box.Outline.Length);
        Assert.Equal(4, scene.Commands.Count(command => command.Kind == PixelCommandKind.FillGradientPolygon));
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.FillRectangle && command.Radius == 0);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ZeroStrokeWidth_LeavesFillAndTextWithoutGradientInk() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'strokeWidth': 0}}}%%\nagentflow-beta\nA[Visible task]");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(0, Assert.Single(layout.Boxes).StrokeWidth);
        Assert.DoesNotContain(scene.Commands, command => command.Kind == PixelCommandKind.FillGradientPolygon);
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.FillRectangle);
        Assert.Contains(scene.Labels, label => label.Value == "Visible task");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void OversizedRadius_IsClampedToTheAvailableNodeHeight() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'default', 'themeVariables': {'radius': 10000}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes);
        Assert.Equal(1, layout.Graph.Items.Length);
        LayeredGraph.Item item = layout.Graph.Items[0];
        Assert.Equal(10000, box.CornerRadius);
        PixelCommand rectangle = Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle);
        Assert.Equal(MathF.Min(item.Width, item.Height) / 2, rectangle.Radius);
        Assert.All(box.Outline, point => {
            Assert.True(float.IsFinite(point.X));
            Assert.True(float.IsFinite(point.Y));
        });
    }

    [Fact]
    public void GlobalMetrics_RetainFixedFlowFrameAndCollapsedCardConventions() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'strokeWidth': 8, 'radius': 0}}}%%\nagentflow-beta\nflow expanded[Expanded]\nA\nend\nflow card[Card]@{view: collapsed}\nB\nend");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        // Mermaid 13 draws the expanded frame 0.75 wide whatever the theme's strokeWidth (render.ts FRAME_WIDTH).
        Assert.Equal(0.75f * PixelScene.LinePixel, Assert.Single(layout.Boxes, box => box.IsCluster).StrokeWidth);
        FlowchartPixelLayout.Box card = Assert.Single(layout.Boxes, box => box.IsCollapsed);
        Assert.Equal(8 * PixelScene.LinePixel, card.StrokeWidth);
        Assert.Equal(10, card.CornerRadius);
        Assert.Equal(0, Assert.Single(layout.Boxes, box => !box.IsCluster && !box.IsCollapsed).CornerRadius);
    }

    [Theory]
    [InlineData("strokeWidth", "-1px")]
    [InlineData("strokeWidth", "10000.1px")]
    [InlineData("strokeWidth", "NaN")]
    [InlineData("strokeWidth", "2em")]
    [InlineData("strokeWidth", "var(--width)")]
    [InlineData("radius", "-1")]
    [InlineData("radius", "10000.1")]
    [InlineData("radius", "Infinity")]
    [InlineData("radius", "50%")]
    [InlineData("radius", "var(--radius)")]
    public void UnsupportedMetric_ReportsOriginalValueAndKeepsThemeDefaults(string key, string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'{key}': '{value}'}}}}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes);
        Assert.Equal(2 * PixelScene.LinePixel, box.StrokeWidth);
        Assert.Equal(3, box.CornerRadius);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(value.StartsWith("10000.1", StringComparison.Ordinal) ? DiagnosticCode.NotRendered : DiagnosticCode.ThemeVariableDropped, diagnostic.Code);
        Assert.Equal($"'{value}'", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void SourceThemeOptOut_IgnoresStrokeAndRadiusOverrides() {
        const string body = "agentflow-beta\nA --> B";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'themeVariables': {'strokeWidth': 'invalid', 'radius': 0}}}%%\n" + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void MetricResolver_PreservesFractionalWidthsAndOriginalSourceSpans() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'default', 'themeVariables': {'strokeWidth': 'var(--width)', 'radius': 'var(--radius)'}}}%%\nagentflow-beta\nA --> B");
        var resolver = new MetricResolver();
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.All(layout.Boxes, box => {
            Assert.Equal(2.5f * PixelScene.LinePixel, box.StrokeWidth);
            Assert.Equal(12, box.CornerRadius);
        });
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.StrokeRectangle && command.Width == 2.5f * PixelScene.LinePixel && command.Radius == 12);
        Assert.Contains(scene.Commands, command => command.Kind is PixelCommandKind.StrokeBezier or PixelCommandKind.StrokePolyline && command.Width == 2.5f * PixelScene.LinePixel);
        Assert.Equal("'var(--width)'", document.Text(resolver.Spans["strokeWidth"]).ToString());
        Assert.Equal("'var(--radius)'", document.Text(resolver.Spans["radius"]).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("neo", 2)]
    [InlineData("redux", 2)]
    [InlineData("default", 1)]
    public void ThemeDefaults_UseTheirNodeAndEdgeStrokeWidths(string theme, float width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': '{theme}'}}}}%%\nagentflow-beta\nA --> B");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.All(layout.Boxes, box => Assert.Equal(width * PixelScene.LinePixel, box.StrokeWidth));
        Assert.Contains(scene.Commands, command => command.Kind is PixelCommandKind.StrokeBezier or PixelCommandKind.StrokePolyline && command.Width == width * PixelScene.LinePixel);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
