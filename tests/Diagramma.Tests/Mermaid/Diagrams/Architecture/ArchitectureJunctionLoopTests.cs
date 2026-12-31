using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureJunctionLoopTests {
    public static TheoryData<char, char, bool> PortPairs() {
        var result = new TheoryData<char, char, bool>();
        foreach (char from in "LRTB") {
            foreach (char to in "LRTB") {
                foreach (bool grouped in new[] { false, true })
                    result.Add(from, to, grouped);
            }
        }

        return result;
    }

    [Theory]
    [MemberData(nameof(PortPairs))]
    public void JunctionSelfEdges_HaveVisibleAreaAndKeepTheirSharedPoint(char from, char to, bool grouped) {
        string source = "architecture-beta\n" + (grouped ? "group g(cloud)[Root]\n" : "")
            + "junction j" + (grouped ? " in g" : "") + "\nj:" + from + " -[Loop]-> " + to + ":j";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            SceneArea route = Assert.Single(scene.PartAreas.ToArray(), area => area.Line);
            Vector2[] points = route.Points!;
            Assert.True(points.Distinct().Count() >= 4);
            Assert.Equal(points[0], points[^1]);
            Assert.Equal(Way(from), Vector2.Normalize(points[1] - points[0]));
            Assert.Equal(Way(to), Vector2.Normalize(points[^2] - points[^1]));
            float twiceArea = 0;
            for (int i = 1; i < points.Length; i++)
                twiceArea += (points[i - 1].X * points[i].Y) - (points[i].X * points[i - 1].Y);
            Assert.True(MathF.Abs(twiceArea) > 100);
            ScenePart edge = scene.Parts[route.Part];
            Assert.Equal(edge.From, edge.To);
            Assert.Equal("j", scene.Parts[edge.From].Id);
            (Vector2 Min, Vector2 Max) junction = scene.PartBounds(edge.From);
            Assert.Equal(new Vector2(8), junction.Max - junction.Min);
            Assert.Equal(points[0], (junction.Min + junction.Max) / 2);
            if (grouped) {
                GeometryLabel heading = Assert.Single(builder.Labels, label => label.Value == "Root");
                Vector2 min = new(heading.Left, heading.Y - (heading.FontSize / 2));
                Vector2 max = new(heading.Left + heading.Width, heading.Y + (heading.FontSize / 2));
                for (int i = 1; i < points.Length; i++)
                    Assert.False(PixelRoutes.Crosses(points[i - 1], points[i], min, max));
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());

        static Vector2 Way(char port) {
            return port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
        }
    }
}
