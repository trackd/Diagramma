using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlLineTextTests {
    [Theory]
    [InlineData("Don't retry", "\n")]
    [InlineData("Don't retry", "\r\n")]
    [InlineData("Don't retry", "\r")]
    [InlineData("She said \"wait", "\n")]
    [InlineData("She said \"wait", "\r\n")]
    [InlineData("She said \"wait", "\r")]
    [InlineData("Keep {balanced} text", "\n")]
    [InlineData("Keep {balanced} text", "\r\n")]
    [InlineData("Keep {balanced} text", "\r")]
    public void OpaqueAsyncText_StopsAtItsPhysicalLineAndRetainsFollowingCallScope(string label, string newline) {
        string source = "zenuml\nClient.run(){\nClient->Api: " + label + newline + "Store.load()\n}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int messages = 0, nested = 0, following = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Async) {
                messages++;
                Assert.Equal(label, document.Text(statement.LabelSpan).ToString());
                Assert.Equal(source.IndexOf(label, StringComparison.Ordinal), statement.LabelSpan.Start);
                Assert.Equal(label.Length, statement.LabelSpan.Length);
                Assert.Equal("Client->Api: " + label, document.Text(statement.Node.Span).ToString());
            }
            if (statement.To.Name.SequenceEqual("Store")) {
                nested++;
                Assert.Equal("Client", statement.From.Name.ToString());
                Assert.Equal("Client", statement.Node.Parent.As<ZenUmlStatement>().To.Name.ToString());
            }
            if (statement.To.Name.SequenceEqual("End")) {
                following++;
                Assert.Equal(SyntaxKind.ZenUmlDiagram, statement.Node.Parent.Kind);
                Assert.Equal("End.read()", document.Text(statement.Node.Span).ToString());
            }
        }
        Assert.Equal(1, messages);
        Assert.Equal(1, nested);
        Assert.Equal(1, following);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        ScenePart message = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge && part.Text == label);
        Assert.Equal("Client", scene.Parts[message.From].Id);
        Assert.Equal("Api", scene.Parts[message.To].Id);
        SourceSpan range = Assert.IsType<SourceSpan>(message.SourceSpan);
        Assert.Equal("Client->Api: " + label, source.AsSpan(range.Start, range.Length).ToString());
    }

    [Theory]
    [InlineData("Don't lose the following calls")]
    [InlineData("Review \"the following calls")]
    public void OpaqueTitleQuotes_DoNotCaptureFollowingParticipantOrCallLines(string title) {
        string source = "zenuml\ntitle " + title + "\r\nApi.read()\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.True(document.TryGetTitle(out SourceSpan span));
        Assert.Equal(title, document.Text(span).ToString());
        Assert.Equal(source.IndexOf(title, StringComparison.Ordinal), span.Start);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            calls++;
            Assert.True(statement.To.Name.SequenceEqual("Api") || statement.To.Name.SequenceEqual("End"));
        }
        Assert.Equal(2, calls);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlLineTextAllocationTests {
    [Theory]
    [InlineData("zenuml\ntitle Don't hide calls\nClient->Api: She said \"wait\nEnd.read()")]
    [InlineData("zenuml\nClient.run(){Client->Api: Don't retry}\nEnd.read()")]
    public void WarmedOpaqueLineReads_AllocateNoTokenOrLabelStrings(string source) {
        using var context = new MermaidParserContext();
        int textLength = 0;
        void Parse() {
            MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
            if (document.HasErrors)
                throw new InvalidOperationException("Opaque line text must retain following calls.");
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                textLength += statement.LabelSpan.Length;
        }
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
        Assert.True(textLength > 0);
    }
}
