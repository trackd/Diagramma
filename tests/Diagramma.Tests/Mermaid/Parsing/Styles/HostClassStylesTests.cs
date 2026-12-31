using System.Xml.Linq;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

public sealed class HostClassStylesTests {
    public static TheoryData<string, bool, string> Families() {
        var data = new TheoryData<string, bool, string>();
        foreach (string family in new[] { "mindmap", "kanban" }) {
            foreach (bool modern in new[] { false, true }) {
                foreach (string newline in new[] { "\n", "\r\n" })
                    data.Add(family, modern, newline);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void ResolvedClasses_OverridePaletteInSourceOrderAndRetainOriginalSpans(string family, bool modern, string newline) {
        string source = ("%% 😀\n" + Body(family)).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        var resolver = new Resolver();
        PixelScene scene = Arrange(document, modern, resolver);
        Assert.Equal(new[] { "column", "accent", "quiet", "unknown" }, resolver.Calls.Select(call => call.Name));
        foreach ((string Name, SourceSpan Span) call in resolver.Calls)
            Assert.Equal(call.Name, document.Text(call.Span).ToString());
        Assert.Equal("unknown", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
        XDocument svg = Svg(scene);
        Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("fill") == "#2468ac");
        // The classic mindmap look fills its nodes without an outline (PixelGraph); the author's stroke shows where nodes are outlined.
        if (modern || family != "mindmap") {
            Assert.Contains(svg.Descendants(), element => (string?)element.Attribute("stroke") == "#1a2b3c"
                && (string?)element.Attribute("stroke-width") == "3" && element.Attribute("stroke-dasharray") is not null);
        }

        XElement label = Assert.Single(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "Alpha");
        Assert.Equal("#a12345", (string?)label.Attribute("fill"));
        Assert.Equal("bold", (string?)label.Attribute("font-weight"));
        int alpha = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == "a");
        (System.Numerics.Vector2 min, System.Numerics.Vector2 max) = scene.PartBounds(alpha);
        Assert.Equal(alpha, scene.HitTest((min + max) / 2, 0));
        Assert.Contains("a[Alpha]", document.Text(scene.Parts[alpha].SourceSpan!.Value).ToString(), StringComparison.Ordinal);
        context.ParseReused("pie\n\"Different\":1");
        Assert.Equal("#a12345", (string?)label.Attribute("fill"));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void UnresolvedClasses_KeepFallbackAndReportNamesAtRenderTime(string family, bool modern, string newline) {
        string source = Body(family).Replace("\n", newline, StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        PixelScene fallback = Arrange(document, modern, null);
        PixelScene missing = Arrange(document, modern, new Resolver { Available = false });
        Assert.Equal(SvgEncoder.EncodeToString(fallback, new RasterOptions()), SvgEncoder.EncodeToString(missing, new RasterOptions()));
        Assert.All(document.Diagnostics.ToArray(), diagnostic => Assert.Equal(DiagnosticCode.NotRendered, diagnostic.Code));
        Assert.Equal(4, document.Diagnostics.Length);
        Assert.Equal(new[] { "column", "accent", "quiet", "unknown" }, document.Diagnostics.ToArray().Select(diagnostic => document.Text(diagnostic.Span).ToString()).Distinct());
        Assert.Equal(source, document.SourceText);
    }

    [Theory]
    [MemberData(nameof(Families))]
    public void HostAnswers_ArePerRenderAndIndependentOfSourceThemeOptOut(string family, bool modern, string newline) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family).Replace("\n", newline, StringComparison.Ordinal));
        var resolver = new Resolver();
        var options = new PixelLayoutOptions {
            Theme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            ClassResolver = resolver
        };
        PixelScene first = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        string original = SvgEncoder.EncodeToString(first, new RasterOptions());
        resolver.Fill = 0x7a3bc1;
        PixelScene second = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
        Assert.Contains("#7a3bc1", SvgEncoder.EncodeToString(second, new RasterOptions()), StringComparison.Ordinal);
        Assert.Equal(original, SvgEncoder.EncodeToString(first, new RasterOptions()));
        Assert.Equal(8, resolver.Calls.Count);
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void ClassBudget_RejectsTheFirstExcessNameBeforeCallingTheHost(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family));
        var resolver = new Resolver();
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { ClassResolver = resolver, MaxStyleEntries = 2 }));
        Assert.Equal(new[] { "column", "accent" }, resolver.Calls.Select(call => call.Name));
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray(), diagnostic => diagnostic.Code == DiagnosticCode.StyleLimitExceeded);
        Assert.Equal("quiet", document.Text(error.Span).ToString());
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void ExactClassBudget_AcceptsAllNamesAndCellsDoNotCallTheHost(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family));
        var resolver = new Resolver();
        Assert.NotNull(MermaidDiagram.Arrange(document, new PixelLayoutOptions { ClassResolver = resolver, MaxStyleEntries = 4 }));
        Assert.Equal(4, resolver.Calls.Count);
        resolver.Calls.Clear();
        OrNull.Arrange(document, new PixelLayoutOptions { ClassResolver = resolver, Mode = LayoutMode.Cells });
        Assert.Empty(resolver.Calls);
    }

    [Theory]
    [InlineData("mindmap")]
    [InlineData("kanban")]
    public void InvalidHostDash_KeepsFallbackAndDoesNotPaintPartialStyle(string family) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(Body(family));
        PixelScene fallback = Arrange(document, false, null);
        PixelScene invalid = Arrange(document, false, new Resolver { InvalidDash = true });
        Assert.Equal(SvgEncoder.EncodeToString(fallback, new RasterOptions()), SvgEncoder.EncodeToString(invalid, new RasterOptions()));
    }

    [Fact]
    public void ApplyingResolvedClasses_DoesNotAllocateSourceStringsOrLookupTables() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("mindmap\nRoot\n  :::accent"); // `Root:::accent` is one bare id in Mermaid 13
        var spans = new List<SourceSpan>();
        foreach (MindmapClass decoration in document.Descendants<MindmapClass>())
            spans.Add(decoration.NamesSpan);
        SourceSpan span = Assert.Single(spans);
        var resolver = new FixedResolver();
        SceneStyle style = default;
        Assert.Equal(0, Allocations.Measure(() => {
            int count = 0;
            for (int i = 0; i < 100; i++)
                HostClassStyles.Apply(document, span, ref style, resolver, ref count, 100);
        }));
        Assert.Equal(0x2468ac, style.Fill.Rgb);
    }

    [Fact]
    public void LaterMindmapClasses_ReplaceEarlierOnes() {
        using var context = new MermaidParserContext();
        var resolver = new Resolver();
        PixelScene replaced = Arrange(context.ParseReused("mindmap\n  root[Root]\n    a[Alpha]\n    :::accent\n    ::icon(x)\n    :::quiet\n    b[Beta]\n    :::column"), false, resolver);
        Assert.Equal(["quiet", "column"], resolver.Calls.Select(call => call.Name));
        Assert.DoesNotContain("#1a2b3c", SvgEncoder.EncodeToString(replaced, new RasterOptions()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KanbanClassBorder_DoesNotReplacePriorityStripeOrTicketLink(bool modern) {
        const string source = "%%{init:{'kanban':{'ticketBaseUrl':'https://example.test/#TICKET#'}}}%%\nkanban\n  todo[To do]\n    a[Alpha]@{priority: 'High', ticket: '42'}\n    :::accent";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Arrange(document, modern, new Resolver());
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#1a2b3c", svg, StringComparison.Ordinal);
        Assert.Contains("#ffa500", svg, StringComparison.Ordinal);
        Assert.Equal("https://example.test/42", Assert.Single(scene.Parts, part => part.Link is not null).Link!.Url);
    }

    private static string Body(string family) => family == "mindmap"
        ? "mindmap\n  root[Root]\n  :::column\n    a[Alpha]\n    :::accent quiet\n    b[Beta]\n    :::unknown"
        : "kanban\n  root[Root]\n  :::column\n    a[Alpha]\n    :::accent quiet\n    b[Beta]\n    :::unknown";

    private static PixelScene Arrange(MermaidDocument document, bool modern, IDiagramClassResolver? resolver) =>
        Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
            ClassResolver = resolver,
        }));

    private static XDocument Svg(PixelScene scene) => XDocument.Parse(SvgEncoder.EncodeToString(scene, new RasterOptions()));

    private sealed class Resolver : IDiagramClassResolver {
        internal readonly List<(string Name, SourceSpan Span)> Calls = [];
        internal bool Available = true;
        internal bool InvalidDash;
        internal int Fill = 0x2468ac;

        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            Calls.Add((name.ToString(), span));
            style = name switch {
                "column" => new() { Fill = TextColor.FromRgb(0xc5d6e7) },
                "accent" => new() { Stroke = TextColor.FromRgb(0x1a2b3c), Fill = TextColor.FromRgb(0xdacbad), StrokeWidth = 3, StrokeDash = (4, 2) },
                "quiet" => new() { Fill = TextColor.FromRgb(Fill), Color = TextColor.FromRgb(0xa12345), Decoration = LabelDecoration.Bold },
                _ => default,
            };
            if (InvalidDash)
                style = style with { StrokeDash = (float.NaN, 2) };
            return Available && name is "column" or "accent" or "quiet";
        }
    }

    private sealed class FixedResolver : IDiagramClassResolver {
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = new() { Fill = TextColor.FromRgb(0x2468ac) };
            return name.SequenceEqual("accent");
        }
    }
}
