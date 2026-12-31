using Diagramma.Mermaid;
using Diagramma.Tests.Mermaid.Diagrams.Railroad;

namespace Diagramma.Tests.Mermaid.Diagrams.Wardley;

public sealed class WardleySyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Errors(MermaidDocument document) =>
        [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Code)];

    [Theory]
    // Statements follow tokens, not lines: one may share the header's line.
    [InlineData("wardley-beta\naccTitle: t\naccDescr {\nx\n}\ncomponent A [0.5, 0.5]")]
    // A link needs no arrow, and its names may be quoted.
    [InlineData("wardley-beta\n\"A\" 'B'")]
    [InlineData("wardley-beta\nA > B")]
    // A stage's boundary has no range; an annotations box takes whole numbers too.
    [InlineData("wardley-beta\nevolution A@2.5 -> B")]
    [InlineData("wardley-beta\nannotations [1, 0]")]
    [InlineData("wardley-beta\ncomponent A [0.5, 0.5]\npipeline A {\ncomponent B [0.5]\n}")]
    // A title at the end is empty, not a name.
    public void InMermaidsGrammar_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Errors(document));
    }

    [Theory]
    // Keywords have no word boundary: "notebook" is "note" then "book".
    [InlineData("wardley-beta\nnotebook", DiagnosticCode.InvalidNote)]
    [InlineData("wardley-beta\ncomponents -> B", DiagnosticCode.UnexpectedToken)]
    [InlineData("wardley-beta\ncomponent 1A [0.5, 0.5]", DiagnosticCode.InvalidIdentifier)]
    // A coordinate is a decimal, at most 100 %.
    [InlineData("wardley-beta\ncomponent A [1, 0.5]", DiagnosticCode.InvalidValue)]
    [InlineData("wardley-beta\ncomponent A [0.5, 150.0]", DiagnosticCode.InvalidValue)]
    [InlineData("wardley-beta\nevolve A 80", DiagnosticCode.InvalidValue)]
    // A pipeline holds a component, and belongs to one.
    [InlineData("wardley-beta\ncomponent A [0.5, 0.5]\npipeline A {\n}", DiagnosticCode.UnexpectedToken)]
    [InlineData("wardley-beta\npipeline X {\ncomponent B [0.5]\n}", DiagnosticCode.InvalidIdentifier)]
    [InlineData("wardley-beta\ncomponent A [0.5, 0.5]\npipeline A {\ncomponent B [0.5]\ncomponent C [0.6]", DiagnosticCode.UnclosedBlock)]
    // A label after ";" is not empty.
    [InlineData("wardley-beta\nA -> B;", DiagnosticCode.UnexpectedToken)]
    // Detected without case, parsed with it.
    // A "\" before a line separator escapes nothing.
    [InlineData("wardley-beta\nnote \"a\\\u2028b\" [0.5, 0.5]", DiagnosticCode.UnterminatedString)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Errors(document)[0]);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    [Fact]
    public void APipelinesBadLine_ReportsOnce_AndTheRestIsKept() {
        using MermaidDocument document = Parse("wardley-beta\ncomponent A [0.5, 0.5]\npipeline A {\ncomponent B [x]\ncomponent C [0.6]\n}\ncomponent D [0.1, 0.1]");
        Assert.Single(Errors(document));
        var names = new List<string>();
        foreach (WardleyComponent component in document.Descendants<WardleyComponent>())
            names.Add(component.Name.ToString());
        Assert.Equal(["A", "C", "D"], names);
    }

    [Fact]
    public void QuotedNames_AreUnescaped() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\ncomponent \"say \\\"hi\\\"\" [0.5, 0.5]");
        Assert.Contains(Enumerable.Range(0, scene.Parts.Count).Select(scene.Describe), static told => told == "say \"hi\"");
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(RailroadWardleyTests.Map).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(RailroadWardleyTests.Map)));
    }

    // Mermaid 13 e2e wardley/nightly-check cases Mermaid draws (conformance parser.spec.ts, warnings.spec.ts).
    [Theory]
    // A pipeline may name an earlier pipeline's component by its id, `<pipeline>_<component>`: it nests there.
    [InlineData("wardley-beta\ncomponent P [0.4, 0.5]\npipeline P {\n  component c [0.2]\n}\npipeline P_c {\n  component d [0.6]\n}", null)]
    // The first annotations box is kept; a later one's range is not read.
    [InlineData("wardley-beta\nannotations [0.1, 0.9]\nannotations [500, 0.5]\nannotation 1, [0.5, 0.5] \"x\"", null)]
    // An evolve of an unknown name is skipped with a warning before its range is checked.
    [InlineData("wardley-beta\ncomponent Tea [0.5, 0.5]\nevolve Cup 120.0\nevolve Tea 0.9", DiagnosticCode.NotRendered)]
    // The last size wins; a side below 1 warns and takes the default.
    [InlineData("wardley-beta\nsize [600, 800]\ncomponent A [0.5, 0.5]\nsize [0, 0]", DiagnosticCode.ValueOutOfRange)]
    public void MermaidDraws_IsDrawn(string source, DiagnosticCode? warning) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        Assert.Empty(Errors(document));
        Assert.Equal(warning is { } code ? [code] : [], document.Diagnostics.ToArray().Select(static diagnostic => diagnostic.Code));
    }

    /// <summary>A pipeline names a component of an earlier pipeline only: not its own, not a later one's, not part of a name.</summary>
    [Theory]
    [InlineData("P_c", true)]
    [InlineData("P_c_d", true)]
    [InlineData("P_e", true)]
    [InlineData("'P_c'", true)]
    [InlineData("P_c_", false)]
    [InlineData("P_", false)]
    [InlineData("Pc", false)]
    [InlineData("P_f", false)]
    [InlineData("P_late", false)]
    [InlineData("P_n", false)]
    public void PipelineNamesAComponentOfAnEarlierOne(string name, bool known) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\ncomponent P [0.4, 0.5]\npipeline P {\n  component c [0.2]\n  component c_d [0.3]\n}\n"
            + "pipeline P {\n  component c [0.2]\n  component e [0.3]\n}\npipeline " + name + " {\n  component n [0.6]\n}\npipeline P {\n  component late [0.2]\n}");
        Assert.Equal(known ? [] : [DiagnosticCode.InvalidIdentifier], Errors(document));
    }

    /// <summary>Each of these looked through all the pipelines before it: 8 s to read.</summary>
    [Fact]
    public void ManyPipelinesOfUnknownNames_AreReadInTimeOfTheirNumber() {
        string source = "wardley-beta\n" + string.Concat(Enumerable.Range(0, 20_000).Select(static i => $"pipeline p{i} {{\ncomponent c [0.5]\n}}\n"));
        using var context = new MermaidParserContext();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Assert.True(context.ParseReused(source).HasErrors);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(3), $"{watch.Elapsed}");
    }

    [Fact]
    public void Evolve_OfAKnownNamePast100_IsAnError() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("wardley-beta\ncomponent Tea [0.5, 0.5]\nevolve Tea 120.0");
        Assert.True(document.HasErrors); // a parse error, as Mermaid's parse() rejects it
        Assert.Null(OrNull.Arrange(document));
        Assert.Equal([DiagnosticCode.InvalidValue], Errors(document));
    }

    [Fact]
    public void PipelineOfAPipelineComponent_NestsAtItsVisibility() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\ncomponent P [0.4, 0.5]\npipeline P {\n  component c [0.2]\n}\npipeline P_c {\n  component d [0.6]\n}");
        Assert.Contains(scene.Parts, static part => part.Id == "P_c_d");
    }

    /// <summary>A pipeline child whose id a component already has is one node with it, at the child's place and with its label
    /// (conformance wardley parser.spec.ts, e2e <c>parser-pipeline-id-collision</c>).</summary>
    [Fact]
    public void PipelineChildOverAComponentOfItsId_IsOneNode() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\ncomponent P [0.5,0.5]\ncomponent P_c [0.1,0.1] label [5,5] (buy) inertia\npipeline P {\n component c [0.2]\n}");
        Assert.Single(scene.Parts, static part => part.Id == "P_c");
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.DoesNotContain(">P_c<", svg, StringComparison.Ordinal);
        Assert.Contains(">c<", svg, StringComparison.Ordinal);
    }

    /// <summary>The annotations box lists only annotations with text (diagram-wardley layout.ts <c>annotationsBoxOf</c>).</summary>
    [Fact]
    public void AnnotationWithoutText_HasNoLineInTheBox() {
        PixelScene scene = MermaidDiagram.Arrange("wardley-beta\nannotations [0.9, 0.1]\nannotation 2,[0.3, 0.7] \"Second\"\nannotation 1,[0.5, 0.5] \"First\"\nannotation 3,[0.7, 0.3] \"\"");
        string svg = Diagramma.Imaging.SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains(">1. First<", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">3. <", svg, StringComparison.Ordinal);
        Assert.DoesNotContain(">3.<", svg, StringComparison.Ordinal);
    }
}
