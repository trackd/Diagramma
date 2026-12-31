using System.Numerics;
using System.Text;
using Diagramma.Imaging;

namespace Diagramma.Tests.Mermaid.Diagrams.Flowchart;

[Collection(SerialAllocations.Name)]
public sealed class SwimlaneDirectRoutingTests {
    [Theory]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void ClearAlignedConnections_StayStraightWithTheOriginalEndpoints(bool modern, string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Team\na[First] --> b[Second] --> c[Third] --> d[Fourth]\nend\nlinkStyle default stroke:#123456,stroke-width:2px";
        PixelScene scene = Render(source, modern);
        int edges = 0;
        foreach (ScenePart? edge in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge)) {
            Assert.True(edge.Directed);
            Assert.Equal(new[] { "a", "b", "c" }[edges], scene.Parts[edge.From].Id);
            Assert.Equal(new[] { "b", "c", "d" }[edges], scene.Parts[edge.To].Id);
            Vector2[] points = Curve(scene, edges++);
            Vector2 delta = points[^1] - points[0];
            Assert.True(delta.Length() > 0);
            foreach (Vector2 point in points) {
                Vector2 relative = point - points[0];
                Assert.InRange(MathF.Abs((delta.X * relative.Y) - (delta.Y * relative.X)), 0, 0.02f);
            }
        }
        Assert.Equal(3, edges);
        string svg = SvgEncoder.EncodeToString(scene, new RasterOptions());
        Assert.Contains("#123456", svg, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void BlockedAlignedConnections_KeepTheirDetourAroundUnrelatedNodes(bool modern, string direction) {
        string source = "swimlane-beta " + direction + "\nsubgraph Team\na[First] --> b[Middle] --> c[Last]\na --> c\nend";
        PixelScene scene = Render(source, modern);
        Vector2[] points = Curve(scene, 2);
        Assert.True(points.Length > 4);
        AssertAvoidsNode(scene, points, "b");
        ScenePart edge = scene.Parts.Single(part => part.Kind == ScenePartKind.Edge && scene.Parts[part.From].Id == "a" && scene.Parts[part.To].Id == "c");
        Assert.True(edge.Directed);
    }

    [Theory]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    public void AutomaticPortSpreading_DoesNotBendTheClearImmediateConnections(bool modern, string direction) {
        PixelScene scene = Render("swimlane-beta " + direction + "\nsubgraph Team\na[First] --> b[Second] --> c[Third]\na --> c\nend", modern);
        for (int edge = 0; edge < 2; edge++) {
            Vector2[] points = Curve(scene, edge);
            Vector2 delta = points[^1] - points[0];
            foreach (Vector2 point in points) {
                Vector2 relative = point - points[0];
                Assert.InRange(MathF.Abs((delta.X * relative.Y) - (delta.Y * relative.X)), 0, 0.02f);
            }
        }
        AssertAvoidsNode(scene, Curve(scene, 2), "b");
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void TwoLinksBetweenTwoBoxes_DoNotShareALine(string direction) {
        // Mermaid's edge-end-crop: there `n9 --> n4` goes on along the line `n8 --> n9` starts on.
        PixelScene scene = Render("swimlane-beta " + direction + "\nsubgraph L0[Lane 0]\nn4\nn6\nn8\nend\nsubgraph L1[Lane 1]\nn1\nn7\nn9\nend\nn8 -->|yes| n9\nn7 --> n8\nn9 --> n4\nn7 --> n6\n", true);
        Vector2[] first = Curve(scene, 0), second = Curve(scene, 2);
        for (int i = 1; i < first.Length; i++) {
            for (int j = 1; j < second.Length; j++) {
                foreach (bool level in (ReadOnlySpan<bool>)[true, false])
                    Assert.True(Shared(first[i - 1], first[i], second[j - 1], second[j], level) < -10, $"{direction}: two links run on one line.");
            }
        }

        // How far two legs less than the usual step of 7 px apart run beside each other; below 0, the gap between them end to end, where rounded corners are.
        static float Shared(Vector2 a, Vector2 b, Vector2 c, Vector2 d, bool level) {
            if (level)
                (a, b, c, d) = (new(a.Y, a.X), new(b.Y, b.X), new(c.Y, c.X), new(d.Y, d.X));
            return MathF.Abs(a.X - b.X) > 0.1f || MathF.Abs(c.X - d.X) > 0.1f || MathF.Abs(a.X - c.X) >= 6.9f ? float.NegativeInfinity
                : MathF.Min(MathF.Max(a.Y, b.Y), MathF.Max(c.Y, d.Y)) - MathF.Max(MathF.Min(a.Y, b.Y), MathF.Min(c.Y, d.Y));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParallelRelationships_KeepSeparateEndpointsAndBothLabels(bool modern) {
        PixelScene scene = Render("swimlane-beta LR\nsubgraph Team\na[First] -->|One| b[Last]\na -->|Two| b\nend", modern);
        Vector2[] first = Curve(scene, 0), second = Curve(scene, 1);
        Assert.True(Vector2.Distance(first[0], second[0]) > 1);
        Assert.True(Vector2.Distance(first[^1], second[^1]) > 1);
        Assert.Equal(new[] { "One", "Two" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).Select(part => part.Text));
        Assert.All(scene.Parts.Where(part => part.Kind == ScenePartKind.Edge), edge => Assert.True(edge.Directed));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturnAndSelfConnections_RetainTheirLoopsAndSourceIdentity(bool modern) {
        const string source = "swimlane-beta LR\nsubgraph Team\na[First] --> b[Second] --> c[Third]\nc --> a\nb --> b\nend";
        PixelScene scene = Render(source, modern);
        ScenePart[] edges = scene.Parts.Where(part => part.Kind == ScenePartKind.Edge).ToArray();
        Assert.Equal(4, edges.Length);
        Assert.Equal(("c", "a"), (scene.Parts[edges[2].From].Id, scene.Parts[edges[2].To].Id));
        Assert.Equal(edges[3].From, edges[3].To);
        Assert.Equal("b", scene.Parts[edges[3].From].Id);
        Assert.True(Curve(scene, 2).Length > 4);
        Assert.True(Curve(scene, 3).Length > 4);
        AssertAvoidsNode(scene, Curve(scene, 2), "b");
        Assert.All(edges, edge => Assert.True(edge.SourceSpan.HasValue));
    }

    [Fact]
    public void ClearChain_StaysBelowTheGridSearchAllocationBudget() {
        var source = new StringBuilder("swimlane-beta LR\nsubgraph Team\n");
        for (int i = 0; i < 32; i++) {
            source.Append('a').Append(i).Append("[Step ").Append(i).Append("]\n");
            if (i > 0)
                source.Append('a').Append(i - 1).Append(" --> a").Append(i).Append('\n');
        }
        source.Append("end\n");
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source.ToString());
        var options = new PixelLayoutOptions { DefaultTheme = DiagramTheme.Default };
        PixelScene? last = null;
        long perArrangement = Allocations.Measure(() => last = OrNull.Arrange(document, options), iterations: 16) / 16;
        Assert.InRange(perArrangement, 1, 256 * 1024);
        Assert.Equal(64, last!.Parts.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    private static PixelScene Render(string source, bool modern) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic }));
        Assert.Empty(document.Diagnostics.ToArray());
        return scene;
    }

    private static Vector2[] Curve(PixelScene scene, int ordinal) {
        int part = Enumerable.Range(0, scene.Parts.Count).Where(i => scene.Parts[i].Kind == ScenePartKind.Edge).ElementAt(ordinal);
        return Assert.Single(scene.PartAreas.ToArray(), area => area.Part == part && area.Line).Points!;
    }

    internal static void AssertAvoidsNode(PixelScene scene, Vector2[] points, string id) {
        int node = Enumerable.Range(0, scene.Parts.Count).Single(i => scene.Parts[i].Id == id);
        (Vector2 min, Vector2 max) = scene.PartBounds(node);
        for (int segment = 0; segment + 3 < points.Length; segment += 3) {
            for (int step = 0; step <= 32; step++) {
                float t = step / 32f, u = 1 - t;
                Vector2 point = (u * u * u * points[segment]) + (3 * u * u * t * points[segment + 1])
                    + (3 * u * t * t * points[segment + 2]) + (t * t * t * points[segment + 3]);
                Assert.True(point.X <= min.X || point.X >= max.X || point.Y <= min.Y || point.Y >= max.Y,
                    "A connector passes through an unrelated node.");
            }
        }
    }
}
