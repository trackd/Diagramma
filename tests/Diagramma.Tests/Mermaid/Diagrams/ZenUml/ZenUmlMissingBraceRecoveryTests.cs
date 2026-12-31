using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

[Collection(SerialAllocations.Name)]
public sealed class ZenUmlMissingBraceRecoveryTests {
    [Theory]
    [MemberData(nameof(ZenUmlHeaderRecoveryTests.Headers), MemberType = typeof(ZenUmlHeaderRecoveryTests))]
    public void MissingBrace_PreservesTheFollowingCallAndNote(string header) {
        foreach (string newline in new[] { "\n", "\r\n", "\r" }) {
            foreach (string suffix in new[] { "", " %% ignored", " /* ignored */" }) {
                string source = "zenuml" + newline + header + suffix + newline + "// Retained" + newline + "End.read()";
                using var parser = new MermaidParserContext();
                MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
                bool rejected = ZenUmlHeaderRecoveryTests.NeedsBlock(header);
                Assert.Equal(rejected, document.HasErrors);
                var calls = new List<ZenUmlStatement>();
                if (!rejected) {
                    calls = ZenUmlHeaderRecoveryTests.WithoutEmptyFrame(document, header);
                }
                else {
                    foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>())
                        calls.Add(statement);
                }

                ZenUmlStatement call = Assert.Single(calls);
                Assert.Equal(ZenUmlStatementKind.Sync, call.Kind);
                Assert.Equal("End", call.To.GetNameText());
                Assert.Equal("End.read()", call.Node.Text.ToString());
                Assert.Equal("Retained", call.GetCommentText());
                Assert.Equal("// Retained", document.Text(call.CommentSpan).ToString());
                Assert.True(document.SourceText.SequenceEqual(source));
                if (!rejected)
                    continue;
                Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
                Assert.Equal(DiagnosticCode.UnbalancedBracket, error.Code);
                // A group fails at its line break; `try` looks past it for its block, as Mermaid 13 does, and fails at the comment.
                int boundary = source.IndexOf(newline, source.IndexOf(header, StringComparison.Ordinal), StringComparison.Ordinal);
                Assert.Equal(header == "try"
                    ? new SourceSpan(source.IndexOf("// Retained", StringComparison.Ordinal), "// Retained".Length)
                    : new SourceSpan(boundary, newline.Length), error.Span);
            }
        }
    }

    [Theory]
    [InlineData("group Data")]
    [InlineData("loop Read")]
    [InlineData("if(ready)")]
    public void NestedMissingBrace_KeepsTheActiveCallerAndReusesPooledStorage(string header) {
        string source = "zenuml\nOwner.run(){" + header + "\n// Retained\nEnd.read()}";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source, ZenUmlParser.Instance);
        Assert.Equal(ZenUmlHeaderRecoveryTests.NeedsBlock(header), document.HasErrors);
        Assert.Equal(0, Allocations.Measure(() => document = parser.ParseReused(source, ZenUmlParser.Instance), warmup: 256));
        int found = 0;
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.To.Node.IsDefault || statement.To.GetNameText() != "End")
                continue;
            found++;
            Assert.Equal("Owner", statement.From.GetNameText());
            Assert.Equal("Retained", statement.GetCommentText());
            Assert.Equal("End.read()", statement.Node.Text.ToString());
        }
        Assert.Equal(1, found);
    }
}
