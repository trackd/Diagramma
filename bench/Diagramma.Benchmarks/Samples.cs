using System.Globalization;
using System.Text;

namespace Diagramma.Benchmarks;

/// <summary>Benchmark inputs: one block per family from the shared fixture plus synthetic flowcharts.</summary>
public static class Samples {
    private static readonly Lazy<Dictionary<string, string>> s_blocks = new(Load);

    public static IReadOnlyDictionary<string, string> Blocks => s_blocks.Value;

    /// <summary>Family names; set DIAGRAMMA_BENCH_FILTER to a substring, or several separated by commas, to run a subset.</summary>
    public static IEnumerable<string> Names => Environment.GetEnvironmentVariable("DIAGRAMMA_BENCH_FILTER") is { Length: > 0 } filter
        ? Blocks.Keys.Where(name => filter.Split(',').Any(part => name.Contains(part, StringComparison.Ordinal)))
        : Blocks.Keys;

    private static Dictionary<string, string> Load() {
        string text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mermaid.md")).ReplaceLineEndings("\n");
        var blocks = new Dictionary<string, string>(StringComparer.Ordinal);
        int index = 0;
        while ((index = text.IndexOf("```mermaid\n", index, StringComparison.Ordinal)) >= 0) {
            int start = index + "```mermaid\n".Length;
            int end = text.IndexOf("\n```", start, StringComparison.Ordinal);
            string block = text[start..end];
            string name = block.AsSpan(0, block.IndexOfAny([' ', '\n'])).ToString();
            blocks[name] = block;
            index = end + 4;
        }

        blocks["flowchart-50"] = Flowchart(50, 5);
        blocks["flowchart-200"] = Flowchart(200, 4);
        blocks["sequence-40"] = Sequence(40);
        return blocks;
    }

    /// <summary>
    /// Six participants (the most that fit 80 columns) and <paramref name="messages"/> messages in loops of ten. Each loop has a note and activates its
    /// first receiver, which deactivates on the loop's last message. 40 messages fit the renderer's limits; more is AST-only.
    /// </summary>
    public static string Sequence(int messages) {
        var builder = new StringBuilder("sequenceDiagram\n    autonumber\n");
        for (int i = 0; i < 6; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    {(i == 0 ? "actor" : "participant")} P{i} as S{i}\n");
        int active = 0;
        for (int i = 0; i < messages; i++) {
            int from = i % 6;
            int to = (i + 3) % 6;
            switch (i % 10) {
                case 0:
                    active = to;
                    builder.Append(CultureInfo.InvariantCulture, $"    loop batch {i / 10}\n        Note over P{from},P{to}: batch {i / 10}\n");
                    builder.Append(CultureInfo.InvariantCulture, $"        P{from}->>+P{to}: message {i}\n");
                    break;
                case 9:
                    builder.Append(CultureInfo.InvariantCulture, $"        P{active}-->>-P{from}: message {i}\n    end\n");
                    break;
                default:
                    builder.Append(CultureInfo.InvariantCulture, $"        P{from}{(i % 2 == 0 ? "->>" : "-->>")}P{to}: message {i}\n");
                    break;
            }
        }

        return builder.ToString();
    }

    /// <summary>A layered flowchart: <paramref name="nodes"/> nodes, <paramref name="perRank"/> per rank, each linked to the next rank.</summary>
    public static string Flowchart(int nodes, int perRank) {
        var builder = new StringBuilder("flowchart TD\n");
        for (int i = 0; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i}[Node {i}]\n");
        for (int i = perRank; i < nodes; i++)
            builder.Append(CultureInfo.InvariantCulture, $"    N{i - perRank} --> N{i}\n");
        return builder.ToString();
    }
}
