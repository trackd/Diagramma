using System.Numerics;
using System.Xml.Linq;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateThemeScopeTests {
    [Fact]
    public void RepeatedParsingAndRendering_PreserveTheScopedThemeAndDrawing() {
        using var context = new MermaidParserContext();
        string source = Init("'theme':'dark','state':{'theme':'forest'}");
        MermaidDocument document = context.ParseReused(source);
        string expected = FlatSvg.EncodeToString(MermaidDiagram.Arrange(document, Options(true)), new RasterOptions());
        for (int i = 0; i < 3; i++) {
            PixelScene repeated = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
            Assert.Equal(expected, FlatSvg.EncodeToString(repeated, new RasterOptions()));
            document = context.ParseReused(source);
            PixelScene reparsed = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
            Assert.Equal(expected, FlatSvg.EncodeToString(reparsed, new RasterOptions()));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void ScopedDark_ActuallyPaintsTheStateFillInCpuOutput() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'state':{'theme':'dark'}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        int index = scene.Parts.ToList().FindIndex(part => part.Id == "B");
        Assert.True(index >= 0);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int x = (int)((bounds.Min.X + bounds.Max.X) / 2);
        int y = (int)(bounds.Min.Y + 5);
        int fill = DiagramTheme.Dark.NodeFill.Rgb;
        Assert.Equal(new byte[] { (byte)(fill >> 16), (byte)(fill >> 8), (byte)fill, 255 }, raster.Pixels.Span.Slice(((y * raster.Width) + x) * 4, 4).ToArray());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LegacyHeader_UsesTheSameScopedPaletteWithEitherLineEnding(bool crlf) {
        string source = Init("'state':{'theme':'dark'}", "stateDiagram\nA --> B");
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private const string Body = "stateDiagram-v2\nstate Work {\nA: Processing\nA: Validate the request\nA --> B\n}\nWork --> Done\nnote right of Done: Finished";
    private static string Init(string settings, string body = Body) => "%%{init:{" + settings + "}}%%\n" + body;
    private static PixelLayoutOptions Options(bool modern) => new() { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic };

    [Theory]
    [InlineData("default", false)]
    [InlineData("default", true)]
    [InlineData("dark", false)]
    [InlineData("dark", true)]
    [InlineData("forest", false)]
    [InlineData("forest", true)]
    [InlineData("neutral", false)]
    [InlineData("neutral", true)]
    [InlineData("base", false)]
    [InlineData("base", true)]
    public void ScopedNamedTheme_ReachesTheCanvasAndStatePalette(string name, bool modern) {
        using var context = new MermaidParserContext();
        string source = Init("'state':{'theme':'" + name + "'}");
        MermaidDocument document = context.ParseReused(source);
        int nodes = document.NodeCount;
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(modern)));
        DiagramTheme expected = (modern, name) switch {
            (true, "dark") => DiagramTheme.Dark,
            (true, "default") => DiagramTheme.Default,
            _ => ThemeVariables.Calculate(name)!,
        };
        Assert.NotNull(scene.Theme);
        Assert.Equal(expected.Background, scene.Theme.Background);
        Assert.Equal(expected.NodeFill, scene.Theme.NodeFill);
        Assert.Equal(expected.NodeText, scene.Theme.NodeText);
        Assert.Equal(expected.ClusterFill, scene.Theme.ClusterFill);
        Assert.Equal(expected.NoteFill, scene.Theme.NoteFill);
        // The family follows the theme drawn: a classic theme under a Mermaid 13 host stays classic.
        Assert.Equal(modern && name is "default" or "dark", scene.Theme.Tokens.Family != ThemeFamily.Classic);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == $"#{expected.NodeFill.Rgb:x6}");
        Assert.Contains(scene.Parts, part => part.Id == "A" && part.Text == "Processing\nValidate the request");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "A" && scene.Parts[part.To].Id == "B");
        Assert.Equal(source, document.SourceText);
        SyntaxDescendants<Directive>.Enumerator directives = document.Descendants<Directive>().GetEnumerator();
        Assert.True(directives.MoveNext());
        Assert.Equal("{'state':{'theme':'" + name + "'}}", directives.Current.Arguments.ToString());
        Assert.False(directives.MoveNext());
        Assert.Equal(nodes, document.NodeCount);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("'theme':'dark','state':{'theme':'forest'}")]
    [InlineData("'state':{'theme':'forest'},'theme':'dark'")]
    [InlineData("'state':{'theme':'forest'},'flowchart':{'theme':'dark'}")]
    public void ScopedTheme_WinsIndependentlyOfRootOrOtherFamilyPropertyOrder(string settings) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init(settings));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Forest.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(DiagramTheme.Forest.Background, scene.Theme.Background);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("---\nconfig:\n  state:\n    theme: dark\n---")]
    [InlineData("---\nconfig: {state: {theme: dark}}\n---")]
    [InlineData("%%{init:{'state':{'theme':'dark'}}}%%")]
    [InlineData("---\nconfig:\n  state:\n    theme: forest\n---\n%%{init:{'state':{'theme':'dark'}}}%%\n%%{init:{'state':{'theme':null}}}%%")]
    public void SourceFormsAndNullMerges_KeepTheirEffectiveNamedTheme(string preamble) {
        using var context = new MermaidParserContext();
        string source = preamble + "\n" + Body;
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(DiagramTheme.Dark.Background, scene.Theme.Background);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("null")]
    [InlineData("42")]
    [InlineData("false")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("''")]
    public void NonStringOrEmptyScopedValues_LeaveTheRootThemeInPlace(string value) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'theme':'dark','state':{'theme':" + value + "}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(DiagramTheme.Dark.Background, scene.Theme.Background);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ExplicitBackgroundAndTextVariables_KeepPrecedenceOverTheScopedPalette() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'theme':'dark','state':{'theme':'forest'},'themeVariables':{'background':'#123456','textColor':'#ffffff','mainBkg':'#abcdef'}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(0x123456, scene.Theme!.Background);
        Assert.Equal(0xffffff, scene.Theme.Text);
        Assert.Equal(0xabcdef, scene.Theme.NodeFill);
        var svg = XDocument.Parse(FlatSvg.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == "#123456");
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#abcdef");
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        Assert.Equal(new byte[] { 0x12, 0x34, 0x56, 0xff }, raster.Pixels.Span[..4].ToArray());
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceThemeOptOut_KeepsTheHostThemeObject(bool modern) {
        PixelLayoutOptions options = Options(modern) with { Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'state':{'theme':'dark'}"));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Equal(options.Theme, scene.Theme);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("not-a-theme")]
    [InlineData("redux-colour")]
    public void UnavailableNames_WarnAtTheirScopedValueAndStillRender(string name) {
        using var context = new MermaidParserContext();
        string source = Init("'state':{'theme':'" + name + "'}");
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true)));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("'" + name + "'", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void ReusedContext_DoesNotKeepThePreviousScopedTheme() {
        using var context = new MermaidParserContext();
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(Init("'state':{'theme':'dark'}")), Options(true)));
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(Body), Options(true)));
        Assert.Equal(DiagramTheme.Dark.Background, first.Theme!.Background);
        Assert.Equal(DiagramTheme.Default, second.Theme);
        Assert.Equal(DiagramTheme.Dark.NodeFill, first.Theme.NodeFill);
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B", "dark")]
    [InlineData("flowchart LR\nA --> B", "forest")]
    public void FamilyScopedThemes_StayWithTheirOwnParser(string body, string expectedName) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Init("'flowchart':{'theme':'forest'},'state':{'theme':'dark'}", body));
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, Options(true)));
        Assert.Equal(expectedName == "dark" ? DiagramTheme.Dark.NodeFill : DiagramTheme.FromMermaid(expectedName)!.NodeFill, scene.Theme!.NodeFill);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
