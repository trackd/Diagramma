using System.Globalization;
using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

public sealed class SwimlaneOrderingTests {
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void ModernTasks_MixedCycleRetainsAuthoredEdgesAndSeparatesEveryNode(string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Team\nA[Alpha] --> B[Beta] --> C[Complete] --> A\nD[Deliver] --> C\nend";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (float? width in new float?[] { null, 300, 600 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
                DefaultTheme = DiagramTheme.Default,
                Width = width,
            }));
            ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
            Assert.Equal(new[] { "A>B", "B>C", "C>A", "D>C" }, edges.Select(edge => scene.Parts[edge.From].Id + ">" + scene.Parts[edge.To].Id));
            Assert.All(edges, edge => Assert.True(edge.Directed));
            foreach (string id in new[] { "A", "B", "C", "D" }) {
                int node = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == id);
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
                Assert.Equal(node, scene.HitTest((bounds.Min + bounds.Max) / 2, 0));
                Assert.Equal(id, document.Text(scene.Parts[node].SourceSpan!.Value).ToString());
            }
            // Mermaid 13 begins with the one node no link goes to, so that B --> C is the link back.
            Assert.True(Rank(scene, "C", direction) > Rank(scene, "D", direction));
            Assert.True(Rank(scene, "A", direction) > Rank(scene, "C", direction));
            Assert.True(Rank(scene, "B", direction) > Rank(scene, "A", direction));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    /// <summary>Mermaid 13 orders boxes that nothing else decides by their names, by code unit: the same in every culture.</summary>
    [Theory]
    [InlineData("en-US")]
    [InlineData("sv-SE")]
    [InlineData("tr-TR")]
    public void Ties_AreOrderedByNameInEveryCulture(string culture) {
        CultureInfo before = CultureInfo.CurrentCulture;
        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            const string Names = "ä i Z a I";
            using var context = new MermaidParserContext();
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(context.ParseReused("swimlane-beta TB\nsubgraph Team\n" + string.Concat(Names.Split(' ').Select(static n => n + " --> end1\n")) + "end"),
                new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default }));
            string[] ranked = [.. Names.Split(' ').OrderBy(n => Rank(scene, n, "TB")).ThenBy(static n => n, StringComparer.Ordinal)];
            Assert.Equal(["I", "Z", "a", "i", "ä"], ranked);
        }
        finally {
            CultureInfo.CurrentCulture = before;
        }
    }

    public static TheoryData<string, string, bool> Cases {
        get {
            var data = new TheoryData<string, string, bool>();
            foreach (string direction in new[] { "TB", "BT", "LR", "RL" }) {
                foreach (string topology in new[] { "merge", "chains", "nested", "forward" }) {
                    foreach (bool crlf in new[] { false, true })
                        data.Add(direction, topology, crlf);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ModernTasks_PreserveReadyDeclarationOrderWithoutViolatingDependencies(string direction, string topology, bool crlf) {
        string body = topology switch {
            "merge" => "A[Alpha] --> C[Complete]\nB[Beta] --> C",
            "chains" => "A[Alpha] --> B[Beta]\nC[Complete] --> D[Deliver]",
            "nested" => "subgraph Inner\nA[Alpha] --> C[Complete]\nB[Beta] --> C\nend",
            _ => "C[Complete]\nA[Alpha] --> B[Beta] --> C",
        };
        string source = "%% 😀\nswimlane-beta " + direction + "\nsubgraph Team\n" + body + "\nend";
        if (crlf)
            source = source.Replace("\n", "\r\n", StringComparison.Ordinal);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        ScenePart[]? original = null;
        foreach (float? width in new float?[] { null, 300, 600 }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions {
                DefaultTheme = DiagramTheme.Default,
                Width = width,
            }));
            (string From, string To)[] before = topology == "chains"
                ? [("A", "B"), ("C", "D"), ("A", "C")]
                : [("A", "B"), ("B", "C")];
            foreach ((string From, string To) pair in before)
                Assert.True(Rank(scene, pair.To, direction) > Rank(scene, pair.From, direction), $"{topology} {direction}: {pair.From} must precede {pair.To}");
            ScenePart[] nodes = scene.Parts.Where(part => part.Kind == ScenePartKind.Node).ToArray();
            Assert.Equal(topology == "chains" ? 4 : 3, nodes.Length);
            Assert.Equal(2, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
            for (int i = 0; i < scene.Parts.Count; i++) {
                ScenePart part = scene.Parts[i];
                if (part.Kind != ScenePartKind.Node)
                    continue;
                Assert.NotNull(part.SourceSpan);
                Assert.Equal(part.Id, document.Text(part.SourceSpan.Value).ToString());
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(i);
                Assert.Equal(i, scene.HitTest((bounds.Min + bounds.Max) / 2, 0));
            }
            if (original is null)
                original = scene.Parts.ToArray();
            else
                Assert.Equal(original, scene.Parts);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static float Rank(PixelScene scene, string id, string direction) {
        int index = Enumerable.Range(0, scene.Parts.Count).Single(index => scene.Parts[index].Id == id);
        (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
        Vector2 center = (bounds.Min + bounds.Max) / 2;
        return direction switch { "LR" => center.X, "RL" => -center.X, "BT" => -center.Y, _ => center.Y };
    }
}
