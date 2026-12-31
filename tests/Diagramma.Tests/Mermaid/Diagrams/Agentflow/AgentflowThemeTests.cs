using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowThemeTests {
    private sealed class PaletteResolver : IThemeValueResolver {
        internal readonly List<(string Name, string Value, SourceSpan Span)> Calls = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            Calls.Add((name, value, span));
            resolved = "['#123456']";
            return name == "borderColorArray" && value == "var(--role-colors)";
        }
    }
    private static readonly JsonDocument Corpus = JsonDocument.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Agentflow", "themes.json")));
    public static TheoryData<string> Cases() => new(Corpus.RootElement.GetProperty("cases").EnumerateArray()
        .Select(entry => entry.GetProperty("id").GetString()!));

    [Theory]
    [MemberData(nameof(Cases))]
    public void ReferenceThemes_RetainRoleFlowAndAuthorColors(string id) {
        JsonElement entry = Corpus.RootElement.GetProperty("cases").EnumerateArray().Single(entry => entry.GetProperty("id").GetString() == id);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Empty(document.Diagnostics.ToArray());
        LayoutSettings themed = ThemeReader.Apply(document, options);
        Assert.True(FlowchartPixelLayout.Arrange(document, themed, null, false, out _, out _, out FlowchartPixelLayout? layout));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        JsonElement[] expected = entry.GetProperty("expected").EnumerateArray().ToArray();
        Assert.Equal(expected.Length, layout.Boxes.Count);
        foreach (JsonElement node in expected) {
            FlowchartPixelLayout.Box box = Assert.Single(layout.Boxes, box => new FlowchartNode(new SyntaxNode(document, box.Row)).Id.SequenceEqual(node.GetProperty("id").GetString()));
            Assert.Equal(node.GetProperty("fill").GetString(), box.Fill is { } fill ? $"#{fill:x6}" : null);
            if (node.TryGetProperty("gradient", out JsonElement gradient)) {
                if (!node.TryGetProperty("strokeWidth", out JsonElement width) || width.GetSingle() > 0) {
                    Assert.Contains("<linearGradient", svg);
                    foreach (JsonElement stop in gradient.EnumerateArray())
                        Assert.Contains(stop.GetString()!, svg);
                }
            }
            else {
                Assert.Equal(node.GetProperty("stroke").GetString(), $"#{box.Stroke:x6}");
                Assert.Contains(node.GetProperty("stroke").GetString()!, svg);
            }
            if (node.TryGetProperty("text", out JsonElement text)) {
                // This corpus pins explicit source themes. Bare sources use the host's current palette, where
                // 13.0.0's `default` theme draws #1f2240 text.
                string? expectedText = text.GetString();
                if (!entry.GetProperty("source").GetString()!.Contains("theme", StringComparison.Ordinal) && expectedText == "#1f2240")
                    expectedText = $"#{options.DefaultTheme!.NodeText.Rgb:x6}";
                Assert.Equal(expectedText, $"#{box.Color:x6}");
            }
            if (node.TryGetProperty("fontSize", out JsonElement fontSize))
                Assert.Equal(fontSize.GetSingle(), box.Text.Font.Size);
            if (node.TryGetProperty("strokeWidth", out JsonElement strokeWidth))
                Assert.Equal(strokeWidth.GetSingle() * PixelScene.LinePixel, box.StrokeWidth);
            if (node.GetProperty("fill").GetString() is { } expectedFill)
                Assert.Contains(expectedFill, svg);
        }
    }

    [Fact]
    public void RolePalette_ReachesCpuRasterAndCanIgnoreSourceTheme() {
        const string source = "%%{init: {'agentflow': {'theme': 'redux-color'}}}%%\nagentflow-beta\nA@{ shape: input, label: Request }";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        Assert.True(ContainsColor(raster, 0x22d3ee));
        Assert.True(ContainsColor(raster, 0xecfeff));
        PixelScene disabled = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { Theme = DiagramTheme.Terminal }));
        Assert.DoesNotContain("#22d3ee", SvgEncoder.EncodeToString(disabled, new RasterOptions()));
    }

    [Theory]
    [InlineData("'unrecognized'")]
    [InlineData("42")]
    [InlineData("false")]
    public void InvalidTheme_ReportsItsSourceAndRetainsHostTheme(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'agentflow': {{'theme': {value}}}}}}}%%\nagentflow-beta\nA");
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("agentflow-beta\nA", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("neo", "#ffffff")]
    [InlineData("neo-dark", "#2a2020")]
    public void NeoThemes_UseGradientBordersInSvgAndCpuRaster(string name, string fill) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'agentflow': {{'theme': '{name}'}}}}}}%%\nagentflow-beta\nA");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(fill, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.DoesNotContain("#2dd4bf", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("<linearGradient", svg);
        Assert.Contains("#0042eb", svg);
        Assert.Contains("#eb0042", svg);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = 2 });
        bool blue = false, red = false;
        for (int offset = 0; offset < raster.Pixels.Length; offset += 4) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(offset, 4);
            blue |= pixel[2] > pixel[0] + 80 && pixel[2] > 120;
            red |= pixel[0] > pixel[2] + 80 && pixel[0] > 120;
        }
        Assert.True(blue, "The left outline must contain blue gradient ink.");
        Assert.True(red, "The right outline must contain red gradient ink.");
    }

    [Theory]
    [InlineData("'not-an-array'")]
    [InlineData("['#123456', 'unrecognized']")]
    public void InvalidPalette_ReportsItsSourceAndFallsBackWithoutPartialApplication(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'themeVariables': {{'borderColorArray': {value}}}}}}}%%\nagentflow-beta\nA");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.AgentflowConfigInvalid, diagnostic.Code);
        Assert.Equal(value, document.Text(diagnostic.Span).ToString());
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#2dd4bf", svg);
        Assert.DoesNotContain("#123456", svg);
    }

    [Theory]
    [InlineData("'themeVariables': {'useGradient': false}", "")]
    [InlineData("'themeVariables': {'borderColorArray': ['#123456']}", "")]
    [InlineData("", "style A stroke:#123456")]
    [InlineData("", "style A stroke-dasharray:6 3")]
    public void NeoAuthorStylesAndPalette_SuppressDefaultGradient(string config, string style) {
        string source = $"%%{{init: {{'theme': 'neo'{(config.Length == 0 ? "" : ", " + config)}}}}}%%\nagentflow-beta\nA\n{style}";
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain("<linearGradient", svg);
        Assert.Contains(config.Contains("#123456", StringComparison.Ordinal) || style.Contains("#123456", StringComparison.Ordinal) ? "#123456" : "#000000", svg);
        if (style.Contains("dasharray", StringComparison.Ordinal))
            Assert.Contains("stroke-dasharray=\"6 3\"", svg);
    }

    [Fact]
    public void NeoSourceThemeOptOut_RetainsHostColorsWithoutGradient() {
        const string body = "agentflow-beta\nA --> B";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Default };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'theme': 'neo-dark'}}%%\n" + body, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData("gradientStart", "#0042eb")]
    [InlineData("gradientStop", "#eb0042")]
    public void InvalidNeoGradientStop_ReportsItsSourceAndUsesDefaultStop(string key, string fallback) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'{key}': 'unknown-color'}}}}}}%%\nagentflow-beta\nA");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ThemeVariableDropped, diagnostic.Code);
        Assert.Equal("'unknown-color'", document.Text(diagnostic.Span).ToString());
        Assert.Contains(fallback, SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void NeoTransparentGradient_DoesNotLeaveASolidBorderUnderneath() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'gradientStart': '#0042eb00', 'gradientStop': '#eb004200'}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out _));
        PixelCommand[] gradients = scene.Commands.Where(command => command.Kind == PixelCommandKind.FillGradientPolygon).ToArray();
        Assert.NotEmpty(gradients);
        Assert.All(gradients, command => {
            Assert.Equal(0, command.Ink.Alpha);
            Assert.Equal(0, command.EndInk.Alpha);
        });
        Assert.DoesNotContain(scene.Commands, command => command.Kind is PixelCommandKind.StrokeRectangle or PixelCommandKind.StrokePolygon);
    }

    [Theory]
    [InlineData("tool", 2)]
    [InlineData("refdoc", 1)]
    public void NeoGradient_RetainsRoleInteriorLines(string role, int lines) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo'}}}}%%\nagentflow-beta\nA@{{shape: {role}}}");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out _));
        PixelCommand[] strokes = scene.Commands.Where(command => command.Kind == PixelCommandKind.StrokeLine).ToArray();
        Assert.Equal(lines, strokes.Length);
        Assert.All(strokes, command => Assert.Equal(2 * PixelScene.LinePixel, command.Width));
        Assert.Contains(scene.Commands, command => command.Kind == PixelCommandKind.FillGradientPolygon);
    }

    [Fact]
    public void DisablingSourceTheme_PreservesHostPaletteAndIgnoresInvalidValues() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'agentflow': {'theme': 'unrecognized'}, 'themeVariables': {'borderColorArray': ['invalid']}}}%%\nagentflow-beta\nA");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { Theme = DiagramTheme.Default }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("#2dd4bf", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void PaletteResolver_ReceivesOriginalValueAndItsSourceSpan() {
        using var context = new MermaidParserContext();
        const string source = "%%{init: {'themeVariables': {'borderColorArray': 'var(--role-colors)'}}}%%\nagentflow-beta\nA";
        MermaidDocument document = context.ParseReused(source);
        var resolver = new PaletteResolver();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, ThemeValueResolver = resolver }));
        (string Name, string Value, SourceSpan Span) call = Assert.Single(resolver.Calls);
        Assert.Equal("borderColorArray", call.Name);
        Assert.Equal("var(--role-colors)", call.Value);
        Assert.Equal("'var(--role-colors)'", document.Text(call.Span).ToString());
        Assert.Contains("#123456", SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void AgentflowTheme_DoesNotChangeFlowchartStyling() {
        const string body = "flowchart LR\nA --> B";
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene baseline = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        PixelScene actual = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("%%{init: {'agentflow': {'theme': 'redux-dark-color'}, 'themeVariables': {'borderColorArray': ['#123456']}}}%%\n" + body, options));
        Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    private static bool ContainsColor(RgbaRaster raster, int color) {
        for (int offset = 0; offset < raster.Pixels.Length; offset += 4) {
            ReadOnlySpan<byte> pixel = raster.Pixels.Span.Slice(offset, 4);
            if (pixel[0] == ((color >> 16) & 255) && pixel[1] == ((color >> 8) & 255) && pixel[2] == (color & 255))
                return true;
        }
        return false;
    }

    /// <summary>13.0.0's view: the tool and action paddings are the theme's own, and a flow without a title has no title band.</summary>
    [Theory]
    [InlineData("a{Dia} --> b{{Hex}}", 450, 183)]
    [InlineData("a[(Db)] --> b[[Sub]]", 380, 63)]
    [InlineData("flow\n a[A]\nend", 206, 103)]
    [InlineData("flow a\n b\nend\na --> c", 406, 103)]
    [InlineData("flow f[Title]\n a[A]\nend", 206, 115)]
    public void Mermaid13_ShapePaddingsAndUntitledFlows(string body, float width, float height) {
        PixelScene scene = MermaidDiagram.Arrange("agentflow LR\n" + body, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default });
        string view = (string)System.Xml.Linq.XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions())).Root!.Attribute("viewBox")!;
        float[] box = [.. view.Split(' ').Select(static part => float.Parse(part, System.Globalization.CultureInfo.InvariantCulture))];
        Assert.InRange(box[2], width - 1, width + 1);
        Assert.InRange(box[3], height - 1, height + 1);
    }
}
