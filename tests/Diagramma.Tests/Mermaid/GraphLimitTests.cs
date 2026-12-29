using Diagramma.Layout;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Mermaid.Diagrams;
using Diagramma.Rendering;
using static System.FormattableString;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Generated graphs right at the text drawing's size limit: the largest of a family that is drawn, and the sizes round it. Each is drawn or
/// refused with the size limit's own diagnostic, never an exception; in a Debug build the router also asserts that every box and
/// route lies on its grid, which its pooled arrays would hide. The seeds are fixed, so a failure names a source that fails again.
/// </summary>
public sealed class GraphLimitTests {
    private const int Seeds = 12, Most = 600;
    private static readonly string[] s_directions = ["TB", "BT", "LR", "RL"];
    private static readonly int[] s_widths = [80, 120, 240, 4_000];
    private static readonly string[] s_words = ["order", "validate", "the", "a", "customer", "of", "payment", "internationalization", "store", "and"];

    [Theory]
    [InlineData("flowchart")]
    [InlineData("class")]
    [InlineData("state")]
    [InlineData("er")]
    public void GraphNearTheLimit_IsDrawnOrRefused(string type) {
        int tallest = 0, largest = 0;
        for (int seed = 0; seed < Seeds; seed++) {
            int width = s_widths[seed % s_widths.Length], low = 1, high = 2;
            while (high < Most && Drawn(type, seed, high, width, ref tallest, ref largest))
                (low, high) = (high, high * 2);
            while (high - low > 1) {
                int middle = (low + high) / 2;
                if (Drawn(type, seed, middle, width, ref tallest, ref largest))
                    low = middle;
                else
                    high = middle;
            }
            for (int size = low + 2; size < low + 5; size++)
                Drawn(type, seed, size, width, ref tallest, ref largest);
        }
        // The sweep is worth running only while it comes near the limits.
        Assert.True(tallest > 1_600 || largest > 200_000, $"{type}: the largest drawings have {tallest} rows and {largest} cells.");
    }

    private static bool Drawn(string type, int seed, int size, int width, ref int tallest, ref int largest) {
        string source = Graph(type, new Random(seed), seed, size);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        Assert.False(document.HasErrors, $"{type} {seed} {size}: {document.Diagnostics.ToArray().FirstOrDefault()}\n{source}");
        TextScene? scene = null;
        if (Record.Exception(() => {
            scene = MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = width });
            scene?.ToText(CellCharset.Unicode);
            scene?.ToText(CellCharset.Ascii);
        }) is { } thrown)
            Assert.Fail($"{type} seed {seed}, size {size}, width {width}: {thrown}\n{source}");
        if (scene is null) {
            Assert.True(document.Diagnostics[^1].Code is DiagnosticCode.DrawingTooLarge, $"{type} {seed} {size}: {document.Diagnostics[^1]}");
            return false;
        }
        Assert.InRange(scene.Width, 1, Math.Max(width, MermaidLimits.MaxGraphColumns));
        // The key under a class drawing is a list, not part of the drawing the limits hold for.
        if (type != "class")
            Assert.True(MermaidLimits.FitsLongText(scene.Width, scene.Height), $"{type} {seed} {size}: {scene.Width} x {scene.Height}");
        tallest = Math.Max(tallest, scene.Height);
        largest = Math.Max(largest, scene.Width * scene.Height);
        return true;
    }

    /// <summary>A graph of <paramref name="size"/> boxes: a chain, a tree, a star or a ladder, with parallel links, self-loops, links back, nested groups and long labels by the seed.</summary>
    private static string Graph(string type, Random random, int seed, int size) {
        string direction = s_directions[seed % 4];
        int shape = seed / 4, parallel = seed is 1 or 7 ? 4 : 1, loops = seed % 3 == 1 ? 2 : 0, depth = seed % 3 == 0 ? 4 : 0, words = seed % 5 * 2, fan = random.Next(2, 6);
        var edges = new List<(int From, int To)>();
        for (int i = 1; i < size; i++) {
            int parent = shape == 0 ? i - 1 : shape == 1 ? (i - 1) / fan : Math.Max(0, i - fan);
            for (int k = 0; k < parallel; k++)
                edges.Add((parent, i));
            if (i % 9 == 8)
                edges.Add((i, i / 2));
        }
        for (int i = 0; i < size * loops; i += 5)
            edges.Add((i / loops, i / loops));
        string Label(int index, int most) => most == 0 ? "" : string.Join(' ', Enumerable.Range(index, 1 + (index % most)).Select(word => s_words[word % s_words.Length]));
        var source = new StringBuilder();
        source.Append(type switch { "flowchart" => $"flowchart {direction}\n", "class" => $"classDiagram\ndirection {direction}\n", "state" => $"stateDiagram-v2\ndirection {direction}\n", _ => $"erDiagram\ndirection {direction}\n" });
        if (depth > 0 && type is "flowchart" or "state") {
            // One group in another, each with its share of the boxes.
            for (int group = 0; group < depth; group++) {
                source.Append(type == "flowchart" ? Invariant($"subgraph G{group}\n") : Invariant($"state G{group} {{\n"));
                for (int i = group; i < size; i += depth)
                    source.Append(type == "flowchart" ? Invariant($"N{i}\n") : Invariant($"state \"N{i}\" as N{i}\n"));
            }
            source.Insert(source.Length, type == "flowchart" ? "end\n" : "}\n", depth);
        }
        for (int i = 0; i < size; i++) {
            string text = Label(i + seed, 6);
            source.Append(type switch {
                "flowchart" => Invariant($"N{i}[\"{text}\"]\n"),
                "class" => Invariant($"class N{i} {{\n+{text.Replace(' ', '_')}()\n}}\n"),
                "state" => Invariant($"N{i} : {text}\n"),
                _ => Invariant($"N{i} {{\nstring {text.Replace(' ', '_')}\n}}\n")
            });
        }
        for (int i = 0; i < edges.Count; i++) {
            (int from, int to) = edges[i];
            string text = Label(i + seed, words);
            source.Append(type switch {
                "flowchart" => Invariant($"N{from} -->{(text.Length > 0 ? $"|{text}|" : "")} N{to}\n"),
                "class" => Invariant($"N{from} \"1\" --> \"0..many\" N{to}{(text.Length > 0 ? " : " + text : "")}\n"),
                "state" => Invariant($"N{from} --> N{to}{(text.Length > 0 ? " : " + text : "")}\n"),
                _ => Invariant($"N{from} ||--o{{ N{to} : \"{(text.Length > 0 ? text : "has")}\"\n")
            });
        }
        return source.ToString();
    }
}
