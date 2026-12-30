using Diagramma.Layout;
using System.Text.Json;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Syntax;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>A source text output does not draw says why: an error diagnostic, whether the parser or the layout stopped.</summary>
public sealed class TextRefusalTests {
    private static readonly string Fixtures = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");

    [Theory]
    [InlineData("mermaid13-corpus.json")]
    [InlineData("mermaid13-docs-corpus.json")]
    public void CorpusCases_NeverFailWithoutADiagnostic(string file) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(Fixtures, file)));
        using var context = new MermaidParserContext();
        var silent = new List<string>();
        int cases = 0;
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            cases++;
            if (Refusal(context, entry.GetProperty("source").GetString()!, out _) is { Length: 0 })
                silent.Add(entry.GetProperty("id").GetString()!);
        }
        Assert.True(cases > 0);
        Assert.Empty(silent);
    }

    [Theory]
    [InlineData("eventmodeling")]
    [InlineData("eventmodeling\ndata D {\n  a\n}")]
    [InlineData("ishikawa-beta\n")]
    [InlineData("railroad-beta\ntitle \"Empty\"")]
    [InlineData("railroad-abnf-beta")]
    [InlineData("treeView-beta")]
    [InlineData("usecase-beta\naccTitle: T")]
    [InlineData("venn-beta\n")]
    [InlineData("c4-beta\n")]
    public void NothingToDraw_IsAnEmptyDiagramAtTheHeader(string source) {
        using var context = new MermaidParserContext();
        Assert.Equal([DiagnosticCode.EmptyDiagram], Refusal(context, source, out SourceSpan span)!);
        int end = source.AsSpan().IndexOfAny(' ', '\n');
        Assert.Equal(SourceSpan.FromBounds(0, end < 0 ? source.Length : end), span);
    }

    [Fact]
    public void TreeViewNodeWithAnEmptyName_IsWrittenInQuotes() =>
        Assert.Equal("\"\"", MermaidDiagram.ArrangeText(new MermaidParserContext().Parse("treeView-beta\n  \"\"")).ToText(CellCharset.Unicode).TrimEnd());

    /// <summary>The errors a source is refused with, or null when it is drawn.</summary>
    private static DiagnosticCode[]? Refusal(MermaidParserContext context, string source, out SourceSpan first) {
        first = default;
        MermaidDocument document = context.Parse(source);
        if (!document.HasErrors && OrNull.ArrangeText(document, new TextLayoutOptions { Width = 160 }) is not null)
            return null;
        var errors = new List<DiagnosticCode>();
        foreach (Diagnostic diagnostic in document.Diagnostics) {
            if (diagnostic.Severity != DiagnosticSeverity.Error)
                continue;
            if (errors.Count == 0)
                first = diagnostic.Span;
            errors.Add(diagnostic.Code);
        }
        return [.. errors];
    }
}
