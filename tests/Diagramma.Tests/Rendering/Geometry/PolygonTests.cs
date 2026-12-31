using Diagramma.Mermaid;


namespace Diagramma.Tests.Rendering.Geometry;

public sealed class PolygonTests {
    [Theory]
    [InlineData(ShapeKind.Hexagon, 6)]
    [InlineData(ShapeKind.Parallelogram, 4)]
    [InlineData(ShapeKind.ParallelogramAlternate, 4)]
    [InlineData(ShapeKind.Trapezoid, 4)]
    [InlineData(ShapeKind.TrapezoidAlternate, 4)]
    public void PolygonVertices_StayInsideBoundsAndHaveExpectedCorners(object kindCase, int expected) {
        var kind = (ShapeKind)kindCase;
        Span<(int X, int Y)> vertices = stackalloc (int, int)[6];
        int count = Polygons.GetVertices(kind, 12, 5, vertices);
        Assert.Equal(expected, count);
        foreach ((int x, int y) in vertices[..count]) {
            Assert.InRange(x, 0, 11);
            Assert.InRange(y, 0, 4);
        }
        Assert.Equal(kind is ShapeKind.ParallelogramAlternate or ShapeKind.TrapezoidAlternate ? 0 : 2, vertices[0].X);
        if (kind == ShapeKind.Hexagon)
            Assert.Equal((0, 2), vertices[5]);
        else
            Assert.Equal(4, vertices[3].Y);
    }

    [Theory]
    [InlineData("A[/Run/]", 2, 0)]
    [InlineData("A[\\Run\\]", 0, 2)]
    [InlineData("A[/Run\\]", 2, 2)]
    [InlineData("A[\\Run/]", 0, 0)]
    public void PolygonRaster_UsesSlopedSidesRatherThanRectangleCorners(string declaration, int leftInset, int rightInset) {
        TextScene scene = MermaidDiagram.ArrangeText("flowchart TD\n" + declaration, new TextLayoutOptions { Width = 60 })!;
        Assert.NotNull(scene);
        SceneShape shape = scene.Shapes.Span[0];
        Raster raster = scene.Rasterize(4, 8);
        int y = (shape.Y * 8) + 4;
        int left = (shape.X * 4) + 2;
        int right = ((shape.X + shape.Width - 1) * 4) + 2;
        Assert.Equal(leftInset == 0 ? 1 : 0, raster.Pixels.Span[(y * raster.Width) + left]);
        Assert.Equal(rightInset == 0 ? 1 : 0, raster.Pixels.Span[(y * raster.Width) + right]);
        Assert.Equal(1, raster.Pixels.Span[(y * raster.Width) + left + (leftInset * 4)]);
        Assert.Equal(1, raster.Pixels.Span[(y * raster.Width) + right - (rightInset * 4)]);
        Assert.Contains(declaration == "A[\\Run\\]" ? '╲' : '╱', scene.ToText());
    }
}
