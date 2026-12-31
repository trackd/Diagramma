using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlInvocationBudgetTests {
    [Theory]
    [InlineData("abcd = Api.x()", "x()", "abcd", "abcd", 4)]
    [InlineData("Record result = Api.read()", "read()", "result:Record", "Record result", 13)]
    [InlineData("\"\\R\\e\\a\\d\" = Api.x()", "x()", "Read", "\\R\\e\\a\\d", 4)]
    [InlineData("readonly Record /* type */ result = Api.read()", "read()", "result:Record", "Record /* type */ result", 13)]
    public void SeparateReplyBudget_PreservesLabelsEndpointsAndOriginalAssignmentProvider(string body, string call, string reply, string raw, int limit) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit });
        Assert.NotNull(scene);
        ScenePart[] edges = scene!.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(2, edges.Length);
        Assert.Equal(call, edges[0].Text);
        Assert.Equal(reply, edges[1].Text);
        Assert.Equal(edges[0].From, edges[1].To);
        Assert.Equal(edges[0].To, edges[1].From);
        Assert.Equal(edges[0].SourceSpan, edges[1].SourceSpan);
        Assert.Equal(body, document.Text(Assert.IsType<SourceSpan>(edges[0].SourceSpan)).ToString());
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(raw, document.Text(diagnostic.Span).ToString());
        Assert.Equal(source.IndexOf(raw, StringComparison.Ordinal), diagnostic.Span.Start);
    }

    [Fact]
    public void AssignmentAfterAnExplicitReturn_IsDrawnAndBudgeted() {
        const string body = "VeryLongAssignmentName = Api.x(){return ok}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 22 });
        Assert.NotNull(scene);
        Assert.Equal(["x()", "ok", "VeryLongAssignmentName"], scene!.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Sync)
                Assert.Equal("VeryLongAssignmentName", document.Text(statement.AssigneeSpan).ToString());
        }

        Assert.False(document.HasErrors);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 21 }));
        Assert.Equal("VeryLongAssignmentName", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
    }

    [Fact]
    public void AssignmentOfACallToItself_IsBudgetedWithTheCall() {
        const string source = "zenuml\nA.m(){ab = n()}";
        using var context = new MermaidParserContext();
        Assert.NotNull(MermaidDiagram.Arrange(context.ParseReused(source, ZenUmlParser.Instance), new PixelLayoutOptions { MaxLabelLength = 8 }));
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = 7 }));
        Assert.Equal("ab", document.Text(Assert.Single(document.Diagnostics.ToArray()).Span).ToString());
    }

    [Theory]
    [InlineData("Api.\"\\R\\e\\a\\d\"()", "Read()", 6)]
    [InlineData("Api.x(  value  )", "x(value)", 8)]
    [InlineData("new E(id)", "«id»", 4)]
    [InlineData("new \"A\\\\B\"()", "«create»", 8)]
    public void InvocationBudget_CountsItsDisplayedNameCodeAndPunctuation(string body, string expected, int limit) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        PixelScene? scene = OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit });
        Assert.NotNull(scene);
        Assert.Equal(expected, Assert.Single(scene!.Parts, part => part.Kind == ScenePartKind.Edge).Text);
        document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Null(OrNull.Arrange(document, new PixelLayoutOptions { MaxLabelLength = limit - 1 }));
        Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.TextTooLong, diagnostic.Code);
        Assert.Equal(body, document.Text(diagnostic.Span).ToString());
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlInvocationAllocationTests {
    [Theory]
    [InlineData("Api.read(id)", "read(id)")]
    [InlineData("Api.\"\\R\\e\\a\\d\"()", "Read()")]
    [InlineData("Api.\"Read\"\"only\"(  value  )", "Read\"only(value)")]
    [InlineData("new \"A\\\\B\"()", "«create»")]
    public void InvocationFormatting_CountsWithoutAllocatingAndOwnsOnlyTheFinalLabel(string body, string expected) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        ZenUmlStatement statement = default;
        foreach (ZenUmlStatement item in document.Descendants<ZenUmlStatement>())
            statement = item;
        Assert.True(statement.Kind is ZenUmlStatementKind.Sync or ZenUmlStatementKind.Create);
        bool creation = statement.Kind == ZenUmlStatementKind.Create;
        long length = -1;
        void Count() {
            length = ZenUmlText.InvocationLength(document, statement.MethodSpan,
            statement.ArgumentsSpan, statement.Kind);
        }

        Assert.Equal(0, Allocations.Measure(Count, warmup: 256));
        Assert.Equal(expected.Length, length);
        string value = string.Empty;
        long baseline = Allocations.Measure(() => value = new string('x', expected.Length), warmup: 256);
        long actual = Allocations.Measure(() => value = ZenUmlText.Invocation(document, statement.MethodSpan, statement.ArgumentsSpan, creation, (int)length), warmup: 256);
        Assert.Equal(baseline, actual);
        Assert.Equal(expected, value);
    }
}
