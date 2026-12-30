namespace Diagramma.Rendering.Geometry;

/// <summary>Cell-space vertices shared by text and raster outlines.</summary>
internal static class Polygons {
    internal static int GetVertices(ShapeKind kind, int width, int height, Span<(int X, int Y)> vertices) {
        int right = width - 1;
        int bottom = height - 1;
        int inset = Math.Min(2, right / 3);
        switch (kind) {
            case ShapeKind.Hexagon:
                vertices[0] = (inset, 0);
                vertices[1] = (right - inset, 0);
                vertices[2] = (right, bottom / 2);
                vertices[3] = (right - inset, bottom);
                vertices[4] = (inset, bottom);
                vertices[5] = (0, bottom / 2);
                return 6;
            case ShapeKind.Parallelogram:
                vertices[0] = (inset, 0);
                vertices[1] = (right, 0);
                vertices[2] = (right - inset, bottom);
                vertices[3] = (0, bottom);
                return 4;
            case ShapeKind.ParallelogramAlternate:
                vertices[0] = (0, 0);
                vertices[1] = (right - inset, 0);
                vertices[2] = (right, bottom);
                vertices[3] = (inset, bottom);
                return 4;
            case ShapeKind.Trapezoid:
                vertices[0] = (inset, 0);
                vertices[1] = (right - inset, 0);
                vertices[2] = (right, bottom);
                vertices[3] = (0, bottom);
                return 4;
            case ShapeKind.TrapezoidAlternate:
                vertices[0] = (0, 0);
                vertices[1] = (right, 0);
                vertices[2] = (right - inset, bottom);
                vertices[3] = (inset, bottom);
                return 4;
            default:
                return 0;
        }
    }
}
