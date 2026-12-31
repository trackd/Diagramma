using Diagramma.Mermaid;


namespace Diagramma.Tests.Mermaid;

public sealed class ShapeTests {
    [Theory]
    [InlineData("A[Run]", "rect", ShapeKind.Rectangle)]
    [InlineData("A(Run)", "rounded", ShapeKind.RoundedRectangle)]
    [InlineData("A{Run}", "diamond", ShapeKind.Decision)]
    [InlineData("A([Run])", "stadium", ShapeKind.Stadium)]
    [InlineData("A[[Run]]", "subproc", ShapeKind.Subroutine)]
    [InlineData("A[(Run)]", "cyl", ShapeKind.Cylinder)]
    [InlineData("A((Run))", "circle", ShapeKind.Circle)]
    [InlineData("A(((Run)))", "dbl-circ", ShapeKind.DoubleCircle)]
    [InlineData("A{{Run}}", "hex", ShapeKind.Hexagon)]
    [InlineData("A[/Run/]", "lean-r", ShapeKind.Parallelogram)]
    [InlineData("A[\\Run\\]", "lean-l", ShapeKind.ParallelogramAlternate)]
    [InlineData("A[/Run\\]", "trap-b", ShapeKind.Trapezoid)]
    [InlineData("A[\\Run/]", "trap-t", ShapeKind.TrapezoidAlternate)]
    public void ClassicAndAttributeShapes_PreserveTheSameGeometryAndLabels(string classic, string name, object kindCase) {
        var kind = (ShapeKind)kindCase;
        TextScene first = MermaidDiagram.ArrangeText("flowchart TD\n" + classic, new TextLayoutOptions { Width = 60 })!;
        TextScene second = MermaidDiagram.ArrangeText("flowchart TD\nA@{ shape: " + name + ", label: \"Run\" }", new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(kind, first.Shapes.Span[0].Kind);
        Assert.Equal(kind, second.Shapes.Span[0].Kind);
        Assert.Equal(first.ToText(), second.ToText());
        Assert.Equal(first.Labels.ToArray(), second.Labels.ToArray());
        Assert.Equal(first.Rasterize(4, 8).Pixels.ToArray(), second.Rasterize(4, 8).Pixels.ToArray());
    }

    [Fact]
    public void AttributeLabels_PreserveQuotedCommasColonsAndLatestDefinitions() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA@{shape: cyl, label: \"old\"} --> B\nA@{label: \"new, label: value\"}", new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        Assert.Equal(ShapeKind.Cylinder, scene.Shapes.Span[0].Kind);
        Assert.Contains("new, label: value", string.Join(' ', scene.Labels.ToArray().Select(label => label.Text)), StringComparison.Ordinal);
        Assert.DoesNotContain(scene.Labels.ToArray(), label => label.Text == "old");
        Assert.Single(scene.Links.ToArray());
    }

    [Fact]
    public void CircleRaster_UsesCurvedGeometryRatherThanRectangleCorners() {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\nA((Run))", new TextLayoutOptions { Width = 40 })!;
        SceneShape shape = scene.Shapes.Span[0];
        Raster raster = scene.Rasterize(4, 8);
        int left = (shape.X * 4) + 2;
        int top = (shape.Y * 8) + 4;
        int right = ((shape.X + shape.Width - 1) * 4) + 2;
        Assert.Equal(0, raster.Pixels.Span[(top * raster.Width) + left]);
        Assert.Equal(1, raster.Pixels.Span[(top * raster.Width) + ((left + right) / 2)]);
        Assert.Contains('╱', scene.ToText());
    }

    [Theory]
    [InlineData("A@{shape: unknown}")]
    [InlineData("A@{shape: \"\"\"circle\"\"\"}")]
    [InlineData("A@{shape: circle, label: \"unterminated}")]
    public void UnsupportedAttributes_RetainTheCodeFallback(string node) => Assert.False(MermaidDiagram.TryArrangeText("flowchart TD\n" + node, out _, new TextLayoutOptions { Width = 60 }));
}
