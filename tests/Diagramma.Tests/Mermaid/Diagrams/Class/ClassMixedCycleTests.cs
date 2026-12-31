using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassMixedCycleTests {
    public static TheoryData<bool, string, string> Cases {
        get {
            var cases = new TheoryData<bool, string, string>();
            foreach (bool modern in new[] { false, true }) {
                foreach (string direction in new[] { "TB", "BT", "LR", "RL" }) {
                    foreach (string kind in new[] { "triangle", "branch", "nested" })
                        cases.Add(modern, direction, kind);
                }
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void MixedCycles_KeepEndpointOwnershipAndReadableLabels(bool modern, string direction, string kind) {
        string[] relations = kind == "branch"
            ? ["A \"one\" --> \"many\" B", "A \"two\" --> \"some\" C", "B \"few\" --> \"all\" D", "C \"a\" --> \"b\" D", "D \"x\" --> \"y\" A"]
            : ["A \"one\" --> \"many\" B", "B \"two\" --> \"some\" C", "C \"few\" --> \"all\" A"];
        const string group = "namespace N[\"Services\"] { class A\nclass B }";
        string source = "classDiagram\ndirection " + direction + "\n" + (kind == "nested" ? group + "\n" : string.Empty) + string.Join('\n', relations);
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(relations.Length, edges.Length);
        Assert.Equal(relations.Length * 2, graph.EndLabels.Count);
        for (int edge = 0; edge < edges.Length; edge++) {
            Assert.Equal(relations[edge], document.Text(edges[edge].SourceSpan!.Value).ToString());
            Assert.Equal(relations[edge][..1], scene.Parts[edges[edge].From].Id);
            Assert.Equal(relations[edge][^1..], scene.Parts[edges[edge].To].Id);
        }
        if (kind == "nested")
            Assert.Equal(group, document.Text(Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Group).SourceSpan!.Value).ToString());
        for (int first = 0; first < graph.EndLabels.Count; first++) {
            (Vector2 Center, Vector2 Size) label = graph.EndLabels[first];
            Vector2 min = label.Center - (label.Size / 2), max = label.Center + (label.Size / 2);
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            Vector2[] own = graph.Drawn[first / 2].Route;
            Vector2 tip = first % 2 == 0 ? own[0] : own[^1], other = first % 2 == 0 ? own[^1] : own[0];
            Assert.True(Vector2.Distance(label.Center, tip) < Vector2.Distance(label.Center, other));
            for (int node = 0; node < scene.Parts.Count; node++) {
                if (scene.Parts[node].Kind != ScenePartKind.Node)
                    continue;
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
                Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y,
                    $"Label {first} crosses class {scene.Parts[node].Id}.");
            }
            foreach ((Vector2[] Route, Vector2[] Curve) drawing in graph.Drawn) {
                for (int segment = 1; segment < drawing.Route.Length; segment++) {
                    Assert.False(ClassParallelEndpointTests.HitsLabel(drawing.Route[segment - 1], drawing.Route[segment], min, max),
                        $"Label {first} {min}..{max} crosses {drawing.Route[segment - 1]}..{drawing.Route[segment]}.");
                }
            }

            for (int second = 0; second < first; second++) {
                (Vector2 Center, Vector2 Size) previous = graph.EndLabels[second];
                Assert.True(MathF.Abs(label.Center.X - previous.Center.X) >= (label.Size.X + previous.Size.X) / 2
                    || MathF.Abs(label.Center.Y - previous.Center.Y) >= (label.Size.Y + previous.Size.Y) / 2,
                    $"Labels {first} and {second} overlap.");
            }
        }
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
