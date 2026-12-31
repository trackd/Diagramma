using System.Numerics;

namespace Diagramma.Mermaid.Diagrams.Flowchart;

/// <summary>A bounded, sharp literal drop shadow; blurred and host CSS filters stay separate.</summary>
internal readonly record struct AgentflowShadow(Vector2 Offset, RgbaColor Ink) {
    internal static bool TryRead(ReadOnlySpan<char> source, out AgentflowShadow shadow) {
        shadow = default;
        source = source.Trim();
        const string prefix = "drop-shadow(";
        if (!source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || source.Length > 400 || source[^1] != ')')
            return false;
        source = source[prefix.Length..^1].Trim();
        if (!Word(ref source, out ReadOnlySpan<char> x) || !Length(x, out float dx) || MathF.Abs(dx) > 100 ||
            !Word(ref source, out ReadOnlySpan<char> y) || !Length(y, out float dy) || MathF.Abs(dy) > 100) {
            return false;
        }

        ReadOnlySpan<char> color = source;
        if (Word(ref source, out ReadOnlySpan<char> blur) && Length(blur, out float radius)) {
            if (radius != 0)
                return false;
            color = source;
        }
        if (!CssColor.TryRead(color.ToString(), out RgbaColor ink))
            return false;
        shadow = new(new(dx, dy), ink);
        return true;
    }

    private static bool Word(ref ReadOnlySpan<char> source, out ReadOnlySpan<char> word) {
        int end = 0;
        while (end < source.Length && !char.IsWhiteSpace(source[end]))
            end++;
        word = source[..end];
        source = source[end..].TrimStart();
        return !word.IsEmpty;
    }

    private static bool Length(ReadOnlySpan<char> source, out float value) {
        if (source.EndsWith("px", StringComparison.OrdinalIgnoreCase))
            source = source[..^2];
        return float.TryParse(source, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out value) && float.IsFinite(value);
    }

    internal void Draw(PixelSceneBuilder scene, ReadOnlySpan<Vector2> outline, bool filled, float strokeWidth, StrokePattern? pattern) {
        if (Ink.Alpha == 0)
            return;
        Span<Vector2> shifted = stackalloc Vector2[outline.Length];
        for (int i = 0; i < shifted.Length; i++)
            shifted[i] = outline[i] + Offset;
        if (filled)
            scene.FillPolygon(shifted, Ink);
        else if (strokeWidth > 0)
            scene.StrokePolygon(shifted, Ink, strokeWidth, pattern);
    }
}
