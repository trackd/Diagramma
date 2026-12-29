using System.Numerics;

namespace Diagramma.Tests;

/// <summary>
/// Layout asserts that state what a picture means (order, containment, overlap, spacing)
/// rather than where its pixels fall, so a harmless layout change does not break them.
/// </summary>
internal static class Geometry {
    /// <summary>The slack every check allows for rounding.</summary>
    public const float Slack = 0.5f;

    /// <summary>Asserts <paramref name="values"/> strictly increase: each one at least <paramref name="gap"/> past the one before.</summary>
    public static void Increasing(ReadOnlySpan<float> values, float gap = Slack) {
        for (int i = 1; i < values.Length; i++)
            Assert.True(values[i] - values[i - 1] >= gap, $"value {i} ({values[i]}) is not past value {i - 1} ({values[i - 1]})");
    }

    /// <summary>Asserts the steps between consecutive <paramref name="values"/> are all equal, within <paramref name="tolerance"/>.</summary>
    public static void EquallySpaced(ReadOnlySpan<float> values, float tolerance = Slack) {
        Assert.True(values.Length >= 3, "equal spacing needs three values");
        float step = values[1] - values[0];
        for (int i = 2; i < values.Length; i++)
            Assert.True(MathF.Abs(values[i] - values[i - 1] - step) <= tolerance, $"step {i} is {values[i] - values[i - 1]}, the first is {step}");
    }

    /// <summary>Asserts two values agree within <paramref name="tolerance"/>: aligned edges or centres, equal sizes.</summary>
    public static void Aligned(float expected, float actual, float tolerance = Slack) =>
        Assert.True(MathF.Abs(expected - actual) <= tolerance, $"{actual} is not aligned with {expected}");

    /// <summary>Asserts <paramref name="inner"/> lies inside <paramref name="outer"/>.</summary>
    public static void Inside((Vector2 Min, Vector2 Max) inner, (Vector2 Min, Vector2 Max) outer, float tolerance = Slack) =>
        Assert.True(inner.Min.X >= outer.Min.X - tolerance && inner.Min.Y >= outer.Min.Y - tolerance
            && inner.Max.X <= outer.Max.X + tolerance && inner.Max.Y <= outer.Max.Y + tolerance,
            $"{inner} is not inside {outer}");

    /// <summary>Asserts two boxes do not overlap (touching is fine).</summary>
    public static void Apart((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b) =>
        Assert.False(MathF.Min(a.Max.X, b.Max.X) - MathF.Max(a.Min.X, b.Min.X) > Slack
            && MathF.Min(a.Max.Y, b.Max.Y) - MathF.Max(a.Min.Y, b.Min.Y) > Slack, $"{a} overlaps {b}");

    /// <summary>Asserts <paramref name="point"/> lies on the border of <paramref name="box"/>: within it, and on one of its sides.</summary>
    public static void OnBorder(Vector2 point, (Vector2 Min, Vector2 Max) box, float tolerance = Slack) {
        Inside((point, point), box, tolerance);
        Assert.True(MathF.Abs(point.X - box.Min.X) <= tolerance || MathF.Abs(point.X - box.Max.X) <= tolerance
            || MathF.Abs(point.Y - box.Min.Y) <= tolerance || MathF.Abs(point.Y - box.Max.Y) <= tolerance, $"{point} is not on the border of {box}");
    }

    /// <summary>The box spanned by <paramref name="points"/>.</summary>
    public static (Vector2 Min, Vector2 Max) Span(ReadOnlySpan<Vector2> points) {
        Vector2 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (Vector2 point in points) {
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }
        return (min, max);
    }
}
