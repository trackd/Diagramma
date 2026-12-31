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
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        if (title) {
            AccessibleTitle value = Assert.Single(All<AccessibleTitle>(document));
            Assert.Equal("Read flow", value.Text.ToString());
            Assert.Equal(statement, value.Node.Text.ToString());
        }
        else {
            AccessibleDescription value = Assert.Single(All<AccessibleDescription>(document));
            Assert.Equal("Read flow", value.Text.ToString());
            Assert.Equal(statement, value.Node.Text.ToString());
        }
        ZenUmlStatement[] calls = All<ZenUmlStatement>(document).Where(item => item.Kind == ZenUmlStatementKind.Sync).ToArray();
        Assert.Equal(2, calls.Length);
        ZenUmlStatement load = Assert.Single(calls, item => item.GetMethodText() == "load");
        Assert.Equal("Store.load()", load.Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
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
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        AccessibleTitle title = Assert.Single(All<AccessibleTitle>(document));
        Assert.Equal("Read flow", title.Text.ToString());
        Assert.Equal("accTitle: Read flow", title.Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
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
        MermaidDocument document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.True(document.TryGetFrontMatter(out FrontMatter matter));
        Assert.Equal("Read flow", matter.Title.ToString());
        Assert.Equal("---" + newline + "title: Read flow" + newline + "---", matter.Node.Text.ToString());
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document));
        Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Node));
    }

    private static string Newline(string id) => id switch {
        "LF" => "\n",
        "CRLF" => "\r\n",
        "CR" => "\r",
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };

    private static List<T> All<T>(MermaidDocument document) where T : struct, ISyntaxNode<T> {
        List<T> result = [];
        foreach (T item in document.Descendants<T>())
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
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Sync)
                calls++;
        }

        Assert.Equal(2, calls);
    }
}
