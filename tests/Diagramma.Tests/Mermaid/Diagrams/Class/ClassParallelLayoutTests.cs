using System.Numerics;
using Diagramma.Layout.Pixels;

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
        var document = context.Parse(source);
        var baseline = ClassLowering.Arrange(document, new PixelLayoutOptions())!;
        var adapted = ClassLowering.Arrange(document, new PixelLayoutOptions { AvailableWidth = 160 })!;
        Assert.True(adapted.Graph.Width < baseline.Graph.Width);
        var builder = new PixelSceneBuilder();
        var size = adapted.Draw(builder, null, keep: true);
        var scene = builder.Build(size.X, size.Y);
        Assert.Equal(new[] { "A", "B", "C", "D", "E", "F" }, scene.Parts.Where(part => part.Kind == ScenePartKind.Node).Select(part => part.Id));
        Assert.Equal(5, scene.Parts.Count(part => part.Kind == ScenePartKind.Edge));
        foreach (var part in scene.Parts.Where(part => part.Kind == ScenePartKind.Edge))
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
        var document = context.Parse("classDiagram\ndirection " + direction + "\nA \"one<br/>or more\" --> \"zero<br/>or one\" B");
        var graph = ClassLowering.Arrange(document, new PixelLayoutOptions())!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        if (direction is "TB" or "BT")
            Assert.Equal(graph.Graph.Height, size.Y, 2);
        else
            Assert.Equal(graph.Graph.Width, size.X, 2);
        var scene = builder.Build(size.X, size.Y);
        foreach (var label in graph.EndLabels) {
            Vector2 min = label.Center - label.Size / 2, max = label.Center + label.Size / 2;
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            for (int node = 0; node < 2; node++) {
                var bounds = scene.PartBounds(node);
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
        var document = context.Parse(source);
        var graph = ClassLowering.Arrange(document, new PixelLayoutOptions { AvailableWidth = 200 })!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        var labels = builder.Labels.Where(label => label.Value.Contains('W')).ToArray();
        Assert.Equal(title, string.Concat(labels.Select(label => label.Value)));
        var route = Assert.Single(graph.Drawn).Route;
        Assert.All(route, point => Assert.InRange(MathF.Abs(point.X - route[0].X), 0, 0.01f));
        var scene = builder.Build(size.X, size.Y);
        var part = Assert.Single(scene.Parts, part => part.Text == title);
        Assert.Equal(group, document.Text(part.SourceSpan!.Value).ToString());
        var frame = scene.PartBounds(scene.Parts.ToList().IndexOf(part));
        float widest = labels.Max(label => label.Width);
        Assert.All(labels, label => Assert.True(label.Left >= frame.Min.X && label.Left + label.Width <= frame.Max.X));
        Assert.InRange(frame.Max.X - frame.Min.X, widest + 31, widest + 34);
        Assert.Empty(document.Diagnostics.ToArray());
    }

    [Fact]
    public void FittingParallelLayouts_KeepTheirGeometryAndAllocationCost() {
        using var context = new MermaidParserContext();
        var document = context.Parse("classDiagram\nA --> B\nA --> C");
        var baseline = new PixelLayoutOptions();
        var wide = baseline with { AvailableWidth = 1000 };
        var first = ClassLowering.Arrange(document, baseline)!;
        var second = ClassLowering.Arrange(document, wide)!;
        Assert.Equal(first.Graph.Width, second.Graph.Width);
        Assert.Equal(first.Graph.Height, second.Graph.Height);
        Assert.Equal(Allocations.Measure(() => ClassLowering.Arrange(document, baseline)), Allocations.Measure(() => ClassLowering.Arrange(document, wide)));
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
        var document = context.Parse("classDiagram\ndirection " + direction + "\nclass A\nA \"one<br/>or more\" --> \"zero<br/>or one\" A");
        var graph = ClassLowering.Arrange(document, new PixelLayoutOptions { Theme = modern ? DiagramTheme.Mermaid13 : DiagramTheme.Classic })!;
        var builder = new PixelSceneBuilder();
        var size = graph.Draw(builder, null, keep: true);
        var bounds = builder.Build(size.X, size.Y).PartBounds(0);
        Assert.Equal(2, graph.EndLabels.Count);
        foreach (var label in graph.EndLabels) {
            Vector2 min = label.Center - label.Size / 2, max = label.Center + label.Size / 2;
            Assert.InRange(min.X, 0, size.X);
            Assert.InRange(min.Y, 0, size.Y);
            Assert.InRange(max.X, 0, size.X + 0.1f);
            Assert.InRange(max.Y, 0, size.Y + 0.1f);
            Assert.True(max.X <= bounds.Min.X || min.X >= bounds.Max.X || max.Y <= bounds.Min.Y || min.Y >= bounds.Max.Y);
            foreach (var drawing in graph.Drawn) {
                for (int segment = 1; segment < drawing.Route.Length; segment++) {
                    for (int sample = 0; sample <= 100; sample++) {
                        Vector2 point = Vector2.Lerp(drawing.Route[segment - 1], drawing.Route[segment], sample / 100f);
                        Assert.False(point.X > min.X && point.X < max.X && point.Y > min.Y && point.Y < max.Y);
                    }
                }
            }
        }
        var first = graph.EndLabels[0];
        var second = graph.EndLabels[1];
        bool right = direction is "TB" or "BT";
        Assert.True(right ? first.Center.Y < second.Center.Y : first.Center.X < second.Center.X);
        float outside = Assert.Single(graph.Drawn).Route.Max(point => right ? point.X : point.Y);
        Assert.All(graph.EndLabels, label => Assert.True(right ? label.Center.X - label.Size.X / 2 > outside : label.Center.Y - label.Size.Y / 2 > outside));
        Assert.True(MathF.Abs(first.Center.X - second.Center.X) >= (first.Size.X + second.Size.X) / 2
            || MathF.Abs(first.Center.Y - second.Center.Y) >= (first.Size.Y + second.Size.Y) / 2);
        Assert.Empty(document.Diagnostics.ToArray());
    }
}
