using System.Numerics;
using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowShadowTests {
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "shadows.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    private sealed class ShadowResolver(string value = "none") : IThemeValueResolver {
        internal SourceSpan Span;
        public bool TryResolve(string name, string source, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = value;
            if (name != "dropShadow" || source != "var(--shadow)")
                return false;
            Span = span;
            return true;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceShadowControls_PreserveDefaultsAndExplicitDisabling(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        bool expected = entry.GetProperty("expected").EnumerateArray().Any(node => node.GetProperty("shadow").GetBoolean());
        Assert.Equal(expected, scene.Commands.Any(command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Alpha is > 0 and < 255));
        Assert.Equal(entry.GetProperty("expected").GetArrayLength(), layout.Boxes.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("redux")]
    [InlineData("neo")]
    public void DisablingShadows_ChangesRasterInkWithoutChangingContentOrGeometry(string theme) {
        string source = $"%%{{init: {{'theme': '{theme}'}}}}%%\nagentflow-beta\nA[Task]";
        string disabledSource = $"%%{{init: {{'theme': '{theme}', 'themeVariables': {{'dropShadow': 'none'}}}}}}%%\nagentflow-beta\nA[Task]";
        PixelScene normal = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source));
        PixelScene disabled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(disabledSource));
        var options = new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 };
        Assert.Equal(normal.GetSize(options), disabled.GetSize(options));
        Assert.Equal(normal.Parts.Select(part => (part.Id, part.Text)), disabled.Parts.Select(part => (part.Id, part.Text)));
        var first = new RgbaRaster();
        var second = new RgbaRaster();
        normal.Rasterize(first, options);
        disabled.Rasterize(second, options);
        Assert.False(first.Pixels.Span.SequenceEqual(second.Pixels.Span));
    }

    [Theory]
    [InlineData("unknown")]
    [InlineData("drop-shadow(10px 6px 2px #123456)")]
    [InlineData("url(#external)")]
    public void UnsupportedShadowContext_ReportsItsSourceAndRetainsDefault(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'dropShadow': '{value}'}}}}}}%%\nagentflow-beta\nA");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'theme': 'neo'}}%%\nagentflow-beta\nA"));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(value[0] == 'd' ? DiagnosticCode.NotRendered : DiagnosticCode.ThemeVariableDropped, diagnostic.Code);
        Assert.Equal($"'{value}'", document.Text(diagnostic.Span).ToString());
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void ShadowResolver_UsesResolvedDisablingAndKeepsAuthoredRange() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'var(--shadow)'}}}%%\nagentflow-beta\nA");
        var resolver = new ShadowResolver();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ThemeValueResolver = resolver }));
        Assert.Equal("'var(--shadow)'", document.Text(resolver.Span).ToString());
        Assert.DoesNotContain("fill-opacity", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SourceThemeOptOut_IgnoresShadowOverridesAndDiagnostics() {
        const string body = "agentflow-beta\nA";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'themeVariables': {'dropShadow': 'unsupported'}}}%%\n" + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Fact]
    public void UnsupportedShadowWarning_RemainsSingleAcrossRetainedDocumentRedraws() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'var(--shadow)'}}}%%\nagentflow-beta\nA --> B");
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Single(document.Diagnostics.ToArray());
        foreach (float width in new[] { 320f, 640f, 960f })
            Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { Width = width }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, diagnostic.Code);
        Assert.Equal("'var(--shadow)'", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("drop-shadow(20px 14px 0 #123456)", 20, 14)]
    [InlineData("drop-shadow(-20px -14px #123456)", -20, -14)]
    [InlineData("drop-shadow(-100px 100px 0px #123456)", -100, 100)]
    [InlineData("drop-shadow(1.5px -2.25px #123456)", 1.5f, -2.25f)]
    public void LiteralShadow_PreservesAuthoredOffsetsColorAndVisibleCanvasBounds(string value, float dx, float dy) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"---\ntitle: Processing\n---\n%%{{init: {{'theme': 'neo', 'themeVariables': {{'dropShadow': '{value}'}}}}}}%%\nagentflow-beta\nA -->|Edge| B");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions());
        AgentflowSettings settings = AgentflowConfiguration.Agentflow(document, options);
        AgentflowShadow shadow = Assert.IsType<AgentflowShadow>(settings.Shadow);
        Assert.Equal(new Vector2(dx, dy), shadow.Offset);
        Assert.Equal(0x123456, shadow.Ink.Rgb);
        Assert.True(FlowchartPixelLayout.Arrange(document, options, "Processing", true, out PixelSceneBuilder? scene, out Vector2 size, out FlowchartPixelLayout? layout));
        PixelCommand[] masks = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0x123456).ToArray();
        Assert.Equal(2, masks.Length);
        foreach (PixelCommand mask in masks) {
            foreach (Vector2 point in scene.Points.Skip(mask.First).Take(mask.Count)) {
                Assert.InRange(point.X, 0, size.X);
                Assert.InRange(point.Y, 0, size.Y);
            }
        }
        Assert.Equal(2, layout.Boxes.Count);
        Assert.Single(layout.Drawn);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene rendered = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        var raster = new RgbaRaster();
        rendered.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        Assert.True(ContainsColor(raster, 0x123456));
    }

    [Theory]
    [InlineData("drop-shadow(100.01px 0 #123456)")]
    [InlineData("drop-shadow(0 -101 #123456)")]
    [InlineData("drop-shadow(1 2 -1 #123456)")]
    [InlineData("drop-shadow(1 2 3 #123456)")]
    [InlineData("drop-shadow(1 2 currentColor)")]
    [InlineData("drop-shadow(1em 2px #123456)")]
    [InlineData("drop-shadow(NaN 2px #123456)")]
    [InlineData("drop-shadow(1 2 #123456) drop-shadow(2 3 red)")]
    public void UnsupportedLiteralShadow_IsAtomicAndKeepsDefault(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'dropShadow': '{value}'}}}}}}%%\nagentflow-beta\nA");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal($"'{value}'", document.Text(diagnostic.Span).ToString());
        Assert.DoesNotContain("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void TransparentLiteralShadow_LeavesNoDefaultShadowOrExtraCanvas() {
        const string body = "agentflow-beta\nA";
        PixelScene transparent = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'drop-shadow(-100px 100px #12345600)'}}}%%\n" + body));
        PixelScene none = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'none'}}}%%\n" + body));
        Assert.Equal(SvgEncoder.EncodeToString(none, new RasterOptions()), SvgEncoder.EncodeToString(transparent, new RasterOptions()));
    }

    [Theory]
    [InlineData("task")]
    [InlineData("tool")]
    [InlineData("input")]
    [InlineData("decision")]
    [InlineData("refdoc")]
    [InlineData("action")]
    [InlineData("connector")]
    [InlineData("card")]
    public void LiteralShadow_PreservesEveryVisibleRoleAndCollapsedProjection(string role) {
        string body = role switch {
            "connector" => "connector A[Service]",
            "card" => "flow work[Work]@{view: collapsed}\nHidden\nend",
            _ => $"A@{{shape: {role}, label: Example}}",
        };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'drop-shadow(-20px 20px #123456)'}}}%%\nagentflow-beta\n" + body);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions());
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes);
        Assert.Equal(role == "card", box.IsCollapsed);
        Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0x123456);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("drop-shadow(-4px 8px rgba(18, 52, 86, 0.5))")]
    [InlineData("drop-shadow(-4 8 0 #12345680)")]
    public void LiteralShadow_PreservesColorAlphaAndNestedColorSyntax(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'dropShadow': '{value}'}}}}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions());
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out _));
        PixelCommand mask = Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.FillPolygon && command.Ink.Rgb == 0x123456);
        Assert.Equal(128, mask.Ink.Alpha);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ShadowResolver_CanSupplyALiteralWhileRetainingAuthoredRange() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'var(--shadow)'}}}%%\nagentflow-beta\nA");
        var resolver = new ShadowResolver("drop-shadow(20px 20px #123456)");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { ThemeValueResolver = resolver }));
        Assert.Contains("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Equal("'var(--shadow)'", document.Text(resolver.Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiteralFrameShadow_PreservesFillPolicyStrokeAlphaAndCanvasBounds(bool filled) {
        using var context = new MermaidParserContext();
        string fill = filled ? ",fill:#ddeeff" : "";
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'drop-shadow(-100px 100px #12345680)'}}}%%\nagentflow-beta\nflow frame[Frame]\nA\nend\nstyle frame stroke-width:8px" + fill);
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions());
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out Vector2 size, out FlowchartPixelLayout? layout));
        FlowchartPixelLayout.Box frame = Assert.Single(layout.Boxes, box => box.IsCluster);
        Assert.Equal(filled, frame.Fill is not null);
        Assert.Equal(8 * PixelScene.LinePixel, frame.StrokeWidth);
        PixelCommand[] shadows = scene.Commands.Where(command => command.Ink.Rgb == 0x123456).ToArray();
        Assert.Equal(2, shadows.Length);
        Assert.All(shadows, command => Assert.Equal(128, command.Ink.Alpha));
        if (filled) {
            Assert.All(shadows, command => Assert.Equal(PixelCommandKind.FillPolygon, command.Kind));
        }
        else {
            PixelCommand outline = Assert.Single(shadows, command => command.Kind == PixelCommandKind.StrokePolygon);
            Assert.Equal(8 * PixelScene.LinePixel, outline.Width);
            foreach (Vector2 point in scene.Points.Skip(outline.First).Take(outline.Count)) {
                Assert.InRange(point.X - 4, 0, size.X);
                Assert.InRange(point.X + 4, 0, size.X);
                Assert.InRange(point.Y - 4, 0, size.Y);
                Assert.InRange(point.Y + 4, 0, size.Y);
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void LiteralUnfilledFrameShadow_RetainsTheAuthoredDashPattern() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'dropShadow': 'drop-shadow(20px 20px #12345680)'}}}%%\nagentflow-beta\nflow frame[Frame]\nA\nend\nstyle frame stroke-dasharray:6 3");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions());
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        PixelCommand outline = Assert.Single(scene.Commands, command => command.Kind == PixelCommandKind.StrokePolygon && command.Ink.Rgb == 0x123456);
        Assert.True(outline.Dotted);
        Assert.Equal((6f, 3f), outline.Pattern);
        Assert.Equal(128, outline.Ink.Alpha);
        PixelScene rendered = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Contains("stroke-dasharray=\"6 3\"", SvgEncoder.EncodeToString(rendered, new RasterOptions()));
        var raster = new RgbaRaster();
        rendered.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        FlowchartPixelLayout.Box frame = Assert.Single(layout.Boxes, box => box.IsCluster);
        int y = (int)MathF.Floor(frame.Outline.Max(point => point.Y) + 20);
        int left = (int)MathF.Ceiling(frame.Outline.Min(point => point.X) + 24);
        int right = (int)MathF.Floor(frame.Outline.Max(point => point.X) + 16);
        bool ink = false, gap = false;
        for (int x = left; x < right; x++) {
            byte red = raster.Pixels.Span[((y * raster.Width) + x) * 4];
            ink |= red < 250;
            gap |= red == 255;
        }
        Assert.True(ink, "The translated frame must retain visible shadow dashes.");
        Assert.True(gap, "The translated frame must retain unpainted gaps between the dashes.");
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static bool ContainsColor(RgbaRaster raster, int color) {
        for (int i = 0; i < raster.Pixels.Length; i += 4) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(i, 4);
            if (pixel[0] == ((color >> 16) & 255) && pixel[1] == ((color >> 8) & 255) && pixel[2] == (color & 255))
                return true;
        }
        return false;
    }
}
