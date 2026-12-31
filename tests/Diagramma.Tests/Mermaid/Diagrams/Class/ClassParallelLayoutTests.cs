using System.Numerics;

namespace Diagramma.Tests.Mermaid.Diagrams.Class;

[Collection(SerialAllocations.Name)]
public sealed class ClassParallelLayoutTests {
    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    public void WideFanout_TriesANarrowerOrientationWithoutLosingOrderOrSource(string direction) {
        const string edges = "A --> B\nA --> C\nA --> D\nA --> E\nA --> F";
        string source = "classDiagram\ndirection " + direction + "\n" + edges;
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph baseline = ClassLayout.Arrange(document, new PixelLayoutOptions())!;
        PixelGraph adapted = ClassLayout.Arrange(document, new PixelLayoutOptions { Width = 160 })!;
        Assert.True(adapted.Graph.Width < baseline.Graph.Width);
        var builder = new PixelSceneBuilder();
        Vector2 size = adapted.Draw(builder, null, keep: true);
        PixelScene scene = builder.Build(size.X, size.Y);
        Assert.Equal(new[] { "A", "B", "C", "D", "E", "F" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (ScenePart? part in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge))
            Assert.StartsWith("A --> ", document.Text(part.SourceSpan!.Value).ToString());
        Assert.Equal(source, document.SourceText);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData("TB")]
    [InlineData("BT")]
    [InlineData("LR")]
    [InlineData("RL")]
    public void EndpointReserve_UsesOnlyTheAxisWhereLabelsArePlaced(string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nA \"one<br/>or more\" --> \"zero<br/>or one\" B");
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions())!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        if (direction is "TB" or "BT")
            Assert.Equal(graph.Graph.Height, size.Y, 2);
        else
            Assert.Equal(graph.Graph.Width, size.X, 2);
        PixelScene scene = builder.Build(size.X, size.Y);
        foreach ((Vector2 Center, Vector2 Size) label in graph.EndLabels) {
            Vector2 min = label.Center - (label.Size / 2), max = label.Center + (label.Size / 2);
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            for (int node = 0; node < 2; node++) {
                (Vector2 Min, Vector2 Max) bounds = scene.PartBounds(node);
                Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y);
            }
        }
        Assert.Equal(2, graph.EndLabels.Count);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    // Mermaid 13 leaves a title no clear place fits where it is, over the route, without widening its namespace
    // (core/src/layout/layered/titles.ts clearTitles).
    public void WideCompoundCaptions_WrapInTheirNamespaceWithoutBendingTheEdge(bool nested) {
        string title = new('W', 30);
        string group = "namespace N[\"" + title + "\"] { class A }";
        string source = "classDiagram\ndirection BT\n" + (nested ? "namespace Outer { " + group + " }" : group) + "\nclass X\nA --> X";
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused(source);
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { Width = 200 })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        GeometryLabel[] labels = builder.Labels.Where(label => label.Value.Contains('W')).ToArray();
        Assert.Equal(title, string.Concat(labels.Select(label => label.Value)));
        Vector2[] route = Assert.Single(graph.Drawn).Route;
        Assert.All(route, point => Assert.InRange(MathF.Abs(point.X - route[0].X), 0, 0.01f));
        PixelScene scene = builder.Build(size.X, size.Y);
        ScenePart part = Assert.Single(scene.Parts, part => part.Text == title);
        Assert.Equal(group, document.Text(part.SourceSpan!.Value).ToString());
        (Vector2 Min, Vector2 Max) frame = scene.PartBounds(scene.Parts.ToList().IndexOf(part));
        float widest = labels.Max(label => label.Width);
        Assert.All(labels, label => Assert.True(label.Left >= frame.Min.X && label.Left + label.Width <= frame.Max.X));
        Assert.InRange(frame.Max.X - frame.Min.X, widest + 31, widest + 34);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void FittingParallelLayouts_KeepTheirGeometryAndAllocationCost() {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\nA --> B\nA --> C");
        var baseline = new PixelLayoutOptions();
        PixelLayoutOptions wide = baseline with { Width = 1000 };
        PixelGraph first = ClassLayout.Arrange(document, baseline)!;
        PixelGraph second = ClassLayout.Arrange(document, wide)!;
        Assert.Equal(first.Graph.Width, second.Graph.Width);
        Assert.Equal(first.Graph.Height, second.Graph.Height);
        Assert.Equal(Allocations.Measure(() => ClassLayout.Arrange(document, baseline)), Allocations.Measure(() => ClassLayout.Arrange(document, wide)));
    }

    [Theory]
    [InlineData(false, "TB")]
    [InlineData(true, "TB")]
    [InlineData(false, "BT")]
    [InlineData(true, "BT")]
    [InlineData(false, "LR")]
    [InlineData(true, "LR")]
    [InlineData(false, "RL")]
    [InlineData(true, "RL")]
    public void SelfLoopEndpointLabels_StayInsideCanvasAndOutsideTheirClass(bool modern, string direction) {
        using var context = new MermaidParserContext();
        MermaidDocument document = context.ParseReused("classDiagram\ndirection " + direction + "\nclass A\nA \"one<br/>or more\" --> \"zero<br/>or one\" A");
        PixelGraph graph = ClassLayout.Arrange(document, new PixelLayoutOptions { DefaultTheme = modern ? DiagramTheme.Default : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        Vector2 size = graph.Draw(builder, null, keep: true);
        (Vector2 Min, Vector2 Max) bounds = builder.Build(size.X, size.Y).PartBounds(0);
        Assert.Equal(2, graph.EndLabels.Count);
        foreach ((Vector2 Center, Vector2 Size) label in graph.EndLabels) {
            Vector2 min = label.Center - (label.Size / 2), max = label.Center + (label.Size / 2);
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y);
            foreach ((Vector2[] Route, Vector2[] Curve) drawing in graph.Drawn) {
                for (int segment = 1; segment < drawing.Route.Length; segment++) {
                    for (int sample = 0; sample <= 100; sample++) {
                        var point = Vector2.Lerp(drawing.Route[segment - 1], drawing.Route[segment], sample / 100f);
                        Assert.False(point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y);
                    }
                }
            }
        }
        (Vector2 Center, Vector2 Size) first = graph.EndLabels[0];
        (Vector2 Center, Vector2 Size) second = graph.EndLabels[1];
        bool right = direction is "TB" or "BT";
        Assert.True(right ? first.Center.Y < second.Center.Y : first.Center.X < second.Center.X);
        float outside = Assert.Single(graph.Drawn).Route.Max(point => right ? point.X : point.Y);
        Assert.All(graph.EndLabels, label => Assert.True(right ? label.Center.X - (label.Size.X / 2) > outside : label.Center.Y - (label.Size.Y / 2) > outside));
        Assert.True(MathF.Abs(first.Center.X - second.Center.X) >= (first.Size.X + second.Size.X) / 2
            || MathF.Abs(first.Center.Y - second.Center.Y) >= (first.Size.Y + second.Size.Y) / 2);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
