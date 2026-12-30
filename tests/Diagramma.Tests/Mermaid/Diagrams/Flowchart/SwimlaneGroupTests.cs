using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Diagramma.Layout;
using Diagramma.Mermaid;
using Diagramma.Rendering;
using Xunit;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

/// <summary>
/// In a swimlane every box stands in the frames of its own groups and of no other, and two frames overlap only where one group is in
/// the other. What is in what the generated sources tell, and for the corpus the layered drawing of the same source.
/// </summary>
public sealed class SwimlaneGroupTests {
    [Fact]
    public void NoBoxOfTheCorpus_StandsInAForeignGroup() {
        using var corpus = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "Conformance", "mermaid13-corpus.json")));
        var wrong = new List<string>();
        int grouped = 0;
        foreach (JsonElement entry in corpus.RootElement.GetProperty("cases").EnumerateArray()) {
            if (entry.GetProperty("module").GetString() is not ("class" or "er" or "flowchart" or "requirement" or "state" or "usecase") || !entry.GetProperty("accepted").GetBoolean())
                continue;
            if (Misplaced(entry.GetProperty("source").GetString()!, null, wrong, entry.GetProperty("id").GetString()!))
                grouped++;
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n{string.Join('\n', wrong)}");
        Assert.True(grouped >= 100, $"only {grouped} drawings with groups");
    }

    [Theory]
    [InlineData("flowchart", null)]
    [InlineData("flowchart", 800)]
    [InlineData("swimlane", null)]
    [InlineData("swimlane", 800)]
    [InlineData("state", null)]
    [InlineData("state", 800)]
    [InlineData("class", null)]
    [InlineData("er", null)]
    [InlineData("er", 800)]
    [InlineData("usecase", null)]
    public void NoBoxOfANestedSource_StandsInAForeignGroup(string type, int? width) {
        var wrong = new List<string>();
        for (int seed = 0; seed < 40; seed++) {
            string source = Nested(type, seed, out Dictionary<string, string> parents);
            int before = wrong.Count;
            Assert.True(Misplaced(source, width, wrong, seed.ToString(CultureInfo.InvariantCulture), parents), $"{seed} has no groups:\n{source}");
            if (before == 0 && wrong.Count > 0)
                wrong.Add(source);
        }
        Assert.True(wrong.Count == 0, $"{wrong.Count}:\n{string.Join('\n', wrong)}");
    }

    private static bool Misplaced(string source, int? width, List<string> wrong, string name, Dictionary<string, string>? parents = null) {
        using var context = new MermaidParserContext();
        if (Draw(context, source, "swimlane", width) is not { } lanes || !lanes.Parts.Any(static part => part.Kind == ScenePartKind.Group))
            return false;
        using var other = new MermaidParserContext();
        PixelScene? layered = parents is null ? Draw(other, source, "layered", null)! : null;
        // The two may leave out different links, one between a group and its own box for example.
        int[] theirs = layered is null ? [] : Boxes(layered), ours = Boxes(lanes);
        Assert.True(layered is null || theirs.Length == ours.Length, name);
        for (int group = 0; group < lanes.Parts.Count; group++) {
            if (lanes.Parts[group].Kind != ScenePartKind.Group)
                continue;
            for (int part = 0; part < lanes.Parts.Count; part++) {
                if (part == group || lanes.Parts[part].Kind == ScenePartKind.Edge || lanes.Parts[part].Kind == ScenePartKind.Group && part > group)
                    continue;
                float shared = Shared(lanes.PartBounds(group), lanes.PartBounds(part)), size = Shared(lanes.PartBounds(part), lanes.PartBounds(part));
                bool member = Within(group, part), holds = lanes.Parts[part].Kind == ScenePartKind.Group && Within(part, group);
                if (member ? shared < size - 1 : !holds && shared > 1)
                    wrong.Add($"{name}: {lanes.Parts[part].Name} {(member ? "out of" : "in")} {lanes.Parts[group].Name}");
            }
        }
        return true;

        bool Within(int group, int part) {
            if (layered is not null)
                return Holds(layered.PartBounds(theirs[Array.IndexOf(ours, group)]), layered.PartBounds(theirs[Array.IndexOf(ours, part)]));
            string? at = lanes.Parts[part].Name;
            while (parents!.TryGetValue(at, out at))
                if (at == lanes.Parts[group].Name)
                    return true;
            return false;
        }

        static bool Holds((Vector2 Min, Vector2 Max) group, (Vector2 Min, Vector2 Max) part) => Shared(group, part) > 0.9f * Shared(part, part);

        static int[] Boxes(PixelScene scene) => [.. Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind != ScenePartKind.Edge)];

        // The area two boxes have in common, less a border's width.
        static float Shared((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) {
            Vector2 common = Vector2.Min(a.Max, b.Max) - Vector2.Max(a.Min, b.Min) - new Vector2(1);
            return common.X > 0 && common.Y > 0 ? common.X * common.Y : 0;
        }
    }

    private static PixelScene? Draw(MermaidParserContext context, string source, string engine, int? width) {
        int at = 0;
        if (source.TrimStart().StartsWith("---", StringComparison.Ordinal) && source.IndexOf("\n---", StringComparison.Ordinal) is var end and > 0)
            at = source.IndexOf('\n', end + 1) is var line and > 0 ? line + 1 : 0;
        source = source.Insert(at, $"%%{{init: {{\"layout\": \"{engine}\"}}}}%%\n");
        if (engine == "layered")
            source = source.Replace("swimlane-beta", "flowchart", StringComparison.Ordinal);
        return OrNull.Arrange(context.Parse(source), new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default, Width = width });
    }

    // Two or three groups with boxes and groups in them, and links between any of them.
    private static string Nested(string type, int seed, out Dictionary<string, string> parents) {
        var random = new Random(seed);
        var text = new StringBuilder();
        string direction = new[] { "TB", "LR", "BT", "RL" }[seed % 4];
        text.Append(type switch {
            "flowchart" => "flowchart " + direction,
            "swimlane" => "swimlane-beta " + direction,
            "state" => "stateDiagram-v2\ndirection " + direction,
            "class" => "classDiagram\ndirection " + direction,
            "er" => "erDiagram\ndirection " + direction,
            _ => "usecase-beta\ndirection " + direction,
        }).Append('\n');
        List<string> boxes = [], groups = [];
        var within = new Dictionary<string, string>();
        parents = within;
        int top = random.Next(1, 4);
        for (int i = 0; i < top; i++)
            Group(1, null);
        for (int i = random.Next(3); i > 0; i--)
            Box(null);
        for (int i = random.Next(boxes.Count, 2 * boxes.Count); i > 0; i--) {
            // Use cases and classes have links between boxes alone.
            bool groupToo = type is not ("usecase" or "class") && random.Next(5) == 0;
            string from = boxes[random.Next(boxes.Count)], to = groupToo ? groups[random.Next(groups.Count)] : boxes[random.Next(boxes.Count)];
            if (random.Next(2) == 0)
                (from, to) = (to, from);
            bool labelled = random.Next(3) == 0;
            text.Append(type switch {
                "flowchart" or "swimlane" => from + (labelled ? " -->|go| " : " --> ") + to,
                "er" => from + " ||--|| " + to + " : go",
                _ => from + " --> " + to + (labelled && type != "usecase" ? " : go" : ""),
            }).Append('\n');
        }
        return text.ToString();

        void Group(int depth, string? parent) {
            string id = "G" + groups.Count.ToString(CultureInfo.InvariantCulture);
            groups.Add(id);
            if (parent is not null)
                within[id] = parent;
            text.Append(type switch { "state" => "state " + id + " {", "class" => "namespace " + id + " {", "usecase" => "systemBoundary " + id, _ => "subgraph " + id }).Append('\n');
            for (int i = random.Next(1, 5); i > 0; i--) {
                if (depth < 3 && type != "usecase" && random.Next(3) == 0)
                    Group(depth + 1, id);
                else
                    Box(id);
            }
            // No empty group: that is a box, or nothing.
            Box(id);
            text.Append(type is "state" or "class" ? "}" : "end").Append('\n');
        }

        void Box(string? parent) {
            string id = "N" + boxes.Count.ToString(CultureInfo.InvariantCulture);
            boxes.Add(id);
            if (parent is not null)
                within[id] = parent;
            text.Append(type switch { "class" => "class " + id, "usecase" => id + "(\"" + id + "\")", _ => id }).Append('\n');
        }
    }
}
