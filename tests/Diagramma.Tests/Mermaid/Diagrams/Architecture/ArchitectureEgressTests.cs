using System.Numerics;
using System.Text;
using Diagramma.Layout.Pixels;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureEgressTests {
    [Theory]
    [InlineData('L')]
    [InlineData('R')]
    [InlineData('T')]
    [InlineData('B')]
    public void GroupedServiceSelfEdges_ClearTheHeadingAndKeepTheirDeclaredSide(char port) {
        string source = "architecture-beta\ngroup g(cloud)[Root]\nservice a(server)[API] in g\na:" + port + " -[Self]-> " + port + ":a";
        Verify(source, 1, port, port, true);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(8)]
    public void GroupedTopBundles_ClearTheHeadingWithoutBoundaryModifiers(int count) {
        var source = new StringBuilder("architecture-beta\ngroup g1(cloud)[Left]\ngroup g2(cloud)[Right]\nservice a(server)[Alpha] in g1\nservice b(database)[Beta] in g2\n");
        for (int i = 0; i < count; i++)
            source.Append("a:T -[Flow ").Append(i + 1).Append("]-> B:b\n");
        Verify(source.ToString(), count, 'T', 'B', false);
    }

    private static void Verify(string source, int count, char from, char to, bool self) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.Parse(source);
        foreach (var theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLowering.Lower(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out var builder, out var size));
            PixelScene scene = builder.Build(size.X, size.Y);
            SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
            Assert.Equal(count, routes.Length);
            foreach (var route in routes) {
                Vector2[] points = route.Points!;
                if (self)
                    Assert.True(points.Distinct().Count() >= 4);
                Assert.InRange(Vector2.DistanceSquared(Way(from), Vector2.Normalize(points[1] - points[0])), 0, 0.0001f);
                Assert.InRange(Vector2.DistanceSquared(Way(to), Vector2.Normalize(points[^2] - points[^1])), 0, 0.0001f);
                foreach (var label in builder.Labels.Where(label => label.Value is "Root" or "Left" or "Right")) {
                    Vector2 min = new(label.Left, label.Y - label.FontSize / 2), max = new(label.Left + label.Width, label.Y + label.FontSize / 2);
                    for (int i = 1; i < points.Length; i++)
                        Assert.False(PixelRoutes.Crosses(points[i - 1], points[i], min, max));
                }
            }
        }
        Assert.Empty(document.Diagnostics.ToArray());

        static Vector2 Way(char port) => port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
    }
}
