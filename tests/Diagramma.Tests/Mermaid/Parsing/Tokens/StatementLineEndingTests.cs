using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Parsing.Tokens;

[Collection(SerialAllocations.Name)]
public sealed class StatementLineEndingTests {
    public static TheoryData<string> Sources => new() {
        "sequenceDiagram\nparticipant A as Client\nparticipant B as Server\nbox Service\nparticipant C\nend\nA->>B: Read\nalt Found\nB-->>A: Result\nelse Missing\nB->>C: Fetch\nend\nNote over A,B: Complete",
        "stateDiagram-v2\nstate Outer {\nstate \"Read record\" as A\nA --> B: Save\n}\n[*] --> Outer",
        "stateDiagram-v2\nA --> B\nnote right of A\nFirst line\n%% hidden\nSecond line\nend note\nB --> C",
        "classDiagram\nnamespace Domain {\nclass Order {\n+int Id\n+Save() void\n}\n}\nOrder --> Store : Writes",
        "classDiagram\nclass Order\nnote for Order \"First line\n%% hidden\nSecond line\"\nOrder --> Store : Writes",
        "erDiagram\nORDER {\nint id PK\nstring name\n}\nORDER ||--o{ ITEM : contains",
        "flowchart LR\nA[Read] --> B[Save]\n  %% comment\nB --> C[Complete]\n%% hidden\nC --> D[Done]",
        "flowchart LR\nA[Read] --> B[Save]\n%% hidden\nB --> C[Complete]\nC --> D[Done]",
        "zenuml\nA as \"Authentication gateway\"\nB\nC\nD\nE\nA->E: Read records",
        "zenuml\nOwner.run() {\n// Request\nif (ready) {\nStore.load()\n}\n}\nEnd.read()",
        "usecase-beta\nactor Customer\nCheckout(\"Place order\")\nCustomer --> Checkout\n%% hidden\nnote for Checkout \"Review cart\"",
        "railroad-beta\ntitle Tokens\n%% hidden\nword = sequence(terminal(\"a\"), nonterminal(\"tail\"));",
        "railroad-ebnf-beta\ntitle Tokens\n%% hidden\nword = \"a\", tail;",
        "railroad-abnf-beta\ntitle Tokens\n; hidden\nword = 1*3ALPHA;\nnext = \"b\";",
        "railroad-peg-beta\ntitle Tokens\n# hidden\nword <- 'a' tail?;\nnext <- 'b';",
        "json\n%% hidden\nstyle a fill:#ff0000\n{\"a\":{\"b\":1}}\nstyle a.b color:#000000",
        "json\n{\"a\":1}\n%% hidden\nstyle a fill:#abcdef",
    };

    [Theory]
    [MemberData(nameof(Sources))]
    public void LogicalLines_PreserveMeaningSpansAndRendering(string source) {
        using var parser = new MermaidParserContext();
        foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
            string input = source.Replace("\n", ending, StringComparison.Ordinal);
            MermaidDocument document = parser.ParseReused(input);
            Assert.False(document.HasErrors);
            foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
                var options = new PixelLayoutOptions { DefaultTheme = theme, Width = 300 };
                PixelScene actual = Assert.IsType<PixelScene>(OrNull.Arrange(document, options));
                PixelScene expected = Assert.IsType<PixelScene>(MermaidDiagram.Arrange(source, options));
                Assert.Equal(SvgEncoder.EncodeToString(expected, new RasterOptions()), SvgEncoder.EncodeToString(actual, new RasterOptions()));
                Assert.Equal(expected.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)),
                    actual.Parts.Select(part => (part.Kind, part.Id, part.Text, part.From, part.To)));
                Assert.Equal(expected.Parts.Select(part => part.SourceSpan is { } span ? source.AsSpan(span.Start, span.Length).ToString() : null),
                    actual.Parts.Select(part => part.SourceSpan is { } span ? input.AsSpan(span.Start, span.Length).ToString().ReplaceLineEndings("\n") : null));
            }
            Assert.Empty(document.Diagnostics.ToArray());
            Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(input), warmup: 256));
        }
    }

    [Theory]
    [InlineData("json\n{\"a\":1} {\"b\":2}")]
    [InlineData("json\n{\"a\":1} style a fill:red")]
    [InlineData("json\n{\"a\":\"first\nsecond\"}")]
    public void Json_StillRejectsSameLineSuffixesAndRawStringLineBreaks(string source) {
        using var parser = new MermaidParserContext();
        foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
            MermaidDocument document = parser.ParseReused(source.Replace("\n", ending, StringComparison.Ordinal));
            Assert.True(document.HasErrors);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(DiagnosticCode.InvalidJson, diagnostic.Code);
            Assert.True(diagnostic.Span.Start >= source.IndexOf('{'));
        }
    }

    [Theory]
    [InlineData("railroad-ebnf-beta", "\"ok\"")]
    [InlineData("railroad-beta", "terminal(\"ok\")")]
    public void Railroad_DiagnosticEndsAtTheAuthoredLine(string header, string definition) {
        using var parser = new MermaidParserContext();
        foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
            string source = header + ending + "bad = @" + ending + "good = " + definition + ";";
            MermaidDocument document = parser.ParseReused(source);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal("@", document.Text(diagnostic.Span).ToString());
            Assert.Equal((2, 7), document.GetLineColumn(diagnostic.Span.Start));
            Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(source), warmup: 256));
        }
    }

    [Theory]
    // Mermaid 13 reads `invalid ???` as an actor and fails at the line's end, where an arrow should be.
    [InlineData("sequenceDiagram\nA->>B: Before\ninvalid ???\nB->>A: After", "")]
    // Mermaid 13 fails at the line's end, where the transition's target should be.
    [InlineData("stateDiagram-v2\nA --> B\ninvalid -->\nB --> C: After", "")]
    [InlineData("classDiagram\nclass A\ninvalid ???\nA --> B : After", "???")]
    // ER statements need no line break between them (Mermaid 13): `invalid` is an entity and `???` the error.
    [InlineData("erDiagram\nA ||--o{ B : Before\ninvalid ???\nB ||--o{ C : After", "???")]
    public void InvalidLine_RecoversAtTheNextAuthoredSeparator(string source, string invalid = "invalid ???") {
        using var parser = new MermaidParserContext();
        foreach (string ending in new[] { "\n", "\r\n", "\r" }) {
            string input = source.Replace("\n", ending, StringComparison.Ordinal);
            MermaidDocument document = parser.ParseReused(input);
            Diagnostic diagnostic = Assert.Single(document.Diagnostics.ToArray());
            Assert.Equal(invalid, document.Text(diagnostic.Span).ToString());
            bool recovered = false;
            foreach (SyntaxNode node in document.Descendants<SyntaxNode>()) {
                if (node.Kind is SyntaxKind.SequenceMessage or SyntaxKind.StateTransition or SyntaxKind.ClassRelation or SyntaxKind.EntityRelationship)
                    recovered |= node.Text.Contains("After", StringComparison.Ordinal);
            }

            Assert.True(recovered);
            Assert.Equal(0, Allocations.Measure(() => parser.ParseReused(input), warmup: 256));
        }
    }
}
