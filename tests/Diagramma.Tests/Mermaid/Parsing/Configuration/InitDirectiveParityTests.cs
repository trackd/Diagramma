using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Parsing.Configuration;

/// <summary>
/// <c>%%{init: …}%%</c> arguments are ignored with a warning exactly when Mermaid 13 ignores them with <c>INVALID_DIRECTIVE</c>:
/// strict JSON after reading <c>'</c> as <c>"</c>, or a single bare word. Regenerate the expectations with
/// <c>node tools/mermaid-comparison/init-json-corpus.mjs --write</c>.
/// </summary>
public sealed class InitDirectiveParityTests {
    public static TheoryData<int, string, bool> Cases() {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Completion", "mermaid13-init-json.json")));
        var data = new TheoryData<int, string, bool>();
        int index = 0;
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray())
            data.Add(index++, entry.GetProperty("arguments").GetString()!, entry.GetProperty("accepted").GetBoolean());
        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void InitArguments_AreIgnoredExactlyWhenMermaid13IgnoresThem(int index, string arguments, bool accepted) {
        _ = index;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init: " + arguments + "}%%\nflowchart LR\nA-->B");
        Diagnostic[] invalid = [.. document.Diagnostics.ToArray().Where(diagnostic => diagnostic.Code == DiagnosticCode.InvalidDirective)];
        var directives = new List<Directive>();
        foreach (Directive directive in document.Descendants<Directive>())
            directives.Add(directive);
        Assert.Equal(accepted, invalid.Length == 0);
        Assert.Equal(accepted, Assert.Single(directives).IsApplied);
        if (!accepted)
            Assert.Equal(DiagnosticSeverity.Warning, Assert.Single(invalid).Severity);
    }
}
