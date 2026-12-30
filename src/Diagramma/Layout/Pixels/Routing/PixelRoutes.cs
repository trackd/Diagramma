using System.Numerics;

namespace Diagramma.Layout.Pixels.Routing;

/// <summary>Visibility checks shared by connector layouts. No route or label strings are created.</summary>
internal static class PixelRoutes {
    /// <summary>Whether a segment meets a box; one along its edge does with <paramref name="edges"/> alone.</summary>
    internal static bool Meets(Vector2 start, Vector2 end, Vector2 min, Vector2 max, bool edges = true) {
        Vector2 delta = end - start;
        float first = 0, last = 1;
        return Clip(start.X, delta.X, min.X, max.X) && Clip(start.Y, delta.Y, min.Y, max.Y);

        bool Clip(float value, float change, float low, float high) {
            if (change == 0)
                return edges ? value >= low && value <= high : value > low && value < high;
            float a = (low - value) / change, b = (high - value) / change;
            first = MathF.Max(first, MathF.Min(a, b));
            last = MathF.Min(last, MathF.Max(a, b));
            return first <= last;
        }
    }

    internal static Vector2 Border(Vector2 inside, Vector2 toward, Vector2 min, Vector2 max) {
        Vector2 delta = toward - inside;
        float distance = 1;
        if (delta.X > 0)
            distance = MathF.Min(distance, (max.X - inside.X) / delta.X);
        else if (delta.X < 0)
            distance = MathF.Min(distance, (min.X - inside.X) / delta.X);
        if (delta.Y > 0)
            distance = MathF.Min(distance, (max.Y - inside.Y) / delta.Y);
        else if (delta.Y < 0)
            distance = MathF.Min(distance, (min.Y - inside.Y) / delta.Y);
        return inside + (delta * distance);
    }

    internal static bool Crosses(Vector2 from, Vector2 to, Vector2 min, Vector2 max) {
        Vector2 delta = to - from;
        float low = 0, high = 1;
        return Slab(from.X, delta.X, min.X, max.X, ref low, ref high)
            && Slab(from.Y, delta.Y, min.Y, max.Y, ref low, ref high);
    }

    private static bool Slab(float origin, float direction, float min, float max, ref float low, ref float high) {
        if (MathF.Abs(direction) < 0.0001f)
            return origin > min && origin < max;
        float first = (min - origin) / direction, last = (max - origin) / direction;
        low = MathF.Max(low, MathF.Min(first, last));
        high = MathF.Min(high, MathF.Max(first, last));
        return low < high;
    }
}
