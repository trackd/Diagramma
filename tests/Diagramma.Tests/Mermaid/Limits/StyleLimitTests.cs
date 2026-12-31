namespace Diagramma.Tests.Mermaid.Limits;

/// <summary><c>StyleLimitExceeded</c> says which limit a diagram is over, and the option that raises it where there is one.</summary>
public sealed class StyleLimitTests {
    [Theory]
    [InlineData("flowchart LR\nA-->B\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("flowchart LR\nA-->B\nstyle A fill:red\nstyle B fill:red", "1 styled box ")]
    [InlineData("flowchart LR\nA-->B\nclassDef a fill:red\nclass A,B a", "1 box with classes ")]
    [InlineData("classDiagram\nclass A\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("stateDiagram-v2\nA --> B\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("erDiagram\nA ||--o{ B : c\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("requirementDiagram\nelement a {\ntype: b\n}\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("block\nA B\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("usecase\nactor A\nclassDef a fill:red\nclassDef b fill:red", "1 class definition ")]
    [InlineData("treemap-beta\n\"a\": 2\nclassDef aa fill:#f00\nclassDef bb fill:#f00", "1 class definition ")]
    [InlineData("json\n{\"a\":1,\"b\":2}\nstyle a fill:red\nstyle b fill:red", "1 styled path ")]
    [InlineData("json\n{\"a\":1,\"b\":2}\nclassDef c fill:red\nclass a,b c", "1 path with a class ")]
    [InlineData("c4-beta\nperson a \"A\"\nstyle person fill:red\nstyle system fill:red", "1 styled kind or tag ")]
    public void Message_NamesTheLimitAndItsOption(string source, string what) {
        Diagnostic diagnostic = Limit(source, 1);
        Assert.Contains(what, diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("MaxStyleEntries", diagnostic.Message, StringComparison.Ordinal);
    }

    /// <summary>Terminal text has the built-in limit, which no option raises.</summary>
    [Fact]
    public void Message_InTextNamesNoOption() {
        string source = "flowchart LR\nA\nclassDef " + string.Join(",", Enumerable.Range(0, 4_200).Select(static i => $"c{i}")) + " fill:red";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.ArrangeText(document));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.StyleLimitExceeded);
        Assert.Contains("class definitions", diagnostic.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("MaxStyleEntries", diagnostic.Message, StringComparison.Ordinal);
    }

    private static Diagnostic Limit(string source, int most) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxStyleEntries = most }));
        return Assert.Single(document.Diagnostics.ToArray(), static item => item.Code == DiagnosticCode.StyleLimitExceeded);
    }
}
