namespace Diagramma.Tests.Mermaid.Diagrams.Info;

public sealed class InfoSyntaxTests {
    private static MermaidDocument Parse(string source) => SceneParser.Parse(source);

    private static DiagnosticCode[] Errors(MermaidDocument document) =>
        [.. document.Diagnostics.ToArray().Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).Select(static diagnostic => diagnostic.Code)];

    [Theory]
    // `showInfo` may follow the header after line breaks, and statements may share its line.
    [InlineData("info\n\nshowInfo\ntitle a")]
    [InlineData("info showInfo title a")]
    [InlineData("info\n---\n---\ntitle a")]
    public void InMermaidsGrammar_IsRead(string source) {
        using MermaidDocument document = Parse(source);
        Assert.Empty(Errors(document));
    }

    [Theory]
    [InlineData("info\nshowInfo\nshowInfo", DiagnosticCode.UnexpectedToken)]
    [InlineData("info x", DiagnosticCode.UnexpectedToken)]
    [InlineData("infox", DiagnosticCode.ExpectedHeader)]
    [InlineData("info\u2028showInfo", DiagnosticCode.UnexpectedToken)]
    public void OutsideMermaidsGrammar_IsAnError(string source, DiagnosticCode code) {
        using MermaidDocument document = Parse(source);
        Assert.Equal(code, Errors(document)[0]);
    }

    [Fact]
    public void ShowInfo_IsRead() {
        using MermaidDocument document = Parse("info\nshowInfo");
        Assert.True(document.Descendants<InfoDiagram>().GetEnumerator() is var e && e.MoveNext() && e.Current.HasShowInfo);
    }

    [Fact]
    public void ReusedContext_ParsesWithoutAllocating() {
        const string source = "info showInfo\ntitle T\naccTitle: a\n%% comment";
        using var context = new MermaidParserContext();
        for (int i = 0; i < 3; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        Assert.Equal(0, Allocations.Measure(() => context.ParseReused(source)));
    }
}
