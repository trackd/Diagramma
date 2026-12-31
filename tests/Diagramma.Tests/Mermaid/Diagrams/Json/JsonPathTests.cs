using Diagramma.Mermaid.Diagrams.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Json;

public sealed class JsonPathTests {
    [Theory]
    [InlineData("$")]
    [InlineData("$.a[0].b")]
    [InlineData("a[0].b")]
    [InlineData("[\"a b\"][12]")]
    [InlineData("[\"\\u0061\"]")]
    [InlineData("a[9999999999999999999999999999]")]
    public void ValidPaths_AcceptRootKeysEscapesAndIndexes(string path) => Assert.True(JsonPath.Valid(path));

    [Theory]
    [InlineData("")]
    [InlineData("a.")]
    [InlineData("a..b")]
    [InlineData("a[01]")]
    [InlineData("a[-1]")]
    [InlineData("[\"\\uZZZZ\"]")]
    [InlineData("[\"\\q\"]")]
    [InlineData("[\"a\"")]
    [InlineData("a[]")]
    [InlineData("a b")]
    public void MalformedPaths_AreRejected(string path) => Assert.False(JsonPath.Valid(path));

    [Theory]
    [InlineData("a@{ view: other }")]
    [InlineData("a@{ view: collapsed, extra: true }")]
    [InlineData("a[01]@{ view: collapsed }")]
    [InlineData("a@{ view: collapsed")]
    public void MalformedViews_ReportBoundedSyntaxErrors(string statement) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"a\":{\"b\":1}}\n" + statement);
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.InvalidJson, diagnostic.Code);
        Assert.InRange(diagnostic.Span.Start, 0, document.SourceText.Length);
        Assert.InRange(diagnostic.Span.End, diagnostic.Span.Start, document.SourceText.Length);
    }

    [Fact]
    public void RepeatedResolution_DoesNotAllocateNormalizedPaths() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("json\n{\"first name\":[{\"\\u0061\":42}]}");
        JsonDatum root = default;
        foreach (JsonDiagram diagram in document.Descendants<JsonDiagram>())
            Assert.True(diagram.TryGetRoot(out root));
        Assert.Equal(JsonDatumKind.Object, root.Kind);
        const string path = "[\"first\\u0020name\"][0].a";
        for (int i = 0; i < 100; i++)
            Assert.True(JsonPath.Resolve(root, path, out _));
        int found = 0;
        long allocated = Allocations.Measure(() => {
            found = 0;
            for (int i = 0; i < 1000; i++) {
                if (JsonPath.Resolve(root, path, out JsonDatum value) && value.RawText.SequenceEqual("42"))
                    found++;
            }
        });
        Assert.Equal(1000, found);
        Assert.Equal(0, allocated);
    }
}
