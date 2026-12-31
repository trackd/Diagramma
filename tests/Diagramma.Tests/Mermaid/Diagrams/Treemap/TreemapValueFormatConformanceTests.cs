using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Diagramma.Tests.Mermaid.Diagrams.Treemap;

/// <summary>
/// <c>treemap.valueFormat</c> parity with Mermaid 13 over upstream's value-format table: every specifier formats every
/// value, and <c>mermaid13-treemap-value-formats.json</c> holds Mermaid's string for each pair (recorded by
/// <c>tools/mermaid-comparison/treemap-value-format.mjs</c>). The specifier goes through the configuration reader as
/// an authored <c>valueFormat</c> would, so a rejected specifier falls back as the renderer does.
/// <c>mermaid13-treemap-value-format-mismatches.json</c> is the known gap list: a row fails when Diagramma differs
/// from it in either direction. Rewrite it with <c>DIAGRAMMA_UPDATE_BASELINES=1</c> and review the diff.
/// </summary>
public sealed class TreemapValueFormatConformanceTests {
    private const string BaselineName = "mermaid13-treemap-value-format-mismatches.json";
    private static readonly string Directory = Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance");

    private static readonly Lazy<Table> Data = new(() => {
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, "mermaid13-treemap-value-formats.json")));
        string[] values = table.RootElement.GetProperty("values").EnumerateArray()
            .Select(value => value.ValueKind == JsonValueKind.String ? value.GetString()! : value.GetRawText()).ToArray();
        var rows = table.RootElement.GetProperty("rows").EnumerateArray().ToDictionary(row => row.GetProperty("specifier").GetString()!,
            row => row.GetProperty("outputs").EnumerateArray().Select(output => output.GetString()!).ToArray(), StringComparer.Ordinal);
        using var baseline = JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory, BaselineName)));
        var known = baseline.RootElement.GetProperty("mismatches").EnumerateArray()
            .ToDictionary(entry => (entry.GetProperty("specifier").GetString()!, entry.GetProperty("value").GetString()!),
                entry => entry.GetProperty("diagramma").GetString()!);
        return new(values, rows, known);
    });

    /// <param name="Values">The table's values as written there; <c>NaN</c>, <c>-0</c> and the infinities are strings.</param>
    private sealed record Table(string[] Values, Dictionary<string, string[]> Rows, Dictionary<(string Specifier, string Value), string> Known);

    public static TheoryData<string> Specifiers() => new(Data.Value.Rows.Keys);

    [Theory]
    [MemberData(nameof(Specifiers))]
    public void Specifier_FormatsLikeMermaid13ExceptForKnownMismatches(string specifier) {
        Table table = Data.Value;
        var differences = new List<string>();
        foreach ((string? value, string? mermaid, string? diagramma) in Compare(specifier, table)) {
            string? known = table.Known.GetValueOrDefault((specifier, value));
            string? actual = diagramma == mermaid ? null : diagramma;
            if (actual != known)
                differences.Add($"{value}: Mermaid {Quote(mermaid)}, Diagramma {Quote(diagramma)}, baseline {(known is null ? "agreement" : Quote(known))}");
        }
        Assert.True(differences.Count == 0, $"{JsonSerializer.Serialize(specifier)}: {differences.Count} values differ from the recorded baseline:\n"
            + string.Join('\n', differences));
    }

    [Fact]
    public void Baseline_NamesOnlyTablePairs() {
        Table table = Data.Value;
        if (Environment.GetEnvironmentVariable("DIAGRAMMA_UPDATE_BASELINES") == "1")
            WriteBaseline(table);
        HashSet<string> values = table.Values.ToHashSet(StringComparer.Ordinal);
        Assert.Empty(table.Known.Keys.Where(key => !table.Rows.ContainsKey(key.Specifier) || !values.Contains(key.Value)));
        Assert.All(table.Rows.Values, outputs => Assert.Equal(table.Values.Length, outputs.Length));
    }

    private static IEnumerable<(string Value, string Mermaid, string Diagramma)> Compare(string specifier, Table table) {
        TreemapValueFormat format = Resolve(specifier);
        string[] expected = table.Rows[specifier];
        for (int i = 0; i < table.Values.Length; i++)
            yield return (table.Values[i], expected[i], format.Format(double.Parse(table.Values[i], NumberStyles.Float, CultureInfo.InvariantCulture), null));
    }

    /// <summary>The format a treemap draws with when <paramref name="specifier"/> is its authored <c>valueFormat</c>.</summary>
    private static TreemapValueFormat Resolve(string specifier) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("%%{init:{\"treemap\":{\"valueFormat\":" + JsonSerializer.Serialize(specifier) + "}}}%%\ntreemap\n\"A\": 1");
        return TreemapConfiguration.TreemapGeometry(document).ValueFormat ?? TreemapValueFormat.Default;
    }

    /// <summary>
    /// Mermaid 13 drops every config string of diagram text that holds <c>&lt;</c> or <c>&gt;</c> (core/src/config/resolve.ts
    /// <c>walkValue</c>, <c>CONFIG_UNSAFE_VALUE</c>), so there an authored <c>valueFormat: "&gt;8"</c> never reaches d3-format.
    /// Diagramma keeps a valid specifier, where the two are alignment characters (deliberate-differences.json).
    /// </summary>
    [Theory]
    [InlineData("%%{init:{\"treemap\":{\"valueFormat\":\">8\"}}}%%\ntreemap\n\"A\": 1", "       1")]
    [InlineData("---\nconfig:\n  treemap:\n    valueFormat: \"*<10\"\n---\ntreemap\n\"A\": 1", "1*********")]
    [InlineData("---\nconfig:\n  treemap:\n    valueFormat: \"$<10,.2f\"\n---\ntreemap\n\"A\": 1", "$1.00      ")]
    public void AlignedSpecifier_InDiagramText_Formats(string source, string one) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        TreemapValueFormat format = Assert.NotNull(TreemapConfiguration.TreemapGeometry(document).ValueFormat);
        Assert.Equal(one, format.Format(1, null));
    }

    /// <summary>What is not a specifier stays unsafe, as does markup under any other key: dropped with DGM355.</summary>
    [Theory]
    [InlineData("%%{init:{\"treemap\":{\"valueFormat\":\"<b>\"}}}%%\ntreemap\n\"A\": 1", "treemap.valueFormat")]
    [InlineData("%%{init:{\"treemap\":{\"valueFormat\":\">8url(data:x)\"}}}%%\ntreemap\n\"A\": 1", "treemap.valueFormat")]
    [InlineData("---\nconfig:\n  fontFamily: \">8\"\n---\ntreemap\n\"A\": 1", "fontFamily")]
    [InlineData("---\nconfig:\n  gantt:\n    axisFormat: \"<%Y>\"\n---\ntreemap\n\"A\": 1", "gantt.axisFormat")]
    [InlineData("---\nconfig:\n  themeVariables:\n    primaryColor: \"<8\"\n---\ntreemap\n\"A\": 1", "themeVariables.primaryColor")]
    public void MarkupInDiagramText_IsDroppedAsUnsafe(string source, string path) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Diagnostic warning = Assert.Single(document.Diagnostics.ToArray());
        Assert.Equal(DiagnosticCode.ConfigUnsafeValue, warning.Code);
        Assert.Equal($"Config value of \"{path}\" contains markup or a data URL; ignored.", warning.Message);
        Assert.Null(TreemapConfiguration.TreemapGeometry(document).ValueFormat);
    }

    private static void WriteBaseline(Table table) {
        var builder = new StringBuilder();
        builder.Append("{\"reference\":\"mermaid@13.0.0\",\"policy\":\"Known differences between Diagramma's treemap valueFormat and Mermaid 13's ")
            .Append("over mermaid13-treemap-value-formats.json. TreemapValueFormatConformanceTests fails when this list and Diagramma disagree; fixes remove entries.\",\"mismatches\":[");
        bool first = true;
        foreach (string specifier in table.Rows.Keys) {
            foreach ((string? value, string? mermaid, string? diagramma) in Compare(specifier, table)) {
                if (mermaid == diagramma)
                    continue;
                builder.Append(first ? "\n " : ",\n ").Append(JsonSerializer.Serialize(new { specifier, value, mermaid, diagramma }, Options));
                first = false;
            }
        }
        builder.Append("\n]}\n");
        File.WriteAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures", "Conformance", BaselineName)), builder.ToString());
    }

    private static readonly JsonSerializerOptions Options = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static string Quote(string value) => JsonSerializer.Serialize(value, Options);
}
