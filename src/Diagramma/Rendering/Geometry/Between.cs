using System.Numerics;

namespace Diagramma.Rendering.Geometry;

/// <summary>
/// What is between two values. The runtime's own Lerp uses a fused multiply-add where the processor has one, so a point
/// and then a pixel would depend on the processor and on how the program was compiled.
/// </summary>
internal static class Between {
    internal static Vector2 Lerp(Vector2 from, Vector2 to, float amount) => (from * (1 - amount)) + (to * amount);

    /// <summary>The point at <paramref name="t"/> of a cubic Bézier curve. Every flattening goes through these operations in this order.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Vector2 Cubic(Vector2 start, Vector2 control1, Vector2 control2, Vector2 end, float t) {
        float u = 1 - t;
        return (u * u * u * start) + (3 * u * u * t * control1) + (3 * u * t * t * control2) + (t * t * t * end);
    }

    internal static float Lerp(float from, float to, float amount) => (from * (1 - amount)) + (to * amount);

    internal static double Lerp(double from, double to, double amount) => (from * (1 - amount)) + (to * amount);
}
