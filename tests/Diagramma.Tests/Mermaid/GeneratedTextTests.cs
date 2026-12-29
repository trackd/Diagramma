using Diagramma.Layout;
using System.Globalization;
using System.Text;
using Diagramma.Mermaid;
using Diagramma.Rendering;

namespace Diagramma.Tests.Mermaid;

/// <summary>
/// Text drawings of generated diagrams, larger and with longer labels than the corpus has: one within the size limits is never refused, and
/// no label loses a letter. A layout that gives labels more room can push a tall drawing over the limits, which no corpus drawing shows.
/// The seeds are fixed, so a failure names a source that fails again.
/// </summary>
public sealed class GeneratedTextTests {
    private const int Seeds = 40;
    private static readonly string[] s_words = ["order", "validate", "the", "a", "customer", "of", "payment", "retry", "confirmation", "queue", "to", "internationalization", "store", "and"];

    [Theory]
    [InlineData("sequence")]
    [InlineData("zenuml")]
    [InlineData("state")]
    [InlineData("flowchart")]
    [InlineData("architecture")]
    public void LargeDiagram_IsDrawnWithEveryLabelWhole(string type) {
        var failures = new StringBuilder();
        for (int seed = 0; seed < Seeds; seed++) {
            var random = new Random(seed);
            var labels = new List<string>();
            string source = type switch {
                "sequence" => Sequence(random, labels),
                "zenuml" => ZenUml(random, labels),
                "state" => State(random, labels),
                "flowchart" => Flowchart(random, labels),
                _ => Architecture(random, labels)
            };
            using var context = new MermaidParserContext();
            MermaidDocument document = context.Parse(source);
            Assert.False(document.HasErrors, $"{type} {seed}: {document.Diagnostics.ToArray().FirstOrDefault()}\n{source}");
            if (MermaidDiagram.ArrangeText(document, new TextLayoutOptions { Width = 120 }) is not TextScene scene) {
                failures.Append(CultureInfo.InvariantCulture, $"{type} {seed} refused: {document.Diagnostics[^1].Code}, {source.AsSpan().Count('\n')} lines\n");
                continue;
            }
            if (Lost(scene, labels) is { } lost)
                failures.Append(CultureInfo.InvariantCulture, $"{type} {seed} lost: {lost}\n");
        }
        Assert.True(failures.Length == 0, failures.ToString());
    }

    // Long drawings that a wider column for each label pushed over the limits once: each fits with its labels over the lifelines.
    [Theory]
    [InlineData(12, 80, 3)]
    [InlineData(12, 80, 6)]
    [InlineData(5, 120, 8)]
    [InlineData(8, 80, 8)]
    [InlineData(8, 120, 8)]
    // Past 512 rows.
    [InlineData(5, 400, 3)]
    [InlineData(10, 300, 6)]
    public void LongSequence_IsDrawnWithEveryLabelWhole(int participants, int messages, int words) {
        foreach (string type in new[] { "sequenceDiagram", "zenuml" }) {
            var labels = new List<string>();
            var source = new StringBuilder(type + "\n");
            for (int i = 0; i < messages; i++) {
                int from = i * 5 % participants, to = (from + 1 + (i * 3 % (participants - 1))) % participants;
                string label = string.Create(CultureInfo.InvariantCulture, $"n{i}x {string.Join(' ', Enumerable.Range(i, words - 1).Select(word => s_words[word % s_words.Length]))}");
                labels.Add(label);
                source.Append(CultureInfo.InvariantCulture, $"P{from}{(type == "zenuml" ? "->" : "->>")}P{to}: {label}\n");
            }
            TextScene scene = MermaidDiagram.ArrangeText(source.ToString(), new TextLayoutOptions { Width = 120 });
            Assert.Null(Lost(scene, labels));
        }
    }

    /// <summary>
    /// The first label with a letter that is not drawn, or null. A label may wrap, and a word may go on in the next row: its lines stand under
    /// each other, from the one with its number down.
    /// </summary>
    private static string? Lost(TextScene scene, List<string> labels) {
        string[] rows = scene.ToText(CellCharset.Unicode).Split('\n');
        SceneLabel[] drawn = scene.Labels.ToArray();
        foreach (SceneLabel label in drawn) {
            if (label.Y >= rows.Length || !rows[label.Y].AsSpan(Math.Min(label.X, rows[label.Y].Length)).StartsWith(label.Text.TrimEnd(), StringComparison.Ordinal))
                return $"{label.Text} at {label.X},{label.Y}";
        }
        foreach (string label in labels) {
            string whole = label.Replace(" ", string.Empty, StringComparison.Ordinal), number = label[..(label.IndexOf(' ', StringComparison.Ordinal) + 1)];
            int at = Array.FindIndex(drawn, line => (line.Text + " ").Contains(number, StringComparison.Ordinal));
            if (at < 0)
                return label;
            SceneLabel last = drawn[at];
            string text = last.Text[(last.Text + " ").IndexOf(number, StringComparison.Ordinal)..].Replace(" ", string.Empty, StringComparison.Ordinal);
            while (!text.StartsWith(whole, StringComparison.Ordinal)) {
                SceneLabel above = last;
                last = drawn.Where(line => line.Y == above.Y + 1 && line.X < above.X + above.Text.Length && above.X < line.X + line.Text.Length)
                    .OrderBy(line => Math.Abs((2 * (line.X - above.X)) + line.Text.Length - above.Text.Length)).FirstOrDefault();
                if (last.Text is null)
                    return label;
                text += last.Text.Replace(" ", string.Empty, StringComparison.Ordinal);
            }
        }
        return null;
    }

    private static string Label(Random random, List<string> labels, int most = 8) {
        // The number makes each label its own.
        string label = string.Create(CultureInfo.InvariantCulture, $"n{labels.Count}x {string.Join(' ', random.GetItems(s_words, random.Next(1, most + 1)))}");
        labels.Add(label);
        return label;
    }

    private static string Sequence(Random random, List<string> labels) {
        int participants = random.Next(2, 17), messages = random.Next(4, 201), at = 0;
        bool boxes = random.Next(2) == 0;
        var source = new StringBuilder("sequenceDiagram\n");
        for (int i = 0; i < participants; i++) {
            if (boxes)
                source.Append(CultureInfo.InvariantCulture, $"box Group {i}\nparticipant P{i}\nend\n");
            else
                source.Append(CultureInfo.InvariantCulture, $"participant P{i}\n");
        }
        for (int i = 0; i < messages; i++) {
            int to = random.Next(participants);
            bool bar = random.Next(6) == 0;
            source.Append(CultureInfo.InvariantCulture, $"P{at}->>{(bar ? "+" : "")}P{to}: {Label(random, labels)}\n");
            if (bar)
                source.Append(CultureInfo.InvariantCulture, $"P{to}-->>-P{at}: {Label(random, labels, 3)}\n");
            if (random.Next(12) == 0)
                source.Append(CultureInfo.InvariantCulture, $"note {(random.Next(2) == 0 ? "left" : "right")} of P{to}: {Label(random, labels)}\n");
            at = to;
        }
        return source.ToString();
    }

    private static string ZenUml(Random random, List<string> labels) {
        int participants = random.Next(2, 17), messages = random.Next(4, 201);
        var source = new StringBuilder("zenuml\n");
        for (int i = 0; i < participants; i++)
            source.Append(CultureInfo.InvariantCulture, $"P{i}\n");
        for (int i = 0; i < messages; i++) {
            if (random.Next(12) == 0)
                source.Append(CultureInfo.InvariantCulture, $"// {Label(random, labels)}\n");
            source.Append(CultureInfo.InvariantCulture, $"P{random.Next(participants)}->P{random.Next(participants)}: {Label(random, labels)}\n");
        }
        return source.ToString();
    }

    private static string State(Random random, List<string> labels) {
        int states = random.Next(3, 13), groups = random.Next(0, 4);
        var source = new StringBuilder("stateDiagram-v2\n[*] --> S0\n");
        for (int i = 0; i < groups; i++)
            source.Append(CultureInfo.InvariantCulture, $"state G{i} {{\nI{i} --> J{i} : {Label(random, labels, 4)}\n}}\nS{random.Next(states)} --> G{i} : {Label(random, labels, 4)}\n");
        for (int i = 1; i < states; i++)
            source.Append(CultureInfo.InvariantCulture, $"S{random.Next(i)} --> S{i} : {Label(random, labels, 4)}\n");
        for (int i = random.Next(4); i > 0; i--)
            source.Append(CultureInfo.InvariantCulture, $"S{random.Next(states)} --> [*] : {Label(random, labels, 3)}\n");
        return source.ToString();
    }

    private static string Flowchart(Random random, List<string> labels) {
        int nodes = random.Next(3, 17), groups = random.Next(0, 4);
        var source = new StringBuilder(random.Next(2) == 0 ? "flowchart TB\n" : "flowchart LR\n");
        for (int i = 0; i < groups; i++)
            source.Append(CultureInfo.InvariantCulture, $"subgraph G{i}\nI{i}[\"{Label(random, labels, 5)}\"] --> J{i}\nend\nI{i} -- {Label(random, labels, 3)} --> N{random.Next(nodes)}\n");
        for (int i = 1; i < nodes; i++)
            source.Append(CultureInfo.InvariantCulture, $"N{random.Next(i)} -- {Label(random, labels, 4)} --> N{i}[\"{Label(random, labels, 5)}\"]\n");
        return source.ToString();
    }

    private static string Architecture(Random random, List<string> labels) {
        int services = random.Next(3, 10), groups = random.Next(1, 4);
        var source = new StringBuilder("architecture-beta\n");
        for (int i = 0; i < groups; i++)
            source.Append(CultureInfo.InvariantCulture, $"group g{i}(cloud)[{Label(random, labels, 3)}]\n");
        for (int i = 0; i < services; i++)
            source.Append(CultureInfo.InvariantCulture, $"service s{i}(server)[{Label(random, labels, 3)}] in g{i % groups}\n");
        for (int i = 1; i < services; i++)
            source.Append(CultureInfo.InvariantCulture, $"s{Math.Max(0, i - random.Next(1, 4))}:{(random.Next(2) == 0 ? "R -- L" : "B -- T")}:s{i}\n");
        return source.ToString();
    }
}
