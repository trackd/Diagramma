using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureDenseEdgeTests {
    [Theory]
    [MemberData(nameof(ArchitectureTests.PortPairs), MemberType = typeof(ArchitectureTests))]
    public void EveryPixelPortPair_LeavesAndEntersItsSideWithoutCrossingServiceBodies(char from, char to) {
        string source = "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\na:" + from + " --> " + to + ":b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            SceneArea route = Assert.Single(scene.PartAreas.ToArray(), area => area.Line);
            Assert.InRange(Vector2.DistanceSquared(Way(from), Vector2.Normalize(route.Points![1] - route.Points[0])), 0, 0.0001f);
            Assert.InRange(Vector2.DistanceSquared(Way(to), Vector2.Normalize(route.Points[^2] - route.Points[^1])), 0, 0.0001f);
            foreach (int node in new[] { scene.Parts[route.Part].From, scene.Parts[route.Part].To }) {
                (Vector2 Min, Vector2 Max) body = scene.PartBounds(node);
                if (theme == DiagramTheme.Default)
                    body.Max.Y = body.Min.Y + 80;
                for (int i = 1; i < route.Points.Length; i++)
                    Assert.False(PixelRoutes.Crosses(route.Points[i - 1], route.Points[i], body.Min, body.Max));
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());

        static Vector2 Way(char port) {
            return port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
        }
    }

    [Theory]
    [InlineData('L')]
    [InlineData('R')]
    [InlineData('T')]
    [InlineData('B')]
    public void SamePortSelfEdges_HaveVisibleRoutesOutsideTheNode(char port) {
        string source = "architecture-beta\nservice a(server)[API]\na:" + port + " -[Self]- " + port + ":a";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            SceneArea route = Assert.Single(scene.PartAreas.ToArray(), area => area.Line);
            float length = 0;
            for (int i = 1; i < route.Points!.Length; i++)
                length += Vector2.Distance(route.Points[i - 1], route.Points[i]);
            Assert.True(length > 20);
            Assert.True(route.Points!.Distinct().Count() >= 4);
            Vector2 way = port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
            Assert.Equal(way, Vector2.Normalize(route.Points[1] - route.Points[0]));
            Assert.Equal(way, Vector2.Normalize(route.Points[^2] - route.Points[^1]));
            ScenePart edge = scene.Parts[route.Part];
            Assert.Equal(edge.From, edge.To);
            (Vector2 Min, Vector2 Max) body = scene.PartBounds(edge.From);
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == "Self");
            Assert.False(MathF.Min(label.Left + label.Width, body.Max.X) - MathF.Max(label.Left, body.Min.X) > 0.5f
                && MathF.Min(label.Y + (label.FontSize / 2), body.Max.Y) - MathF.Max(label.Y - (label.FontSize / 2), body.Min.Y) > 0.5f);
            for (int i = 1; i < route.Points.Length; i++)
                Assert.False(PixelRoutes.Crosses(route.Points[i - 1], route.Points[i], body.Min, body.Max));
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ParallelAndReverseEdges_KeepDistinctAnchorsAndReadableCaptions(bool grouped, bool reverse) {
        string source = grouped
            ? "architecture-beta\ngroup root(cloud)[Root]\ngroup g1(cloud)[Left] in root\ngroup g2(cloud)[Right] in root\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g2\n"
            : "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\n";
        string modifier = grouped ? "{group}" : "";
        source += "a" + modifier + ":R -[Read]-> L:b" + modifier + "\n";
        source += reverse ? "b:L -[Reply]-> R:a" : "a" + modifier + ":R -[Write]-> L:b" + modifier + "\na" + modifier + ":R -[Sync]-> L:b" + modifier;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
            Assert.Equal(reverse ? 2 : 3, routes.Length);
            for (int i = 0; i < routes.Length; i++) {
                Vector2[] a = routes[i].Points!;
                ScenePart edge = scene.Parts[routes[i].Part];
                CheckEndpoint(a[0], edge.From, a[1]);
                CheckEndpoint(a[^1], edge.To, a[^2]);
                for (int j = i + 1; j < routes.Length; j++) {
                    Vector2[] b = routes[j].Points!;
                    Assert.False((a[0] == b[0] && a[^1] == b[^1]) || (a[0] == b[^1] && a[^1] == b[0]));
                }
            }
            for (int i = 0; i < builder.Labels.Count; i++) {
                GeometryLabel a = builder.Labels[i];
                for (int j = i + 1; j < builder.Labels.Count; j++) {
                    GeometryLabel b = builder.Labels[j];
                    Assert.False(MathF.Min(a.Left + a.Width, b.Left + b.Width) - MathF.Max(a.Left, b.Left) > 1
                        && MathF.Min(a.Y + (a.FontSize / 2), b.Y + (b.FontSize / 2)) - MathF.Max(a.Y - (a.FontSize / 2), b.Y - (b.FontSize / 2)) > 1,
                        a.Value + " overlaps " + b.Value);
                }
            }

            void CheckEndpoint(Vector2 point, int node, Vector2 outward) {
                bool right = scene.Parts[node].Id == "a";
                Assert.Equal(new Vector2(right ? 1 : -1, 0), Vector2.Normalize(outward - point));
                if (grouped)
                    node = scene.Parts.Select((part, index) => (Part: part, Index: index)).Single(item => item.Part.Id == (right ? "g1" : "g2")).Index;
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
                Assert.Equal(right ? bounds.Max.X : bounds.Min.X, point.X, 2);
                float bottom = !grouped && theme == DiagramTheme.Default ? bounds.Min.Y + 80 : bounds.Max.Y;
                Assert.InRange(point.Y, bounds.Min.Y + PixelRouter.Clear - 0.05f, bottom - PixelRouter.Clear + 0.05f);
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
