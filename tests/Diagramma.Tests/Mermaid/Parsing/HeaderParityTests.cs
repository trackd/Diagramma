using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Parsing;

/// <summary>
/// Header acceptance matches Mermaid 13: each case is one valid source with its header keyword varied (bare, -beta,
/// colon, letter case, glued suffixes), and <c>accepted</c> records whether mermaid@13.0.0 parses it. Regenerate the
/// expectations with <c>node tools/mermaid-comparison/header-corpus.mjs --write</c>.
/// </summary>
public sealed class HeaderParityTests {
    private static JsonDocument Corpus() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "mermaid13-headers.json")));

    public static TheoryData<string> Cases() {
        using JsonDocument corpus = Corpus();
        var data = new TheoryData<string>();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
            data.Add(entry.GetProperty("id").GetString()!);
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Header_AcceptedExactlyWhenMermaid13AcceptsIt(string id) {
        using JsonDocument corpus = Corpus();
        JsonElement entry = corpus.RootElement.GetProperty("cases").EnumerateArray().Single(e => e.GetProperty("id").GetString() == id);
        bool expected = entry.GetProperty("accepted").GetBoolean();
        if (entry.TryGetProperty("exception", out _))
            expected = false;

        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(entry.GetProperty("source").GetString()!);
        bool accepted = true;
        foreach (Diagnostic diagnostic in document.Diagnostics)
            accepted &= !Refusal.IsOne(diagnostic);

        Assert.True(expected == accepted, $"{id}: Mermaid 13 {(expected ? "accepts" : "rejects")} it, Diagramma {(accepted ? "accepts" : "rejects")} it.");
        if (accepted)
            Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    // A directive that is never closed takes the word behind its name and the white space after that, in the header as anywhere.
    [Theory]
    [InlineData("agent%%{a}%%flow%%{b c\n\nA --> B", false)]
    [InlineData("agent%%{a}%%flow%%{b c \u2028", true)]
    [InlineData("info%%{b c\n showInfo", false)]
    [InlineData("in%%{b c fo", true)]
    [InlineData("in%%{a}%%fo%%{b c", true)]
    [InlineData("er%%{b c Diagram\nA", true)]
    [InlineData("er%%{a}%%Dia%%{b c\ngram\nA", true)]
    [InlineData("flowchart%%{a}%%%%{b {\u2028 TD\nA", false)]
    [InlineData("pie%%{b c\n\"a\" : 1", false)]
    [InlineData("sequence%%{wrap x Diagram\nA->>B: hi", true)]
    public void UnclosedDirective_IsCutFromTheHeader(string source, bool accepted) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Equal(accepted, !document.HasErrors);
        Diagnostic[] warnings = [.. document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Warning)];
        Assert.Equal(source.LastIndexOf("%%{", StringComparison.Ordinal), Assert.Single(warnings).Span.Start);
        if (accepted)
            Assert.NotNull(MermaidDiagram.Arrange(document));
    }

    // `%%{}%%` has no name and is no directive: Mermaid finds the type by the word before it, and its parser takes or refuses the rest.
    [Theory]
    [InlineData("journey%%{}%%\ntitle t\nsection S\na: 1", true)]
    [InlineData("mindmap%%{}%%\n  a", true)]
    [InlineData("timeline%%{ }%% TD\na : b", true)]
    [InlineData("requirementDiagram%%{-}%%\nelement e {\n}", true)]
    [InlineData("---\ntitle: x\n---\njson%%{\u00E9}%%\n{}", true)]
    [InlineData("---\ntitle: x\n---\nyaml%%{}%%\na: 1", true)]
    [InlineData("erDiagram%%{}%%\nA", false)]
    [InlineData("gantt%%{}%%\na : 2024-01-01, 1d", false)]
    [InlineData("graph%%{}%% TD\nA", false)]
    public void NamelessDirective_IsLeftToTheType(string source, bool accepted) {
        using MermaidDocument document = SceneParser.Parse(source);
        Assert.Equal(accepted, !document.HasErrors);
    }

    [Fact]
    public void Exceptions_AreOnlyHeadersMermaidAccepts() {
        using JsonDocument corpus = Corpus();
        var known = corpus.RootElement.GetProperty("exceptions").EnumerateArray().Select(e => e.GetProperty("id").GetString()).ToHashSet();
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            if (!entry.TryGetProperty("exception", out JsonElement exception))
                continue;
            Assert.Contains(exception.GetString(), known);
            Assert.True(entry.GetProperty("accepted").GetBoolean(), entry.GetProperty("id").GetString());
        }
    }
}
