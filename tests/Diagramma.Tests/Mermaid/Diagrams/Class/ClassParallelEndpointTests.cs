using Diagramma.Mermaid;
using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

public sealed class ClassParallelEndpointTests {
    public static TheoryData<bool, string, int> ParallelCases {
        get {
            var cases = new TheoryData<bool, string, int>();
            foreach (bool modern in new[] { false, true })
                foreach (string direction in new[] { "TB", "BT", "LR", "RL" })
                    foreach (int count in new[] { 2, 3, 5 })
                        cases.Add(modern, direction, count);
            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(ParallelCases))]
    public void FanoutMultiplicities_StayBesideTheirOwnRoutes(bool modern, string direction, int count) {
        VerifyFanAttachments(modern, direction, count, incoming: false);
    }

    [Theory]
    [MemberData(nameof(ParallelCases))]
    public void FaninMultiplicities_StayBesideTheirOwnRoutes(bool modern, string direction, int count) {
        VerifyFanAttachments(modern, direction, count, incoming: true);
    }

    [Theory]
    [InlineData("rounded")]
    [InlineData("basis")]
    public void Multiplicities_StandPastTheMarkAwayFromTheTurn(string curve) {
        // core/src/layout/layered/index.ts endLabels: 4 px past the mark, 6 off the line, on the side the route does not turn to.
        using var context = new MermaidParserContext();
        var document = context.ParseReused($"---\nconfig:\n  class:\n    curve: {curve}\n---\nclassDiagram\nA \"1\" --o \"2\" B : left\nA \"3\" --o \"4\" C : right");
        var graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default })!;
        graph.Draw(new PixelSceneBuilder(), null, keep: true);
        Assert.Equal(4, graph.EndLabels.Count);
        for (int line = 0; line < 2; line++) {
            var route = graph.Drawn[line].Route;
            float turn = MathF.Sign(route[^1].X - route[0].X);
            Assert.NotEqual(0, turn);
            var (start, end) = (graph.EndLabels[2 * line], graph.EndLabels[(2 * line) + 1]);
            // At the head the diamond takes 20 px.
            Assert.Equal(route[^1].Y - 24 - (end.Size.Y / 2), end.Center.Y, 0.1f);
            Assert.Equal(route[^1].X + (turn * (6 + (end.Size.X / 2))), end.Center.X, 0.1f);
            // Between the two lines there is room for one: the other's goes to the outer side, where a curved line leaves none.
            if (line == 1 && curve == "basis")
                continue;
            Assert.Equal(route[0].Y + 4 + (start.Size.Y / 2), start.Center.Y, 0.1f);
            Assert.Equal(route[0].X + 6 + (start.Size.X / 2), start.Center.X, 0.1f);
        }
    }

    [Fact]
    public void Title_StandsAsFarAboveTheClassesAsInMermaid13() {
        using var context = new MermaidParserContext();
        var document = context.ParseReused("---\ntitle: Bank example\n---\nclassDiagram\nclass BankAccount");
        var plain = context.ParseReused("classDiagram\nclass BankAccount");
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        var titled = ClassLayout.Arrange(document, options)!.Draw(new PixelSceneBuilder(), "Bank example");
        // The baseline stands 25 px above the drawing, with 8 above the ascent.
        Assert.InRange(titled.Y - ClassLayout.Arrange(plain, options)!.Draw(new PixelSceneBuilder(), null).Y, 45, 47);
    }

    private static void VerifyFanAttachments(bool modern, string direction, int count, bool incoming) {
        string[] declarations = incoming
            ? ["B \"many\" --> \"one\" A", "C \"some\" --> \"two\" A", "D \"all\" --> \"few\" A", "E \"b\" --> \"a\" A", "F \"y\" --> \"x\" A"]
            : ["A \"one\" --> \"many\" B", "A \"two\" --> \"some\" C", "A \"few\" --> \"all\" D", "A \"a\" --> \"b\" E", "A \"x\" --> \"y\" F"];
        string relations = string.Join('\n', declarations.Take(count));
        using var context = new MermaidParserContext();
        var document = context.ParseReused("classDiagram\ndirection " + direction + "\n" + relations);
        var graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        var scene = builder.Build(size.X, size.Y);
        Assert.Equal(count * 2, graph.EndLabels.Count);
        for (int first = 0; first < graph.EndLabels.Count; first++) {
            var label = graph.EndLabels[first];
            var route = graph.Drawn[first / 2].Route;
            Vector2 tip = first % 2 == 0 ? route[0] : route[^1];
            Vector2 otherTip = first % 2 == 0 ? route[^1] : route[0];
            Assert.True(Vector2.Distance(label.Center, tip) < Vector2.Distance(label.Center, otherTip));
            Assert.True(Vector2.Distance(label.Center, tip) <= label.Size.Length() + 64);
            Vector2 min = label.Center - label.Size / 2, max = label.Center + label.Size / 2;
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            foreach (var drawing in graph.Drawn)
                for (int segment = 1; segment < drawing.Route.Length; segment++)
                    Assert.False(HitsLabel(drawing.Route[segment - 1], drawing.Route[segment], min, max),
                        $"Label {first} {min}..{max} intersects {drawing.Route[segment - 1]}..{drawing.Route[segment]}.");
            for (int node = 0; node < scene.Parts.Count; node++) {
                if (scene.Parts[node].Kind != ScenePartKind.Node)
                    continue;
                var bounds = scene.PartBounds(node);
                Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y);
            }
            for (int second = 0; second < first; second++) {
                var previous = graph.EndLabels[second];
                Assert.True(MathF.Abs(label.Center.X - previous.Center.X) >= (label.Size.X + previous.Size.X) / 2
                    || MathF.Abs(label.Center.Y - previous.Center.Y) >= (label.Size.Y + previous.Size.Y) / 2);
            }
        }
        AssertRelationships(document, scene, relations);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    internal static bool HitsLabel(Vector2 start, Vector2 end, Vector2 min, Vector2 max) {
        if (Inside(start) || Inside(end))
            return true;
        Vector2 delta = end - start;
        if (delta.X != 0) {
            foreach (float x in new[] { min.X, max.X }) {
                float t = (x - start.X) / delta.X, y = start.Y + t * delta.Y;
                if (t > 0 && t < 1 && y > min.Y && y < max.Y)
                    return true;
            }
        }
        if (delta.Y != 0) {
            foreach (float y in new[] { min.Y, max.Y }) {
                float t = (y - start.Y) / delta.Y, x = start.X + t * delta.X;
                if (t > 0 && t < 1 && x > min.X && x < max.X)
                    return true;
            }
        }
        return false;

        bool Inside(Vector2 point) => point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y;
    }

    private static void AssertRelationships(MermaidDocument document, PixelScene scene, string relations) {
        var parts = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        string[] expected = relations.Split('\n');
        Assert.Equal(expected.Length, parts.Length);
        for (int edge = 0; edge < parts.Length; edge++) {
            var part = parts[edge];
            Assert.Equal(expected[edge], document.Text(part.SourceSpan!.Value).ToString());
            Assert.Equal(expected[edge][..1], scene.Parts[part.From].Id);
            Assert.Equal(expected[edge][^1..], scene.Parts[part.To].Id);
        }
    }

    [Theory]
    [MemberData(nameof(ParallelCases))]
    public void OpposingMultiplicities_StayWithTheirAuthoredEndpoints(bool modern, string direction, int count) {
        string relations = string.Join('\n', new[] { "A \"one\" --> \"many\" B", "B \"two\" --> \"some\" A", "A \"few\" --> \"all\" B", "B \"a\" --> \"b\" A", "A \"x\" --> \"y\" B" }.Take(count));
        using var context = new MermaidParserContext();
        var document = context.ParseReused("classDiagram\ndirection " + direction + "\n" + relations);
        var graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        var scene = builder.Build(size.X, size.Y);
        Assert.Equal(count * 2, graph.EndLabels.Count);
        AssertRelationships(document, scene, relations);
        for (int first = 0; first < graph.EndLabels.Count; first++) {
            var label = graph.EndLabels[first];
            var route = graph.Drawn[first / 2].Route;
            Vector2 tip = first % 2 == 0 ? route[0] : route[^1];
            if (direction is "TB" or "BT")
                Assert.Equal(tip.X + label.Size.X / 2 + 6, label.Center.X, 2);
            else
                Assert.Equal(tip.Y + label.Size.Y / 2 + 6, label.Center.Y, 2);
            for (int second = 0; second < first; second++) {
                var previous = graph.EndLabels[second];
                Assert.True(MathF.Abs(label.Center.X - previous.Center.X) >= (label.Size.X + previous.Size.X) / 2
                    || MathF.Abs(label.Center.Y - previous.Center.Y) >= (label.Size.Y + previous.Size.Y) / 2);
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [MemberData(nameof(ParallelCases))]
    public void ParallelMultiplicities_StaySeparatedAndKeepTheirRelationshipSpans(bool modern, string direction, int count) {
        string relations = string.Join('\n', new[] { "A \"one\" --> \"many\" B", "A \"two\" --> \"some\" B", "A \"few\" --> \"all\" B", "A \"a\" --> \"b\" B", "A \"x\" --> \"y\" B" }.Take(count));
        string source = "classDiagram\ndirection " + direction + "\n" + relations;
        using var context = new MermaidParserContext();
        var document = context.ParseReused(source);
        var graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        var scene = builder.Build(size.X, size.Y);
        Assert.Equal(count * 2, graph.EndLabels.Count);
        for (int first = 0; first < graph.EndLabels.Count; first++) {
            var label = graph.EndLabels[first];
            Vector2 min = label.Center - label.Size / 2, max = label.Center + label.Size / 2;
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            var route = graph.Drawn[first / 2].Route;
            Vector2 tip = first % 2 == 0 ? route[0] : route[^1];
            if (direction is "TB" or "BT")
                Assert.Equal(tip.X + label.Size.X / 2 + 6, label.Center.X, 2);
            else
                Assert.Equal(tip.Y + label.Size.Y / 2 + 6, label.Center.Y, 2);
            for (int node = 0; node < 2; node++) {
                var bounds = scene.PartBounds(node);
                Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y);
            }
            for (int second = 0; second < first; second++) {
                var previous = graph.EndLabels[second];
                Assert.True(MathF.Abs(label.Center.X - previous.Center.X) >= (label.Size.X + previous.Size.X) / 2
                    || MathF.Abs(label.Center.Y - previous.Center.Y) >= (label.Size.Y + previous.Size.Y) / 2,
                    $"Labels {first} at {label} and {second} at {previous} overlap in canvas {size}.");
            }
        }
        Assert.Equal(relations.Split('\n'), scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => document.Text(part.SourceSpan!.Value).ToString()));
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
