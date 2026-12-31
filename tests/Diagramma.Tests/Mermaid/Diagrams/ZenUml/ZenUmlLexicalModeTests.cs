using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlLexicalModeTests {
    [Theory]
    [InlineData("A->B C.run()", "A->B")]
    [InlineData("@return A->B C.run()", "@return A->B")]
    [InlineData("if(x){A->B C.run()}", "A->B")]
    public void AdjacentArrowStatement_PreservesFollowingCallAndSeparateSourceOwnership(string body, string first) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal(string.Empty, edges[0].Text);
        Assert.Equal("run()", edges[1].Text);
        Assert.Equal(first, document.Text(Assert.IsType<SourceSpan>(edges[0].SourceSpan)).ToString());
        Assert.Equal("C.run()", document.Text(Assert.IsType<SourceSpan>(edges[1].SourceSpan)).ToString());
        Assert.Equal("A", scene.Parts[edges[0].From].Id);
        Assert.Equal("B", scene.Parts[edges[0].To].Id);
        Assert.Equal("C", scene.Parts[edges[1].To].Id);
    }

    [Theory]
    [InlineData(":( raw )\nEnd.x()")]
    [InlineData("n():;d(\nEnd.x()")]
    public void OpaqueRecovery_PreservesTheFollowingCallAtItsOriginalSource(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.True(document.HasErrors);
        Assert.Contains(document.Diagnostics.ToArray(), diagnostic => diagnostic.Span == new SourceSpan(source.IndexOf(':'), 1));
        int found = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.GetMethodText() == "x") {
                found++;
                Assert.Equal(new SourceSpan(source.IndexOf("End.x()", StringComparison.Ordinal), 7), statement.Node.Span);
                Assert.Equal("End", statement.To.GetNameText());
            }
        }

        Assert.Equal(1, found);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlLexicalModeAllocationTests {
    [Theory]
    [InlineData("A->B C.run()", false)]
    [InlineData(":(\np.u", true)]
    [InlineData("group{(;I\nB", true)]
    [InlineData("try{:{}finally{", true)]
    public void LexicalStateParsing_ReusesPooledStorageWithoutAllocating(string body, bool errors) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(errors, document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        Assert.Equal(errors, document.HasErrors);
    }
}
