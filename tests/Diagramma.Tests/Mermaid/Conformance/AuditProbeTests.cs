using System.Globalization;
using System.Text.Json;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Conformance;

/// <summary>
/// The audit probes: small sources written to check one behaviour of a type (an alias, a recovery, a duplicate, a limit)
/// against Mermaid 13, with Mermaid's verdict recorded in <c>mermaid13-audit-probes.json</c> by
/// <c>tools/mermaid-comparison/audit-probes.mjs</c>. Diagramma must accept what Mermaid accepts and draw it, and reject
/// what Mermaid rejects with its first error on Mermaid's line, and for ZenUML at Mermaid's column.
/// </summary>
public sealed class AuditProbeTests {
    private static readonly Lazy<Probe[]> Probes = new(() => {
        using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-audit-probes.json")));
        return [.. file.RootElement.GetProperty("cases").EnumerateArray().Select(static entry => new Probe(
            entry.GetProperty("id").GetString()!, entry.GetProperty("module").GetString()!, entry.GetProperty("source").GetString()!,
            entry.GetProperty("accepted").GetBoolean(),
            entry.TryGetProperty("errorAt", out JsonElement at) ? at[1].GetInt32() : 0,
            entry.TryGetProperty("errorAt", out at) ? at[2].GetInt32() : 0))];
    });

    private sealed record Probe(string Id, string Module, string Source, bool Accepted, int ErrorLine, int ErrorColumn);

    public static TheoryData<string> Modules() => new(Probes.Value.Select(static probe => probe.Module).Distinct().Order(StringComparer.Ordinal));

    [Theory]
    [MemberData(nameof(Modules))]
    public void Module_AcceptsAndRejectsAsMermaid13(string module) {
        var differences = new List<string>();
        using var context = new MermaidParserContext();
        foreach (Probe probe in Probes.Value) {
            if (probe.Module != module)
                continue;
            MermaidDocument document = context.ParseReused(probe.Source);
            if (probe.Accepted) {
                if (document.HasErrors || OrNull.Arrange(document) is null)
                    differences.Add($"{probe.Id}: Mermaid 13 accepts it, Diagramma {(document.HasErrors ? "rejects" : "draws nothing for")} it ({string.Join(", ", document.Diagnostics.ToArray().Select(static d => d.Code))})");
                continue;
            }
            Diagnostic? first = document.Diagnostics.ToArray().Where(Refusal.IsOne).Cast<Diagnostic?>().FirstOrDefault();
            if (first is not { } error)
                differences.Add($"{probe.Id}: Mermaid 13 rejects it, Diagramma accepts it");
            else if (probe.ErrorLine > 0 && Line(probe.Source, error.Span.Start) != probe.ErrorLine)
                differences.Add($"{probe.Id}: Mermaid 13's first error is on line {probe.ErrorLine}, Diagramma's {error.Code} on line {Line(probe.Source, error.Span.Start)}");
            else if (module == "zenuml" && Column(probe.Source, error.Span.Start) != probe.ErrorColumn)
                differences.Add($"{probe.Id}: Mermaid 13's first error is at {probe.ErrorLine}:{probe.ErrorColumn}, Diagramma's {error.Code} at column {Column(probe.Source, error.Span.Start)}");
        }
        Assert.True(differences.Count == 0, string.Join('\n', differences));
    }

    /// <summary>
    /// Mermaid 13 writes <c>accTitle</c> and <c>accDescr</c> (the last of each, a block one across its lines) as the SVG's
    /// <c>title</c> and <c>desc</c>; the body is drawn as without them.
    /// </summary>
    [Theory]
    [InlineData("xychart\n  accTitle: Quarterly sales\n  accDescr {\n    Bars for each month\n  }\n  x-axis [jan, feb, mar]\n  bar [20, 50, 80]", "xychart\n  x-axis [jan, feb, mar]\n  bar [20, 50, 80]")]
    [InlineData("treemap-beta\naccTitle: Quarterly sales\naccDescr: Bars for each month\n\"A\"\n  \"B\": 1\n  \"C\": 2", "treemap-beta\n\"A\"\n  \"B\": 1\n  \"C\": 2")]
    [InlineData("info\ntitle Version\naccTitle: Quarterly sales\naccDescr {\n  Bars for each month\n}", "info")]
    public void AccessibleTitleAndDescription_AreTheSvgsTitleAndDesc(string source, string bare) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.False(document.HasErrors);
        Assert.Equal("Quarterly sales", scene.AccessibleTitle);
        Assert.Equal("Bars for each month", scene.AccessibleDescription);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("<title>Quarterly sales</title>", svg, StringComparison.Ordinal);
        Assert.Contains("<desc>Bars for each month</desc>", svg, StringComparison.Ordinal);
        PixelScene plain = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused(bare), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
        Assert.Equal(plain.GetSize(), scene.GetSize());
    }

    /// <summary>
    /// The node and depth limits as each type's limits.spec.ts in Mermaid 13 has them: what counts, where the one error
    /// goes (the first item over the cap), and the defaults (10,000 nodes, 100 levels). A null offender draws.
    /// </summary>
    public static TheoryData<string, string, int, int, string?> Limits() {
        static string Lines(string header, string format, int count) {
            return header + string.Join('\n', Enumerable.Range(0, count).Select(i => string.Format(CultureInfo.InvariantCulture, format, i)));
        }

        static string Chain(string header, string first, int depth, Func<int, string> line) {
            return header + first + string.Concat(Enumerable.Range(0, depth).Select(line));
        }

        const string Timeline = "timeline\n  section A\n  2001 : one\n       : two\n  section B\n  2002 : three\n";
        const string Bone = "ishikawa-beta\n  Effect\n  A\n    a1\n    a2\n  B\n    b1\n";
        const string Tree = "treeView-beta\n  a\n    b\n    c\n  d\n    e\n";
        const string Venn = "venn-beta\nset A\nset B\nunion A, B\ntext A, B t1\ntext A t2\n";
        const string Packet = "packet-beta\n0-7: \"a\"\n8-15: \"b\"\n16-23: \"c\"\n24-31: \"d\"\n";
        string IshikawaChain(int depth) {
            return Chain("ishikawa-beta\n", "  Effect\n", depth, i => new string(' ', i + 2) + "c" + (i + 1).ToString(CultureInfo.InvariantCulture) + "\n");
        }

        string TreeChain(int depth) {
            return Chain("treeView-beta\n", "", depth + 1, i => new string(' ', i + 1) + "n" + i.ToString(CultureInfo.InvariantCulture) + "\n");
        }

        return new() {
            { "timeline", Timeline, 7, 0, null }, { "timeline", Timeline, 4, 0, "section B" }, { "timeline", Timeline, 2, 0, ": one" }, { "timeline", Timeline, 1, 0, "2001" },
            { "timeline", Lines("timeline\n", "p{0}", 10_001), 0, 0, "p10000" },
            { "ishikawa", Bone, 5, 0, null }, { "ishikawa", Bone, 3, 0, "B\n" },
            { "ishikawa", IshikawaChain(5), 0, 5, null }, { "ishikawa", IshikawaChain(5), 0, 2, "c3" },
            { "ishikawa", "ishikawa-beta\n  Effect\n  A\n          a1\n", 0, 2, null },
            { "ishikawa", Lines("ishikawa-beta\n  Effect\n", "  c{0}", 10_001), 0, 0, "c10000" },
            { "ishikawa", IshikawaChain(100), 0, 0, null }, { "ishikawa", IshikawaChain(101), 0, 0, "c101" },
            { "treeview", Tree, 5, 0, null }, { "treeview", Tree, 3, 0, "d" },
            { "treeview", TreeChain(4), 0, 4, null }, { "treeview", TreeChain(4), 0, 2, "n3" },
            { "treeview", Lines("treeView-beta\n", "  n{0}", 10_001), 0, 0, "n10000" },
            { "treeview", TreeChain(100), 0, 0, null }, { "treeview", TreeChain(101), 0, 0, "n101" },
            { "venn", Venn, 5, 0, null }, { "venn", Venn, 2, 0, "union" }, { "venn", Venn, 3, 0, "text A, B" },
            // Deliberate (Size limits): this layout takes at most 32 sets, where Mermaid 13 refuses the 10,001st.
            { "venn", Lines("venn-beta\n", "set s{0}", 10_001), 0, 0, "set s32\n" },
            { "packet", Packet, 4, 0, null }, { "packet", Packet, 2, 0, "16-23" },
            { "packet", Lines("packet-beta\n", "+1: \"f{0}\"", 10_001), 0, 0, "+1: \"f10000\"" },
        };
    }

    [Theory]
    [MemberData(nameof(Limits))]
    public void Limits_AreMermaid13s(string module, string source, int maxNodes, int maxDepth, string? offending) {
        _ = module;
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        if (maxNodes > 0)
            options = options with { MaxNodes = maxNodes };
        if (maxDepth > 0)
            options = options with { MaxDepth = maxDepth };
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene? scene = OrNull.Arrange(document, options);
        Diagnostic[] errors = [.. document.Diagnostics.ToArray().Where(static d => d.Severity == DiagnosticSeverity.Error)];
        if (offending is null) {
            Assert.Empty(errors);
            Assert.NotNull(scene);
            return;
        }
        Assert.Null(scene);
        Diagnostic error = Assert.Single(errors);
        Assert.True(error.Code is DiagnosticCode.TooManyNodes or DiagnosticCode.NestingTooDeep, error.Code.ToString());
        Assert.Equal(source.IndexOf(offending, StringComparison.Ordinal), error.Span.Start);
    }

    private static int Column(string source, int offset) => offset - source.AsSpan(0, Math.Min(offset, source.Length)).LastIndexOf('\n');

    private static int Line(string source, int offset) => source.AsSpan(0, Math.Min(offset, source.Length)).Count('\n') + 1;
}
