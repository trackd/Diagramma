using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagnostics;

/// <summary>
/// Error position parity with Mermaid 13 over the upstream conformance corpus: for each case both reject, Diagramma's
/// first error should sit on the line, then the column, of Mermaid's error (<c>errorAt</c> in
/// <c>mermaid13-corpus.json</c>). <c>mermaid13-error-positions.json</c> names the cases that miss, per type; a case
/// not named there that misses fails the type, so positions only get better. The meaning sources beside the corpus that
/// Mermaid rejects (docs examples and this repository's fixtures) are held to the same rule, with their sources, errors
/// and misses in <c>mermaid13-source-error-positions.json</c>. Re-record with
/// <c>node tools/mermaid-comparison/conformance-corpus.mjs --record --source-root &lt;mermaid checkout&gt;</c>.
/// </summary>
public sealed class ErrorPositionTests {
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");

    private static readonly Lazy<Recorded> Data = new(() => Load("mermaid13-corpus.json", "mermaid13-error-positions.json"));
    private static readonly Lazy<Recorded> Sources = new(() => Load("mermaid13-source-error-positions.json", "mermaid13-source-error-positions.json"));

    /// <summary>The cases with Mermaid's error position from <paramref name="casesFile"/>, and the known misses per type from <paramref name="baselineFile"/>.</summary>
    private static Recorded Load(string casesFile, string baselineFile) {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, casesFile)));
        Case[] cases = corpus.RootElement.GetProperty("cases").EnumerateArray()
            .Where(entry => entry.TryGetProperty("errorAt", out _))
            .Select(entry => {
                JsonElement at = entry.GetProperty("errorAt");
                return new Case(entry.GetProperty("id").GetString()!, entry.GetProperty("module").GetString()!,
                    entry.GetProperty("source").GetString()!, at[1].GetInt32(), at[2].GetInt32());
            })
            .ToArray();
        using var baseline = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, baselineFile)));
        var types = baseline.RootElement.GetProperty("types").EnumerateObject().ToDictionary(type => type.Name,
            type => new Known(Ids(type.Value, "lines"), Ids(type.Value, "columns")), StringComparer.Ordinal);
        return new(cases, types);
    }

    private sealed record Recorded(Case[] Cases, Dictionary<string, Known> Types);

    private sealed record Case(string Id, string Module, string Source, int Line, int Column);

    private sealed record Known(HashSet<string> Lines, HashSet<string> Columns);

    private static HashSet<string> Ids(JsonElement type, string name)
        => type.GetProperty(name).EnumerateArray().Select(id => id.GetString()!).ToHashSet(StringComparer.Ordinal);

    public static TheoryData<string> Modules() => new(Data.Value.Cases.Select(c => c.Module).Distinct().Order(StringComparer.Ordinal));

    public static TheoryData<string> SourceModules() => new(Sources.Value.Cases.Select(c => c.Module).Distinct().Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_FirstErrorIsNoFurtherFromMermaid13ThanRecorded(string module) => NoFurtherThanRecorded(Data.Value, module);

    [Theory]
    [MemberData(nameof(SourceModules))]
    public void SourceModule_FirstErrorIsNoFurtherFromMermaid13ThanRecorded(string module) => NoFurtherThanRecorded(Sources.Value, module);

    private static void NoFurtherThanRecorded(Recorded recorded, string module) {
        (Case[]? cases, Dictionary<string, Known>? types) = recorded;
        Known known = types.GetValueOrDefault(module) ?? new Known([], []);
        var worse = new List<string>();
        using var context = new MermaidParserContext();
        foreach (Case entry in cases) {
            if (entry.Module != module || FirstError(context.ParseReused(entry.Source)) is not { } offset)
                continue;
            (int line, int column) = Position(entry.Source, offset);
            if (line != entry.Line) {
                if (!known.Lines.Contains(entry.Id))
                    worse.Add($"{entry.Id}: Mermaid line {entry.Line}, Diagramma line {line}");
            }
            else if (column != entry.Column && !known.Lines.Contains(entry.Id) && !known.Columns.Contains(entry.Id)) {
                worse.Add($"{entry.Id}: Mermaid {entry.Line}:{entry.Column}, Diagramma {line}:{column}");
            }
        }
        Assert.True(worse.Count == 0, $"{worse.Count} first errors moved away from Mermaid's position:\n" + string.Join('\n', worse.Take(40)));
    }

    [Fact]
    public void Baseline_NamesOnlyRejectedCorpusCases() {
        foreach ((Case[]? cases, Dictionary<string, Known>? types) in new[] { Data.Value, Sources.Value }) {
            var ids = cases.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
            Assert.Empty(types.Values.SelectMany(type => type.Lines.Concat(type.Columns)).Where(id => !ids.Contains(id)));
        }
    }

    [Theory]
    [InlineData("pie\n  \"a\": x", 11, 2, 8)]
    [InlineData("a\r\nb\rc", 6, 3, 2)]
    [InlineData("a\r", 2, 2, 1)]
    [InlineData("ab", 9, 1, 10)]
    public void Position_CountsLinesAsMermaidDoes(string source, int offset, int line, int column)
        => Assert.Equal((line, column), Position(source, offset));

    private static int? FirstError(MermaidDocument document) {
        foreach (ref readonly Diagnostic diagnostic in document.Diagnostics) {
            if (Refusal.IsOne(diagnostic))
                return diagnostic.Span.Start;
        }

        return null;
    }

    /// <summary>1-based line and column of a UTF-16 offset; <c>\n</c>, <c>\r\n</c> and a lone <c>\r</c> each end a line.</summary>
    private static (int Line, int Column) Position(ReadOnlySpan<char> source, int offset) {
        int line = 1, start = 0, end = Math.Min(offset, source.Length);
        for (int index = 0; index < end; index++) {
            if (source[index] is '\n' || (source[index] is '\r' && (index + 1 >= source.Length || source[index + 1] is not '\n'))) {
                line++;
                start = index + 1;
            }
        }
        return (line, offset - start + 1);
    }
}
