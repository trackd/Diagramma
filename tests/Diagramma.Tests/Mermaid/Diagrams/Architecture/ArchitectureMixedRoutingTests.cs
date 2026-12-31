using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitectureMixedRoutingTests {
    [Theory]
    [InlineData('L', 'B', 'R', 'B', false)]
    [InlineData('T', 'T', 'B', 'R', false)]
    [InlineData('T', 'B', 'R', 'R', false)]
    [InlineData('L', 'B', 'R', 'B', true)]
    [InlineData('T', 'B', 'R', 'R', true)]
    [InlineData('L', 'T', 'L', 'R', false)]
    [InlineData('L', 'T', 'R', 'R', false)]
    [InlineData('L', 'T', 'T', 'R', false)]
    [InlineData('L', 'T', 'B', 'R', false)]
    [InlineData('L', 'T', 'L', 'R', true)]
    [InlineData('L', 'T', 'R', 'R', true)]
    [InlineData('L', 'T', 'T', 'R', true)]
    [InlineData('L', 'T', 'B', 'R', true)]
    public void JunctionCycles_KeepPortsAndCaptionsClear(char from, char into, char outof, char to, bool grouped) {
        string parent = grouped ? " in g" : "";
        string source = "architecture-beta\n" + (grouped ? "group g(cloud)[Root]\n" : "")
            + "service a(server)[Alpha]" + parent + "\nservice b(database)[Beta]" + parent
            + "\nservice c(disk)[Gamma]" + parent + "\njunction j" + parent
            + "\na:" + from + " -[Read]-> " + into + ":j\nj:" + outof + " -[Store]-> " + to
            + ":b\nj:B -[Archive]-> T:c\nb:R -[Reply]-> L:a";
        using var parser = new MermaidParserContext();
        MermaidDocument document = parser.ParseReused(source);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }, null, out PixelSceneBuilder? builder, out Vector2 size));
            PixelScene scene = builder.Build(size.X, size.Y);
            SceneArea[] routes = scene.PartAreas.ToArray().Where(area => area.Line).ToArray();
            Assert.Equal(4, routes.Length);
            foreach (SceneArea route in routes) {
                ScenePart edge = scene.Parts[route.Part];
                string statement = source.Substring(edge.SourceSpan!.Value.Start, edge.SourceSpan.Value.Length);
                Vector2[] points = route.Points!;
                Assert.Equal(Way(statement[statement.IndexOf(':') + 1]), Vector2.Normalize(points[1] - points[0]));
                Assert.Equal(Way(statement[statement.LastIndexOf(':') - 1]), Vector2.Normalize(points[^2] - points[^1]));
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
        }
        Assert.Empty(document.Diagnostics.ToArray());

        static Vector2 Way(char port) {
            return port switch { 'L' => new(-1, 0), 'R' => new(1, 0), 'T' => new(0, -1), _ => new(0, 1) };
        }
    }
}
