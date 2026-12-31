using System.Numerics;
using Diagramma.Imaging;
using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

[Collection(SerialImaging.Name)]
public sealed class JsonPresentationTests {
    private sealed class Resolver : IThemeValueResolver {
        internal string Ink = "#123456";
        internal readonly List<SourceSpan> Spans = [];
        public bool TryResolve(string name, string value, SourceSpan span, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? resolved) {
            resolved = Ink;
            if (value != "var(--ink)")
                return false;
            Spans.Add(span);
            return true;
        }
    }
    private static string Source(string variables, string body = "{\"child\":{\"text\":\"hello\",\"number\":42,\"flag\":true,\"none\":null,\"color\":\"#abc\"},\"hidden\":{\"x\":1},\"values\":[\"item\",2]}") =>
        "%%{init: {\"theme\":\"base\",\"themeVariables\":{" + variables + "}}}%%\njson\n" + body + "\nhidden@{ view: collapsed }";

    [Fact]
    public void AuthoredPaintRoles_ReachTablesLabelsEdgesSwatchesAndCollapseMarkers() {
        const string roles = "\"jsonBorder0\":\"#172554\",\"jsonBorder1\":\"#312e81\",\"jsonHeaderBkg1\":\"#dbeafe\",\"jsonHeaderTextColor\":\"#312e81\",\"jsonBoxBkg\":\"#ffffff\",\"jsonRowSeparator\":\"#64748b\",\"jsonKeyColor\":\"#334155\",\"jsonStringColor\":\"#14532d\",\"jsonNumberColor\":\"#7c2d12\",\"jsonBooleanColor\":\"#115e59\",\"jsonNullColor\":\"#475569\",\"jsonSummaryColor\":\"#581c87\",\"jsonSwatchBorder\":\"#020617\",\"jsonEdgeColor\":\"#0f172a\",\"jsonCollapsedColor\":\"#701a75\"";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source(roles));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        int Ink(string value) {
            return Assert.Single(builder.Labels.Where(l => l.Value == value)).Color.Rgb;
        }

        Assert.Equal(0x334155, Ink("text"));
        Assert.Equal(0x14532d, Ink("hello"));
        Assert.Equal(0x7c2d12, Ink("42"));
        Assert.Equal(0x115e59, Ink("true"));
        Assert.Equal(0x475569, Ink("null"));
        Assert.Equal(0x581c87, Ink("0"));
        Assert.Contains(builder.Labels, l => l.Value == "child" && l.Color == 0x312e81 && l.Anchor == GeometryAnchor.Start);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x172554);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xdbeafe);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeLine && c.Ink.Rgb == 0x64748b);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokePolyline && c.Ink.Rgb == 0x0f172a);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xaabbcc && c.Radius == 3);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x020617 && c.Radius == 3);
        Assert.Equal(3, builder.Commands.Count(c => c.Kind == PixelCommandKind.FillEllipse && c.B == new Vector2(2) && c.Ink.Rgb == 0x701a75));
    }

    [Fact]
    public void EveryDepthRole_IsAppliedAndWrapsAtTwelveSlots() {
        for (int slot = 0; slot < 12; slot++) {
            using var context = new MermaidParserContext();
            string data = string.Concat(Enumerable.Repeat("{\"n\":", 14)) + "\"leaf\"" + new string('}', 14);
            MermaidDocument document = context.ParseReused(Source("\"jsonBorder" + slot + "\":\"#123456\",\"jsonHeaderBkg" + slot + "\":\"#bde0fe\"", data));
            Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
            Assert.Equal(1 + ((13 - slot) / 12), builder.Commands.Count(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456));
            Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xbde0fe);
            Assert.Single(document.Diagnostics.ToArray()); // The helper's hidden view does not name this tree.
        }
    }

    [Fact]
    public void SharedPalettes_WrapIndependentlyAndExplicitRolesWin() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("\"primaryBorderColor\":\"#111111\",\"borderColorArray\":[\"#123456\",\"#654321\"],\"bkgColorArray\":[\"#dbeafe\"],\"jsonBorder1\":\"#abcdef\""));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x123456);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0xabcdef);
        // jsonSwatchBorder is primaryBorderColor (theme/table.ts); no table outline takes it while a palette is set.
        Assert.DoesNotContain(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x111111 && c.Radius != 3);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xdbeafe);
    }

    [Fact]
    public void FontsGeometryAndLiteralShadows_AreResolvedBeforeMeasuring() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("\"fontSize\":24,\"fontFamily\":\"monospace\",\"radius\":4,\"strokeWidth\":3,\"dropShadow\":\"drop-shadow(4px 5px 0px #123456)\""));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out Vector2 size));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.All(builder.Labels, label => Assert.Equal(24, label.FontSize));
        Assert.All(builder.Labels, label => Assert.Equal(LabelFont.MonospaceFamily, label.FontFamily));
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Radius == 4 && c.Width == 3 * PixelScene.LinePixel);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0x123456);
        Assert.True(float.IsFinite(size.X) && float.IsFinite(size.Y));
    }

    [Fact]
    public void PathFontsAndFillOpacity_RespectClassDirectAndBoxInheritance() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"child\":{\"a\":\"hello\",\"b\":\"world\"}}\nclassDef large font-size:24px,font-family:monospace\nclass child large\nstyle child.a font-size:12px,fill:#000000,fill-opacity:0.5,color:#ffffff");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(12, Assert.Single(builder.Labels.Where(l => l.Value == "hello")).FontSize);
        Assert.Equal(24, Assert.Single(builder.Labels.Where(l => l.Value == "world")).FontSize);
        Assert.Equal(LabelFont.MonospaceFamily, Assert.Single(builder.Labels.Where(l => l.Value == "hello")).FontFamily);
        Assert.Contains(builder.Commands, c => c.Kind is PixelCommandKind.FillRectangle or PixelCommandKind.FillPolygon && c.Ink == new RgbaColor(0x000000, 128));
    }

    [Fact]
    public void FillOpacity_AlsoCompositesThemeFillsAndMatchingPortCenters() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"themeVariables\":{\"jsonBoxBkg\":\"#000000\"}}}%%\njson\n{\"child\":{\"nested\":{\"leaf\":1}}}\nstyle child fill-opacity:0.5");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Radius == 5 && c.Ink == new RgbaColor(0x000000, 128));
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillEllipse && c.B == new Vector2(4) && c.Ink.Rgb == 0x7f7f7f);
    }

    [Theory]
    [InlineData("jsonNumberColor", "\"var(--unresolved)\"")]
    [InlineData("jsonBoxBkg", "[]")]
    [InlineData("radius", "-1")]
    [InlineData("strokeWidth", "1000")]
    [InlineData("borderColorArray", "[\"invalid-color\"]")]
    [InlineData("dropShadow", "\"drop-shadow(0 1px 5px black)\"")]
    public void UnsupportedThemeValues_ReportTheirSourceOnceAndKeepRendering(string key, string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("\"" + key + "\":" + value));
        for (int i = 0; i < 2; i++)
            Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        // What Mermaid 13 drops, or what it takes and this library does not draw.
        Assert.Equal(key is "borderColorArray" or "dropShadow" || value == "1000" ? DiagnosticCode.NotRendered : DiagnosticCode.ThemeVariableDropped, warning.Code);
        Assert.Contains(value.Trim('"'), document.Text(warning.Span).ToString());
    }

    [Fact]
    public void SourceThemeOptOutAndContrastFallback_KeepHostOutputReadable() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Source("\"jsonNumberColor\":\"#ffffff\",\"jsonBoxBkg\":\"#ffffff\",\"fontSize\":24"));
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? themed, out _));
        Assert.NotEqual(0xffffff, Assert.Single(themed.Labels.Where(l => l.Value == "42")).Color);
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { Theme = DiagramTheme.Terminal, Font = new LabelFont { Size = 18 } }, null, out PixelSceneBuilder? host, out _));
        Assert.Equal(18, Assert.Single(host.Labels.Where(l => l.Value == "42")).FontSize);
    }

    [Theory]
    [InlineData("redux")]
    [InlineData("redux-color")]
    [InlineData("redux-dark")]
    [InlineData("redux-dark-color")]
    [InlineData("neo")]
    [InlineData("neo-dark")]
    public void ModernThemeNames_RenderWithoutFallbackWarnings(string theme) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"theme\":\"" + theme + "\"}}%%\njson\n{\"a\":{\"b\":42}}");
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(theme.Contains("dark", StringComparison.Ordinal), scene.Theme!.IsDark);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.True(raster.Pixels.Span.IndexOfAnyExcept(raster.Pixels.Span[0]) >= 0);
    }

    [Fact]
    public void YamlPalettesAndNullDirectiveOverrides_PreserveTheEffectiveSourcePaints() {
        const string prefix = "---\nconfig:\n  themeVariables:\n    jsonNumberColor: '#123456'\n    borderColorArray:\n      - '#334455'\n      - '#556677'\n    bkgColorArray: ['#dbeafe']\n---\n";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(prefix + "%%{init: {\"themeVariables\":{\"jsonNumberColor\":null}}}%%\njson\n{\"a\":{\"b\":42}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Equal(0x123456, Assert.Single(builder.Labels.Where(l => l.Value == "42")).Color);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x334455);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.StrokeRectangle && c.Ink.Rgb == 0x556677);
        Assert.Contains(builder.Commands, c => c.Kind == PixelCommandKind.FillRectangle && c.Ink.Rgb == 0xdbeafe);
    }

    [Fact]
    public void HostThemeResolution_IsFreshPerArrangementAndRetainsRawSourceSpans() {
        using var context = new MermaidParserContext();
        string source = Source("\"jsonNumberColor\":\"var(--ink)\"");
        MermaidDocument document = context.ParseReused(source);
        var resolver = new Resolver();
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal, ThemeValueResolver = resolver };
        string first = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, options)), new RasterOptions());
        resolver.Ink = "#654321";
        string second = SvgEncoder.EncodeToString(Assert.IsType<PixelScene>(OrNull.Arrange(document, options)), new RasterOptions());
        Assert.Contains("#123456", first);
        Assert.Contains("#654321", second);
        Assert.Equal(2, resolver.Spans.Count);
        Assert.All(resolver.Spans, span => Assert.Contains("var(--ink)", document.Text(span).ToString()));
        Assert.Equal(source, document.SourceText.ToString());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void EmptyPalettesResetToMonochromeAndSwatchesRespectYamlStringStyle() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"themeVariables\":{\"borderColorArray\":[],\"bkgColorArray\":[]}}}%%\nyaml\ncolor: &c '#abc'\ncopy: *c\nliteral: |-\n  #abc\nfolded: >-\n  #def\nnested: {a: {b: 1}}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        Assert.Empty(document.Diagnostics.ToArray());
        Assert.Single(builder.Commands.Where(c => c.Kind == PixelCommandKind.StrokeRectangle && c.Radius != 3).Select(c => c.Ink.Rgb).Distinct());
        Assert.Equal(3, builder.Commands.Count(c => c.Kind == PixelCommandKind.FillRectangle && c.Radius == 3));
        Assert.Equal(2, builder.Commands.Count(c => c.Kind == PixelCommandKind.FillRectangle && c.Radius == 3 && c.Ink.Rgb == 0xaabbcc));
    }

    /// <summary>
    /// The sizes 13.0.0 draws (measured in Chromium): 14 px beside the text, 8 above and below a row, 10 for a header, 16 between
    /// the columns, ranks 80 px apart, a value wrapped at 300 px, and the front-matter title as the root box's header.
    /// </summary>
    [Theory]
    [InlineData("json\n{ \"name\": \"Apple\", \"calories\": 52 }", 145, 81)]
    [InlineData("---\ntitle: Theme\n---\njson\n{ \"name\": \"Apple\", \"calories\": 52 }", 145, 117)]
    [InlineData("json\n{ \"long\": \"a value that is long enough to wrap over more than one line because it goes past three hundred pixels in all\" }", 371, 81)]
    [InlineData("json\n{ \"a\": { \"b\": 1 } }", 251, 85)]
    public void Boxes_HaveMermaidsSizes(string source, int width, int height) {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal((width, height), scene.GetSize());
    }

    /// <summary>The corner radius and the outline are the theme's: 5 and 1 px in the classic themes, 3 and 2 in neo, 12 and 2 elsewhere.</summary>
    [Theory]
    [InlineData("classic", 5, 1)]
    [InlineData("neo", 3, 2)]
    [InlineData("redux", 12, 2)]
    [InlineData("redux-color", 12, 2)]
    public void Boxes_TakeTheThemesCornersAndOutline(string theme, float radius, float width) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: {\"theme\": \"" + theme + "\"}}%%\njson\n{\"a\": 1}");
        Assert.True(JsonLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Terminal }, null, out PixelSceneBuilder? builder, out _));
        PixelCommand outline = Assert.Single(builder.Commands.Where(static c => c.Kind == PixelCommandKind.StrokeRectangle));
        Assert.Equal((radius, width * PixelScene.LinePixel), (outline.Radius, outline.Width));
    }

    /// <summary>The title is drawn as the root box's header, and is still what the scene is called.</summary>
    [Fact]
    public void Title_IsTheScenesHeading() {
        PixelScene scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange("---\ntitle: Services\n---\njson\n{\"a\": 1}", new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal("Services", scene.Heading);
    }
}
