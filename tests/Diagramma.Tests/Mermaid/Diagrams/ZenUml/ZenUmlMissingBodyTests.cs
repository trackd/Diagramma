using System.Text;
using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>A header without a body leaves an empty section; what follows stands outside it. The expectations are Mermaid 13.0.0's models.</summary>
[Collection(SerialAllocations.Name)]
public sealed class ZenUmlMissingBodyTests {
    [Theory]
    [InlineData("loop Read\nEnd.read()", "loop[] End.read")]
    [InlineData("opt;End.read()", "opt[] End.read")]
    [InlineData("if(a)\nelse { End.read() }", "alt[|End.read]")]
    [InlineData("if(a)\nelse if(b)\nelse\nEnd.read()", "alt[||] End.read")]
    [InlineData("if(a) { Api.run() } else if\nEnd.read()", "alt[Api.run|] End.read")]
    [InlineData("if(a) { Api.run() } else;End.read()", "alt[Api.run|] End.read")]
    [InlineData("Api.run() { loop Read\nStore.load() }\nEnd.read()", "Api.run loop[] Store.load End.read")]
    [InlineData("loop Read\nloop Next { End.read() }", "loop[] loop[End.read]")]
    public void FollowingStatements_StandOutsideTheEmptySection(string body, string expected) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.NotEmpty(document.Diagnostics.ToArray());
        Assert.All(document.Diagnostics.ToArray(), item => Assert.Equal(DiagnosticSeverity.Warning, item.Severity));
        Assert.Equal(expected, Outline(document));
        Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    private static string Outline(MermaidDocument document) {
        var found = new StringBuilder();
        foreach (ZenUmlStatement statement in document.Descendants<ZenUmlStatement>()) {
            if (statement.Node.Parent.Kind != SyntaxKind.ZenUmlSection)
                Append(found.Append(found.Length > 0 ? " " : ""), statement);
        }

        return found.ToString();

        static void Append(StringBuilder target, ZenUmlStatement statement) {
            if (statement.Kind != ZenUmlStatementKind.Fragment) {
                target.Append(statement.To.Node.IsDefault ? "_STARTER_" : statement.To.GetNameText()).Append('.').Append(statement.GetMethodText());
                return;
            }
            target.Append(statement.Fragment.ToString().ToLowerInvariant()).Append('[');
            bool first = true;
            foreach (ZenUmlSection section in statement.Sections) {
                if (!first)
                    target.Append('|');
                first = false;
                foreach (ZenUmlStatement inner in section.Statements)
                    Append(target, inner);
            }
            target.Append(']');
        }
    }

    /// <summary>Mermaid 13.0.0 shows this body outside its guard. It keeps its error.</summary>
    [Theory]
    [InlineData("if(ready) Store.load()")]
    public void LikelyBody_IsNotMovedOutsideItsGuard(string body) {
        using var parser = new MermaidParserContext();
        Assert.True(parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance).HasErrors);
    }

    /// <summary>
    /// Input Mermaid 13.0.0 draws with a <c>ZENUML_INCOMPLETE</c> warning: a header whose statement ends before a comment or a
    /// <c>;</c> is an empty frame, an <c>else</c> before a name and a block is an empty section beside a call, and a <c>(</c> never
    /// closed takes the rest of the text.
    /// </summary>
    [Theory]
    [InlineData("if(ready);{Store.load()}", "alt[] section[Store.load]")]
    [InlineData("loop Read // note\n{Store.load()}", "loop[] section[Store.load]")]
    [InlineData("if(ready){Api.read()}else Other {Store.read()}", "alt[Api.read|] _STARTER_.Other Store.read")]
    [InlineData("if(ready){Api.read()}else \"Other\" {Store.read()}", "alt[Api.read|] _STARTER_.Other Store.read")]
    [InlineData("if(a){Api.read()}else // note\n{End.read()}", "alt[Api.read|] section[End.read]")]
    [InlineData("if(a){Api.read()}else if(other", "alt[Api.read|]")]
    [InlineData("loop (ready", "loop[]")]
    [InlineData("loop Read; {End.read()}", "loop[] section[End.read]")]
    [InlineData("Owner.run(){loop (ready}", "Owner.run loop[]")]
    [InlineData("{Api.read(", "section[Api.read]")]
    [InlineData("Owner.run(){{Store.load(}", "Owner.run section[Store.load]")]
    [InlineData("Api.read(){Store.load(", "Api.read Store.load")]
    public void IncompleteInput_IsDrawnWithWarningsAsMermaidDrawsIt(string body, string expected) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.False(document.HasErrors, string.Join("; ", document.Diagnostics.ToArray()));
        Assert.NotEmpty(document.Diagnostics.ToArray());
        Assert.Equal(expected, Outline(document));
        Assert.IsType<PixelScene>(OrNull.Arrange(document));
    }

    /// <summary>Mermaid 13.0.0 shows the statement outside the fragment, which changes the meaning. Here it is an error that says what to do.</summary>
    [Theory]
    [InlineData("if(x) End.r()")]
    [InlineData("if(x) return value")]
    [InlineData("if(x) Api->End: call")]
    [InlineData("loop \"again\" End.r()")]
    [InlineData("while(x) loop { End.r() }")]
    [InlineData("if(x) { Api.s() } else End.r()")]
    [InlineData("if(x) { Api.s() } else if(y) End.r()")]
    [InlineData("Api.run() { if(x) End.r() }")]
    public void StatementOnTheHeaderLine_IsRejectedWithAdvice(string body) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Diagnostic error = document.Diagnostics.ToArray().First(item => item.Severity == DiagnosticSeverity.Error);
        Assert.Equal(DiagnosticCode.UnbalancedBracket, error.Code);
        Assert.Contains("put it in '{ }'", error.Message, StringComparison.Ordinal);
        Assert.Contains("on its own line", error.Message, StringComparison.Ordinal);
        Assert.Null(OrNull.Arrange(document));
    }

    /// <summary>Mermaid 13.0.0 rejects only a bare `if` whose block is on the next line.</summary>
    [Theory]
    [InlineData("if\n{ Api.run() }", true)]
    [InlineData("if\r\n{ Api.run() }", true)]
    [InlineData("Api.run() { if\n{ Store.load() } }", true)]
    [InlineData("if { Api.run() }", false)]
    [InlineData("if(ready)\n{ Api.run() }", false)]
    [InlineData("if(ready) { Api.run() }\nelse if\n{ Store.load() }\nelse\n{ End.read() }", false)]
    [InlineData("loop\n{ Api.run() }", false)]
    [InlineData("opt\n{ Api.run() }", false)]
    [InlineData("par\n{ Api.run() }", false)]
    [InlineData("critical\n{ Api.run() }", false)]
    [InlineData("section\n{ Api.run() }", false)]
    [InlineData("frame\n{ Api.run() }", false)]
    [InlineData("while\n{ Api.run() }", false)]
    [InlineData("try\n{ Api.run() }\ncatch\n{ Store.load() }\nfinally\n{ End.read() }", false)]
    [InlineData("group\n{ Api }", false)]
    public void BlockOnTheNextLine_IsRejectedOnlyAfterABareIf(string body, bool rejected) {
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused("zenuml\n" + body, ZenUmlParser.Instance);
        Assert.Equal(rejected, document.HasErrors);
        if (rejected) {
            Diagnostic error = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.UnbalancedBracket, error.Code);
            Assert.Contains("`if` needs a condition", error.Message, StringComparison.Ordinal);
            Assert.Contains("\n", document.Text(error.Span).ToString(), StringComparison.Ordinal);
        }
        else {
            Assert.Empty(document.Diagnostics.ToArray());
        }
    }

    [Fact]
    public void EmptySections_ReparseWithoutAllocating() {
        const string source = "zenuml\nif(a)\nelse if(b)\nelse // note\nEnd.read()";
        using var parser = new MermaidParserContext();
        void Parse() {
            if (parser.ParseReused(source, ZenUmlParser.Instance).HasErrors)
                throw new InvalidOperationException("Sections without a body no longer parse.");
        }
        Parse();
        Assert.Equal(0, Allocations.Measure(Parse, warmup: 256));
    }
}
