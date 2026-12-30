namespace Diagramma.Rendering.Geometry;

/// <summary>A precise rectangular region in cell coordinates, with retained source values and hierarchy.</summary>
internal readonly record struct Area(double X, double Y, double Width, double Height, string Id, string Label,
    double Value, SceneStyle Style, int Parent = -1) {
    /// <summary>Its cells take the style as a shape's do, the outline in its stroke and the rest on its fill; without it they are filled with it.</summary>
    internal bool Outlined { get; init; }
    internal bool Contains(double x, double y) => x >= X && x < X + Width && y >= Y && y < Y + Height;
}
