using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.State;

[Collection(SerialImaging.Name)]
public sealed class StateThemeScopeTests {
    [Fact]
    public void RepeatedParsingAndRendering_PreserveTheScopedThemeAndDrawing() {
        using var context = new MermaidParserContext();
        string source = Init("'theme':'dark','state':{'theme':'forest'}");
        var document = context.Parse(source);
        string expected = SvgEncoder.EncodeToString(MermaidDiagram.Arrange(document, Options(true))!, new RasterOptions());
        for (int i = 0; i < 3; i++) {
            var repeated = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
            Assert.Equal(expected, SvgEncoder.EncodeToString(repeated, new RasterOptions()));
            document = context.Parse(source);
            var reparsed = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
            Assert.Equal(expected, SvgEncoder.EncodeToString(reparsed, new RasterOptions()));
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void ScopedDark_ActuallyPaintsTheStateFillInCpuOutput() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("'state':{'theme':'dark'}"));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        int index = scene.Parts.ToList().FindIndex(part => part.Id == "B");
        Assert.True(index >= 0);
        var bounds = scene.PartBounds(index);
        var raster = new RgbaRaster();
        scene.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake });
        int x = (int)((bounds.Min.X + bounds.Max.X) / 2);
        int y = (int)(bounds.Min.Y + 5);
        int fill = DiagramTheme.Mermaid13Dark.NodeFill;
        Assert.Equal(new byte[] { (byte)(fill >> 16), (byte)(fill >> 8), (byte)fill, 255 }, raster.Pixels.Span.Slice((y * raster.Width + x) * 4, 4).ToArray());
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
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Mermaid13Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private const string Body = "stateDiagram-v2\nstate Work {\nA: Processing\nA: Validate the request\nA --> B\n}\nWork --> Done\nnote right of Done: Finished";
    private static string Init(string settings, string body = Body) => "%%{init:{" + settings + "}}%%\n" + body;
    private static PixelLayoutOptions Options(bool modern) => new() { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic };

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
        var document = context.Parse(source);
        int nodes = document.NodeCount;
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(modern)));
        var expected = (modern, name) switch {
            (true, "dark") => DiagramTheme.Mermaid13Dark,
            (true, "default") => DiagramTheme.Mermaid13,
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
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("fill") == $"#{expected.NodeFill:x6}");
        Assert.Contains(scene.Parts, part => part.Id == "A" && part.Text == "Processing\nValidate the request");
        Assert.Contains(scene.Parts, part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "A" && scene.Parts[part.To].Id == "B");
        Assert.Equal(source, document.SourceText);
        var directives = document.Descendants<Directive>().GetEnumerator();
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
        var document = context.Parse(Init(settings));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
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
        var document = context.Parse(source);
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Mermaid13Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(DiagramTheme.Mermaid13Dark.Background, scene.Theme.Background);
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
        var document = context.Parse(Init("'theme':'dark','state':{'theme':" + value + "}"));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Equal(DiagramTheme.Mermaid13Dark.NodeFill, scene.Theme!.NodeFill);
        Assert.Equal(DiagramTheme.Mermaid13Dark.Background, scene.Theme.Background);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void ExplicitBackgroundAndTextVariables_KeepPrecedenceOverTheScopedPalette() {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("'theme':'dark','state':{'theme':'forest'},'themeVariables':{'background':'#123456','textColor':'#ffffff','mainBkg':'#abcdef'}"));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Equal(0x123456, scene.Theme!.Background);
        Assert.Equal(0xffffff, scene.Theme.Text);
        Assert.Equal(0xabcdef, scene.Theme.NodeFill);
        var svg = XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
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
        var options = Options(modern) with { UseSourceTheme = false };
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("'state':{'theme':'dark'}"));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, options));
        Assert.Same(options.Theme, scene.Theme);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("not-a-theme")]
    [InlineData("redux-colour")]
    public void UnavailableNames_WarnAtTheirScopedValueAndStillRender(string name) {
        using var context = new MermaidParserContext();
        string source = Init("'state':{'theme':'" + name + "'}");
        var document = context.Parse(source);
        Assert.NotNull(MermaidDiagram.Arrange(document, Options(true)));
        var diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
        Assert.Equal("'" + name + "'", document.Text(diagnostic.Span).ToString());
    }

    [Fact]
    public void ReusedContext_DoesNotKeepThePreviousScopedTheme() {
        using var context = new MermaidParserContext();
        var first = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(context.Parse(Init("'state':{'theme':'dark'}")), Options(true)));
        var second = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(context.Parse(Body), Options(true)));
        Assert.Equal(DiagramTheme.Mermaid13Dark.Background, first.Theme!.Background);
        Assert.Same(DiagramTheme.Mermaid13, second.Theme);
        Assert.Equal(DiagramTheme.Mermaid13Dark.NodeFill, first.Theme.NodeFill);
    }

    [Theory]
    [InlineData("stateDiagram-v2\nA --> B", "dark")]
    [InlineData("flowchart LR\nA --> B", "forest")]
    public void FamilyScopedThemes_StayWithTheirOwnParser(string body, string expectedName) {
        using var context = new MermaidParserContext();
        var document = context.Parse(Init("'flowchart':{'theme':'forest'},'state':{'theme':'dark'}", body));
        var scene = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(document, Options(true)));
        Assert.Equal(expectedName == "dark" ? DiagramTheme.Mermaid13Dark.NodeFill : DiagramTheme.FromMermaid(expectedName)!.NodeFill, scene.Theme!.NodeFill);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
