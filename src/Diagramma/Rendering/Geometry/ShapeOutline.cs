using System.Numerics;
using Diagramma.Layout.Pixels;

namespace Diagramma.Rendering.Geometry;

/// <summary>
/// A shape's outline as <see cref="PixelShapes.Outline"/> gives it, kept as the shape until its points are asked for: a large
/// drawing whose boxes no edge clips and no hit test reaches never flattens their corners.
/// </summary>
internal sealed class ShapeOutline(ShapeKind kind, Vector2 center, Vector2 size, float? cornerRadius) : AreaOutline {
    internal ShapeKind Kind => kind;
    internal Vector2 Center => center;
    internal Vector2 Size => size;
    // NaN for none, as a command holds it (PixelCommand.Radius).
    private readonly float _radius = cornerRadius ?? float.NaN;
    internal float? CornerRadius => float.IsNaN(_radius) ? null : _radius;

    /// <summary>
    /// The points, in <paramref name="buffer"/> (<see cref="PixelShapes.MaxPoints"/> long) unless they are kept already: an edge
    /// clipped to the outline needs them only for a moment. They are the points <see cref="AreaOutline.Points"/> gives.
    /// </summary>
    internal ReadOnlySpan<Vector2> PointsIn(Span<Vector2> buffer) => KeptPoints is { } kept ? kept : buffer[..PixelShapes.Outline(kind, center, size, buffer, CornerRadius)];

    private protected override Vector2[] Flatten() {
        PointBuffer outlineBuffer = default;
        Span<Vector2> outline = outlineBuffer;
        return outline[..PixelShapes.Outline(kind, center, size, outline, CornerRadius)].ToArray();
    }
}
