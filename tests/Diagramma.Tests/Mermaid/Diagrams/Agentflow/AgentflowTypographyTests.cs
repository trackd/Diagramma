using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Agentflow;

[Collection(SerialImaging.Name)]
public sealed class AgentflowTypographyTests {
    private sealed class HostFont : ILabelFontFace, ILabelFontResolver {
        internal readonly List<string> Requests = [];
        internal int RasterCalls;
        public string Family => "Host Agent Sans";
        public ILabelFontFace? Resolve(string family, LabelFontKind fallbackKind) {
            Requests.Add(family);
            return family == Family || family == LabelFont.SansFamily ? this : null;
        }
        public float Measure(ReadOnlySpan<char> text, float size, LabelDecoration decoration) => text.Length * size * 0.6f;
        public LabelInkBounds GetInkBounds(in GeometryLabel label) =>
            new(new(label.Left, label.Y - (label.FontSize / 2)), new(label.Left + label.Width, label.Y + (label.FontSize / 2)));
        public void Rasterize(in GeometryLabel label, Span<byte> coverage, int width, int height) {
            RasterCalls++;
            int left = Math.Clamp((int)MathF.Ceiling(label.Left), 0, width);
            int right = Math.Clamp((int)MathF.Floor(label.Left + label.Width), left, width);
            int top = Math.Clamp((int)MathF.Ceiling(label.Y - (label.FontSize / 2)), 0, height);
            int bottom = Math.Clamp((int)MathF.Floor(label.Y + (label.FontSize / 2)), top, height);
            for (int y = top; y < bottom; y++)
                coverage.Slice((y * width) + left, right - left).Fill(255);
        }
    }

    private sealed class SizeResolver : IThemeValueResolver {
        internal SourceSpan Span;
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = "24px";
            if (name != "fontSize" || value != "var(--diagram-size)")
                return false;
            Span = span;
            return true;
        }
    }

    [Theory]
    [InlineData("redux", 14)]
    [InlineData("redux-dark", 14)]
    [InlineData("redux-color", 14)]
    [InlineData("neo", 14)]
    [InlineData("neo-dark", 14)]
    [InlineData("default", 16)]
    [InlineData("dark", 16)]
    public void NamedTheme_UsesItsReferenceLabelSize(string theme, float size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': '{theme}'}}}}%%\nagentflow-beta\nA -->|Edge| B");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.All(layout.Boxes, box => Assert.Equal(size, box.Text.Font.Size));
        Assert.All(scene.Labels, label => Assert.Equal(size, label.FontSize));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("1px", 1)]
    [InlineData("1.25px", 1.25f)]
    [InlineData("22", 22)]
    [InlineData("256px", 256)]
    public void SourceFontSize_ReachesNodeEdgeAndFlowLabelsWithoutCompactRescaling(string value, float size) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'theme': 'neo', 'themeVariables': {{'fontSize': '{value}'}}}}}}%%\nagentflow-beta\nflow work[Work]\nA -->|Edge| B\nend");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, "Title", false, out PixelSceneBuilder? scene, out _, out FlowchartPixelLayout? layout));
        Assert.All(layout.Boxes, box => Assert.Equal(size, box.Text.Font.Size));
        Assert.NotEmpty(scene.Labels);
        // The title keeps Mermaid 13's fixed 18 px (diagram-agentflow render.ts TITLE_SIZE).
        Assert.All(scene.Labels, label => Assert.Equal(label.Value.ToString() == "Title" ? 18 : size, label.FontSize));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.99px")]
    [InlineData("256.01px")]
    [InlineData("-1px")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("2em")]
    [InlineData("var(--size)")]
    public void UnsupportedFontSize_ReportsAuthoredValueAndRetainsHostSize(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'themeVariables': {{'fontSize': '{value}'}}}}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = new LabelFont { Size = 20 } });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(20, Assert.Single(layout.Boxes).Text.Font.Size);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(value is "0" or "0.99px" or "256.01px" ? DiagnosticCode.NotRendered : DiagnosticCode.ThemeVariableDropped, diagnostic.Code);
        Assert.Equal($"'{value}'", document.Text(diagnostic.Span).ToString());
    }

    [Theory]
    [InlineData("Arial", LabelFontKind.Sans)]
    [InlineData("sans-serif", LabelFontKind.Sans)]
    [InlineData("monospace", LabelFontKind.Monospace)]
    public void EmbeddedFamily_SelectsMatchingMeasurementAndSvgFont(string family, LabelFontKind kind) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused($"%%{{init: {{'fontFamily': '{family}'}}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(kind, Assert.Single(layout.Boxes).Text.Font.Kind);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Contains(kind == LabelFontKind.Monospace ? "Liberation Mono" : "Liberation Sans", SvgEncoder.EncodeToString(scene, new RasterOptions()));
    }

    [Fact]
    public void ThemeVariableFamily_WinsOverRootFamilyAndUsesHostRasterFace() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'fontFamily': 'Unknown Root', 'themeVariables': {'fontFamily': 'Host Agent Sans', 'fontSize': '24px'}}}%%\nagentflow-beta\nA -->|Edge| B");
        var face = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, FontResolver = face }));
        Assert.Equal([face.Family], face.Requests);
        Assert.Contains(face.Family, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(face.RasterCalls >= 3);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void UnavailableSourceFamily_IsNamedAheadOfTheHostFace() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'fontFamily': 'Missing Family'}}%%\nagentflow-beta\nA");
        var face = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document,
            new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, Font = new LabelFont { Face = face } }));
        // Mermaid 13 writes the family it is given; the host face measures and draws it.
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains("Missing Family, " + face.Family, SvgEncoder.EncodeToString(scene, new RasterOptions()), StringComparison.Ordinal);
    }

    [Fact]
    public void FontSizeResolver_UsesResolvedSizeAndKeepsOriginalSourceRange() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'theme': 'neo', 'themeVariables': {'fontSize': 'var(--diagram-size)'}}}%%\nagentflow-beta\nA");
        var resolver = new SizeResolver();
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        Assert.Equal(24, Assert.Single(layout.Boxes).Text.Font.Size);
        Assert.Equal("'var(--diagram-size)'", document.Text(resolver.Span).ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void SourceThemeOptOut_IgnoresFontSettingsAndPreservesHostFont() {
        const string body = "agentflow-beta\nA --> B";
        var options = new PixelLayoutOptions { Theme = DiagramTheme.Terminal, Font = new LabelFont { Kind = LabelFontKind.Monospace, Size = 19 } };
        PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(body, options));
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {'themeVariables': {'fontSize': '0px', 'fontFamily': 'Missing'}}}%%\n" + body);
        PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void HostDefaultResolver_RemainsActiveWithoutSourceTypography(bool useSourceTheme) {
        var face = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("agentflow-beta\nA", new PixelLayoutOptions {
            Theme = useSourceTheme ? null : DiagramTheme.Terminal,
            DefaultTheme = DiagramTheme.Terminal,
            FontResolver = face,
        }));
        Assert.Equal([LabelFont.SansFamily], face.Requests);
        Assert.Contains(face.Family, SvgEncoder.EncodeToString(scene, new RasterOptions()));
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(face.RasterCalls > 0);
    }

    [Fact]
    public void ExplicitHostFace_IsPreservedWithoutResolvingDefaultFamilyAgain() {
        var face = new HostFont();
        var resolver = new HostFont();
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("agentflow-beta\nA", new PixelLayoutOptions {
            DefaultTheme = DiagramTheme.Terminal,
            Font = new LabelFont { Face = face },
            FontResolver = resolver,
        }));
        Assert.Empty(resolver.Requests);
        scene.Rasterize(new RgbaRaster(), new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(face.RasterCalls > 0);
        Assert.Equal(0, resolver.RasterCalls);
    }

    [Fact]
    public void InitFontSize_OverridesFrontMatterWhileRetainingItsFamily() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("---\nconfig:\n  themeVariables:\n    fontSize: 18px\n    fontFamily: monospace\n---\n%%{init: {'theme': 'neo', 'themeVariables': {'fontSize': '24px'}}}%%\nagentflow-beta\nA");
        LayoutSettings options = ThemeReader.Apply(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal });
        Assert.True(FlowchartPixelLayout.Arrange(document, options, null, false, out _, out _, out FlowchartPixelLayout? layout));
        LabelFont font = Assert.Single(layout.Boxes).Text.Font;
        Assert.Equal(24, font.Size);
        Assert.Equal(LabelFontKind.Monospace, font.Kind);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
