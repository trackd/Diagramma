namespace Diagramma.Layout.Cells;

/// <summary>
/// Sums and extremes over spans with Enumerable's results: an int sum is checked, a float sum adds in double,
/// Max skips NaN unless every value is NaN, Min returns NaN once it meets one, ties keep the first value (so the sign of a zero),
/// and an empty Max or Min throws. They exist so layout and drawing need no LINQ, whose enumerator boxing on a List or array
/// is elided or not depending on the JIT tier, which made a render's allocation depend on how warm the process was.
/// </summary>
internal static class Folds {
    internal static int Sum(ReadOnlySpan<int> values) {
        int sum = 0;
        foreach (int value in values)
            sum = checked(sum + value);
        return sum;
    }

    internal static float Sum(ReadOnlySpan<float> values) {
        double sum = 0;
        foreach (float value in values)
            sum += value;
        return (float)sum;
    }

    internal static int Max(ReadOnlySpan<int> values) {
        if (values.IsEmpty)
            throw NoElements();
        int max = values[0];
        for (int i = 1; i < values.Length; i++) {
            if (values[i] > max)
                max = values[i];
        }
        return max;
    }

    internal static float Max(ReadOnlySpan<float> values) {
        if (values.IsEmpty)
            throw NoElements();
        float max = values[0];
        for (int i = 1; i < values.Length; i++)
            max = Max(max, values[i]);
        return max;
    }

    /// <summary>One step of Enumerable.Max over floats: a NaN so far gives way to the next value, a NaN never replaces a number.</summary>
    internal static float Max(float max, float value) => value > max || float.IsNaN(max) ? value : max;

    /// <summary>One step of Enumerable.Min over floats: a NaN wins and stays.</summary>
    internal static float Min(float min, float value) => value < min || float.IsNaN(value) ? value : min;

    internal static InvalidOperationException NoElements() => new("Sequence contains no elements");
}
