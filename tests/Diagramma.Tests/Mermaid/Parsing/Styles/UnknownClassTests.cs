using System.Text;
using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Parsing.Styles;

/// <summary>The warning for a class that differs from the one a <c>classDef</c> defines in case alone.</summary>
public sealed class UnknownClassTests {
    [Theory]
    [InlineData("flowchart LR\nA --> B\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("flowchart LR\nA:::Red --> B\nclassDef red fill:#f00")]
    [InlineData("flowchart LR\nA --> B\nclassDef red fill:#f00\nclassDef blue fill:#00f\nclass A,B blue,Red")]
    [InlineData("flowchart LR\nA --> B\nclassDef blue,red fill:#f00\nclass A Red")]
    [InlineData("swimlane-beta LR\nsubgraph one\nA --> B\nend\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("agentflow-beta\nflow main\nA --> B\nend\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("stateDiagram-v2\n[*] --> A\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("stateDiagram-v2\n[*] --> A:::Red\nclassDef red fill:#f00")]
    [InlineData("classDiagram\nclass A\nclassDef red fill:#f00\ncssClass \"A\" Red")]
    [InlineData("classDiagram\nclass A:::Red\nclassDef red fill:#f00")]
    [InlineData("erDiagram\nA ||--o{ B : has\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("erDiagram\nA:::Red ||--o{ B : has\nclassDef red fill:#f00")]
    [InlineData("requirementDiagram\nrequirement A {\nid: 1\n}\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("requirementDiagram\nrequirement A {\nid: 1\n}\nclassDef red fill:#f00\nA:::Red")]
    [InlineData("block-beta\nA B\nclassDef red fill:#f00\nclass A Red")]
    [InlineData("quadrantChart\nA:::Red: [0.2, 0.3]\nclassDef red color: #f00")]
    [InlineData("treemap-beta\n\"A\"\n  \"B\": 1:::Red\nclassDef red fill:#f00;")]
    [InlineData("usecase\nactor A:::Red\nclassDef red fill:#f00")]
    [InlineData("json-beta\nclassDef red fill:#f00\nclass a Red\n{\"a\": 1}")]
    public void AClass_ThatDiffersInCaseAlone_IsNamedWithTheOneThatIsMeant(string source) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic said = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal((DiagnosticSeverity.Warning, "Red"), (said.Severity, document.Text(said.Span).ToString()));
        Assert.Equal("No classDef defines the class \"Red\". Did you mean \"red\"? Large and small letters count.", said.Message);
        Assert.NotNull(OrNull.Arrange(document, new PixelLayoutOptions()));
    }

    [Theory]
    [InlineData("flowchart LR\nA --> B\nclass A Red")]
    [InlineData("flowchart LR\nA --> B\nclassDef rod fill:#f00\nclass A Red")]
    [InlineData("flowchart LR\nA --> B\nclassDef red fill:#f00\nclassDef Red fill:#f00\nclass A Red\nclass B red")]
    [InlineData("flowchart LR\nA --> B\nclassDef red fill:#f00\nclassDef red stroke:#f00\nclass A red")]
    public void AClass_ThatIsDefined_OrIsLikeNone_IsLeftToThePage(string source) {
        using var context = new MermaidParserContext();
        Assert.Empty(context.ParseReused(source).Diagnostics.ToArray());
    }

    [Fact]
    public void EachWritten_IsNamedOnce_WithTheFirstThatIsLikeIt() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nA:::Red --> B:::Red --> C:::RED\nclassDef red fill:#f00\nclassDef reD fill:#0f0");
        Assert.Equal(["Red", "RED"], document.Diagnostics.ToArray().Select(said => document.Text(said.Span).ToString()));
        Assert.All(document.Diagnostics.ToArray(), static said => Assert.Contains("Did you mean \"red\"?", said.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void AfterAnError_NothingIsSaid_AsTheClassDefMayBeMissing() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("flowchart LR\nclassDef red fill:#f00\nA:::Red --> \nclassDef Red fill:#f00");
        Assert.DoesNotContain(document.Diagnostics.ToArray(), static said => said.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void AHostsClass_IsLeftToTheHost() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("kanban\n  Todo\n    a[Alpha]\n    :::Red");
        Assert.NotNull(OrNull.Arrange(document, new PixelLayoutOptions { ClassResolver = new Known() }));
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private sealed class Known : IDiagramClassResolver {
        public bool TryResolve(ReadOnlySpan<char> name, SourceSpan span, out SceneStyle style) {
            style = default;
            return name is "Red";
        }
    }

    [Fact]
    public void ManyForms_AndManyNames_AreReadOnce() {
        var source = new StringBuilder("flowchart LR\nA --> B\n");
        // Every way to write a name of twelve letters, then as many names that are not alike.
        for (int i = 0; i < 4096; i++) {
            source.Append("classDef ").Append(string.Create(12, i, static (name, bits) => {
                for (int at = 0; at < name.Length; at++)
                    name[at] = ((bits >> at) & 1) == 0 ? 'a' : 'A';
            })).Append(" fill:#f00\nclassDef n").Append(i).Append(" fill:#f00\nclass A N").Append(i).Append('\n');
        }

        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        Assert.Contains("Did you mean \"n0\"?", document.Diagnostics[0].Message, StringComparison.Ordinal);
        Assert.Equal(DiagnosticCode.TooManyDiagnostics, document.Diagnostics[^1].Code);
        Assert.Empty(context.ParseReused("flowchart LR\nA:::red\nclassDef red fill:#f00").Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("mermaid13-corpus.json")]
    [InlineData("mermaid13-docs-corpus.json")]
    public void NoSourceOfMermaids_GetsTheWarning(string file) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", file)));
        using var context = new MermaidParserContext();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            foreach (Diagnostic said in context.ParseReused(entry.GetProperty("source").GetString()!).Diagnostics)
                Assert.False(said.Message.StartsWith("No classDef defines", StringComparison.Ordinal), $"{entry.GetProperty("id")}: {said.Message}");
        }
    }
}
