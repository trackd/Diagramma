using System.Numerics;

namespace Diagramma.Rendering.Geometry;

/// <summary>
/// A turn about a point, clockwise on screen as SVG's <c>rotate</c>. The runtime's own <c>Vector2.Transform</c> uses a fused
/// multiply-add where the processor has one, so a turned label's pixels would depend on the processor (see <see cref="Between"/>).
/// </summary>
internal readonly struct PointRotation {
    /// <summary>A thousandth of a degree: a turn this near a quarter is one, with a sine and cosine of exactly 0 and 1.</summary>
    private const float Near = 0.001f * MathF.PI / 180;

    /// <summary>Where the x and y axes' unit vectors go, and what is then added.</summary>
    private readonly Vector2 _x, _y, _shift;

    internal PointRotation(float degrees, Vector2 about) {
        float angle = MathF.IEEERemainder(degrees * (MathF.PI / 180), MathF.Tau), sin, cos;
        if (MathF.Abs(angle) < Near)
            (sin, cos) = (0, 1);
        else if (MathF.Abs(angle) > MathF.PI - Near)
            (sin, cos) = (0, -1);
        else if (MathF.Abs(MathF.Abs(angle) - (MathF.PI / 2)) < Near)
            (sin, cos) = (MathF.CopySign(1, angle), 0);
        else
            (sin, cos) = Angle.SinCos(angle);
        _x = new(cos, sin);
        _y = new(-sin, cos);
        _shift = new((about.X * (1 - cos)) + (about.Y * sin), (about.Y * (1 - cos)) - (about.X * sin));
    }

    internal Vector2 Turn(Vector2 point) => (_x * point.X) + (_y * point.Y) + _shift;

    /// <summary>An offset turned: a direction and length, with no place.</summary>
    internal Vector2 TurnOffset(Vector2 offset) => (_x * offset.X) + (_y * offset.Y);
}
