using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Conformance;

/// <summary>
/// Accept/reject parity with Mermaid 13 over the upstream conformance corpus (conformance cases, v12 specs, recovery
/// cases and grammar samples at the inventory tag). <c>mermaid13-mismatches.json</c> is the known gap list: a case
/// fails when Diagramma's result differs from it in either direction, so new gaps and silent fixes both show up.
/// Re-record with <c>node tools/mermaid-comparison/conformance-corpus.mjs --record --source-root &lt;mermaid checkout&gt;</c>.
/// </summary>
public sealed class ConformanceAcceptanceTests {
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");

    private static readonly Lazy<(Case[] Cases, Dictionary<string, string> Known)> Data = new(() => {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid13-corpus.json")));
        Case[] cases = corpus.RootElement.GetProperty("cases").EnumerateArray()
            .Select(entry => new Case(entry.GetProperty("id").GetString()!, entry.GetProperty("module").GetString()!,
                entry.GetProperty("source").GetString()!, entry.GetProperty("accepted").GetBoolean(),
                !entry.TryGetProperty("rendered", out JsonElement rendered) || rendered.GetBoolean()))
            .ToArray();
        using var baseline = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid13-mismatches.json")));
        var known = baseline.RootElement.GetProperty("mismatches").EnumerateArray()
            .ToDictionary(entry => entry.GetProperty("id").GetString()!, entry => entry.GetProperty("kind").GetString()!, StringComparer.Ordinal);
        return (cases, known);
    });

    /// <param name="Rendered">False when Mermaid parses the case but its own render refuses it: drawing nothing then agrees.</param>
    private sealed record Case(string Id, string Module, string Source, bool Accepted, bool Rendered);

    public static TheoryData<string> Modules() => new(Data.Value.Cases.Select(c => c.Module).Distinct().Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_MatchesMermaid13ExceptForKnownMismatches(string module) {
        (Case[]? cases, Dictionary<string, string>? known) = Data.Value;
        var differences = new List<string>();
        using var context = new MermaidParserContext();
        foreach (Case entry in cases) {
            if (entry.Module != module)
                continue;
            string? actual = Classify(context, entry);
            string? expected = known.GetValueOrDefault(entry.Id);
            if (actual != expected)
                differences.Add($"{entry.Id}: expected {expected ?? "agreement"}, got {actual ?? "agreement"}");
        }
        Assert.True(differences.Count == 0, $"{differences.Count} cases differ from the recorded baseline:\n" + string.Join('\n', differences.Take(40)));
    }

    [Fact]
    public void Baseline_NamesOnlyCorpusCases() {
        (Case[]? cases, Dictionary<string, string>? known) = Data.Value;
        var ids = cases.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(known.Keys.Where(id => !ids.Contains(id)));
        Assert.Equal(cases.Length, ids.Count);
    }

    private static string? Classify(MermaidParserContext context, Case entry) {
        MermaidDocument document;
        try {
            document = context.ParseReused(entry.Source);
        }
        catch (Exception) {
            return "crash";
        }
        bool errors = Refusal.In(document);
        if (entry.Accepted && errors)
            return "rejects-valid";
        if (!entry.Accepted && !errors)
            return "accepts-invalid";
        if (entry.Accepted && entry.Rendered && OrNull.Arrange(document) is null)
            return "no-scene";
        return null;
    }
}
