using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

public sealed class ZenUmlHeaderRecoveryTests {
    public static TheoryData<string> Headers => new() {
        "loop Read orders", "group Data", "if(ready)", "try", "frame Read",
        "while(ready)", "opt Read", "par Read", "critical Read", "section Read",
    };

    /// <summary>Groups and `try` need their block; every other header without one is shown empty, as in Mermaid 13.0.0.</summary>
    internal static bool NeedsBlock(string header) => header is "group Data" or "try";

    /// <summary>Checks the empty frame a header without a body leaves, and returns the statements after it.</summary>
    internal static List<ZenUmlStatement> WithoutEmptyFrame(MermaidDocument document, string header) {
        var rest = new List<ZenUmlStatement>();
        int frames = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind != ZenUmlStatementKind.Fragment) {
                rest.Add(statement);
                continue;
            }
            frames++;
            Assert.Equal(header, statement.Node.Text.ToString());
            int sections = 0;
            foreach (ZenUmlSection section in statement.Sections) {
                sections++;
                foreach (ZenUmlStatement _ in section.Statements)
                    Assert.Fail("A section without a body must stay empty.");
            }
            Assert.Equal(1, sections);
        }
        Assert.Equal(1, frames);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(DiagnosticCode.ZenUmlIncompleteFragment, warning.Code);
        Assert.Equal(header, document.Text(warning.Span).ToString());
        Assert.Contains("no '{ }' body", warning.Message, StringComparison.Ordinal);
        Assert.NotNull(MermaidDiagram.Arrange(document));
        return rest;
    }

    [Theory]
    [MemberData(nameof(Headers))]
    public void CommentInsteadOfOpeningBrace_PreservesTheFollowingCallAndItsSource(string header) {
        string source = "zenuml\n" + header + " // interrupted\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(NeedsBlock(header), document.HasErrors);
        var calls = new List<ZenUmlStatement>();
        if (!NeedsBlock(header)) {
            calls = WithoutEmptyFrame(document, header);
        }
        else {
            foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                calls.Add(statement);
        }

        ZenUmlStatement call = Assert.Single(calls);
        Assert.Equal(ZenUmlStatementKind.Sync, call.Kind);
        Assert.Equal("End", call.To.GetNameText());
        Assert.Equal("End.read()", call.Node.Text.ToString());
        // The comment belongs to the next statement once its line does not discard the header.
        Assert.Equal(NeedsBlock(header) ? string.Empty : "interrupted", call.GetCommentText());
        if (!NeedsBlock(header))
            return;
        Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.UnbalancedBracket, error.Code);
        Assert.Equal("// interrupted", document.Text(error.Span).ToString());
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void NestedHeaderWithoutBody_RetainsTheOuterCallerAndNextNotes(string newline) {
        string source = "zenuml" + newline + "Owner.run(){loop Read // interrupted" + newline
            + "// Retained" + newline + "End.read()}";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        List<ZenUmlStatement> calls = WithoutEmptyFrame(document, "loop Read");
        Assert.Equal(2, calls.Count);
        ZenUmlStatement nested = Assert.Single(calls, item => item.To.GetNameText() == "End");
        Assert.Equal("Owner", nested.From.GetNameText());
        Assert.Equal("interrupted\nRetained", nested.GetCommentText().ReplaceLineEndings("\n"));
        Assert.Equal("End.read()", nested.Node.Text.ToString());
        Assert.Equal("Owner.run(){loop Read // interrupted" + newline + "// Retained" + newline + "End.read()}", nested.Node.Parent.Text.ToString());
    }

    [Theory]
    [MemberData(nameof(Headers))]
    public void ValidOpeningBraceOnTheNextLine_RemainsACompleteBlock(string header) {
        string source = "zenuml\n" + header + "\n{" + (header.StartsWith("group", StringComparison.Ordinal) ? "Store" : "Store.load()") + "}\nEnd.read()";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.False(document.HasErrors);
        int calls = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Kind == ZenUmlStatementKind.Sync)
                calls++;
        }

        Assert.Equal(header.StartsWith("group", StringComparison.Ordinal) ? 1 : 2, calls);
    }
}

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlHeaderRecoveryAllocationTests {
    [Theory]
    [InlineData("loop Read // interrupted\nEnd.read()")]
    [InlineData("group Data // interrupted\nEnd.read()")]
    [InlineData("Owner.run(){if(ready) // interrupted\n// Retained\nEnd.read()}")]
    public void HeaderWithoutBody_ReparsesWithoutAllocatingAndKeepsTheNextCall(string body) {
        string source = "zenuml\n" + body;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(body.StartsWith("group", StringComparison.Ordinal), document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = context.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        bool found = false;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
            found |= !statement.To.Node.IsDefault && statement.To.GetNameText() == "End";
        Assert.True(found);
    }
}
