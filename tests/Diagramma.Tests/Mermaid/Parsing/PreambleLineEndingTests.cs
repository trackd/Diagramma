using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Parsing;

public sealed class PreambleLineEndingTests {
    [Theory]
    [InlineData("LF", true)]
    [InlineData("CRLF", true)]
    [InlineData("CR", true)]
    [InlineData("LF", false)]
    [InlineData("CRLF", false)]
    [InlineData("CR", false)]
    public void InlineZenUmlAccessibility_DoesNotConsumeTheFollowingInvocation(string ending, bool title) {
        string newline = Newline(ending);
        string statement = (title ? "accTitle" : "accDescr") + ": Read flow";
        string source = "zenuml" + newline + "A.read(){" + statement + newline + "Store.load()}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        if (title) {
            var value = Assert.Single(All<AccessibleTitle>(document));
            Assert.Equal("Read flow", value.Text.ToString());
            Assert.Equal(statement, value.Node.Text.ToString());
        }
        else {
            var value = Assert.Single(All<AccessibleDescription>(document));
            Assert.Equal("Read flow", value.Text.ToString());
            Assert.Equal(statement, value.Node.Text.ToString());
        }
        var calls = All<ZenUmlStatement>(document).Where(item => item.Kind == ZenUmlStatementKind.Sync).ToArray();
        Assert.Equal(2, calls.Length);
        var load = Assert.Single(calls, item => item.GetMethodText() == "load");
        Assert.Equal("Store.load()", load.Node.Text.ToString());
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
    }

    [Theory]
    [InlineData("zen", "LF")]
    [InlineData("zen", "CRLF")]
    [InlineData("zen", "CR")]
    [InlineData("flow", "LF")]
    [InlineData("flow", "CRLF")]
    [InlineData("flow", "CR")]
    [InlineData("sequence", "LF")]
    [InlineData("sequence", "CRLF")]
    [InlineData("sequence", "CR")]
    [InlineData("class", "LF")]
    [InlineData("class", "CRLF")]
    [InlineData("class", "CR")]
    public void AccessibilityAfterTheHeader_PreservesTheDiagramHeaderAndOriginalValue(string family, string ending) {
        string body = family switch {
            "zen" => "zenuml\nA->B: Read",
            "flow" => "flowchart LR\nA-->B",
            "sequence" => "sequenceDiagram\nA->>B: Read",
            "class" => "classDiagram\nclass A\nclass B\nA-->B",
            _ => throw new ArgumentOutOfRangeException(nameof(family)),
        };
        // Mermaid 13 refuses the statement before the header (see MetadataTests); after it, every type reads it.
        int header = body.IndexOf('\n');
        string source = body[..header] + Newline(ending) + "accTitle: Read flow" + Newline(ending) + body[(header + 1)..];
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        var title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("Read flow", title.Text.ToString());
        Assert.Equal("accTitle: Read flow", title.Node.Text.ToString());
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal("Read flow", scene.AccessibleTitle);
        Assert.NotEmpty(scene.Parts);
    }

    [Theory]
    [InlineData("LF")]
    [InlineData("CRLF")]
    [InlineData("CR")]
    public void FrontMatter_AdvancesPastTheWholeOpeningAndClosingLineEnding(string ending) {
        string newline = Newline(ending);
        string source = "---" + newline + "title: Read flow" + newline + "---" + newline + "zenuml\nA->B: Read";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(document.TryGetFrontMatter(out var matter));
        Assert.Equal("Read flow", matter.Title.ToString());
        Assert.Equal("---" + newline + "title: Read flow" + newline + "---", matter.Node.Text.ToString());
        var scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    private static string Newline(string id) => id switch {
        "LF" => "\n", "CRLF" => "\r\n", "CR" => "\r",
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        List<T> result = [];
        foreach (var item in document.Descendants<T>())
            result.Add(item);
        return result;
    }
}

[Collection(SerialAllocations.Name)]
public sealed class PreambleLineEndingAllocationTests {
    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void ReusedContext_ReadsMetadataAndFollowingCallsWithoutAllocating(string newline) {
        string source = "---" + newline + "title: Read flow" + newline + "---" + newline
            + "%%{init:{'theme':'dark'}}%%" + newline + "zenuml" + newline
            + "A.read(){accDescr: Read flow" + newline + "Store.load()}";
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        int calls = 0;
        foreach (var statement in document.Descendants<ZenUmlStatement>())
            if (statement.Kind == ZenUmlStatementKind.Sync)
                calls++;
        Assert.Equal(2, calls);
    }
}
