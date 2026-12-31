namespace Diagramma.Tests.Mermaid.Diagrams.Cynefin;

public sealed class CynefinSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Errors(MermaidDocument document) =>
        [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Code)];

    [Theory]
    // Statements follow tokens, not lines: blocks may share the header's line and each other's.
    // A block's items may follow on later lines, and a string may span lines.
    [InlineData("cynefin\ncomplex\n\"a\nb\"\n'c'")]
    [InlineData("cynefin-beta\ncomplex --> clear : \"x\"")]
    public void InMermaidsGrammar_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Errors(document));
    }

    [Theory]
    // A domain name has no word boundary, and any other word is stray text.
    [InlineData("cynefin-beta\ncomplexity", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\nComplex", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\ncomplex\u00a0\"a\"", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\ncomplex --> clear x", DiagnosticCode.UnexpectedToken)]
    [InlineData("cynefin-beta\ncomplex --> nowhere", DiagnosticCode.InvalidIdentifier)]
    [InlineData("cynefin-beta\ncomplex --> clear : x", DiagnosticCode.InvalidEdgeLabel)]
    // An item belongs to a block, which another statement ends.
    [InlineData("cynefin-beta\n\"a\"", DiagnosticCode.InvalidItem)]
    [InlineData("cynefin-beta\ncomplex\n\"a\"\ntitle X\n\"b\"", DiagnosticCode.InvalidItem)]
    [InlineData("cynefin-beta\ncomplex \"a;", DiagnosticCode.UnterminatedString)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Errors(document)[0]);
        Assert.False(MermaidDiagram.TryArrange(source, out _));
    }

    /// <summary>A backslash in a string escapes any character and <c>\n</c> breaks the line, as Mermaid 13's shared string rule reads it.</summary>
    [Fact]
    public void StringEscapes_AreRead() {
        PixelScene? scene = MermaidDiagram.Arrange("cynefin-beta\ncomplex\n\"a\\nb\\tc\\\\d\\qe\\\"f\"");
        Assert.NotNull(scene);
        Assert.Equal("a b c\\dqe\"f", Assert.Single(scene.Parts, static part => part.Kind == ScenePartKind.Node).Text.ReplaceLineEndings(" "));
    }

    [Fact]
    public void ABlocksItems_SpanLines_AndALaterBlockReplacesIt() {
        using MermaidDocument document = Parse("cynefin-beta\ncomplex \"a\"\n\"b\"\ncomplex \"c\"");
        Assert.Empty(Errors(document));
        var effective = new List<string>();
        foreach (CynefinDomain domain in document.Descendants<CynefinDomain>()) {
            foreach (CynefinItem item in domain.Items)
                effective.Add((domain.IsEffective ? "+" : "-") + item.Label.ToString());
        }
        Assert.Equal(["-a", "-b", "+c"], effective);
        Assert.Equal(DiagnosticCode.DuplicateIdentifier, Assert.Single(document.Diagnostics.ToArray()).Code);
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        const string source = "cynefin-beta\ntitle T\ncomplex \"a\" \"b\"\ncomplicated\n\"c\"\nclear \"d\"\ncomplex --> clear : \"learn\"\n%% comment";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }
}
