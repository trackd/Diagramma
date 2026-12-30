namespace Diagramma.Rendering.Geometry;

/// <summary>
/// The sines and angles of a drawing. They are the C library's, which each system has its own of: single precision differs between two in
/// the last bit for one value in sixty, which now and then moves a point by a hundredth. Double precision hardly ever does, once it is
/// rounded to a <see cref="float"/>.
/// </summary>
internal static class Angle {
    internal static float Sin(float angle) => (float)Math.Sin(angle);

    internal static float Cos(float angle) => (float)Math.Cos(angle);

    internal static (float Sin, float Cos) SinCos(float angle) {
        (double sin, double cos) = Math.SinCos(angle);
        return ((float)sin, (float)cos);
    }

    internal static float Asin(float sine) => (float)Math.Asin(sine);

    internal static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
}
