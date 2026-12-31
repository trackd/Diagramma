using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Architecture;

public sealed class ArchitecturePortWhitespaceTests {
    [Theory]
    [InlineData("a : R --> L : b", "a", false)]
    [InlineData("a\t:\tR\t-->\tL\t:\tb", "a", false)]
    [InlineData("a--v2 : R < -[\"Flow\"]- > L : b", "a--v2", false)]
    [InlineData("a {group} : R < -[\"Flow\"]- > L : b {group}", "a", true)]
    public void SpacedPortsAndGroupModifiers_KeepOriginalIdentifiersAndEndpoints(string edgeSource, string id, bool grouped) {
        string source = "architecture-beta\ngroup g1(cloud)[Left]\ngroup g2(cloud)[Right]\nservice " + id + "(server)[Alpha] in g1\nservice b(database)[Beta] in g2\n" + edgeSource;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.Empty(document.Diagnostics.ToArray());
        int count = 0;
        foreach (ArchitectureEdge edge in document.Descendants<ArchitectureEdge>()) {
            Assert.Equal(id, edge.From.ToString());
            Assert.Equal("b", edge.To.ToString());
            Assert.Equal(id, document.Text(edge.FromSpan).ToString());
            Assert.Equal("b", document.Text(edge.ToSpan).ToString());
            Assert.Equal(ArchitecturePort.Right, edge.FromPort);
            Assert.Equal(ArchitecturePort.Left, edge.ToPort);
            Assert.Equal(grouped, edge.IsFromGroup);
            Assert.Equal(grouped, edge.IsToGroup);
            Assert.Equal(edgeSource, edge.Node.Text.ToString());
            count++;
        }
        Assert.Equal(1, count);
        foreach (DiagramTheme? theme in new[] { DiagramTheme.Classic, DiagramTheme.Default }) {
            PixelScene scene = Assert.IsType<PixelScene>(OrNull.Arrange(document, new PixelLayoutOptions { DefaultTheme = theme }));
            ScenePart edge = Assert.Single(scene.Parts, part => part.Kind == ScenePartKind.Edge);
            Assert.Equal(id, scene.Parts[edge.From].Id);
            Assert.Equal("b", scene.Parts[edge.To].Id);
        }
        Assert.Empty(document.Diagnostics.ToArray());
        for (int i = 0; i < 4; i++)
            Assert.False(context.ParseReused(source).HasErrors);
        long allocated = Allocations.Measure(() => context.ParseReused(source));
        document = context.ParseReused(source);
        Assert.False(document.HasErrors);
        Assert.Equal(0, allocated);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IconCaptions_AreInsideTheirSourceOwnedBounds(bool modern) {
        const string source = "architecture-beta\nservice a(server)[Alpha]\nservice b(database)[Beta]\na:B --> T:b";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        Assert.True(ArchitectureLayout.Arrange(document, new PixelLayoutOptions {
            DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic,
        }, null, out PixelSceneBuilder? builder, out Vector2 size));
        PixelScene scene = builder.Build(size.X, size.Y);
        foreach (string id in new[] { "a", "b" }) {
            int index = Assert.Single(scene.Parts.Select((part, index) => (Part: part, Index: index)), item => item.Part.Id == id).Index;
            (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(index);
            GeometryLabel label = Assert.Single(builder.Labels, label => label.Value == scene.Parts[index].Text);
            // A caption may end on its part's lower edge, within float rounding.
            Assert.InRange(label.Y + (label.LineHeight / 2), bounds.Min.Y, bounds.Max.Y + 0.001f);
        }
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
