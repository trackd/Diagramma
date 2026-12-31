using System.Globalization;
using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.TreeView;

[Collection(SerialImaging.Name)]
public sealed class TreeViewHostClassTests {
    private const string Body = "treeView-beta\nsrc/ :::highlight\n  mmmmmmmmmmmm :::accent :::loud icon(file) ## Entry point\n  other :::unknown";

    [Theory]
    [InlineData(false, "\n")]
    [InlineData(true, "\n")]
    [InlineData(false, "\r\n")]
    [InlineData(true, "\r\n")]
    public void LabelClasses_MergeInSourceOrderWithoutStylingDescriptionIconsOrHighlight(bool modern, string newline) {
        string source = ("%% 😀\n" + Body).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        var host = new Resolver();
        PixelScene actual = Arrange(document, modern, host);
        // As in Mermaid, the last class written is the node's class.
        Assert.Equal(new[] { "loud", "unknown" }, host.Calls.Select(call => call.Name));
        Assert.All(host.Calls, call => Assert.Equal(call.Name, document.Text(call.Span).ToString()));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("unknown", document.Text(warning.Span).ToString());
        XDocument svg = Svg(actual);
        XElement label = Text(svg, "mmmmmmmmmmmm");
        Assert.Equal("#a12345", (string?)label.Attribute("fill"));
        Assert.Equal("bold", (string?)label.Attribute("font-weight"));
        Assert.Equal("italic", (string?)label.Attribute("font-style"));
        Assert.Contains("underline", (string?)label.Attribute("text-decoration") ?? string.Empty, StringComparison.Ordinal);
        Assert.Equal("#6a9955", (string?)Text(svg, "Entry point").Attribute("fill"));
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "polygon" && (string?)element.Attribute("fill") == "#546e7a");
        Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "rect" && (string?)element.Attribute("stroke") == "#ffc107");
        Assert.Equal("mmmmmmmmmmmm\nEntry point", actual.Parts[2].Text);
        Assert.Equal(1, actual.Parts[2].From);
        Assert.Contains("mmmmmmmmmmmm", document.Text(actual.Parts[2].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = actual.PartBounds(2);
        Assert.Equal(2, actual.HitTest((min + max) / 2, 0));
        string before = SvgEncoder.EncodeToString(actual, new RasterOptions());
        context.ParseReused("pie\n\"Different\":1");
        Assert.Equal(before, SvgEncoder.EncodeToString(actual, new RasterOptions()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoldNameMeasurement_ReservesDescriptionColumnAndHitWidth(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        PixelScene baseline = Arrange(document, modern, null);
        PixelScene actual = Arrange(document, modern, new Resolver());
        Assert.Equal(baseline.Parts, actual.Parts);
        Assert.True(Number(Text(Svg(actual), "Entry point"), "x") > Number(Text(Svg(baseline), "Entry point"), "x"));
        Assert.True(actual.PartBounds(2).Max.X > baseline.PartBounds(2).Max.X);
        Assert.True(Number(Svg(actual).Root!, "width") > Number(Svg(baseline).Root!, "width"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void MissingOrInvalidClasses_KeepDefaultDrawingAndDeduplicateDiagnostics(bool modern, bool invalid) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        PixelScene baseline = Arrange(document, modern, null);
        var host = new Resolver { Available = invalid, Invalid = invalid };
        for (int retry = 0; retry < 2; retry++) {
            PixelScene actual = Arrange(document, modern, host);
            Assert.Equal(SvgEncoder.EncodeToString(baseline, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
            Assert.Equal(2, document.Diagnostics.Length);
            Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoxProperties_WarnWhileSupportedLabelColorStillPaints(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\na :::box ## Description");
        PixelScene actual = Arrange(document, modern, new Resolver());
        XDocument svg = Svg(actual);
        Assert.Equal("#123456", (string?)Text(svg, "a").Attribute("fill"));
        Assert.Equal("#6a9955", (string?)Text(svg, "Description").Attribute("fill"));
        Assert.DoesNotContain(svg.Descendants(), element => (string?)element.Attribute("fill") == "#abcdef");
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal("box", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ClassesAndBuiltInHighlight_RespectExactStyleBudgetAndCellsSkipTheHost(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\na :::highlight\nb :::accent\nc :::quiet");
        var host = new Resolver();
        var options = new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, ClassResolver = host, MaxStyleEntries = 3 };
        Assert.NotNull(MermaidDiagram.Arrange(document, options));
        Assert.Equal(2, host.Calls.Count);
        Assert.Empty(document.Diagnostics.ToArray());
        host.Calls.Clear();
        OrNull.Arrange(document, options with { Mode = LayoutMode.Cells });
        Assert.Empty(host.Calls);
        // Text output says once that it leaves out classes other than highlight, as Mermaid 13 warns ASCII_DROPPED.
        Assert.Equal(DiagnosticCode.AsciiDropped, Assert.Single(document.Diagnostics.ToArray()).Code);
        Assert.Null(OrNull.Arrange(document, options with { MaxStyleEntries = 2 }));
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray(), static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.StyleLimitExceeded, warning.Code);
        Assert.Equal("quiet", document.Text(warning.Span).ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HostClasses_ResolvePerRenderWithoutChangingEarlierScenes(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\na :::accent");
        var host = new Resolver();
        PixelScene first = Arrange(document, modern, host);
        string before = SvgEncoder.EncodeToString(first, new RasterOptions());
        host.Color = 0xabcdef;
        PixelScene second = Arrange(document, modern, host);
        Assert.Equal("#abcdef", (string?)Text(Svg(second), "a").Attribute("fill"));
        Assert.Equal(before, SvgEncoder.EncodeToString(first, new RasterOptions()));
        Assert.Equal(2, host.Calls.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LabelColor_ReachesCpuPixelsAtBothScales(bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("treeView-beta\nReadable :::accent");
        PixelScene actual = Arrange(document, modern, new Resolver());
        foreach (int scale in new[] { 1, 2 }) {
            var raster = new RgbaRaster();
            actual.Rasterize(raster, new RasterOptions { Labels = RasterLabels.Bake, Scale = scale });
            int painted = 0;
            ReadOnlySpan<byte> pixels = raster.Pixels.Span;
            for (int i = 0; i < pixels.Length; i += 4) {
                if (pixels[i] == 0x12 && pixels[i + 1] == 0x34 && pixels[i + 2] == 0x56 && pixels[i + 3] == 255)
                    painted++;
            }

            Assert.True(painted > 0);
        }
    }

    [Fact]
    public void DecliningHost_DoesNotAllocatePerRowStylesOrClassNames() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body);
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelLayoutOptions hosted = options with { ClassResolver = new DecliningHost() };
        PixelScene? last = null;
        long baseline = Allocations.Measure(() => last = OrNull.Arrange(document, options));
        long actual = Allocations.Measure(() => last = OrNull.Arrange(document, hosted));
        Assert.Equal(baseline, actual);
        Assert.Equal(4, last!.Parts.Count);
    }

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramClassResolver? host) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic, ClassResolver = host }));
    private static XDocument Svg(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));
    private static XElement Text(XDocument svg, string value) => Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == value);
    private static float Number(XElement element, string name) => float.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);

    private sealed class Resolver : IDiagramClassResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal bool Available = true, Invalid;
        internal int Color = 0x123456;
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            Calls.Add((name.ToString(), span));
            style = name switch {
                "accent" => new() { Color = TextColor.FromRgb(Color), Decoration = LabelDecoration.Bold | LabelDecoration.Italic },
                "quiet" => new() { Color = TextColor.FromRgb(0xa12345), Decoration = LabelDecoration.Underline },
                "loud" => new() { Color = TextColor.FromRgb(0xa12345), Decoration = LabelDecoration.Bold | LabelDecoration.Italic | LabelDecoration.Underline },
                "box" => new() { Fill = TextColor.FromRgb(0xabcdef), Color = TextColor.FromRgb(Color) },
                _ => default,
            };
            if (Invalid)
                style = style with { StrokeDash = (float.NaN, 2) };
            return Available && name is "accent" or "quiet" or "loud" or "box";
        }
    }
    private sealed class DecliningHost : IDiagramClassResolver {
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = default;
            return false;
        }
    }
}
